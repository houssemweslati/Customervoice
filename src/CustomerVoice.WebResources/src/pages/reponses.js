// Réponses : exploration filtrée (période, enquête, campagne, canal, agence, agent, client, scores), détail question par question,
// export CSV. Toutes les lectures passent par les droits CRM de l'utilisateur.
import { api, formatted } from '../lib/api.js';
import { L, getLangue, dateHeure } from '../lib/i18n.js';
import { h, page, champ, texte, erreur, vider, chargement, entete, bouton, lien, data } from '../lib/ui.js';
import { fetchReponses, reponsesLisibles } from '../lib/explorateur.js';
import { chargerQuestions } from '../lib/enquetes.js';
import * as V from '../lib/vues.js';

const main = page('reponses', L('Réponses', 'الإجابات', 'Responses'));
const filtres = h('div', { class: 'ex-filtres' });
const actions = h('div', { class: 'ex-actions' });
const zone = h('div', { class: 'ex-liste' });
const detail = V.panneau(L('Détail de la réponse', 'تفاصيل الإجابة', 'Response detail'));
main.append(h('style', {}, V.CSS_EXPLORATEUR),
  entete(L('Réponses', 'الإجابات', 'Responses'), L('Toutes les réponses de votre périmètre, filtrées comme vous le souhaitez.', 'كل إجابات نطاقك مع التصفية.', 'All responses in your scope, filtered as you need.')),
  filtres, actions, h('div', { class: 'ex-corps' }, zone, detail));

const iso = d => d.toISOString().substring(0, 10);
const params = V.parametres(data());
const du = h('input', { type: 'date', value: iso(new Date(Date.now() - 90 * 864e5)) });
const au = h('input', { type: 'date', value: iso(new Date()) });
const client = texte('', { placeholder: L('Nom du client', 'اسم العميل', 'Customer name'), type: 'search' });
const statut = V.listeRef(L('Tous', 'الكل', 'All'), [[2, L('Terminées', 'مكتملة', 'Completed')], [1, L('Partielles', 'جزئية', 'Partial')]]);
statut.value = '2';
const canal = V.listeRef(L('Tous', 'الكل', 'All'), [[1, L('E-mail', 'بريد', 'E-mail')], [2, L('Téléphone', 'هاتف', 'Phone')]]);
const nps = V.listeRef(L('Toutes', 'الكل', 'All'), [['promoteur', L('Promoteurs (9-10)', 'مروّجون', 'Promoters (9-10)')], ['passif', L('Passifs (7-8)', 'محايدون', 'Passives (7-8)')], ['detracteur', L('Détracteurs (0-6)', 'منتقدون', 'Detractors (0-6)')]]);
const csat = V.listeRef(L('Tous', 'الكل', 'All'), [['satisfait', L('Satisfaits (4-5)', 'راضون', 'Satisfied (4-5)')], ['insatisfait', L('Non satisfaits', 'غير راضين', 'Not satisfied')]]);
const ces = V.listeRef(L('Tous', 'الكل', 'All'), [['faible', L('Effort faible (≤ 2)', 'جهد قليل', 'Low effort (≤ 2)')], ['eleve', L('Effort élevé (≥ 4)', 'جهد كبير', 'High effort (≥ 4)')]]);
const avecRetour = h('input', { type: 'checkbox' });
let enquete, campagne, agence, agent;
const etat = { page: 1, taille: 50, tri: 'createdon', croissant: false, lignes: 0, total: null, plus: false };
let selection = null;
const contactFixe = params.contact || null;
const compteFixe = params.compte || null;

function lireFiltres() {
  return {
    du: du.value ? new Date(du.value) : null, au: au.value ? new Date(au.value) : null,
    statut: statut.value, canal: canal.value, enquete: enquete.value, campagne: campagne.value, agence: agence.value, agent: agent.value,
    nps: nps.value, csat: csat.value, ces: ces.value, avecRetour: avecRetour.checked, clientTexte: client.value, contact: contactFixe, compte: compteFixe,
  };
}

async function init() {
  chargement(zone);
  try {
    const r = await V.references();
    enquete = V.listeRef(L('Toutes', 'الكل', 'All'), r.enquetes);
    campagne = V.listeRef(L('Toutes', 'الكل', 'All'), r.campagnes);
    agence = V.listeRef(L('Toutes', 'الكل', 'All'), r.agences);
    agent = V.listeRef(L('Tous', 'الكل', 'All'), r.agents);
    if (params.enquete) enquete.value = params.enquete;
    if (params.campagne) campagne.value = params.campagne;
    if (params.agent) { if (![...agent.options].some(o => o.value === params.agent)) agent.append(h('option', { value: params.agent }, params.agentNom || params.agent)); agent.value = params.agent; }
    if (params.nps) nps.value = params.nps;
    if (params.tout) { du.value = ''; statut.value = ''; }
    filtres.append(champ(L('Du', 'من', 'From'), du), champ(L('Au', 'إلى', 'To'), au), champ(L('Enquête', 'الاستبيان', 'Survey'), enquete),
      champ(L('Campagne', 'الحملة', 'Campaign'), campagne), champ(L('Canal', 'القناة', 'Channel'), canal), champ(L('Agence', 'الفرع', 'Branch'), agence),
      champ(L('Agent', 'الوكيل', 'Agent'), agent), contactFixe ? champ(L('Client', 'العميل', 'Customer'), h('div', { class: 'ligne' }, h('strong', {}, params.contactNom || ''),
        h('a', { href: lien('reponses'), class: 'petit' }, L('retirer', 'إزالة', 'remove')))) : champ(L('Client', 'العميل', 'Customer'), client),
      compteFixe ? champ(L('Compte', 'الحساب', 'Account'), h('div', { class: 'ligne' }, h('strong', {}, params.compteNom || ''), h('a', { href: lien('reponses'), class: 'petit' }, L('retirer', 'إزالة', 'remove')))) : null,
      champ(L('Statut', 'الحالة', 'Status'), statut), champ('NPS', nps), champ('CSAT', csat), champ('CES', ces),
      h('label', { class: 'ex-case' }, avecRetour, L('Avec retour à traiter', 'مع ملاحظة', 'With follow-up')));
    for (const x of [du, au, statut, canal, enquete, campagne, agence, agent, nps, csat, ces, avecRetour]) x.addEventListener('change', () => { etat.page = 1; charger(); });
    let attente; client.addEventListener('input', () => { clearTimeout(attente); attente = setTimeout(() => { etat.page = 1; charger(); }, 400); });
    actions.append(h('span', { class: 'petit', id: 'compte' }), bouton(L('Exporter (CSV)', 'تصدير', 'Export (CSV)'), { icone: 'exporter', onclick: exporter }));
    await charger();
    if (params.reponse) ouvrir({ inet_reponseid: params.reponse });
  } catch (e) { vider(zone); erreur(e); }
}

const enteteTri = (titre, col) => h('button', { class: 'lien', style: { padding: '0', minHeight: '0', color: 'inherit' }, onclick: () => {
  if (etat.tri === col) etat.croissant = !etat.croissant; else { etat.tri = col; etat.croissant = false; }
  etat.page = 1; charger();
} }, titre + (etat.tri === col ? (etat.croissant ? ' ▲' : ' ▼') : ''));

const COLONNES = () => [
  { titre: enteteTri(L('Date', 'التاريخ', 'Date'), 'createdon'), csv: L('Date', 'التاريخ', 'Date'), val: r => dateHeure(r.createdon), brut: r => r.createdon },
  { titre: L('Client', 'العميل', 'Customer'), val: r => formatted(r, '_inet_contact_value') || '—' },
  { titre: L('Compte', 'الحساب', 'Account'), val: r => formatted(r, '_inet_compte_value') || '' },
  { titre: L('Enquête', 'الاستبيان', 'Survey'), val: r => formatted(r, 'v.inet_enquete') || '—' },
  { titre: L('Campagne', 'الحملة', 'Campaign'), val: r => formatted(r, 'i.inet_campagne') || '' },
  { titre: enteteTri('NPS', 'inet_npsbrut'), csv: 'NPS', val: r => V.pastilleNps(r.inet_npsbrut), brut: r => r.inet_npsbrut },
  { titre: enteteTri('CSAT', 'inet_csatnote'), csv: 'CSAT', val: r => V.nombre(r.inet_csatnote), brut: r => r.inet_csatnote },
  { titre: enteteTri('CES', 'inet_ces'), csv: 'CES', val: r => V.nombre(r.inet_ces), brut: r => r.inet_ces },
  { titre: L('Canal', 'القناة', 'Channel'), val: r => formatted(r, 'inet_canal') || '' },
  { titre: L('Agent', 'الوكيل', 'Agent'), val: r => formatted(r, '_inet_agent_value') || '' },
  { titre: L('Statut', 'الحالة', 'Status'), val: r => formatted(r, 'inet_statut') || '' },
];

async function charger() {
  chargement(zone);
  try {
    const p = await api().fetchXmlPage('inet_reponse', fetchReponses(lireFiltres(), etat));
    Object.assign(etat, { lignes: p.lignes.length, total: p.total, plus: p.plus });
    const cols = COLONNES();
    const tbody = h('tbody', {}, p.lignes.map(r => h('tr', { class: 'clic' + (selection === r.inet_reponseid ? ' sel' : ''), tabindex: '0', 'data-id': r.inet_reponseid,
      onclick: () => ouvrir(r), onkeydown: e => { if (e.key === 'Enter') ouvrir(r); } }, cols.map(c => h('td', {}, c.val(r))))));
    vider(zone).append(h('div', { class: 'carte' },
      p.lignes.length ? h('table', {}, h('thead', {}, h('tr', {}, cols.map(c => h('th', {}, c.titre)))), tbody)
        : h('div', { class: 'vide' }, L('Aucune réponse pour ces filtres.', 'لا توجد إجابات.', 'No responses for these filters.')),
      V.pagination(etat, n => { etat.page = n; charger(); })));
  } catch (e) { vider(zone); erreur(e); }
}

async function exporter() {
  try {
    const lignes = await V.toutesLesLignes('inet_reponse', o => fetchReponses(lireFiltres(), { ...etat, ...o }));
    const cols = COLONNES().map(c => ({ titre: c.csv || c.titre, val: c.brut || c.val }));
    V.telechargerCsv('reponses', cols, lignes);
  } catch (e) { erreur(e); }
}

const questionsParEnquete = new Map();
async function questions(enqueteId) {
  if (!enqueteId) return [];
  if (!questionsParEnquete.has(enqueteId)) questionsParEnquete.set(enqueteId, chargerQuestions(api(), enqueteId).catch(() => []));
  return questionsParEnquete.get(enqueteId);
}

async function ouvrir(ligne) {
  selection = ligne.inet_reponseid;
  for (const tr of zone.querySelectorAll('tr.sel')) tr.classList.remove('sel');
  detail.ouvrir(h('div', { class: 'vide' }, L('Chargement…', 'جار التحميل…', 'Loading…')));
  try {
    const id = ligne.inet_reponseid;
    const [r, retours, regles] = await Promise.all([
      api().get('inet_reponse', id, ['inet_reponseid', 'createdon', 'inet_statut', 'inet_canal', 'inet_donnees', 'inet_npsbrut', 'inet_csatnote', 'inet_ces',
        '_inet_contact_value', '_inet_compte_value', '_inet_agent_value', '_inet_invitation_value', '_inet_version_value']),
      api().list('inet_retour', '$select=inet_retourid,inet_name,inet_statut,inet_echeance,_ownerid_value&$filter=_inet_reponse_value eq ' + id).catch(() => []),
      api().list('inet_regleexecution', '$select=inet_resultat,inet_erreur,inet_enregistrementcree,_inet_regle_value,createdon&$filter=_inet_reponse_value eq ' + id).catch(() => []),
    ]);
    let enqueteId = ligne['v.inet_enquete'] || null;
    if (!enqueteId && r._inet_version_value) {
      const v = await api().get('inet_enqueteversion', r._inet_version_value, ['_inet_enquete_value']).catch(() => null);
      enqueteId = v && v._inet_enquete_value;
    }
    const qr = reponsesLisibles(r.inet_donnees, await questions(enqueteId), getLangue());
    const contactId = r._inet_contact_value, agentId = r._inet_agent_value;
    detail.ouvrir(
      h('h3', {}, formatted(r, '_inet_contact_value') || formatted(r, '_inet_compte_value') || L('Client inconnu', 'عميل غير معروف', 'Unknown customer')),
      h('div', { class: 'ligne', style: { gap: '8px' } }, V.pastilleNps(r.inet_npsbrut),
        r.inet_csatnote != null ? h('span', { class: 'badge' }, 'CSAT ' + V.nombre(r.inet_csatnote)) : null,
        r.inet_ces != null ? h('span', { class: 'badge' }, 'CES ' + V.nombre(r.inet_ces)) : null),
      V.definitions([
        [L('Date', 'التاريخ', 'Date'), V.quand(r.createdon)],
        [L('Compte', 'الحساب', 'Account'), r._inet_compte_value ? h('a', { href: lien('clients', { compte: r._inet_compte_value }) }, formatted(r, '_inet_compte_value') || L('Compte', 'الحساب', 'Account')) : null],
        [L('Enquête', 'الاستبيان', 'Survey'), formatted(ligne, 'v.inet_enquete') || formatted(r, '_inet_version_value')],
        [L('Campagne', 'الحملة', 'Campaign'), formatted(ligne, 'i.inet_campagne')],
        [L('Canal', 'القناة', 'Channel'), formatted(r, 'inet_canal')],
        [L('Statut', 'الحالة', 'Status'), formatted(r, 'inet_statut')],
        [L('Agent', 'الوكيل', 'Agent'), agentId ? h('a', { href: lien('activite', { agent: agentId, agentNom: formatted(r, '_inet_agent_value') }) }, formatted(r, '_inet_agent_value')) : null],
      ]),
      h('div', { class: 'ligne' },
        contactId ? h('a', { href: lien('clients', { contact: contactId }) }, L('Fiche client', 'بطاقة العميل', 'Customer profile')) : null,
        r._inet_invitation_value ? h('a', { href: lien('invitations', { invitation: r._inet_invitation_value }) }, L('Invitation', 'الدعوة', 'Invitation')) : null),
      h('h3', {}, L('Réponses', 'الإجابات', 'Answers')),
      r.inet_donnees == null ? h('p', { class: 'petit' }, L('Réponse anonymisée ou vide.', 'إجابة مجهولة أو فارغة.', 'Anonymised or empty response.'))
        : h('div', {}, qr.map(x => h('div', { class: 'ex-qr' }, h('div', { class: 'q' }, x.question), h('div', { class: 'r' }, x.reponse || '—')))),
      retours.length ? h('h3', {}, L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups')) : null,
      ...retours.map(t => h('div', { class: 'ligne' }, h('span', { class: 'badge ' + (t.inet_statut === 4 ? 'ok' : 'att') }, formatted(t, 'inet_statut')),
        h('a', { href: lien('retours', t.inet_retourid) }, t.inet_name || ''), h('span', { class: 'petit' }, formatted(t, '_ownerid_value') || ''))),
      regles.length ? h('h3', {}, L('Règles exécutées', 'القواعد المنفذة', 'Rules run')) : null,
      ...regles.map(x => h('div', { class: 'ligne petit' }, h('span', { class: 'badge ' + (x.inet_resultat === 1 ? 'ok' : x.inet_resultat === 2 ? 'err' : '') }, formatted(x, 'inet_resultat') || ''),
        formatted(x, '_inet_regle_value') || '', x.inet_erreur ? h('span', { style: { color: 'var(--err)' } }, x.inet_erreur) : null)));
    const tr = zone.querySelector('tr[data-id="' + id + '"]'); if (tr) tr.classList.add('sel');
  } catch (e) { detail.fermer(); erreur(e); }
}
detail.onfermer = () => { selection = null; for (const tr of zone.querySelectorAll('tr.sel')) tr.classList.remove('sel'); };

init();
