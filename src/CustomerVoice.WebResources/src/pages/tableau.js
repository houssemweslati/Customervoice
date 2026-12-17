// Tableau de bord : NPS, CSAT, CES, taux de réponse, NPS par mois, tableau par agence, retours à traiter.
// Toutes les requêtes passent par les droits de l'utilisateur : chacun ne voit que son périmètre.
import { api, formatted } from '../lib/api.js';
import { L } from '../lib/i18n.js';
import { h, page, champ, liste, tableau, erreur, vider, chargement, entete, tuile, etoiles, carteTete, lien } from '../lib/ui.js';
import * as T from '../lib/tableau.js';
import { indicateursRetours } from '../lib/retours.js';

const main = page('tableau', L('Tableau de bord', 'لوحة القيادة', 'Dashboard'));
const barre = h('div', { class: 'grille', style: { gridTemplateColumns: 'repeat(auto-fill,minmax(170px,1fr))', marginBottom: '20px' } });
const kpis = h('div', { class: 'tuiles' });
const graph = h('div');
const repart = h('div');
const agences = h('div', { class: 'carte', style: { padding: 0 } });
const comptes = h('div');
main.append(entete(L('Tableau de bord', 'لوحة القيادة', 'Dashboard'), L('Vous voyez les agences de votre périmètre CRM.', 'ترى فروع نطاقك في CRM.', 'You see the branches within your CRM scope.')),
  barre, kpis,
  h('div', { style: { display: 'flex', flexWrap: 'wrap', gap: '16px', alignItems: 'stretch' } },
    h('div', { class: 'carte', style: { flex: '2 1 520px', minWidth: '0', marginBottom: '0' } }, carteTete(L('NPS par mois', 'NPS حسب الشهر', 'NPS by month')), graph),
    h('div', { class: 'carte', style: { flex: '1 1 280px', marginBottom: '0' } }, carteTete(L('Répartition NPS', 'توزيع NPS', 'NPS breakdown')), repart)),
  h('div', { class: 'carte', style: { marginTop: '16px', padding: '0', overflow: 'hidden' } }, h('div', { style: { padding: '16px 20px 4px' } }, carteTete(L('Par agence', 'حسب الفرع', 'By branch'))), agences));
agences.className = ''; agences.style.padding = '0';
main.append(h('div', { class: 'carte', style: { marginTop: '16px', padding: '0', overflow: 'hidden' } }, h('div', { style: { padding: '16px 20px 4px' } },
  carteTete(L('Par compte', 'حسب الحساب', 'By account'), h('span', { class: 'petit' }, L('15 comptes les plus interrogés', 'أكثر 15 حسابا', 'Top 15 accounts by responses')))), comptes));

const iso = d => d.toISOString().substring(0, 10);
const du = h('input', { type: 'date', value: iso(new Date(Date.now() - 365 * 864e5)) });
const au = h('input', { type: 'date', value: iso(new Date()) });
const enquete = liste([], '');
const canal = liste([{ value: '', label: L('Tous', 'الكل', 'All') }, { value: 1, label: L('E-mail', 'بريد', 'E-mail') }, { value: 2, label: L('Téléphone', 'هاتف', 'Phone') }], '');
const agence = liste([], '');

async function init() {
  try {
    const [enq, bus] = await Promise.all([
      api().list('inet_enquete', '$select=inet_enqueteid,inet_name&$filter=statecode eq 0&$orderby=inet_name'),
      api().list('businessunit', '$select=businessunitid,name&$filter=isdisabled eq false&$orderby=name'),
    ]);
    enquete.append(h('option', { value: '' }, L('Toutes les enquêtes', 'كل الاستبيانات', 'All surveys')), ...enq.map(e => h('option', { value: e.inet_enqueteid }, e.inet_name)));
    agence.append(h('option', { value: '' }, L('Toutes les agences', 'كل الفروع', 'All branches')), ...bus.map(b => h('option', { value: b.businessunitid }, b.name)));
    barre.append(champ(L('Du', 'من', 'From'), du), champ(L('Au', 'إلى', 'To'), au), champ(L('Enquête', 'الاستبيان', 'Survey'), enquete),
      champ(L('Canal', 'القناة', 'Channel'), canal), champ(L('Agence', 'الفرع', 'Branch'), agence));
    for (const x of [du, au, enquete, canal, agence]) x.addEventListener('change', charger);
    charger();
  } catch (e) { erreur(e); }
}

function filtres() {
  return { du: du.value ? new Date(du.value + 'T00:00:00Z') : null, au: au.value ? new Date(au.value + 'T00:00:00Z') : null, enquete: enquete.value || null, canal: canal.value ? Number(canal.value) : null, agence: agence.value || null };
}

const fmt = (v, suffixe = '') => v == null ? '—' : (v > 0 && suffixe === '' ? '+' : '') + v + suffixe;

async function charger() {
  chargement(kpis);
  vider(graph); vider(agences); vider(repart); vider(comptes);
  try {
    const f = filtres();
    const [tot, env, mois, parAg, retours, rep, parCompte] = await Promise.all([
      api().fetchXml('inet_reponse', T.fetchTotaux(f)),
      api().fetchXml('inet_invitation', T.fetchEnvoyees(f)),
      api().fetchXml('inet_reponse', T.fetchParMois(f)),
      api().fetchXml('inet_reponse', T.fetchParAgence(f)),
      api().list('inet_retour', '$select=inet_statut,inet_echeance,inet_cloturele&$filter=createdon ge ' + (f.du || new Date(0)).toISOString()
        + (f.enquete ? ' and _inet_enquete_value eq ' + f.enquete : '')),
      api().fetchXml('inet_reponse', T.fetchRepartitionNps(f)).catch(() => []),
      api().fetchXml('inet_reponse', T.fetchParCompte(f)).catch(() => []),
    ]);
    const k = T.indicateurs(tot[0]);
    const envoyees = Number(env[0] && env[0].n) || 0;
    const taux = T.tauxReponse(k.reponses, envoyees);
    const r = indicateursRetours(retours);
    const tonNps = k.nps == null ? 'bleu' : k.nps < 0 ? 'rouge' : k.nps >= 30 ? 'vert' : 'bleu';
    vider(kpis).append(
      tuile({ titre: 'NPS', valeur: fmt(k.nps), sous: k.reponsesNps + L(' notes', ' تقييمات', ' ratings'), style: 'plein', ton: tonNps, onActualiser: charger,
        onclick: () => { location.href = lien('reponses'); } }),
      tuile({ titre: 'CSAT', valeur: k.csat == null ? '—' : k.csat + ' %', sous: L('clients satisfaits (4–5)', 'عملاء راضون', 'satisfied (4–5)'), style: 'plein', ton: k.csat != null && k.csat < 60 ? 'orange' : 'vert', onActualiser: charger }),
      tuile({ titre: 'CES', valeur: k.ces == null ? '—' : String(k.ces), sous: L('effort moyen (1–5)', 'متوسط الجهد', 'average effort (1–5)'), style: 'teinte', ton: 'orange' }),
      tuile({ titre: L('Taux de réponse', 'نسبة الإجابة', 'Response rate'), valeur: taux == null ? '—' : taux + ' %', sous: k.reponses + ' / ' + envoyees + L(' invitations', ' دعوة', ' invitations'), style: 'teinte', ton: 'violet',
        onclick: () => { location.href = lien('invitations'); } }),
      tuile({ titre: L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), valeur: String(r.ouverts), sous: r.horsDelai + L(' hors délai', ' متأخرة', ' overdue'), style: 'teinte', ton: r.horsDelai ? 'rouge' : 'gris',
        couleurValeur: r.horsDelai ? '#b91c1c' : null, onclick: () => { location.href = lien('retours'); } }),
      tuile({ titre: L('Traités dans le délai', 'عولجت في الموعد', 'Handled on time'), valeur: r.pctDansDelai == null ? '—' : r.pctDansDelai + ' %', sous: L('retours clôturés', 'ملاحظات مغلقة', 'closed follow-ups'), style: 'standard', ton: 'vert' }));
    dessinerNps(T.serieMensuelle(mois));
    dessinerRepartition(T.repartitionNps(rep));
    const lignes = parAg.map(x => ({ nom: x['agence@OData.Community.Display.V1.FormattedValue'] || formatted(x, 'agence') || '—', ...T.indicateurs(x) })).sort((a, b) => b.reponses - a.reponses);
    agences.append(tableau([
      { titre: L('Agence', 'الفرع', 'Branch'), val: x => x.nom },
      { titre: L('Réponses', 'الإجابات', 'Responses'), val: x => String(x.reponses) },
      { titre: 'NPS', val: x => fmt(x.nps) },
      { titre: 'CSAT', val: x => x.csat == null ? '—' : x.csat + ' %' },
      { titre: 'CES', val: x => x.ces == null ? '—' : String(x.ces) },
    ], lignes));
    const lc = parCompte.filter(x => x.compte).map(x => ({ id: x.compte, nom: formatted(x, 'compte') || '—', ...T.indicateurs(x) })).sort((a, b) => b.reponses - a.reponses).slice(0, 15);
    comptes.append(tableau([
      { titre: L('Compte', 'الحساب', 'Account'), val: x => h('a', { href: lien('clients', { compte: x.id }) }, x.nom) },
      { titre: L('Réponses', 'الإجابات', 'Responses'), val: x => String(x.reponses) },
      { titre: 'NPS', val: x => fmt(x.nps) },
      { titre: 'CSAT', val: x => x.csat == null ? '—' : x.csat + ' %' },
      { titre: 'CES', val: x => x.ces == null ? '—' : String(x.ces) },
    ], lc));
  } catch (e) { vider(kpis); erreur(e); }
}

/** Courbe NPS par mois, sur une échelle ajustée aux valeurs (graduations de 10). */
function dessinerNps(serie) {
  const pts = serie.filter(x => x.nps != null);
  if (!pts.length) { graph.append(h('div', { class: 'vide' }, L('Pas encore de note NPS sur la période.', 'لا توجد تقييمات NPS.', 'No NPS rating in this period yet.'))); return; }
  const vals = pts.map(p => p.nps);
  const bas = Math.max(-100, Math.floor((Math.min(...vals) - 5) / 10) * 10), haut = Math.min(100, Math.ceil((Math.max(...vals) + 5) / 10) * 10);
  const W = 720, H = 260, G = 44, D = 24, Hh = 16, B = 32, pw = W - G - D, ph = H - Hh - B;
  const x = i => G + (pts.length === 1 ? pw / 2 : i * pw / (pts.length - 1));
  const y = v => Hh + ph - (v - bas) / (haut - bas || 1) * ph;
  const ns = 'http://www.w3.org/2000/svg';
  const cp = getComputedStyle(document.documentElement).getPropertyValue('--c').trim() || '#0f6cbd';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 ' + W + ' ' + H);
  svg.setAttribute('role', 'img');
  svg.setAttribute('aria-label', L('NPS par mois : ', 'NPS حسب الشهر: ', 'NPS by month: ') + pts.map(p => p.cle + ' ' + p.nps).join(', '));
  svg.style.width = '100%'; svg.style.height = 'auto';
  const el = (t, a, txt) => { const e = document.createElementNS(ns, t); for (const [k, v] of Object.entries(a)) e.setAttribute(k, v); if (txt != null) e.textContent = txt; svg.append(e); return e; };
  for (let g = bas; g <= haut; g += 10) {
    el('line', { x1: G, x2: W - D, y1: y(g), y2: y(g), stroke: g === 0 ? '#9aa1ab' : '#eceff3', 'stroke-width': 1 });
    el('text', { x: G - 8, y: y(g) + 4, 'text-anchor': 'end', 'font-size': 11, fill: '#5d6470' }, (g > 0 ? '+' : '') + g);
  }
  const grad = el('defs', {}); grad.innerHTML = '<linearGradient id="aireNps" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="' + cp + '" stop-opacity=".22"/><stop offset="1" stop-color="' + cp + '" stop-opacity="0"/></linearGradient>';
  if (pts.length > 1) el('polygon', { points: x(0) + ',' + y(bas) + ' ' + pts.map((p, i) => x(i) + ',' + y(p.nps)).join(' ') + ' ' + x(pts.length - 1) + ',' + y(bas), fill: 'url(#aireNps)' });
  el('polyline', { points: pts.map((p, i) => x(i) + ',' + y(p.nps)).join(' '), fill: 'none', stroke: cp, 'stroke-width': 2.5, 'stroke-linejoin': 'round', 'stroke-linecap': 'round' });
  pts.forEach((p, i) => {
    el('circle', { cx: x(i), cy: y(p.nps), r: 4.5, fill: '#fff', stroke: cp, 'stroke-width': 2.5 }).append(Object.assign(document.createElementNS(ns, 'title'), { textContent: p.cle + ' : NPS ' + p.nps + ' (' + p.reponsesNps + ')' }));
    el('text', { x: x(i), y: H - 10, 'text-anchor': 'middle', 'font-size': 11, fill: '#5d6470' }, p.cle.substring(5) + '/' + p.cle.substring(2, 4));
  });
  const der = pts[pts.length - 1];
  el('text', { x: x(pts.length - 1), y: y(der.nps) - 10, 'text-anchor': 'end', 'font-size': 12, 'font-weight': 600, fill: cp }, (der.nps > 0 ? '+' : '') + der.nps);
  graph.append(svg);
}

/** Barre empilée promoteurs / passifs / détracteurs, avec la légende chiffrée. */
function dessinerRepartition(r) {
  if (!r.total) { repart.append(h('div', { class: 'vide' }, L('Pas encore de note NPS.', 'لا توجد تقييمات.', 'No NPS rating yet.'))); return; }
  const parts = [
    [L('Promoteurs (9–10)', 'المروّجون (9–10)', 'Promoters (9–10)'), r.pctPromoteurs, r.promoteurs, '#16a34a'],
    [L('Passifs (7–8)', 'المحايدون (7–8)', 'Passives (7–8)'), r.pctPassifs, r.passifs, '#f59e0b'],
    [L('Détracteurs (0–6)', 'المنتقدون (0–6)', 'Detractors (0–6)'), r.pctDetracteurs, r.detracteurs, '#dc2626'],
  ];
  repart.append(
    h('div', { style: { display: 'flex', height: '14px', borderRadius: '7px', overflow: 'hidden', margin: '8px 0 20px', gap: '2px' }, role: 'img',
      'aria-label': parts.map(p => p[0] + ' ' + p[1] + ' %').join(', ') }, parts.map(p => h('div', { style: { width: p[1] + '%', background: p[3] } }))),
    h('div', { class: 'pile' }, parts.map(p => h('div', { class: 'ligne', style: { flexWrap: 'nowrap', gap: '10px', fontSize: '14px' } },
      h('span', { style: { width: '12px', height: '12px', borderRadius: '3px', background: p[3], flex: '0 0 auto' } }),
      h('span', { style: { flex: '1' } }, p[0]), h('span', { class: 'petit' }, String(p[2])), h('b', { style: { fontWeight: '600', minWidth: '44px', textAlign: 'end' } }, p[1] + ' %')))),
    h('p', { class: 'petit', style: { marginBottom: '0' } }, r.total + L(' notes NPS', ' تقييم NPS', ' NPS ratings')));
}

init();
