// Fiche client 360 : recherche (nom, e-mail, téléphone), consentement, scores, chronologie des invitations, réponses et retours.
// Deux modes : contacts (une personne) et comptes (une société : ses contacts interrogés, ses scores, sa chronologie).
import { api, formatted } from '../lib/api.js';
import { L, dateHeure, dateCourte } from '../lib/i18n.js';
import { h, page, texte, erreur, vider, chargement, entete, lien, data, tuile, etoiles, avatar, carteTete } from '../lib/ui.js';
import { filtreRechercheContact, filtreRechercheCompte, chronologie } from '../lib/explorateur.js';
import { svgIcone } from '../lib/icones.js';
import * as V from '../lib/vues.js';

const main = page('clients', L('Clients', 'العملاء', 'Customers'));
const recherche = texte('', { type: 'search', placeholder: L('Nom, e-mail ou téléphone', 'الاسم أو البريد أو الهاتف', 'Name, e-mail or phone'), 'aria-label': L('Rechercher un client', 'بحث عن عميل', 'Search a customer') });
const resultats = h('div', { class: 'carte', style: { padding: '0' } });
let mode = 'contact';
const modes = h('div', { class: 'puces', style: { marginBottom: '0' } });
function dessinerModes() {
  vider(modes).append(...[['contact', L('Contacts', 'جهات الاتصال', 'Contacts')], ['compte', L('Comptes', 'الحسابات', 'Accounts')]].map(([m, t]) =>
    h('button', { class: mode === m ? 'actif' : null, 'aria-pressed': mode === m ? 'true' : 'false', onclick: () => { if (mode === m) return; mode = m; recherche.value = ''; dessinerModes(); vider(fiche); chercher(); } }, t)));
  recherche.placeholder = mode === 'contact' ? L('Nom, e-mail ou téléphone', 'الاسم أو البريد أو الهاتف', 'Name, e-mail or phone') : L('Nom, téléphone, e-mail ou numéro du compte', 'اسم الحساب أو هاتفه', 'Account name, phone, e-mail or number');
}
const fiche = h('div', { style: { flex: '2 1 560px', minWidth: '0' } });
main.append(h('style', {}, V.CSS_EXPLORATEUR + '.cl-res button{display:block;width:100%;text-align:start;border:0;border-bottom:1px solid var(--bord);border-radius:0;padding:10px 14px;min-height:0;color:var(--txt)}'
  + '.cl-res button.sel{background:var(--sec-cont)}.cl-profil{display:flex;gap:20px;align-items:center;flex-wrap:wrap}.cl-profil .nom{font-size:22px;font-weight:600;color:#1b5e20;margin:0}'
  + '.cl-profil .id{flex:1;min-width:240px;display:flex;flex-direction:column;gap:10px}.cl-res{border-radius:var(--r);overflow:hidden}'),
  entete(L('Clients', 'العملاء', 'Customers'), L('Tout ce que le client a reçu, répondu et signalé, au même endroit.', 'كل ما تلقاه العميل وأجاب عنه في مكان واحد.', 'Everything the customer received, answered and reported, in one place.')),
  h('div', { class: 'ex-corps' },
    h('div', { style: { flex: '1 1 280px', minWidth: '0', display: 'flex', flexDirection: 'column', gap: '12px' } },
      modes, h('label', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('span', { html: svgIcone('recherche'), style: { display: 'flex' } }), recherche), resultats),
    fiche));

let choisi = null;
let attente;
recherche.addEventListener('input', () => { clearTimeout(attente); attente = setTimeout(chercher, 350); });

async function chercher() {
  if (mode === 'compte') return chercherComptes();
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

async function chercherComptes() {
  const f = filtreRechercheCompte(recherche.value);
  if (!f) { vider(resultats).append(h('div', { class: 'vide' }, L('Saisissez au moins un nom, un téléphone ou un numéro de compte.', 'أدخل اسم الحساب أو هاتفه.', 'Type an account name, phone or number.'))); return; }
  chargement(resultats);
  try {
    const rows = await api().list('account', '$select=accountid,name,telephone1,emailaddress1,address1_city&$filter=statecode eq 0 and ' + f + '&$orderby=name&$top=30');
    vider(resultats).append(rows.length ? h('div', { class: 'cl-res' }, rows.map(c => h('button', { class: choisi === c.accountid ? 'sel' : null, onclick: () => ouvrirCompte(c.accountid) },
      h('div', {}, c.name || '—'), h('div', { class: 'petit' }, [c.address1_city, c.telephone1, c.emailaddress1].filter(Boolean).join(' · ')))))
      : h('div', { class: 'vide' }, L('Aucun compte trouvé.', 'لا يوجد حساب.', 'No account found.')));
  } catch (e) { vider(resultats); erreur(e); }
}

const ICONES = { invitation: 'invitations', reponse: 'reponses', retour: 'retours' };

const moyenne = (xs, k) => { const v = xs.map(x => x[k]).filter(x => x != null); return v.length ? v.reduce((a, b) => a + Number(b), 0) / v.length : null; };

/** Tuiles communes aux fiches contact et compte. */
function tuilesScores({ notes, terminees, invitations, retours, onActualiser }) {
  const derniere = notes.length ? notes[0].inet_npsbrut : null;
  const csatMoy = moyenne(terminees, 'inet_csatnote');
  const ouverts = retours.filter(r => r.inet_statut !== 4).length;
  return h('div', { class: 'tuiles' },
    tuile({ titre: L('Dernière note NPS', 'آخر تقييم NPS', 'Last NPS score'), valeur: derniere == null ? '—' : String(derniere), sous: notes.length ? dateCourte(notes[0].createdon) : L('aucune note', 'لا تقييم', 'no score'),
      style: 'plein', ton: derniere == null ? 'gris' : derniere >= 9 ? 'vert' : derniere >= 7 ? 'orange' : 'rouge', onActualiser }),
    tuile({ titre: L('Note NPS moyenne', 'متوسط NPS', 'Average NPS score'), valeur: V.nombre(moyenne(notes, 'inet_npsbrut')), sous: L(notes.length + ' notes', notes.length + ' تقييمات', notes.length + ' scores'), style: 'plein', ton: 'bleu' }),
    h('div', { class: 'tuile' }, h('div', { class: 'tt' }, h('span', {}, L('Satisfaction', 'الرضا', 'Satisfaction'))),
      h('div', { class: 'v' }, csatMoy == null ? '—' : V.nombre(csatMoy), h('span', { class: 'petit', style: { fontSize: '14px', fontWeight: '400' } }, ' / 5')), etoiles(csatMoy),
      h('div', { class: 'petit' }, L('CSAT moyen', 'متوسط CSAT', 'Average CSAT'))),
    tuile({ titre: L('Réponses', 'الإجابات', 'Responses'), valeur: String(terminees.length), sous: L(invitations.length + ' invitations', invitations.length + ' دعوات', invitations.length + ' invitations'), style: 'teinte', ton: 'violet' }),
    tuile({ titre: L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), valeur: String(ouverts), sous: L(retours.length + ' au total', 'المجموع ' + retours.length, retours.length + ' in total'), style: 'teinte', ton: ouverts ? 'rouge' : 'gris' }));
}

async function ouvrirCompte(id) {
  choisi = id;
  for (const b of resultats.querySelectorAll('button')) b.classList.remove('sel');
  chargement(fiche);
  try {
    const filtre = '&$filter=_inet_compte_value eq ' + id;
    const [c, contacts, invitations, reponses, retours] = await Promise.all([
      api().get('account', id, ['accountid', 'name', 'accountnumber', 'telephone1', 'emailaddress1', 'address1_city', 'websiteurl', '_primarycontactid_value', '_owningbusinessunit_value', '_ownerid_value']),
      api().list('contact', '$select=contactid,fullname,emailaddress1,telephone1,mobilephone,inet_desinscrit&$filter=statecode eq 0 and _parentcustomerid_value eq ' + id + '&$orderby=fullname&$top=100').catch(() => []),
      api().list('inet_invitation', '$select=inet_invitationid,createdon,inet_statut,inet_canal,inet_motifignore,_inet_enquete_value,_inet_contact_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_reponse', '$select=inet_reponseid,createdon,inet_statut,inet_canal,inet_npsbrut,inet_csatnote,inet_ces,_inet_agent_value,_inet_version_value,_inet_contact_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_retour', '$select=inet_retourid,inet_name,createdon,inet_statut,inet_echeance,_ownerid_value,_inet_contact_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
    ]);
    if (!recherche.value.trim() && c.name) { recherche.value = c.name; chercherComptes(); }
    const terminees = reponses.filter(r => r.inet_statut === 2);
    const notes = terminees.filter(r => r.inet_npsbrut != null);
    const info = (icone, texte) => texte ? h('span', {}, h('span', { html: svgIcone(icone, 16), style: { display: 'flex' } }), texte) : null;
    const filtres = { compte: id, compteNom: c.name, tout: true };
    const principal = (c._primarycontactid_value || '').toLowerCase();
    // Contacts du compte avec leur dernière note (réponses liées au compte).
    const derniereNote = cid => { const r = notes.find(x => (x._inet_contact_value || '').toLowerCase() === cid.toLowerCase()); return r ? r.inet_npsbrut : null; };
    const nbReponses = cid => terminees.filter(x => (x._inet_contact_value || '').toLowerCase() === cid.toLowerCase()).length;
    const auNomDuCompte = terminees.filter(x => !x._inet_contact_value).length;
    vider(fiche).append(
      h('div', { class: 'carte cl-profil' },
        h('span', { class: 'avatar', style: { background: 'linear-gradient(135deg,#1e88e5,#0d47a1)' }, 'aria-hidden': 'true' }, (c.name || '?').trim().split(/\s+/).map(m => m[0] || '').slice(0, 2).join('').toUpperCase()),
        h('div', { class: 'id' },
          h('div', { class: 'ligne', style: { gap: '10px' } }, h('h2', { class: 'nom', style: { color: '#0d47a1' } }, c.name || '—'), h('span', { class: 'badge c' }, L('Compte', 'الحساب', 'Account')),
            c.accountnumber ? h('span', { class: 'petit' }, '#' + c.accountnumber) : null),
          h('div', { class: 'infos' },
            info('appel', c.telephone1), info('invitations', c.emailaddress1), info('lieu', [c.address1_city, formatted(c, '_owningbusinessunit_value')].filter(Boolean).join(' · ')),
            info('clients', c._primarycontactid_value ? L('Contact principal : ', 'جهة الاتصال الرئيسية: ', 'Primary contact: ') + (formatted(c, '_primarycontactid_value') || '') : null)),
          h('div', { class: 'ligne' },
            h('a', { class: 'ic p', href: lien('reponses', filtres) }, L('Toutes les réponses du compte', 'كل إجابات الحساب', 'All account responses')),
            h('a', { class: 'ic', href: lien('invitations', filtres) }, L('Toutes ses invitations', 'كل دعواته', 'All its invitations'))))),
      tuilesScores({ notes, terminees, invitations, retours, onActualiser: () => ouvrirCompte(id) }),
      h('div', { class: 'carte', style: { padding: '0', overflow: 'hidden' } }, h('div', { style: { padding: '16px 20px 4px' } },
        carteTete(L('Contacts du compte', 'جهات اتصال الحساب', 'Account contacts'), auNomDuCompte ? h('span', { class: 'petit' }, L(auNomDuCompte + ' réponse(s) au nom du compte', auNomDuCompte + ' إجابة باسم الحساب', auNomDuCompte + ' response(s) on behalf of the account')) : null)),
        contacts.length ? h('table', {}, h('thead', {}, h('tr', {}, [L('Contact', 'جهة الاتصال', 'Contact'), L('Coordonnées', 'المعطيات', 'Details'), L('Réponses', 'الإجابات', 'Responses'), L('Dernière note', 'آخر تقييم', 'Last score')].map(t => h('th', {}, t)))),
          h('tbody', {}, contacts.map(x => h('tr', { class: 'clic', onclick: () => { mode = 'contact'; dessinerModes(); recherche.value = ''; ouvrir(x.contactid); } },
            h('td', {}, h('strong', {}, x.fullname || '—'), x.contactid.toLowerCase() === principal ? h('span', { class: 'badge c', style: { marginInlineStart: '8px' } }, L('principal', 'رئيسي', 'primary')) : null,
              x.inet_desinscrit ? h('span', { class: 'badge err', style: { marginInlineStart: '8px' } }, L('désinscrit', 'ألغى', 'unsubscribed')) : null),
            h('td', { class: 'petit' }, [x.emailaddress1, x.mobilephone || x.telephone1].filter(Boolean).join(' · ')),
            h('td', {}, String(nbReponses(x.contactid))), h('td', {}, V.pastilleNps(derniereNote(x.contactid)))))))
          : h('div', { class: 'vide' }, L('Aucun contact rattaché à ce compte.', 'لا توجد جهات اتصال.', 'No contact linked to this account.'))),
      h('div', { class: 'carte' }, carteTete(L('Chronologie', 'التسلسل الزمني', 'Timeline')),
        h('div', { class: 'frise' }, chronologie({ invitations, reponses, retours }).slice(0, 100).map(x => elementChrono(x, true)))));
  } catch (e) { vider(fiche); erreur(e); }
}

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
    if (!recherche.value.trim() && c.fullname) { recherche.value = c.fullname; chercher(); }
    const terminees = reponses.filter(r => r.inet_statut === 2);
    const notes = terminees.filter(r => r.inet_npsbrut != null);
    const moy = (xs, k) => { const v = xs.map(x => x[k]).filter(x => x != null); return v.length ? v.reduce((a, b) => a + Number(b), 0) / v.length : null; };
    const ouverts = retours.filter(r => r.inet_statut !== 4).length;
    const consentement = c.inet_desinscrit
      ? h('span', { class: 'badge err' }, L('Désinscrit', 'ألغى الاشتراك', 'Unsubscribed') + (c.inet_desinscritle ? ' — ' + dateCourte(c.inet_desinscritle) : ''))
      : c.inet_consentementenquete ? h('span', { class: 'badge ok' }, L('Consentement aux enquêtes', 'موافق على الاستبيانات', 'Consents to surveys'))
        : h('span', { class: 'badge att' }, L('Consentement non donné', 'لا موافقة', 'No consent recorded'));
    const info = (icone, texte) => texte ? h('span', {}, h('span', { html: svgIcone(icone, 16), style: { display: 'flex' } }), texte) : null;
    const nomPourFiltres = { contact: id, contactNom: c.fullname, tout: true };
    const derniere = notes.length ? notes[0].inet_npsbrut : null;
    const csatMoy = moy(terminees, 'inet_csatnote');
    vider(fiche).append(
      h('div', { class: 'carte cl-profil' },
        avatar(c.fullname),
        h('div', { class: 'id' },
          h('div', { class: 'ligne', style: { gap: '10px' } }, h('h2', { class: 'nom' }, c.fullname || '—'), consentement),
          h('div', { class: 'infos' },
            info('appel', c.telephone1), info('appel', c.mobilephone && c.mobilephone !== c.telephone1 ? c.mobilephone : null), info('invitations', c.emailaddress1),
            info('lieu', formatted(c, '_owningbusinessunit_value')), info('calendrier', c.inet_dernieresollicitation ? L('Sollicité le ', 'آخر دعوة ', 'Surveyed ') + dateHeure(c.inet_dernieresollicitation) : null)),
          h('div', { class: 'ligne' },
            h('a', { class: 'ic p', href: lien('reponses', nomPourFiltres) }, L('Toutes ses réponses', 'كل إجاباته', 'All their responses')),
            h('a', { class: 'ic', href: lien('invitations', nomPourFiltres) }, L('Toutes ses invitations', 'كل دعواته', 'All their invitations'))))),
      tuilesScores({ notes, terminees, invitations, retours, onActualiser: () => ouvrir(id) }),
      h('div', { class: 'carte' }, carteTete(L('Chronologie', 'التسلسل الزمني', 'Timeline')),
        h('div', { class: 'frise' }, chronologie({ invitations, reponses, retours }).slice(0, 100).map(x => elementChrono(x)))));
  } catch (e) { vider(fiche); erreur(e); }
}

const TONS = { invitation: '#1e88e5', reponse: '#16a34a', retour: '#f59e0b' };

function elementChrono(x, avecContact) {
  const r = x.ligne;
  const qui = avecContact ? (formatted(r, '_inet_contact_value') || L('au nom du compte', 'باسم الحساب', 'on behalf of the account')) : null;
  const [titre, sous, href, extra] = x.type === 'invitation'
    ? [L('Invitation', 'دعوة', 'Invitation') + ' — ' + (formatted(r, '_inet_enquete_value') || ''), [formatted(r, 'inet_statut'), formatted(r, 'inet_motifignore'), formatted(r, 'inet_canal')].filter(Boolean).join(' · '),
      lien('invitations', { invitation: r.inet_invitationid }), null]
    : x.type === 'reponse'
      ? [L('Réponse', 'إجابة', 'Response') + ' — ' + (formatted(r, '_inet_version_value') || ''), [formatted(r, 'inet_statut'), formatted(r, '_inet_agent_value')].filter(Boolean).join(' · '),
        lien('reponses', { reponse: r.inet_reponseid, tout: true }), V.pastilleNps(r.inet_npsbrut)]
      : [L('Retour à traiter', 'ملاحظة', 'Follow-up') + ' — ' + (r.inet_name || ''), [formatted(r, 'inet_statut'), formatted(r, '_ownerid_value')].filter(Boolean).join(' · '),
        lien('retours', r.inet_retourid), null];
  const sousTexte = [qui, sous].filter(Boolean).join(' · ');
  return h('div', {}, h('span', { class: 'pt', style: { background: TONS[x.type] }, html: svgIcone(ICONES[x.type], 18) }),
    h('div', { class: 't' }, h('div', { class: 'd' }, dateHeure(x.date)), h('div', { class: 'ligne', style: { gap: '8px' } }, h('a', { href, style: { fontWeight: '600', textDecoration: 'none' } }, titre), extra),
      sousTexte ? h('div', { class: 'petit' }, sousTexte) : null));
}

const p = V.parametres(data());
if (p.compte) { mode = 'compte'; dessinerModes(); ouvrirCompte(p.compte); }
else { dessinerModes(); if (p.contact) ouvrir(p.contact); else chercher(); }
