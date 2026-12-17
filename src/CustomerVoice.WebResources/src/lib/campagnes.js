// Règles des campagnes côté page (le Service Enquêtes fait l'envoi).
import { L } from './i18n.js';

export const STATUT_CAMPAGNE = { Brouillon: 1, Planifiee: 2, EnCours: 3, Terminee: 4, Annulee: 5 };

export function compteurs(c) {
  const n = k => Number(c['inet_nb' + k]) || 0;
  return { cibles: n('cibles'), exclus: n('exclus'), envoyes: n('envoyes'), ouverts: n('ouverts'), commences: n('commences'), termines: n('termines'), rebonds: n('rebonds'), desinscrits: n('desinscrits') };
}

/** Pourcentage entier, 0 si le total est nul. */
export function pourcent(n, total) { return total > 0 ? Math.round(100 * n / total) : 0; }

/** c : {nom, canaux[], envoi: Date, heureDebut, heureFin, relance1, relance2, vue} → liste d'erreurs. */
export function verifierCampagne(c, maintenant = new Date()) {
  const e = [];
  if (!c.nom) e.push(L('Le nom est obligatoire.', 'الاسم إجباري.', 'Name is required.'));
  if (!c.vue) e.push(L('Choisissez la vue de contacts.', 'اختر العرض.', 'Choose the contact view.'));
  if (!c.canaux || !c.canaux.length) e.push(L('Choisissez au moins un canal.', 'اختر قناة.', 'Choose at least one channel.'));
  if (!c.envoi || isNaN(c.envoi)) e.push(L('Date d\'envoi invalide.', 'تاريخ غير صالح.', 'Invalid send date.'));
  else if (c.envoi.getTime() < maintenant.getTime() - 5 * 60e3) e.push(L('La date d\'envoi est passée.', 'التاريخ مضى.', 'The send date is in the past.'));
  if (!(c.heureDebut >= 0 && c.heureFin <= 23 && c.heureDebut < c.heureFin)) e.push(L('Plage horaire invalide (début avant fin, de 0 à 23 h).', 'النطاق الزمني غير صالح.', 'Invalid time window (start before end, 0 to 23).'));
  if (c.relance1 < 0 || c.relance2 < 0) e.push(L('Les relances ne peuvent pas être négatives.', 'لا يمكن أن يكون سالبا.', 'Reminders cannot be negative.'));
  if (c.relance1 > 0 && c.relance2 > 0 && c.relance2 <= c.relance1) e.push(L('La 2e relance doit venir après la 1re.', 'التذكير الثاني بعد الأول.', 'The 2nd reminder must come after the 1st.'));
  if (c.relance1 === 0 && c.relance2 > 0) e.push(L('Pas de 2e relance sans 1re relance.', 'لا تذكير ثان دون أول.', 'No 2nd reminder without a 1st one.'));
  return e;
}

/** Fige l'utilisateur courant dans la requête d'une vue « Mes … » : le portail l'exécute avec son propre compte CRM. */
export function figerFetch(fetchxml, userId) {
  const u = String(userId || '').replace(/[{}]/g, '').toLowerCase();
  return String(fetchxml || '').replace(/operator=(["'])(eq|ne)-userid\1/g, (m, q, op) => `operator="${op}" value="${u}"`);
}

/** Table de la vue (contact ou account). */
export function tableDeLaVue(fetchxml) {
  const m = /<entity\s+name=(["'])(\w+)\1/.exec(String(fetchxml || ''));
  return m ? m[2] : null;
}

/**
 * Requête qui compte les contacts ciblés par une vue (aperçu avant de planifier), comme le portail : contacts actifs ;
 * pour une vue de comptes, les contacts principaux (actifs, distincts) des comptes actifs.
 */
export function requeteComptage(fetchxml) {
  const comptes = tableDeLaVue(fetchxml) === 'account';
  return String(fetchxml || '')
    .replace(/<attribute\b[^>]*\/>/g, '').replace(/<all-attributes\s*\/>/g, '').replace(/<order\b[^>]*\/>/g, '')
    .replace(/<fetch\b([^>]*)>/, (m, a) => '<fetch' + a.replace(/\s(aggregate|count|top|page|distinct)=(["'])[^"']*\2/g, '') + ' aggregate="true">')
    .replace(/(<entity\b[^>]*>)/, comptes ? '$1<attribute name="primarycontactid" alias="n" aggregate="countcolumn" distinct="true"/>'
      : '$1<attribute name="contactid" alias="n" aggregate="countcolumn" distinct="true"/>')
    .replace(/<\/entity>(?![\s\S]*<\/entity>)/, '<filter><condition attribute="statecode" operator="eq" value="0"/></filter>'
      + (comptes ? '<link-entity name="contact" from="contactid" to="primarycontactid" link-type="inner"><filter><condition attribute="statecode" operator="eq" value="0"/></filter></link-entity>' : '')
      + '</entity>');
}

/** Lien permanent d'une enquête (QR code) : route /survey/q/{code} du portail. */
export function lienPermanent(urlPortail, code) {
  return String(urlPortail).replace(/\/+$/, '') + '/survey/q/' + encodeURIComponent(code);
}
