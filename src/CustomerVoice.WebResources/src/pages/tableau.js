// Tableau de bord : NPS, CSAT, CES, taux de réponse, NPS par mois, tableau par agence, retours à traiter.
// Toutes les requêtes passent par les droits de l'utilisateur : chacun ne voit que son périmètre.
import { api, formatted } from '../lib/api.js';
import { L } from '../lib/i18n.js';
import { h, page, champ, liste, tableau, erreur, vider, chargement } from '../lib/ui.js';
import * as T from '../lib/tableau.js';
import { indicateursRetours } from '../lib/retours.js';

const main = page('tableau', L('Tableau de bord', 'لوحة القيادة', 'Dashboard'));
const barre = h('div', { class: 'carte grille', style: { gridTemplateColumns: 'repeat(auto-fill,minmax(170px,1fr))' } });
const kpis = h('div', { class: 'grille', style: { gridTemplateColumns: 'repeat(auto-fill,minmax(170px,1fr))' } });
const graph = h('div', { class: 'carte' });
const agences = h('div', { class: 'carte', style: { padding: 0 } });
main.append(h('h1', {}, L('Tableau de bord', 'لوحة القيادة', 'Dashboard')), barre, kpis,
  h('h2', {}, L('NPS par mois', 'NPS حسب الشهر', 'NPS by month')), graph,
  h('h2', {}, L('Par agence', 'حسب الفرع', 'By branch')), agences);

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

function carteKpi(titre, valeur, sous, couleur) {
  return h('div', { class: 'carte' }, h('div', { class: 'petit' }, titre), h('div', { class: 'kpi', style: { color: couleur || null } }, valeur), h('div', { class: 'petit' }, sous || ''));
}

const fmt = (v, suffixe = '') => v == null ? '—' : (v > 0 && suffixe === '' ? '+' : '') + v + suffixe;

async function charger() {
  chargement(kpis);
  vider(graph); vider(agences);
  try {
    const f = filtres();
    const [tot, env, mois, parAg, retours] = await Promise.all([
      api().fetchXml('inet_reponse', T.fetchTotaux(f)),
      api().fetchXml('inet_invitation', T.fetchEnvoyees(f)),
      api().fetchXml('inet_reponse', T.fetchParMois(f)),
      api().fetchXml('inet_reponse', T.fetchParAgence(f)),
      api().list('inet_retour', '$select=inet_statut,inet_echeance,inet_cloturele&$filter=createdon ge ' + (f.du || new Date(0)).toISOString()
        + (f.enquete ? ' and _inet_enquete_value eq ' + f.enquete : '')),
    ]);
    const k = T.indicateurs(tot[0]);
    const envoyees = Number(env[0] && env[0].n) || 0;
    const taux = T.tauxReponse(k.reponses, envoyees);
    const r = indicateursRetours(retours);
    vider(kpis).append(
      carteKpi('NPS', fmt(k.nps), k.reponsesNps + L(' notes', ' تقييمات', ' ratings'), k.nps == null ? null : k.nps >= 30 ? 'var(--ok)' : k.nps < 0 ? 'var(--err)' : 'var(--att)'),
      carteKpi('CSAT', k.csat == null ? '—' : k.csat + ' %', L('clients satisfaits (4–5)', 'عملاء راضون', 'satisfied (4–5)')),
      carteKpi('CES', k.ces == null ? '—' : String(k.ces), L('effort moyen (1–5)', 'متوسط الجهد', 'average effort (1–5)')),
      carteKpi(L('Taux de réponse', 'نسبة الإجابة', 'Response rate'), taux == null ? '—' : taux + ' %', k.reponses + ' / ' + envoyees),
      carteKpi(L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), String(r.ouverts), r.horsDelai + L(' hors délai', ' متأخرة', ' overdue'), r.horsDelai ? 'var(--err)' : null),
      carteKpi(L('Traités dans le délai', 'عولجت في الموعد', 'Handled on time'), r.pctDansDelai == null ? '—' : r.pctDansDelai + ' %', ''));
    dessinerNps(T.serieMensuelle(mois));
    const lignes = parAg.map(x => ({ nom: x['agence@OData.Community.Display.V1.FormattedValue'] || formatted(x, 'agence') || '—', ...T.indicateurs(x) })).sort((a, b) => b.reponses - a.reponses);
    agences.append(tableau([
      { titre: L('Agence', 'الفرع', 'Branch'), val: x => x.nom },
      { titre: L('Réponses', 'الإجابات', 'Responses'), val: x => String(x.reponses) },
      { titre: 'NPS', val: x => fmt(x.nps) },
      { titre: 'CSAT', val: x => x.csat == null ? '—' : x.csat + ' %' },
      { titre: 'CES', val: x => x.ces == null ? '—' : String(x.ces) },
    ], lignes));
  } catch (e) { vider(kpis); erreur(e); }
}

/** Barres NPS de −100 à +100 autour d'un axe zéro, avec la valeur sur chaque barre. */
function dessinerNps(serie) {
  const pts = serie.filter(x => x.nps != null);
  if (!pts.length) { graph.append(h('div', { class: 'vide' }, L('Pas encore de note NPS sur la période.', 'لا توجد تقييمات NPS.', 'No NPS rating in this period yet.'))); return; }
  const W = Math.max(320, pts.length * 56), H = 220, zero = H / 2, pas = W / pts.length, ech = (H / 2 - 24) / 100;
  const ns = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 ' + W + ' ' + (H + 20));
  svg.setAttribute('role', 'img');
  svg.setAttribute('aria-label', L('NPS par mois', 'NPS حسب الشهر', 'NPS by month'));
  svg.style.width = '100%'; svg.style.maxHeight = '280px';
  const el = (t, a, txt) => { const e = document.createElementNS(ns, t); for (const [k, v] of Object.entries(a)) e.setAttribute(k, v); if (txt != null) e.textContent = txt; svg.append(e); return e; };
  el('line', { x1: 0, x2: W, y1: zero, y2: zero, stroke: '#8a8886', 'stroke-width': 1 });
  pts.forEach((p, i) => {
    const x = i * pas + pas * 0.2, w = pas * 0.6, hgt = Math.abs(p.nps) * ech;
    const y = p.nps >= 0 ? zero - hgt : zero;
    el('rect', { x, y, width: w, height: Math.max(1, hgt), rx: 2, fill: p.nps >= 0 ? '#0f6cbd' : '#c4314b' }).append(Object.assign(document.createElementNS(ns, 'title'), { textContent: p.cle + ' : NPS ' + p.nps + ' (' + p.reponsesNps + ')' }));
    el('text', { x: x + w / 2, y: p.nps >= 0 ? y - 4 : y + hgt + 12, 'text-anchor': 'middle', 'font-size': 11, fill: '#1f2328' }, (p.nps > 0 ? '+' : '') + p.nps);
    el('text', { x: x + w / 2, y: H + 14, 'text-anchor': 'middle', 'font-size': 11, fill: '#5f6b7a' }, p.cle.substring(5) + '/' + p.cle.substring(2, 4));
  });
  graph.append(svg);
}

init();
