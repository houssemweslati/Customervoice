// Questionnaire agent : l'agent du centre d'appels pose les questions au client et saisit ses réponses.
// Utilisable seul (choix du contact) ou sur les formulaires Contact, Compte et Incident (paramètres id et typename).
// Sur un compte : l'agent choisit l'interlocuteur (contact principal par défaut, autre contact du compte) ou répond au nom du compte.
import { api, ref, lookupId } from '../lib/api.js';
import { L, dateCourte, getLangue } from '../lib/i18n.js';
import { h, page, data, champ, liste, texte, tableau, erreur, message, vider, chargement, confirmer, entete, bouton } from '../lib/ui.js';
import { svgIcone } from '../lib/icones.js';
import { STATUT, definitionPubliee, parseLangues } from '../lib/enquetes.js';
import { afficherEnquete } from '../lib/survey.js';
import { variablesDepuis } from '../lib/variables.js';
import { couleurEffective, lireThemeOrganisation } from '../lib/theme.js';
import { interlocuteurs } from '../lib/comptes.js';

const params = new URLSearchParams(location.search);
const surFormulaire = params.get('typename');
const main = page('questionnaire', L('Questionnaire agent', 'استبيان الوكيل', 'Agent survey'));
const haut = h('div', { class: 'carte pile' });
const zone = h('div');
main.append(entete(L('Questionnaire agent', 'استبيان الوكيل', 'Agent survey'), L('Posez les questions au client et saisissez ses réponses, en son nom.', 'اطرح الأسئلة على العميل وأدخل إجاباته.', 'Ask the customer the questions and enter the answers on their behalf.')), haut, zone);

let contact = null, incident = null, compte = null, contactsCompte = [], enquetes = [];

async function init() {
  try {
    enquetes = (await api().list('inet_enquete', '$select=inet_enqueteid,inet_name,inet_statut,inet_langues,inet_couleur,_inet_versionpubliee_value&$filter=statecode eq 0 and inet_statut eq ' + STATUT.Publiee + '&$orderby=inet_name'));
    const id = (params.get('id') || '').replace(/[{}]/g, '');
    const d = data();
    if (surFormulaire === 'incident' && id) await chargerIncident(id);
    else if (surFormulaire === 'contact' && id) await chargerContact(id);
    else if (surFormulaire === 'account' && id) await chargerCompte(id);
    else if (d && d.contact) { await chargerContact(d.contact); if (d.incident) await chargerIncident(d.incident); }
    rendreHaut();
  } catch (e) { erreur(e); }
}

async function chargerContact(id) {
  contact = await api().get('contact', id, ['contactid', 'fullname', 'firstname', 'lastname', 'telephone1', 'mobilephone', 'emailaddress1', 'inet_desinscrit', 'inet_dernieresollicitation', 'inet_langue', '_owningbusinessunit_value']);
}

async function chargerCompte(id) {
  compte = await api().get('account', id, ['accountid', 'name', 'telephone1', 'emailaddress1', 'address1_city', '_primarycontactid_value', '_owningbusinessunit_value']);
  contactsCompte = await api().list('contact', '$select=contactid,fullname&$filter=statecode eq 0 and _parentcustomerid_value eq ' + compte.accountid + '&$orderby=fullname&$top=100').catch(() => []);
  const { defaut } = interlocuteurs(compte, contactsCompte, getLangue());
  contact = null;
  if (defaut) await chargerContact(defaut).catch(() => { contact = null; });
}

async function chargerIncident(id) {
  incident = await api().get('incident', id, ['incidentid', 'ticketnumber', 'title', 'modifiedon', '_customerid_value']);
  const client = lookupId(incident, 'customerid');
  const type = incident['_customerid_value@Microsoft.Dynamics.CRM.lookuplogicalname'];
  if (client && (!type || type === 'contact')) await chargerContact(client).catch(() => { contact = null; });
  else if (client && type === 'account') await chargerCompte(client).catch(() => { compte = null; });
}

function rendreHaut() {
  vider(haut);
  if (!contact && !compte) {
    const recherche = texte('', { placeholder: L('Nom, téléphone ou e-mail du client', 'اسم العميل أو هاتفه', 'Customer name, phone or e-mail') });
    const res = h('div');
    const chercher = async () => {
      const t = recherche.value.trim().replace(/'/g, "''");
      if (t.length < 2) return;
      try {
        const rows = await api().list('contact', "$select=contactid,fullname,telephone1,mobilephone,emailaddress1&$top=20&$filter=statecode eq 0 and (contains(fullname,'" + t + "') or contains(telephone1,'" + t + "') or contains(mobilephone,'" + t + "') or contains(emailaddress1,'" + t + "'))");
        vider(res).append(tableau([
          { titre: L('Contact', 'جهة الاتصال', 'Contact'), val: c => c.fullname },
          { titre: L('Téléphone', 'الهاتف', 'Phone'), val: c => c.mobilephone || c.telephone1 || '' },
          { titre: 'E-mail', val: c => c.emailaddress1 || '' },
        ], rows, async c => { await chargerContact(c.contactid); rendreHaut(); }));
      } catch (e) { erreur(e); }
    };
    recherche.addEventListener('keydown', e => { if (e.key === 'Enter') chercher(); });
    haut.append(champ(L('Rechercher le client', 'البحث عن العميل', 'Find the customer'), h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, recherche, bouton(L('Chercher', 'بحث', 'Search'), { icone: 'personne', p: true, onclick: chercher }))), res);
    return;
  }
  const choix = liste([{ value: '', label: L('— choisir une enquête —', '— اختر استبيانا —', '— choose a survey —') }].concat(enquetes.map(e => ({ value: e.inet_enqueteid, label: e.inet_name }))), '');
  const personne = contact || { fullname: compte.name, mobilephone: null, telephone1: compte.telephone1 };
  const tel = personne.mobilephone || personne.telephone1;
  const avertissements = [];
  if (contact && contact.inet_desinscrit) avertissements.push(L('Ce client s\'est désinscrit des enquêtes : demandez-lui son accord avant de continuer.', 'هذا العميل ألغى اشتراكه.', 'This customer unsubscribed from surveys: ask for consent before continuing.'));
  if (contact && contact.inet_dernieresollicitation && Date.now() - new Date(contact.inet_dernieresollicitation) < 30 * 864e5)
    avertissements.push(L('Déjà sollicité le ', 'تم طلبه في ', 'Already surveyed on ') + dateCourte(contact.inet_dernieresollicitation) + '.');
  let interlocuteur = null;
  if (compte) {
    const choixI = interlocuteurs(compte, contactsCompte, getLangue());
    interlocuteur = liste(choixI.options, contact ? contact.contactid : '');
    interlocuteur.onchange = async () => {
      try { if (interlocuteur.value) await chargerContact(interlocuteur.value); else contact = null; vider(zone); rendreHaut(); }
      catch (err) { erreur(err); }
    };
  }
  haut.append(
    compte ? h('div', { class: 'ligne', style: { gap: '10px', flexWrap: 'nowrap' } },
      h('span', { class: 'badge c' }, L('Compte', 'الحساب', 'Account')), h('strong', { style: { fontSize: '16px' } }, compte.name || ''),
      compte.address1_city ? h('span', { class: 'petit' }, compte.address1_city) : null) : null,
    interlocuteur ? champ(L('Interlocuteur', 'المحاور', 'Respondent'), interlocuteur) : null,
    h('div', { class: 'ligne', style: { justifyContent: 'space-between', flexWrap: 'nowrap', gap: '14px' } },
      h('span', { 'aria-hidden': 'true', style: { width: '48px', height: '48px', borderRadius: '24px', background: 'var(--c-cont)', color: 'var(--sur-c-cont)', display: 'flex', alignItems: 'center', justifyContent: 'center', fontWeight: '500', flex: '0 0 auto' } },
        (personne.fullname || '?').split(/\s+/).map(m => m[0]).slice(0, 2).join('').toUpperCase()),
      h('div', { style: { flex: '1', minWidth: '0' } }, h('div', { style: { fontSize: '18px' } }, personne.fullname),
        h('div', { class: 'ligne', style: { gap: '12px', marginTop: '4px' } },
          tel ? h('a', { href: 'tel:' + tel, class: 'ligne', style: { gap: '6px' } }, h('span', { html: svgIcone('appel', 18), style: { display: 'flex' } }), tel) : null,
          incident ? h('span', { class: 'badge c' }, (incident.ticketnumber || '') + ' · ' + (incident.title || '')) : null,
          !contact ? h('span', { class: 'petit' }, L('Réponse enregistrée au nom du compte.', 'تسجل الإجابة باسم الحساب.', 'The answer is recorded on behalf of the account.')) : null)),
      surFormulaire ? null : h('button', { class: 'lien', onclick: () => { contact = null; incident = null; compte = null; vider(zone); rendreHaut(); } }, L('Changer de client', 'تغيير العميل', 'Change customer'))),
    ...avertissements.map(a => h('div', { class: 'badge att', style: { display: 'block', borderRadius: '4px', padding: '6px 10px' } }, a)),
    champ(L('Enquête', 'الاستبيان', 'Survey'), choix));
  choix.onchange = () => choix.value ? demarrer(enquetes.find(e => e.inet_enqueteid === choix.value)) : vider(zone);
  historique();
}

async function historique() {
  try {
    const rows = await api().list('inet_reponse', '$select=createdon,inet_canal,inet_npsbrut,inet_csatnote,_inet_version_value&$filter=' + (contact ? '_inet_contact_value eq ' + contact.contactid : '_inet_compte_value eq ' + compte.accountid) + ' and inet_statut eq 2&$orderby=createdon desc&$top=5');
    if (rows.length) haut.append(h('div', { class: 'petit' }, L('Dernières réponses : ', 'آخر الإجابات: ', 'Latest responses: '),
      rows.map(r => dateCourte(r.createdon) + (r.inet_npsbrut != null ? ' · NPS ' + r.inet_npsbrut : '') + (r.inet_csatnote != null ? ' · CSAT ' + r.inet_csatnote : '')).join(' | ')));
  } catch (e) { /* historique facultatif */ }
}

async function demarrer(e) {
  chargement(zone);
  try {
    const version = await definitionPubliee(api(), e);
    if (!version) throw new Error(L('Cette enquête n\'a pas de version publiée.', 'لا توجد نسخة منشورة.', 'This survey has no published version.'));
    const langues = parseLangues(e.inet_langues);
    const couleur = couleurEffective(e.inet_couleur, (await lireThemeOrganisation(api()).catch(() => ({}))).couleur);
    // inet_langue est un choix : 1 Français, 2 Arabe, 3 Anglais.
    const lgContact = contact ? { 1: 'fr', 2: 'ar', 3: 'en' }[contact.inet_langue] : null;
    const lgClient = lgContact && langues.includes(lgContact) ? lgContact : (langues.includes(getLangue()) ? getLangue() : 'fr');
    const langue = liste(langues.map(l => ({ value: l, label: { fr: 'Français', ar: 'العربية', en: 'English' }[l] })), lgClient, { style: { width: 'auto' } });
    let agence = null;
    const bu = contact ? lookupId(contact, 'owningbusinessunit') : lookupId(compte, 'owningbusinessunit');
    if (bu) agence = (await api().get('businessunit', bu, ['name']).catch(() => ({}))).name;
    const variables = variablesDepuis({ contact, incident, agence, enqueteNom: e.inet_name, compte });
    const surface = h('div', { class: 'carte' });
    let invitationId = null;
    const invitation = async () => {
      if (invitationId) return invitationId;
      // Au nom du compte (sans contact) : pas d'invitation (consentement et anti-sollicitation sont par personne).
      if (!contact) return null;
      const inv = { inet_enquete: ref('inet_enquete', e.inet_enqueteid), inet_contact: ref('contact', contact.contactid), inet_canal: 2 };
      if (compte) inv.inet_compte = ref('account', compte.accountid);
      if (incident) inv.inet_objetlie = ref('incident', incident.incidentid);
      invitationId = await api().create('inet_invitation', inv);
      return invitationId;
    };
    const issue = async statut => {
      const texteStatut = statut === 7 ? L('client injoignable', 'العميل غير متاح', 'customer unreachable') : L('refus du client', 'رفض العميل', 'customer declined');
      if (!await confirmer(L('Enregistrer l\'appel : ', 'تسجيل المكالمة: ', 'Record the call: ') + texteStatut + ' ?')) return;
      try {
        const id = await invitation();
        await api().update('inet_invitation', id, { inet_statut: statut });
        message(L('Appel enregistré.', 'تم تسجيل المكالمة.', 'Call recorded.'), 'ok');
        vider(zone);
      } catch (err) { erreur(err); }
    };
    const rendre = () => {
      vider(surface);
      afficherEnquete(surface, version.inet_definition, {
        langue: langue.value, variables, couleur,
        onComplete: async (reponses, survey) => {
          try {
            const inv = await invitation();
            const moi = (await api().whoAmI()).UserId;
            const rep = {
              inet_name: ((contact ? contact.fullname : compte.name) || '') + ' — ' + e.inet_name,
              inet_version: ref('inet_enqueteversion', version.inet_enqueteversionid),
              inet_canal: 2, inet_agent: ref('systemuser', moi), inet_donnees: JSON.stringify(reponses), inet_statut: 2,
            };
            if (inv) rep.inet_invitation = ref('inet_invitation', inv);
            if (contact) rep.inet_contact = ref('contact', contact.contactid);
            if (compte) rep.inet_compte = ref('account', compte.accountid);
            await api().create('inet_reponse', rep);
            message(L('Réponses enregistrées. Les règles s\'exécutent en arrière-plan.', 'تم حفظ الإجابات.', 'Answers saved. Rules run in the background.'), 'ok');
          } catch (err) {
            erreur(err);
            // Les réponses restent à l'écran : l'agent peut réessayer sans tout ressaisir.
            survey.clear(false, false);
            survey.data = reponses;
          }
        },
      });
    };
    langue.onchange = rendre;
    vider(zone).append(
      h('div', { class: 'ligne', style: { marginBottom: '8px' } },
        champ(L('Langue de l\'échange', 'لغة المحادثة', 'Conversation language'), langue),
        h('span', { class: 'esp', style: { flex: 1 } }),
        contact ? h('button', { onclick: () => issue(7) }, L('Client injoignable', 'العميل غير متاح', 'Customer unreachable')) : null,
        contact ? h('button', { class: 'd', onclick: () => issue(8) }, L('Le client refuse', 'العميل يرفض', 'Customer declines')) : null),
      surface);
    rendre();
  } catch (err) { vider(zone); erreur(err); }
}

init();
