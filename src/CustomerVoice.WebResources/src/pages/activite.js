// Activité d'un agent : ses scores comparés à l'ensemble, la répartition NPS, ses retours à traiter et ses dernières réponses.
// Par défaut l'utilisateur connecté ; un responsable peut choisir un autre agent (les droits CRM limitent ce qu'il voit).
import { api, formatted } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, champ, erreur, vider, chargement, entete, lien, data, tuile, etoiles, carteTete } from '../lib/ui.js';
import * as T from '../lib/tableau.js';
import { fetchReponses } from '../lib/explorateur.js';
import { indicateursRetours, enRetard, restant } from '../lib/retours.js';
import * as V from '../lib/vues.js';

const main = page('activite', L('Activité', 'النشاط', 'Activity'));
const barre = h('div', { class: 'ex-filtres' });
const kpis = h('div', { class: 'tuiles' });
const corps = h('div', { class: 'ex-corps' });
main.append(h('style', {}, V.CSS_EXPLORATEUR + '.ac-ecart{font-size:13px}.ac-ecart.plus{color:#0b5a26}.ac-ecart.moins{color:var(--err)}'
  + '.ac-barre{display:flex;gap:2px;height:14px;border-radius:7px;overflow:hidden;background:var(--surf-haut);margin:4px 0 16px}.ac-barre span{display:block}'),
  entete(L('Activité', 'النشاط', 'Activity'), L('Les résultats d\'un agent : ses scores, ses retours à traiter, ses dernières réponses.', 'نتائج الوكيل: تقييماته وملاحظاته وآخر الإجابات.', 'An agent\'s results: scores, follow-ups and latest responses.')),
  barre, kpis, corps);

const params = V.parametres(data());
const iso = d => d.toISOString().substring(0, 10);
const du = h('input', { type: 'date', value: iso(new Date(Date.now() - 90 * 864e5)) });
const au = h('input', { type: 'date', value: iso(new Date()) });
let agent, moi;

async function init() {
  chargement(corps);
  try {
    const [qui, r] = await Promise.all([api().whoAmI(), V.references()]);
    moi = qui.UserId;
    const valeurs = r.agents.filter(([id]) => id.toLowerCase() !== moi.toLowerCase());
    agent = V.listeRef(L('Moi', 'أنا', 'Me'), valeurs);
    agent.options[0].value = moi;   // premier choix « Moi » = l'utilisateur connecté
    if (params.agent && params.agent.toLowerCase() !== moi.toLowerCase()) {
      if (![...agent.options].some(o => o.value.toLowerCase() === params.agent.toLowerCase())) agent.append(h('option', { value: params.agent }, params.agentNom || params.agent));
      agent.value = [...agent.options].find(o => o.value.toLowerCase() === params.agent.toLowerCase()).value;
    }
    barre.append(champ(L('Agent', 'الوكيل', 'Agent'), agent), champ(L('Du', 'من', 'From'), du), champ(L('Au', 'إلى', 'To'), au));
    for (const x of [agent, du, au]) x.addEventListener('change', charger);
    await charger();
  } catch (e) { vider(corps); erreur(e); }
}

function ecart(v, ref, suffixe = '') {
  if (v == null || ref == null) return null;
  const d = Math.round((v - ref) * 10) / 10;
  return h('span', { class: 'ac-ecart ' + (d > 0 ? 'plus' : d < 0 ? 'moins' : '') }, (d > 0 ? '+' : '') + d + suffixe + ' ' + L('vs ensemble', 'مقارنة بالكل', 'vs all'));
}

async function charger() {
  chargement(corps); vider(kpis);
  try {
    const id = agent.value, nom = agent.options[agent.selectedIndex].textContent;
    const f = { du: du.value ? new Date(du.value) : null, au: au.value ? new Date(au.value) : null };
    const fa = { ...f, agent: id };
    const [totA, totG, rep, retours, dernieres] = await Promise.all([
      api().fetchXml('inet_reponse', T.fetchTotaux(fa)).then(x => T.indicateurs(x[0])),
      api().fetchXml('inet_reponse', T.fetchTotaux(f)).then(x => T.indicateurs(x[0])).catch(() => null),
      api().fetchXml('inet_reponse', T.fetchRepartitionNps(fa)).then(T.repartitionNps),
      api().list('inet_retour', '$select=inet_retourid,inet_name,inet_statut,inet_echeance,inet_cloturele,inet_escalade,_inet_contact_value&$filter=_ownerid_value eq ' + id
        + ' and (inet_statut ne 4 or inet_cloturele ge ' + new Date(Date.now() - 30 * 864e5).toISOString() + ')&$orderby=inet_echeance asc').catch(() => []),
      api().fetchXmlPage('inet_reponse', fetchReponses({ ...fa, statut: 2 }, { page: 1, taille: 10 })),
    ]);
    const g = totG || {};
    const kr = indicateursRetours(retours);
    const ton = (v, ref, inverse) => v == null || ref == null ? 'bleu' : (inverse ? v <= ref : v >= ref) ? 'vert' : 'rouge';
    const ecartTxt = (v, ref, suffixe = '') => { const e = ecart(v, ref, suffixe); return e ? e.textContent : L('sur la période', 'خلال الفترة', 'in the period'); };
    kpis.append(
      tuile({ titre: 'NPS', valeur: totA.nps == null ? '—' : String(totA.nps), sous: ecartTxt(totA.nps, g.nps), style: 'plein', ton: ton(totA.nps, g.nps), onActualiser: charger }),
      tuile({ titre: 'CSAT', valeur: totA.csat == null ? '—' : totA.csat + ' %', sous: ecartTxt(totA.csat, g.csat, ' %'), style: 'plein', ton: totA.csat == null ? 'bleu' : ton(totA.csat, g.csat) }),
      tuile({ titre: 'CES', valeur: totA.ces == null ? '—' : String(totA.ces), sous: g.ces != null ? L('ensemble ', 'الكل ', 'all ') + g.ces : '', style: 'teinte', ton: 'orange' }),
      tuile({ titre: L('Réponses', 'الإجابات', 'Responses'), valeur: String(totA.reponses), sous: L('sur la période', 'خلال الفترة', 'in the period'), style: 'teinte', ton: 'violet',
        onclick: () => { location.href = lien('reponses', { agent: id, agentNom: nom }); } }),
      tuile({ titre: L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), valeur: String(kr.ouverts), sous: kr.horsDelai ? kr.horsDelai + ' ' + L('hors délai', 'متأخرة', 'overdue') : L('aucun en retard', 'لا تأخير', 'none overdue'),
        style: 'teinte', ton: kr.horsDelai ? 'rouge' : 'gris' }));
    const pct = (n, c) => h('span', { style: { width: n + '%', background: c } });
    vider(corps).append(
      h('div', { style: { flex: '1 1 320px', minWidth: '0', display: 'flex', flexDirection: 'column', gap: '16px' } },
        h('div', { class: 'carte', style: { margin: '0' } }, carteTete(L('Répartition NPS', 'توزيع NPS', 'NPS breakdown')),
          rep.total ? h('div', {}, h('div', { class: 'ac-barre' }, pct(rep.pctPromoteurs, '#16a34a'), pct(rep.pctPassifs, '#f59e0b'), pct(rep.pctDetracteurs, '#dc2626')),
            V.definitions([[L('Promoteurs', 'مروّجون', 'Promoters'), rep.promoteurs + ' (' + rep.pctPromoteurs + ' %)'], [L('Passifs', 'محايدون', 'Passives'), rep.passifs + ' (' + rep.pctPassifs + ' %)'],
              [L('Détracteurs', 'منتقدون', 'Detractors'), h('a', { href: lien('reponses', { agent: id, agentNom: nom, nps: 'detracteur' }) }, rep.detracteurs + ' (' + rep.pctDetracteurs + ' %)')]]))
            : h('div', { class: 'vide' }, L('Aucune note NPS sur la période.', 'لا توجد تقييمات.', 'No NPS score in the period.'))),
        h('div', { class: 'carte', style: { margin: '0' } }, carteTete(L('Ses retours à traiter', 'ملاحظاته', 'Their follow-ups')),
          retours.filter(r => r.inet_statut !== 4).length ? h('div', {}, retours.filter(r => r.inet_statut !== 4).map(r => h('div', { class: 'ex-qr ligne' },
            h('a', { href: lien('retours', r.inet_retourid), style: { flex: '1' } }, formatted(r, '_inet_contact_value') || r.inet_name),
            h('span', { class: 'badge ' + (enRetard(r) ? 'err' : 'att') }, restant(r.inet_echeance)))))
            : h('div', { class: 'vide' }, L('Aucun retour ouvert.', 'لا توجد ملاحظات مفتوحة.', 'No open follow-up.')))),
      h('div', { class: 'carte', style: { flex: '2 1 480px', minWidth: '0', margin: '0', padding: '0' } },
        h('div', { class: 'ligne', style: { justifyContent: 'space-between', padding: '16px 16px 0' } }, h('h2', { style: { margin: '0' } }, L('Dernières réponses', 'آخر الإجابات', 'Latest responses')),
          h('a', { href: lien('reponses', { agent: id, agentNom: nom }) }, L('Toutes ses réponses', 'كل إجاباته', 'All their responses'))),
        dernieres.lignes.length ? h('table', {}, h('thead', {}, h('tr', {}, [L('Date', 'التاريخ', 'Date'), L('Client', 'العميل', 'Customer'), L('Enquête', 'الاستبيان', 'Survey'), 'NPS', 'CSAT'].map(t => h('th', {}, t)))),
          h('tbody', {}, dernieres.lignes.map(r => h('tr', { class: 'clic', onclick: () => { location.href = lien('reponses', { reponse: r.inet_reponseid, tout: true }); } },
            h('td', {}, dateHeure(r.createdon)), h('td', {}, formatted(r, '_inet_contact_value') || '—'), h('td', {}, formatted(r, 'v.inet_enquete') || ''),
            h('td', {}, V.pastilleNps(r.inet_npsbrut)), h('td', {}, V.nombre(r.inet_csatnote)))))) : h('div', { class: 'vide' }, L('Aucune réponse sur la période.', 'لا توجد إجابات.', 'No responses in the period.'))));
  } catch (e) { vider(corps); erreur(e); }
}

init();
