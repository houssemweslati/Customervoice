// Campagnes : assistant (enquête, vue de contacts, canaux, plage horaire, relances), suivi des compteurs, QR code.
// L'envoi est fait par le portail (chaque minute) : cette page ne fait que créer et piloter les enregistrements inet_campagne.
import qrcode from 'qrcode-generator';
import { api, ref, formatted, utilisateurId } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, data, dialogue, champ, texte, liste, tableau, erreur, message, confirmer, vider, chargement, bouton, entete } from '../lib/ui.js';
import { STATUT } from '../lib/enquetes.js';
import { compteurs, pourcent, verifierCampagne, figerFetch, requeteComptage, tableDeLaVue, lienPermanent, STATUT_CAMPAGNE as S } from '../lib/campagnes.js';

const param = data() || {};
const main = page('campagnes', L('Campagnes', 'الحملات', 'Campaigns'));
const zone = h('div');
main.append(zone);

let enquetes = [], config = null;

async function charger() {
  chargement(zone);
  try {
    const [camps, enq, cfg] = await Promise.all([
      api().list('inet_campagne', '$select=inet_campagneid,inet_name,_inet_enquete_value,inet_statut,inet_envoile,inet_canaux,inet_heuredebut,inet_heurefin,inet_relance1jours,inet_relance2jours,'
        + 'inet_nbcibles,inet_nbexclus,inet_nbenvoyes,inet_nbouverts,inet_nbcommences,inet_nbtermines,inet_nbrebonds,inet_nbdesinscrits&$orderby=createdon desc'),
      api().list('inet_enquete', '$select=inet_enqueteid,inet_name,inet_statut,inet_code&$filter=statecode eq 0&$orderby=inet_name'),
      api().list('inet_configuration', '$select=inet_urlportail,inet_heuredebut,inet_heurefin&$filter=statecode eq 0&$top=1'),
    ]);
    enquetes = enq; config = cfg[0] || {};
    vider(zone).append(
      entete(L('Campagnes', 'الحملات', 'Campaigns'),
        L('Diffusez une enquête à une vue de contacts, par e-mail, appel ou QR code. Le portail envoie chaque minute.', 'انشر استبيانًا لقائمة جهات اتصال عبر البريد أو الهاتف أو رمز QR.', 'Send a survey to a contact view by e-mail, call or QR code. The portal sends every minute.'),
        bouton(L('Lien permanent et QR code', 'رابط دائم و QR', 'Permanent link & QR code'), { icone: 'qr', onclick: () => qr() }),
        bouton(L('Nouvelle campagne', 'حملة جديدة', 'New campaign'), { icone: 'ajouter', p: true, onclick: () => assistant() })),
      h('div', { class: 'carte', style: { padding: 0 } }, tableau([
        { titre: L('Campagne', 'الحملة', 'Campaign'), val: c => c.inet_name },
        { titre: L('Enquête', 'الاستبيان', 'Survey'), val: c => formatted(c, '_inet_enquete_value') || '' },
        { titre: L('Canal', 'القناة', 'Channel'), val: c => (c.inet_canaux || '').split(',').filter(Boolean).map(x => ({ email: L('E-mail', 'بريد', 'E-mail'), lien: L('Lien', 'رابط', 'Link'), telephone: L('Appel', 'هاتف', 'Call') }[x] || x)).join(', ') },
        { titre: L('Statut', 'الحالة', 'Status'), val: c => h('span', { class: 'badge ' + ({ [S.EnCours]: 'c', [S.Terminee]: 'ok', [S.Annulee]: '', [S.Planifiee]: 'att' }[c.inet_statut] || '') }, formatted(c, 'inet_statut') || '') },
        { titre: L('Envoi', 'الإرسال', 'Sending'), val: c => dateHeure(c.inet_envoile) },
        { titre: L('Progression', 'التقدم', 'Progress'), val: c => { const k = compteurs(c); return h('div', { style: { minWidth: '160px' } },
          h('div', { class: 'barre' }, h('div', { style: { width: pourcent(k.envoyes, k.cibles - k.exclus) + '%' } })),
          h('div', { class: 'petit' }, k.envoyes + ' / ' + (k.cibles - k.exclus) + L(' envoyés · ', ' مرسلة · ', ' sent · ') + pourcent(k.termines, k.envoyes) + L(' % répondu', ' % إجابة', ' % answered'))); } },
      ], camps, c => fiche(c))));
    if (param.enquete) { assistant(param.enquete); param.enquete = null; }
  } catch (e) { vider(zone); erreur(e); }
}

/** Vues de contacts et de comptes (système et personnelles). Vue de comptes : envoi au contact principal de chaque compte. */
async function vuesContacts() {
  const lire = async (table, prefixe) => {
    const [sys, perso] = await Promise.all([
      api().list('savedquery', "$select=savedqueryid,name,fetchxml&$filter=returnedtypecode eq '" + table + "' and querytype eq 0 and statecode eq 0&$orderby=name").catch(() => []),
      api().list('userquery', "$select=userqueryid,name,fetchxml&$filter=returnedtypecode eq '" + table + "' and statecode eq 0&$orderby=name").catch(() => []),
    ]);
    return sys.map(v => ({ id: v.savedqueryid, nom: prefixe + v.name, fetchxml: v.fetchxml, perso: false }))
      .concat(perso.map(v => ({ id: v.userqueryid, nom: prefixe + '★ ' + v.name, fetchxml: v.fetchxml, perso: true })));
  };
  const [contacts, comptes] = await Promise.all([lire('contact', L('Contacts — ', 'جهات الاتصال — ', 'Contacts — ')), lire('account', L('Comptes — ', 'الحسابات — ', 'Accounts — '))]);
  return contacts.concat(comptes);
}

async function assistant(enqueteParDefaut) {
  try {
    const publiees = enquetes.filter(e => e.inet_statut === STATUT.Publiee);
    if (!publiees.length) { message(L('Publiez d\'abord une enquête.', 'انشر استبيانا أولا.', 'Publish a survey first.'), 'err'); return; }
    const vues = await vuesContacts();
    const nom = texte('', { placeholder: L('Ex. : Satisfaction décembre', 'مثال: رضا ديسمبر', 'E.g. December satisfaction') });
    const enq = liste(publiees.map(e => ({ value: e.inet_enqueteid, label: e.inet_name })), enqueteParDefaut || publiees[0].inet_enqueteid);
    const vue = liste(vues.map(v => ({ value: v.id, label: v.nom })), '');
    const canaux = ['email', 'telephone'].map(c => h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } },
      h('input', { type: 'checkbox', value: c, checked: c === 'email' }), c === 'email' ? L('E-mail', 'بريد إلكتروني', 'E-mail') : L('Appel (file des agents)', 'مكالمة', 'Call (agent list)')));
    const demain = new Date(Date.now() + 864e5); demain.setHours(9, 0, 0, 0);
    const envoi = h('input', { type: 'datetime-local', value: new Date(demain.getTime() - demain.getTimezoneOffset() * 6e4).toISOString().substring(0, 16) });
    const hd = h('input', { type: 'number', min: 0, max: 23, value: config.inet_heuredebut ?? 9 });
    const hf = h('input', { type: 'number', min: 1, max: 23, value: config.inet_heurefin ?? 19 });
    const r1 = h('input', { type: 'number', min: 0, value: 3 });
    const r2 = h('input', { type: 'number', min: 0, value: 7 });
    const erreurs = h('ul', { class: 'err-liste' });
    dialogue(L('Nouvelle campagne', 'حملة جديدة', 'New campaign'), [
      champ(L('Nom', 'الاسم', 'Name'), nom),
      h('div', { class: 'grille' }, champ(L('Enquête publiée', 'الاستبيان المنشور', 'Published survey'), enq), champ(L('Vue de contacts ou de comptes (cible)', 'عرض جهات الاتصال أو الحسابات', 'Contact or account view (target)'), vue)),
      champ(L('Canaux', 'القنوات', 'Channels'), h('div', { class: 'ligne' }, canaux)),
      h('div', { class: 'grille' }, champ(L('Début d\'envoi', 'بداية الإرسال', 'Send from'), envoi),
        champ(L('Plage horaire : de (h)', 'من الساعة', 'Time window: from (h)'), hd), champ(L('à (h)', 'إلى الساعة', 'to (h)'), hf)),
      h('div', { class: 'grille' }, champ(L('1re relance après (jours, 0 = aucune)', 'التذكير الأول بعد (أيام)', '1st reminder after (days, 0 = none)'), r1),
        champ(L('2e relance après (jours, 0 = aucune)', 'التذكير الثاني بعد (أيام)', '2nd reminder after (days, 0 = none)'), r2)),
      h('p', { class: 'petit' }, L('Vue de comptes : l\'enquête est envoyée au contact principal de chaque compte, et la réponse est rattachée au compte.',
        'عرض الحسابات: يرسل الاستبيان إلى جهة الاتصال الرئيسية لكل حساب.', 'Account view: the survey goes to each account\'s primary contact, and the answer is linked to the account.')),
      h('p', { class: 'petit' }, L('Les contacts désinscrits, sans consentement (si exigé) ou sollicités récemment sont exclus et comptés à part.',
        'يتم استبعاد غير المشتركين.', 'Unsubscribed contacts, contacts without required consent or recently surveyed are excluded and counted separately.')),
      erreurs,
    ], [
      { texte: L('Annuler', 'إلغاء', 'Cancel') },
      { texte: L('Enregistrer en brouillon', 'حفظ كمسودة', 'Save as draft'), action: () => enregistrer(S.Brouillon) },
      { texte: L('Planifier', 'جدولة', 'Schedule'), p: true, action: () => enregistrer(S.Planifiee) },
    ]);
    async function enregistrer(statut) {
      const v = vues.find(x => x.id === vue.value);
      const c = {
        nom: nom.value.trim(), canaux: canaux.map(x => x.querySelector('input')).filter(i => i.checked).map(i => i.value),
        envoi: envoi.value ? new Date(envoi.value) : null, heureDebut: Number(hd.value), heureFin: Number(hf.value),
        relance1: Number(r1.value) || 0, relance2: Number(r2.value) || 0, vue: v,
      };
      const errs = verifierCampagne(c);
      vider(erreurs).append(...errs.map(x => h('li', {}, x)));
      if (errs.length) return false;
      let fx = null, nb = null;
      if (statut === S.Planifiee) {
        ({ fx, nb } = await cible(v));
        if (!nb) { vider(erreurs).append(h('li', {}, VIDE())); return false; }
      }
      await api().create('inet_campagne', {
        inet_name: c.nom, inet_enquete: ref('inet_enquete', enq.value), inet_vue: v.id,
        // Copie figée de la requête : la cible ne bouge plus si la vue est modifiée ensuite.
        inet_fetchxml: fx,
        inet_canaux: c.canaux.join(','), inet_envoile: c.envoi.toISOString(), inet_heuredebut: c.heureDebut, inet_heurefin: c.heureFin,
        inet_relance1jours: c.relance1, inet_relance2jours: c.relance2, inet_statut: statut,
      });
      message(statut === S.Planifiee ? L('Campagne planifiée : ' + nb + ' contact(s) ciblé(s), envoi dans la plage horaire.', 'تمت الجدولة: ' + nb, 'Campaign scheduled: ' + nb + ' contact(s) targeted, sent within the time window.') : L('Brouillon enregistré.', 'تم الحفظ.', 'Draft saved.'), 'ok');
      charger();
    }
  } catch (e) { erreur(e); }
}

const VIDE = () => L('La vue ne renvoie aucun contact actif (pour une vue de comptes : aucun compte avec un contact principal actif) : choisissez une autre vue.', 'العرض لا يحتوي على جهات اتصال نشطة.', 'The view returns no active contact (account view: no account with an active primary contact): choose another view.');

/** Requête figée (utilisateur courant résolu) et nombre de contacts actifs qu'elle cible. */
async function cible(v) {
  const fx = figerFetch(v.fetchxml, utilisateurId());
  const r = await api().fetchXml(tableDeLaVue(fx) || 'contact', requeteComptage(fx));
  const n = r && r[0] ? Number(r[0].n) || 0 : 0;
  return { fx, nb: n };
}

function fiche(c) {
  const k = compteurs(c);
  const ligne = (t, n, total) => h('tr', {}, h('td', {}, t), h('td', {}, String(n)), h('td', { class: 'petit' }, total ? pourcent(n, total) + ' %' : ''));
  const boutons = [{ texte: L('Fermer', 'إغلاق', 'Close') }];
  if (c.inet_statut === S.Brouillon) boutons.push({ texte: L('Planifier', 'جدولة', 'Schedule'), p: true, action: async () => {
    const vues = await vuesContacts();
    const v = vues.find(x => x.id === c.inet_vue);
    if (!v) throw new Error(L('La vue de la campagne n\'existe plus.', 'العرض غير موجود.', 'The campaign view no longer exists.'));
    const { fx, nb } = await cible(v);
    if (!nb) throw new Error(VIDE());
    await api().update('inet_campagne', c.inet_campagneid, { inet_statut: S.Planifiee, inet_fetchxml: fx });
    charger();
  } });
  if ([S.Brouillon, S.Planifiee, S.EnCours].includes(c.inet_statut)) boutons.push({ texte: L('Annuler la campagne', 'إلغاء الحملة', 'Cancel campaign'), d: true, action: async () => {
    if (!await confirmer(L('Annuler la campagne ? Les invitations déjà envoyées restent valables.', 'إلغاء الحملة؟', 'Cancel the campaign? Invitations already sent stay valid.'))) return false;
    await api().update('inet_campagne', c.inet_campagneid, { inet_statut: S.Annulee });
    charger();
  } });
  dialogue(c.inet_name, [
    h('p', {}, formatted(c, '_inet_enquete_value') || '', ' · ', formatted(c, 'inet_statut') || '', ' · ', dateHeure(c.inet_envoile)),
    h('p', { class: 'petit' }, L('Canaux : ', 'القنوات: ', 'Channels: ') + (c.inet_canaux || '') + L(' · Plage ', ' · ', ' · Window ') + c.inet_heuredebut + 'h–' + c.inet_heurefin + 'h'
      + L(' · Relances J+', ' · تذكير +', ' · Reminders D+') + c.inet_relance1jours + ' / J+' + c.inet_relance2jours),
    h('table', {}, h('tbody', {},
      ligne(L('Contacts ciblés', 'المستهدفون', 'Targeted'), k.cibles),
      ligne(L('Exclus (désinscrits, consentement, sollicités récemment)', 'المستبعدون', 'Excluded'), k.exclus, k.cibles),
      ligne(L('Envoyés', 'المرسلة', 'Sent'), k.envoyes, k.cibles - k.exclus),
      ligne(L('Ouverts', 'المفتوحة', 'Opened'), k.ouverts, k.envoyes),
      ligne(L('Commencés', 'المبدوءة', 'Started'), k.commences, k.envoyes),
      ligne(L('Terminés', 'المكتملة', 'Completed'), k.termines, k.envoyes),
      ligne(L('Rebonds', 'المرتدة', 'Bounced'), k.rebonds, k.envoyes),
      ligne(L('Désinscriptions', 'إلغاء الاشتراك', 'Unsubscribed'), k.desinscrits, k.envoyes))),
  ], boutons);
}

function qr() {
  const avecCode = enquetes.filter(e => e.inet_statut === STATUT.Publiee && e.inet_code);
  if (!config.inet_urlportail) { message(L('L\'URL du portail n\'est pas configurée (Administration).', 'رابط البوابة غير مضبوط.', 'The portal URL is not configured (Administration).'), 'err'); return; }
  if (!avecCode.length) { message(L('Aucune enquête publiée n\'a de code. Ajoutez-en un dans les réglages de l\'enquête.', 'لا يوجد رمز.', 'No published survey has a code. Add one in the survey settings.'), 'err'); return; }
  const choix = liste(avecCode.map(e => ({ value: e.inet_enqueteid, label: e.inet_name })), avecCode[0].inet_enqueteid);
  const zoneQr = h('div', { class: 'pile', style: { textAlign: 'center' } });
  const montrer = () => {
    const e = avecCode.find(x => x.inet_enqueteid === choix.value);
    const url = lienPermanent(config.inet_urlportail, e.inet_code);
    const q = qrcode(0, 'M'); q.addData(url); q.make();
    const svg = q.createSvgTag({ cellSize: 6, margin: 4, scalable: true });
    const blob = new Blob([svg], { type: 'image/svg+xml' });
    vider(zoneQr).append(
      h('div', { style: { width: '240px', margin: '0 auto' }, html: svg }),
      h('code', {}, url),
      h('div', { class: 'ligne', style: { justifyContent: 'center' } },
        h('button', { onclick: () => navigator.clipboard.writeText(url).then(() => message(L('Lien copié.', 'تم النسخ.', 'Link copied.'), 'ok')) }, L('Copier le lien', 'نسخ الرابط', 'Copy link')),
        h('a', { href: URL.createObjectURL(blob), download: 'qr-' + e.inet_code + '.svg' }, L('Télécharger le QR (SVG)', 'تنزيل QR', 'Download QR (SVG)'))),
      h('p', { class: 'petit' }, L('Réponses anonymes, sans contact : elles comptent dans les indicateurs mais ne créent pas de retour.', 'إجابات مجهولة.', 'Anonymous responses with no contact: they count in indicators but create no follow-up.')));
  };
  choix.onchange = montrer;
  dialogue(L('Lien permanent et QR code', 'رابط دائم و QR', 'Permanent link & QR code'), [champ(L('Enquête', 'الاستبيان', 'Survey'), choix), zoneQr], [{ texte: L('Fermer', 'إغلاق', 'Close'), p: true }]);
  montrer();
}

charger();
