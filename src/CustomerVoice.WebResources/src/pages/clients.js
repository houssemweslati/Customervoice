// Fiche client 360 : recherche (nom, e-mail, téléphone), consentement, scores, chronologie des invitations, réponses et retours.
import { api, formatted } from '../lib/api.js';
import { L, dateHeure, dateCourte } from '../lib/i18n.js';
import { h, page, texte, erreur, vider, chargement, entete, lien, data } from '../lib/ui.js';
import { filtreRechercheContact, chronologie } from '../lib/explorateur.js';
import { svgIcone } from '../lib/icones.js';
import * as V from '../lib/vues.js';

const main = page('clients', L('Clients', 'العملاء', 'Customers'));
const recherche = texte('', { type: 'search', placeholder: L('Nom, e-mail ou téléphone', 'الاسم أو البريد أو الهاتف', 'Name, e-mail or phone'), 'aria-label': L('Rechercher un client', 'بحث عن عميل', 'Search a customer') });
const resultats = h('div', { class: 'carte', style: { padding: '0' } });
const fiche = h('div', { style: { flex: '2 1 560px', minWidth: '0' } });
main.append(h('style', {}, V.CSS_EXPLORATEUR + '.cl-res button{display:block;width:100%;text-align:start;border:0;border-bottom:1px solid var(--bord);border-radius:0;padding:10px 14px;min-height:0;color:var(--txt)}'
  + '.cl-res button.sel{background:var(--sec-cont)}.cl-chrono{display:flex;flex-direction:column}.cl-chrono>div{display:flex;gap:12px;align-items:center;padding:10px 0;border-bottom:1px solid var(--bord)}'
  + '.cl-chrono .ic{display:flex;color:var(--gris)}.cl-chrono .t{flex:1;min-width:0}'),
  entete(L('Clients', 'العملاء', 'Customers'), L('Tout ce que le client a reçu, répondu et signalé, au même endroit.', 'كل ما تلقاه العميل وأجاب عنه في مكان واحد.', 'Everything the customer received, answered and reported, in one place.')),
  h('div', { class: 'ex-corps' },
    h('div', { style: { flex: '1 1 280px', minWidth: '0', display: 'flex', flexDirection: 'column', gap: '12px' } },
      h('label', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('span', { html: svgIcone('recherche'), style: { display: 'flex' } }), recherche), resultats),
    fiche));

let choisi = null;
let attente;
recherche.addEventListener('input', () => { clearTimeout(attente); attente = setTimeout(chercher, 350); });

async function chercher() {
  const f = filtreRechercheContact(recherche.value);
  if (!f) { vider(resultats).append(h('div', { class: 'vide' }, L('Saisissez au moins un nom, un e-mail ou un téléphone.', 'أدخل اسما أو بريدا أو هاتفا.', 'Type a name, an e-mail or a phone number.'))); return; }
  chargement(resultats);
  try {
    const rows = await api().list('contact', '$select=contactid,fullname,emailaddress1,telephone1,mobilephone&$filter=statecode eq 0 and ' + f + '&$orderby=fullname&$top=30');
    vider(resultats).append(rows.length ? h('div', { class: 'cl-res' }, rows.map(c => h('button', { class: choisi === c.contactid ? 'sel' : null, onclick: () => ouvrir(c.contactid) },
      h('div', {}, c.fullname || '—'), h('div', { class: 'petit' }, [c.emailaddress1, c.telephone1 || c.mobilephone].filter(Boolean).join(' · ')))))
      : h('div', { class: 'vide' }, L('Aucun client trouvé.', 'لا يوجد عميل.', 'No customer found.')));
  } catch (e) { vider(resultats); erreur(e); }
}

const ICONES = { invitation: 'invitations', reponse: 'reponses', retour: 'retours' };

async function ouvrir(id) {
  choisi = id;
  for (const b of resultats.querySelectorAll('button')) b.classList.remove('sel');
  chargement(fiche);
  try {
    const filtre = '&$filter=_inet_contact_value eq ' + id;
    const [c, invitations, reponses, retours] = await Promise.all([
      api().get('contact', id, ['contactid', 'fullname', 'emailaddress1', 'telephone1', 'mobilephone', 'inet_consentementenquete', 'inet_desinscrit', 'inet_desinscritle',
        'inet_langue', 'inet_dernieresollicitation', '_owningbusinessunit_value', '_ownerid_value']),
      api().list('inet_invitation', '$select=inet_invitationid,createdon,inet_statut,inet_canal,inet_motifignore,_inet_enquete_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_reponse', '$select=inet_reponseid,createdon,inet_statut,inet_canal,inet_npsbrut,inet_csatnote,inet_ces,_inet_agent_value,_inet_version_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_retour', '$select=inet_retourid,inet_name,createdon,inet_statut,inet_echeance,_ownerid_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
    ]);
    const terminees = reponses.filter(r => r.inet_statut === 2);
    const notes = terminees.filter(r => r.inet_npsbrut != null);
    const moy = (xs, k) => { const v = xs.map(x => x[k]).filter(x => x != null); return v.length ? v.reduce((a, b) => a + Number(b), 0) / v.length : null; };
    const ouverts = retours.filter(r => r.inet_statut !== 4).length;
    const carte = (t, v, sous) => h('div', { class: 'carte' }, h('div', { class: 'petit' }, t), h('div', { class: 'v' }, v), h('div', { class: 'petit' }, sous || ''));
    const consentement = c.inet_desinscrit
      ? h('span', { class: 'badge err' }, L('Désinscrit', 'ألغى الاشتراك', 'Unsubscribed') + (c.inet_desinscritle ? ' — ' + dateCourte(c.inet_desinscritle) : ''))
      : c.inet_consentementenquete ? h('span', { class: 'badge ok' }, L('Consentement aux enquêtes', 'موافق على الاستبيانات', 'Consents to surveys'))
        : h('span', { class: 'badge att' }, L('Consentement non donné', 'لا موافقة', 'No consent recorded'));
    const nomPourFiltres = { contact: id, contactNom: c.fullname, tout: true };
    vider(fiche).append(
      h('div', { class: 'carte' },
        h('h2', { style: { marginTop: '0' } }, c.fullname || '—'),
        h('div', { class: 'ligne', style: { gap: '8px', marginBottom: '8px' } }, consentement),
        V.definitions([
          [L('E-mail', 'البريد', 'E-mail'), c.emailaddress1], [L('Téléphone', 'الهاتف', 'Phone'), c.telephone1 || c.mobilephone],
          [L('Agence', 'الفرع', 'Branch'), formatted(c, '_owningbusinessunit_value')], [L('Responsable', 'المسؤول', 'Owner'), formatted(c, '_ownerid_value')],
          [L('Langue', 'اللغة', 'Language'), formatted(c, 'inet_langue')],
          [L('Dernière sollicitation', 'آخر دعوة', 'Last surveyed'), c.inet_dernieresollicitation ? dateHeure(c.inet_dernieresollicitation) : null],
        ])),
      h('div', { class: 'ex-kpis' },
        carte(L('Dernière note NPS', 'آخر تقييم NPS', 'Last NPS score'), notes.length ? V.pastilleNps(notes[0].inet_npsbrut) : '—', notes.length ? dateCourte(notes[0].createdon) : ''),
        carte(L('Note NPS moyenne', 'متوسط NPS', 'Average NPS score'), V.nombre(moy(notes, 'inet_npsbrut')), L(notes.length + ' notes', notes.length + ' تقييمات', notes.length + ' scores')),
        carte('CSAT', V.nombre(moy(terminees, 'inet_csatnote')), L('moyenne (1-5)', 'المتوسط', 'average (1-5)')),
        carte(L('Réponses', 'الإجابات', 'Responses'), String(terminees.length), L(invitations.length + ' invitations', invitations.length + ' دعوات', invitations.length + ' invitations')),
        carte(L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), String(ouverts), L(retours.length + ' au total', 'المجموع ' + retours.length, retours.length + ' in total'))),
      h('div', { class: 'ligne', style: { marginBottom: '12px' } },
        h('a', { href: lien('reponses', nomPourFiltres) }, L('Toutes ses réponses', 'كل إجاباته', 'All their responses')),
        h('a', { href: lien('invitations', nomPourFiltres) }, L('Toutes ses invitations', 'كل دعواته', 'All their invitations'))),
      h('div', { class: 'carte' }, h('h2', { style: { marginTop: '0' } }, L('Chronologie', 'التسلسل الزمني', 'Timeline')),
        h('div', { class: 'cl-chrono' }, chronologie({ invitations, reponses, retours }).slice(0, 100).map(x => elementChrono(x)))));
  } catch (e) { vider(fiche); erreur(e); }
}

function elementChrono(x) {
  const r = x.ligne;
  const [titre, sous, href, extra] = x.type === 'invitation'
    ? [L('Invitation', 'دعوة', 'Invitation') + ' — ' + (formatted(r, '_inet_enquete_value') || ''), [formatted(r, 'inet_statut'), formatted(r, 'inet_motifignore'), formatted(r, 'inet_canal')].filter(Boolean).join(' · '),
      lien('invitations', { invitation: r.inet_invitationid }), null]
    : x.type === 'reponse'
      ? [L('Réponse', 'إجابة', 'Response') + ' — ' + (formatted(r, '_inet_version_value') || ''), [formatted(r, 'inet_statut'), formatted(r, '_inet_agent_value')].filter(Boolean).join(' · '),
        lien('reponses', { reponse: r.inet_reponseid, tout: true }), V.pastilleNps(r.inet_npsbrut)]
      : [L('Retour à traiter', 'ملاحظة', 'Follow-up') + ' — ' + (r.inet_name || ''), [formatted(r, 'inet_statut'), formatted(r, '_ownerid_value')].filter(Boolean).join(' · '),
        lien('retours', r.inet_retourid), null];
  return h('div', {}, h('span', { class: 'ic', html: svgIcone(ICONES[x.type]) }),
    h('div', { class: 't' }, h('a', { href }, titre), h('div', { class: 'petit' }, sous)), extra, h('span', { class: 'petit' }, dateHeure(x.date)));
}

const p = V.parametres(data());
if (p.contact) ouvrir(p.contact);
else chercher();
