// Administration : configuration, thème de l'organisation, supervision du Service Enquêtes, causes racines, demandes RGPD, audit.
import { api, ref, lookupId, formatted } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, onglets, dialogue, champ, texte, liste, tableau, erreur, message, confirmer, vider, entete } from '../lib/ui.js';
import { exporter, effacer, etatService } from '../lib/rgpd.js';
import { choixTheme } from '../lib/choixTheme.js';
import { lireLogo, appliquerTheme, oublierThemeOrganisation } from '../lib/theme.js';

const main = page('admin', L('Administration', 'الإدارة', 'Administration'));
main.append(entete(L('Administration', 'الإدارة', 'Administration'), L('Réglages de la solution, supervision du portail, référentiels et RGPD.', 'إعدادات الحل ومراقبة البوابة والمراجع.', 'Solution settings, portal monitoring, reference data and GDPR.')));
const zone = h('div');
main.append(zone);

const COLS_CONFIG = ['inet_configurationid', 'inet_name', 'inet_urlportail', 'inet_languepardefaut', '_inet_fileexpeditrice_value', 'inet_consentementrequis',
  'inet_conservationmois', 'inet_anonymisationauto', 'inet_heuredebut', 'inet_heurefin', 'inet_servicevu', 'inet_serviceversion', 'inet_fileattente', 'inet_derniereerreur'];

async function config() {
  const rows = await api().list('inet_configuration', '$select=' + COLS_CONFIG.join(',') + '&$filter=statecode eq 0&$top=1');
  return rows[0] || null;
}

onglets(zone, [
  { titre: L('Configuration', 'الإعدادات', 'Configuration'), rendu: ongletConfig },
  { titre: L('Thème', 'المظهر', 'Theme'), rendu: ongletTheme },
  { titre: L('Supervision', 'المراقبة', 'Monitoring'), rendu: ongletSupervision },
  { titre: L('Causes racines', 'الأسباب الجذرية', 'Root causes'), rendu: ongletCauses },
  { titre: L('Demandes RGPD', 'طلبات حماية البيانات', 'Data requests'), rendu: ongletRgpd },
  { titre: L('Audit', 'التدقيق', 'Audit'), rendu: ongletAudit },
]);

async function ongletConfig(el) {
  const c = await config() || {};
  const files = await api().list('queue', '$select=queueid,name&$filter=statecode eq 0&$orderby=name');
  const url = h('input', { type: 'url', value: c.inet_urlportail || '', placeholder: 'https://enquetes.exemple.tn' });
  const lang = liste([{ value: 1, label: 'Français' }, { value: 2, label: 'العربية' }, { value: 3, label: 'English' }], c.inet_languepardefaut || 1);
  const file = liste([{ value: '', label: L('— utilisateur qui déclenche l\'envoi —', '— المستخدم —', '— triggering user —') }].concat(files.map(f => ({ value: f.queueid, label: f.name }))), lookupId(c, 'inet_fileexpeditrice') || '');
  const consent = h('input', { type: 'checkbox', checked: c.inet_consentementrequis });
  const conserv = h('input', { type: 'number', min: 1, value: c.inet_conservationmois || 24 });
  const anonym = h('input', { type: 'checkbox', checked: c.inet_anonymisationauto !== false });
  const hd = h('input', { type: 'number', min: 0, max: 23, value: c.inet_heuredebut ?? 9 });
  const hf = h('input', { type: 'number', min: 1, max: 23, value: c.inet_heurefin ?? 19 });
  el.append(h('div', { class: 'carte pile' },
    champ(L('URL publique du portail (liens des e-mails et QR codes)', 'رابط البوابة العام', 'Public portal URL (e-mail links and QR codes)'), url),
    h('div', { class: 'grille' }, champ(L('Langue par défaut', 'اللغة الافتراضية', 'Default language'), lang),
      champ(L('File expéditrice des e-mails (boîte approuvée)', 'قائمة المرسل', 'Sending queue (approved mailbox)'), file)),
    h('div', { class: 'grille' }, champ(L('Conservation des réponses (mois)', 'مدة الحفظ (أشهر)', 'Response retention (months)'), conserv),
      champ(L('Plage d\'envoi par défaut : de (h)', 'من الساعة', 'Default sending window: from (h)'), hd), champ(L('à (h)', 'إلى الساعة', 'to (h)'), hf)),
    h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, consent, L('Consentement exigé avant tout e-mail d\'enquête', 'الموافقة إجبارية قبل أي بريد', 'Consent required before any survey e-mail')),
    h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, anonym, L('Anonymiser automatiquement à la fin de la conservation', 'إخفاء الهوية تلقائيا', 'Anonymise automatically at end of retention')),
    h('button', { class: 'p', onclick: async () => {
      try {
        if (url.value && !/^https:\/\//i.test(url.value)) throw new Error(L('L\'URL du portail doit commencer par https://', 'يجب أن يبدأ الرابط بـ https://', 'The portal URL must start with https://'));
        if (!(Number(hd.value) < Number(hf.value))) throw new Error(L('Plage horaire invalide.', 'نطاق زمني غير صالح.', 'Invalid time window.'));
        const cols = {
          inet_name: 'Configuration', inet_urlportail: url.value.replace(/\/$/, '') || null, inet_languepardefaut: Number(lang.value),
          inet_consentementrequis: consent.checked, inet_conservationmois: Number(conserv.value) || 24, inet_anonymisationauto: anonym.checked,
          inet_heuredebut: Number(hd.value), inet_heurefin: Number(hf.value),
        };
        if (file.value) cols.inet_fileexpeditrice = ref('queue', file.value);
        else if (lookupId(c, 'inet_fileexpeditrice')) cols['inet_fileexpeditrice@lookup'] = null;
        if (c.inet_configurationid) await api().update('inet_configuration', c.inet_configurationid, cols);
        else await api().create('inet_configuration', cols);
        message(L('Configuration enregistrée.', 'تم الحفظ.', 'Configuration saved.'), 'ok');
      } catch (e) { erreur(e); }
    } }, L('Enregistrer', 'حفظ', 'Save'))));
}

// ---------- Thème de l'organisation : couleur et logo par défaut des pages, du portail et des e-mails ----------

async function ongletTheme(el) {
  const rows = await api().list('inet_configuration', '$select=inet_configurationid,inet_couleur&$filter=statecode eq 0&$top=1');
  let c = rows[0] || null;
  const logo = c ? await lireLogo(api(), 'inet_configuration', c.inet_configurationid).catch(() => null) : null;
  const theme = choixTheme({ couleur: c && c.inet_couleur, logo: logo ? logo.url : null, titre: L('Votre avis compte', 'رأيك يهمنا', 'Your opinion matters'), organisation: true });
  el.append(h('div', { class: 'carte pile' },
    h('h2', { style: { marginTop: 0 } }, L('Thème de l\'organisation', 'مظهر المؤسسة', 'Organisation theme')),
    h('div', { class: 'petit' }, L('Appliqué aux pages de la solution dans le CRM, au portail et aux e-mails d\'invitation. Chaque enquête peut choisir une autre couleur et un autre logo.',
      'يطبق على صفحات الحل والبوابة ورسائل الدعوة. يمكن لكل استبيان اختيار لون وشعار آخرين.',
      'Applied to the solution pages in the CRM, the portal and invitation e-mails. Each survey can choose another colour and logo.')),
    theme.el,
    h('div', { class: 'petit' }, L('Dans un modèle d\'e-mail, écrivez {{logo}} à l\'endroit du logo.', 'اكتب {{logo}} في نموذج البريد.', 'In an e-mail template, write {{logo}} where the logo goes.')),
    h('div', {}, h('button', { class: 'p', onclick: async () => {
      try {
        const couleur = theme.couleur();
        if (!c) {
          const nouvel = await api().create('inet_configuration', { inet_name: 'Configuration', inet_couleur: couleur });
          c = { inet_configurationid: nouvel };
        } else await api().update('inet_configuration', c.inet_configurationid, { inet_couleur: couleur });
        await theme.enregistrerLogo(api(), 'inet_configuration', c.inet_configurationid);
        oublierThemeOrganisation();
        appliquerTheme(couleur);
        try { sessionStorage.setItem('cv.couleur', couleur); } catch (e) { /* stockage indisponible */ }
        message(L('Thème enregistré. Le portail l\'applique sous cinq minutes.', 'تم حفظ المظهر.', 'Theme saved. The portal applies it within five minutes.'), 'ok');
      } catch (e) { erreur(e); }
    } }, L('Enregistrer le thème', 'حفظ المظهر', 'Save theme')))));
}

async function ongletSupervision(el) {
  const c = await config() || {};
  const etat = etatService(c.inet_servicevu);
  el.append(h('div', { class: 'grille' },
    h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('Service Enquêtes', 'خدمة الاستبيانات', 'Survey service')),
      h('div', { class: 'kpi', style: { color: etat === 'ok' ? 'var(--ok)' : 'var(--err)' } },
        etat === 'ok' ? L('En ligne', 'متصل', 'Online') : etat === 'horsligne' ? L('Service hors ligne', 'الخدمة غير متصلة', 'Service offline') : L('Jamais vu', 'لم يُرصد', 'Never seen')),
      h('div', { class: 'petit' }, L('Dernier passage : ', 'آخر مرور: ', 'Last seen: ') + (dateHeure(c.inet_servicevu) || '—'))),
    h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('Version', 'النسخة', 'Version')), h('div', { class: 'kpi' }, c.inet_serviceversion || '—')),
    h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('File d\'attente locale (réponses à rejouer)', 'قائمة الانتظار المحلية', 'Local queue (responses to replay)')),
      h('div', { class: 'kpi', style: { color: c.inet_fileattente ? 'var(--att)' : null } }, String(c.inet_fileattente ?? '—')))),
    h('div', { class: 'carte' }, h('strong', {}, L('Dernière erreur', 'آخر خطأ', 'Last error')), h('pre', { style: { whiteSpace: 'pre-wrap', margin: '8px 0 0' } }, c.inet_derniereerreur || '—')));
  const rebonds = await api().list('inet_invitation', '$select=inet_invitationid&$filter=inet_statut eq 9 and modifiedon ge ' + new Date(Date.now() - 7 * 864e5).toISOString()).catch(() => []);
  el.append(h('p', { class: 'petit' }, L('Rebonds sur 7 jours : ', 'المرتدة خلال 7 أيام: ', 'Bounces over 7 days: ') + rebonds.length));
}

async function ongletCauses(el) {
  const rows = await api().list('inet_causeracine', '$select=inet_causeracineid,inet_name,inet_active&$filter=statecode eq 0&$orderby=inet_name');
  const nom = texte('', { placeholder: L('Nouvelle cause racine', 'سبب جديد', 'New root cause') });
  el.append(h('div', { class: 'carte pile' },
    h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, nom, h('button', { class: 'p', onclick: async () => {
      if (!nom.value.trim()) return;
      try { await api().create('inet_causeracine', { inet_name: nom.value.trim(), inet_active: true }); vider(el); ongletCauses(el); } catch (e) { erreur(e); }
    } }, L('Ajouter', 'إضافة', 'Add'))),
    tableau([
      { titre: L('Cause racine', 'السبب الجذري', 'Root cause'), val: r => r.inet_name },
      { titre: L('Active', 'نشط', 'Active'), val: r => {
        const cb = h('input', { type: 'checkbox', checked: r.inet_active });
        cb.onchange = () => api().update('inet_causeracine', r.inet_causeracineid, { inet_active: cb.checked }).catch(erreur);
        return cb;
      } },
    ], rows)));
}

async function ongletRgpd(el) {
  const rows = await api().list('inet_demandergpd', '$select=inet_demandergpdid,inet_name,_inet_contact_value,inet_type,inet_statut,inet_traiteele,createdon&$orderby=createdon desc&$top=200');
  el.append(h('div', { class: 'ligne', style: { marginBottom: '8px' } }, h('button', { class: 'p', onclick: () => nouvelle(el) }, L('Nouvelle demande', 'طلب جديد', 'New request'))),
    h('div', { class: 'carte', style: { padding: 0 } }, tableau([
      { titre: L('Contact', 'جهة الاتصال', 'Contact'), val: r => formatted(r, '_inet_contact_value') || L('(anonymisé)', '(مجهول)', '(anonymised)') },
      { titre: L('Type', 'النوع', 'Type'), val: r => formatted(r, 'inet_type') || '' },
      { titre: L('Statut', 'الحالة', 'Status'), val: r => h('span', { class: 'badge ' + (r.inet_statut === 2 ? 'ok' : 'att') }, formatted(r, 'inet_statut') || '') },
      { titre: L('Reçue le', 'تاريخ الاستلام', 'Received'), val: r => dateHeure(r.createdon) },
      { titre: L('Traitée le', 'تاريخ المعالجة', 'Handled'), val: r => dateHeure(r.inet_traiteele) },
      { titre: '', val: r => r.inet_statut === 2 || !lookupId(r, 'inet_contact') ? '' : h('button', { class: 'lien', onclick: e => { e.stopPropagation(); traiter(r, el); } }, L('Traiter', 'معالجة', 'Handle')) },
    ], rows)));
}

function nouvelle(el) {
  const recherche = texte('', { placeholder: L('Nom ou e-mail du contact', 'اسم أو بريد جهة الاتصال', 'Contact name or e-mail') });
  const res = h('div');
  const type = liste([{ value: 1, label: L('Accès (export des données)', 'الوصول', 'Access (data export)') }, { value: 2, label: L('Effacement', 'المحو', 'Erasure') }], 1);
  let choisi = null;
  recherche.addEventListener('keydown', async e => {
    if (e.key !== 'Enter') return;
    const t = recherche.value.trim().replace(/'/g, "''");
    try {
      const rows = await api().list('contact', "$select=contactid,fullname,emailaddress1&$top=10&$filter=contains(fullname,'" + t + "') or contains(emailaddress1,'" + t + "')");
      vider(res).append(tableau([{ titre: L('Contact', 'جهة الاتصال', 'Contact'), val: c => c.fullname + ' — ' + (c.emailaddress1 || '') }], rows,
        c => { choisi = c; vider(res).append(h('strong', {}, '✓ ' + c.fullname)); }));
    } catch (err) { erreur(err); }
  });
  dialogue(L('Nouvelle demande', 'طلب جديد', 'New request'), [champ(L('Contact (Entrée pour chercher)', 'جهة الاتصال', 'Contact (Enter to search)'), recherche), res, champ(L('Type', 'النوع', 'Type'), type)], [
    { texte: L('Annuler', 'إلغاء', 'Cancel') },
    { texte: L('Créer', 'إنشاء', 'Create'), p: true, action: async () => {
      if (!choisi) { message(L('Choisissez un contact.', 'اختر جهة اتصال.', 'Choose a contact.'), 'err'); return false; }
      await api().create('inet_demandergpd', { inet_name: (Number(type.value) === 1 ? 'Accès' : 'Effacement') + ' — ' + choisi.fullname, inet_contact: ref('contact', choisi.contactid), inet_type: Number(type.value), inet_statut: 1 });
      vider(el); ongletRgpd(el);
    } },
  ]);
}

async function traiter(r, el) {
  const contactId = lookupId(r, 'inet_contact');
  try {
    if (r.inet_type === 1) {
      const donnees = await exporter(api(), contactId);
      const a = h('a', { href: URL.createObjectURL(new Blob([JSON.stringify(donnees, null, 2)], { type: 'application/json' })), download: 'export-' + contactId + '.json' });
      document.body.append(a); a.click(); a.remove();
    } else {
      if (!await confirmer(L('Anonymiser définitivement toutes les réponses de ce contact et le désinscrire ? Les notes restent dans les statistiques. Action irréversible.',
        'إخفاء هوية جميع إجابات جهة الاتصال؟ لا رجعة فيه.', 'Permanently anonymise all of this contact\'s responses and unsubscribe them? Scores stay in statistics. This cannot be undone.'))) return;
      const n = await effacer(api(), contactId);
      message(n + L(' réponse(s) anonymisée(s).', ' إجابة تم إخفاؤها.', ' response(s) anonymised.'), 'ok');
    }
    await api().update('inet_demandergpd', r.inet_demandergpdid, { inet_statut: 2, inet_traiteele: new Date().toISOString() });
    vider(el); ongletRgpd(el);
  } catch (e) { erreur(e); }
}

async function ongletAudit(el) {
  const tables = ['inet_enquete', 'inet_question', 'inet_regle', 'inet_campagne', 'inet_retour', 'inet_configuration', 'inet_reponse', 'inet_demandergpd'];
  try {
    const f = tables.map(t => "objecttypecode eq '" + t + "'").join(' or ');
    const rows = await api().list('audit', '$select=createdon,operation,action,objecttypecode,_userid_value,_objectid_value&$filter=' + f + '&$orderby=createdon desc&$top=100');
    el.append(h('div', { class: 'carte', style: { padding: 0 } }, tableau([
      { titre: L('Date', 'التاريخ', 'Date'), val: r => dateHeure(r.createdon) },
      { titre: L('Utilisateur', 'المستخدم', 'User'), val: r => formatted(r, '_userid_value') || '' },
      { titre: L('Table', 'الجدول', 'Table'), val: r => r.objecttypecode },
      { titre: L('Action', 'الإجراء', 'Action'), val: r => formatted(r, 'action') || formatted(r, 'operation') || '' },
      { titre: L('Enregistrement', 'السجل', 'Record'), val: r => formatted(r, '_objectid_value') || '' },
    ], rows.slice(0, 100))));
  } catch (e) {
    el.append(h('div', { class: 'vide carte' }, L('Audit non disponible : vérifiez que l\'audit est activé et que vous avez le droit « Afficher l\'historique d\'audit ».',
      'التدقيق غير متاح.', 'Audit unavailable: check that auditing is enabled and that you have the "View Audit History" privilege.')));
  }
}
