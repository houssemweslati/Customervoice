// Invitations : entonnoir (envoyées, ouvertes, répondues), liste filtrée, détail, relance et export CSV.
import { api, formatted } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, champ, texte, erreur, message, vider, chargement, entete, bouton, lien, data, confirmer, tuile } from '../lib/ui.js';
import { fetchInvitations, fetchEntonnoir, entonnoir } from '../lib/explorateur.js';
import * as V from '../lib/vues.js';

const main = page('invitations', L('Invitations', 'الدعوات', 'Invitations'));
const filtres = h('div', { class: 'ex-filtres' });
const kpis = h('div', { class: 'tuiles' });
const actions = h('div', { class: 'ex-actions' });
const zone = h('div', { class: 'ex-liste' });
const detail = V.panneau(L('Détail de l\'invitation', 'تفاصيل الدعوة', 'Invitation detail'));
main.append(h('style', {}, V.CSS_EXPLORATEUR),
  entete(L('Invitations', 'الدعوات', 'Invitations'), L('Qui a été sollicité, qui a ouvert, qui a répondu, et pourquoi certains ont été écartés.', 'من تمت دعوته ومن فتح ومن أجاب.', 'Who was invited, who opened, who answered, and why some were left out.')),
  filtres, kpis, actions, h('div', { class: 'ex-corps' }, zone, detail));

const params = V.parametres(data());
const iso = d => d.toISOString().substring(0, 10);
const du = h('input', { type: 'date', value: iso(new Date(Date.now() - 90 * 864e5)) });
const au = h('input', { type: 'date', value: iso(new Date()) });
const client = texte('', { placeholder: L('Nom du client', 'اسم العميل', 'Customer name'), type: 'search' });
const STATUTS = [[1, L('Créée', 'منشأة', 'Created')], [2, L('Envoyée', 'مرسلة', 'Sent')], [3, L('Ouverte', 'مفتوحة', 'Opened')], [4, L('Répondue', 'تمت الإجابة', 'Answered')],
  [5, L('Expirée', 'منتهية', 'Expired')], [6, L('Ignorée', 'مستبعدة', 'Skipped')], [7, L('Injoignable', 'تعذر الوصول', 'Unreachable')], [8, L('Refus', 'رفض', 'Declined')], [9, L('Rebond', 'ارتداد', 'Bounced')]];
const statut = V.listeRef(L('Tous', 'الكل', 'All'), STATUTS);
const motif = V.listeRef(L('Tous', 'الكل', 'All'), [[1, L('Désinscrit', 'ألغى الاشتراك', 'Unsubscribed')], [2, L('Sans consentement', 'دون موافقة', 'No consent')], [3, L('Sollicitation récente', 'دعوة حديثة', 'Recently surveyed')]]);
const canal = V.listeRef(L('Tous', 'الكل', 'All'), [[1, L('E-mail', 'بريد', 'E-mail')], [2, L('Téléphone', 'هاتف', 'Phone')]]);
const relances = V.listeRef(L('Toutes', 'الكل', 'All'), [['0', L('Aucune', 'بدون', 'None')], ['1', '1'], ['2+', L('2 ou plus', '2 أو أكثر', '2 or more')]]);
let enquete, campagne, agence;
const etat = { page: 1, taille: 50, tri: 'createdon', croissant: false, lignes: 0, total: null, plus: false };
const contactFixe = params.contact || null;
const compteFixe = params.compte || null;

const lireFiltres = () => ({
  du: du.value ? new Date(du.value) : null, au: au.value ? new Date(au.value) : null, statut: statut.value, motif: motif.value, canal: canal.value,
  enquete: enquete.value, campagne: campagne.value, agence: agence.value, relances: relances.value, clientTexte: client.value, contact: contactFixe, compte: compteFixe,
});

async function init() {
  chargement(zone);
  try {
    const r = await V.references();
    enquete = V.listeRef(L('Toutes', 'الكل', 'All'), r.enquetes);
    campagne = V.listeRef(L('Toutes', 'الكل', 'All'), r.campagnes);
    agence = V.listeRef(L('Toutes', 'الكل', 'All'), r.agences);
    if (params.campagne) campagne.value = params.campagne;
    if (params.statut) statut.value = String(params.statut);
    if (params.tout || params.invitation) du.value = '';
    filtres.append(champ(L('Du', 'من', 'From'), du), champ(L('Au', 'إلى', 'To'), au), champ(L('Enquête', 'الاستبيان', 'Survey'), enquete),
      champ(L('Campagne', 'الحملة', 'Campaign'), campagne), champ(L('Statut', 'الحالة', 'Status'), statut), champ(L('Motif d\'exclusion', 'سبب الاستبعاد', 'Skip reason'), motif),
      champ(L('Canal', 'القناة', 'Channel'), canal), champ(L('Agence', 'الفرع', 'Branch'), agence), champ(L('Relances', 'التذكيرات', 'Reminders'), relances),
      contactFixe ? champ(L('Client', 'العميل', 'Customer'), h('div', { class: 'ligne' }, h('strong', {}, params.contactNom || ''), h('a', { href: lien('invitations'), class: 'petit' }, L('retirer', 'إزالة', 'remove'))))
        : champ(L('Client', 'العميل', 'Customer'), client),
      compteFixe ? champ(L('Compte', 'الحساب', 'Account'), h('div', { class: 'ligne' }, h('strong', {}, params.compteNom || ''), h('a', { href: lien('invitations'), class: 'petit' }, L('retirer', 'إزالة', 'remove')))) : null);
    for (const x of [du, au, statut, motif, canal, enquete, campagne, agence, relances]) x.addEventListener('change', () => { etat.page = 1; charger(); });
    let attente; client.addEventListener('input', () => { clearTimeout(attente); attente = setTimeout(() => { etat.page = 1; charger(); }, 400); });
    actions.append(h('span'), bouton(L('Exporter (CSV)', 'تصدير', 'Export (CSV)'), { icone: 'exporter', onclick: exporter }));
    await charger();
    if (params.invitation) ouvrir({ inet_invitationid: params.invitation });
  } catch (e) { vider(zone); erreur(e); }
}

function badgeStatut(r) {
  const s = r.inet_statut;
  const cls = s === 4 ? 'ok' : s === 3 ? 'c' : [5, 7, 8, 9].includes(s) ? 'err' : s === 6 ? '' : 'att';
  return h('span', { class: 'badge ' + cls }, formatted(r, 'inet_statut') || String(s || ''));
}

function dessinerKpis(k) {
  const filtrer = st => () => { statut.value = String(st); etat.page = 1; charger(); };
  vider(kpis).append(
    tuile({ titre: L('Envoyées', 'مرسلة', 'Sent'), valeur: k.envoyees.toLocaleString(), sous: L(k.total.toLocaleString() + ' invitations au total', 'المجموع ' + k.total, k.total.toLocaleString() + ' invitations in total'), style: 'plein', ton: 'bleu', onActualiser: charger }),
    tuile({ titre: L('Ouvertes', 'مفتوحة', 'Opened'), valeur: k.ouvertes.toLocaleString(), sous: k.tauxOuverture == null ? '' : k.tauxOuverture + ' % ' + L('des envoyées', 'من المرسلة', 'of sent'), style: 'teinte', ton: 'violet', onclick: filtrer(3) }),
    tuile({ titre: L('Répondues', 'تمت الإجابة', 'Answered'), valeur: k.repondues.toLocaleString(), sous: k.tauxReponse == null ? '' : k.tauxReponse + ' % ' + L('de réponse', 'نسبة الإجابة', 'response rate'), style: 'plein', ton: 'vert', onclick: filtrer(4) }),
    tuile({ titre: L('Ignorées', 'مستبعدة', 'Skipped'), valeur: k.ignorees.toLocaleString(), sous: L('désinscription, consentement, délai', 'إلغاء، موافقة، مهلة', 'unsubscribe, consent, delay'), style: 'teinte', ton: 'gris', onclick: filtrer(6) }));
}

const enteteTri = (titre, col) => h('button', { class: 'lien', style: { padding: '0', minHeight: '0', color: 'inherit' }, onclick: () => {
  if (etat.tri === col) etat.croissant = !etat.croissant; else { etat.tri = col; etat.croissant = false; }
  etat.page = 1; charger();
} }, titre + (etat.tri === col ? (etat.croissant ? ' ▲' : ' ▼') : ''));

const COLONNES = () => [
  { titre: enteteTri(L('Date', 'التاريخ', 'Date'), 'createdon'), csv: L('Date', 'التاريخ', 'Date'), val: r => dateHeure(r.createdon), brut: r => r.createdon },
  { titre: L('Client', 'العميل', 'Customer'), val: r => formatted(r, '_inet_contact_value') || '—' },
  { titre: L('Compte', 'الحساب', 'Account'), val: r => formatted(r, '_inet_compte_value') || '' },
  { titre: L('Enquête', 'الاستبيان', 'Survey'), val: r => formatted(r, '_inet_enquete_value') || '' },
  { titre: L('Campagne', 'الحملة', 'Campaign'), val: r => formatted(r, '_inet_campagne_value') || '' },
  { titre: L('Canal', 'القناة', 'Channel'), val: r => formatted(r, 'inet_canal') || '' },
  { titre: enteteTri(L('Statut', 'الحالة', 'Status'), 'inet_statut'), csv: L('Statut', 'الحالة', 'Status'), val: badgeStatut, brut: r => formatted(r, 'inet_statut') },
  { titre: L('Motif', 'السبب', 'Reason'), val: r => formatted(r, 'inet_motifignore') || '' },
  { titre: enteteTri(L('Ouverte le', 'فتحت في', 'Opened'), 'inet_ouvertle'), csv: L('Ouverte le', 'فتحت في', 'Opened'), val: r => r.inet_ouvertle ? dateHeure(r.inet_ouvertle) : '', brut: r => r.inet_ouvertle },
  { titre: enteteTri(L('Relances', 'التذكيرات', 'Reminders'), 'inet_nbrelances'), csv: L('Relances', 'التذكيرات', 'Reminders'), val: r => String(r.inet_nbrelances || 0), brut: r => r.inet_nbrelances || 0 },
];

async function charger() {
  chargement(zone);
  try {
    const f = lireFiltres();
    const [p, k] = await Promise.all([
      api().fetchXmlPage('inet_invitation', fetchInvitations(f, etat)),
      api().fetchXml('inet_invitation', fetchEntonnoir(f)).then(entonnoir).catch(() => null),
    ]);
    if (k) dessinerKpis(k);
    Object.assign(etat, { lignes: p.lignes.length, total: p.total, plus: p.plus });
    const cols = COLONNES();
    vider(zone).append(h('div', { class: 'carte' },
      p.lignes.length ? h('table', {}, h('thead', {}, h('tr', {}, cols.map(c => h('th', {}, c.titre)))),
        h('tbody', {}, p.lignes.map(r => h('tr', { class: 'clic', tabindex: '0', 'data-id': r.inet_invitationid, onclick: () => ouvrir(r), onkeydown: e => { if (e.key === 'Enter') ouvrir(r); } },
          cols.map(c => h('td', {}, c.val(r)))))))
        : h('div', { class: 'vide' }, L('Aucune invitation pour ces filtres.', 'لا توجد دعوات.', 'No invitations for these filters.')),
      V.pagination(etat, n => { etat.page = n; charger(); })));
  } catch (e) { vider(zone); erreur(e); }
}

async function exporter() {
  try {
    const lignes = await V.toutesLesLignes('inet_invitation', o => fetchInvitations(lireFiltres(), { ...etat, ...o }));
    V.telechargerCsv('invitations', COLONNES().map(c => ({ titre: c.csv || c.titre, val: c.brut || c.val })), lignes);
  } catch (e) { erreur(e); }
}

const RELANCABLE = [2, 3];

async function ouvrir(ligne) {
  const id = ligne.inet_invitationid;
  for (const tr of zone.querySelectorAll('tr.sel')) tr.classList.remove('sel');
  const tr = zone.querySelector('tr[data-id="' + id + '"]'); if (tr) tr.classList.add('sel');
  detail.ouvrir(h('div', { class: 'vide' }, L('Chargement…', 'جار التحميل…', 'Loading…')));
  try {
    const [r, reponses] = await Promise.all([
      api().get('inet_invitation', id, ['inet_invitationid', 'createdon', 'inet_statut', 'inet_canal', 'inet_motifignore', 'inet_expiration', 'inet_ouvertle', 'inet_cliquele',
        'inet_nbrelances', 'inet_derniererelance', 'inet_demanderelance', '_inet_contact_value', '_inet_compte_value', '_inet_enquete_value', '_inet_campagne_value', '_inet_objetlie_value', '_inet_retour_value']),
      api().list('inet_reponse', '$select=inet_reponseid,inet_statut,createdon,inet_npsbrut&$filter=_inet_invitation_value eq ' + id + '&$orderby=createdon desc').catch(() => []),
    ]);
    const expiree = r.inet_expiration && new Date(r.inet_expiration) < new Date();
    const relancer = async () => {
      if (!await confirmer(L('Relancer ce client maintenant ? Il recevra de nouveau le lien de l\'enquête.', 'تذكير هذا العميل الآن؟', 'Remind this customer now? They will receive the survey link again.'))) return;
      try { await api().update('inet_invitation', id, { inet_demanderelance: true }); message(L('Relance demandée.', 'تم طلب التذكير.', 'Reminder requested.'), 'ok'); ouvrir(ligne); }
      catch (e) { erreur(e); }
    };
    const contactId = r._inet_contact_value;
    detail.ouvrir(
      h('h3', {}, formatted(r, '_inet_contact_value') || L('Client inconnu', 'عميل غير معروف', 'Unknown customer')),
      h('div', { class: 'ligne' }, badgeStatut(r), r.inet_motifignore ? h('span', { class: 'badge' }, formatted(r, 'inet_motifignore')) : null),
      V.definitions([
        [L('Créée le', 'أنشئت في', 'Created'), V.quand(r.createdon)],
        [L('Compte', 'الحساب', 'Account'), r._inet_compte_value ? h('a', { href: lien('clients', { compte: r._inet_compte_value }) }, formatted(r, '_inet_compte_value') || L('Compte', 'الحساب', 'Account')) : null],
        [L('Enquête', 'الاستبيان', 'Survey'), formatted(r, '_inet_enquete_value')],
        [L('Campagne', 'الحملة', 'Campaign'), formatted(r, '_inet_campagne_value')],
        [L('Canal', 'القناة', 'Channel'), formatted(r, 'inet_canal')],
        [L('Ouverte le', 'فتحت في', 'Opened'), r.inet_ouvertle ? dateHeure(r.inet_ouvertle) : null],
        [L('Relances', 'التذكيرات', 'Reminders'), String(r.inet_nbrelances || 0) + (r.inet_derniererelance ? ' — ' + dateHeure(r.inet_derniererelance) : '')],
        [L('Expire le', 'تنتهي في', 'Expires'), r.inet_expiration ? dateHeure(r.inet_expiration) : null],
        [L('Objet lié', 'العنصر المرتبط', 'Related record'), formatted(r, '_inet_objetlie_value')],
        [L('Suivi du retour', 'متابعة الملاحظة', 'Follow-up of'), r._inet_retour_value ? h('a', { href: lien('retours', r._inet_retour_value) }, formatted(r, '_inet_retour_value') || L('Retour', 'ملاحظة', 'Follow-up')) : null],
      ]),
      reponses.length ? h('h3', {}, L('Réponses', 'الإجابات', 'Responses')) : null,
      ...reponses.map(x => h('div', { class: 'ligne' }, V.pastilleNps(x.inet_npsbrut), h('a', { href: lien('reponses', { reponse: x.inet_reponseid, tout: true }) }, dateHeure(x.createdon)),
        h('span', { class: 'petit' }, formatted(x, 'inet_statut') || ''))),
      h('div', { class: 'ligne' },
        contactId ? h('a', { href: lien('clients', { contact: contactId }) }, L('Fiche client', 'بطاقة العميل', 'Customer profile')) : null,
        RELANCABLE.includes(r.inet_statut) && !expiree
          ? (r.inet_demanderelance ? h('span', { class: 'petit' }, L('Relance en cours…', 'التذكير جار…', 'Reminder pending…'))
            : bouton(L('Relancer', 'تذكير', 'Remind'), { icone: 'invitations', onclick: relancer }))
          : null));
  } catch (e) { detail.fermer(); erreur(e); }
}
detail.onfermer = () => { for (const tr of zone.querySelectorAll('tr.sel')) tr.classList.remove('sel'); };

init();
