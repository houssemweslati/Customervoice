// Explorateurs (réponses, invitations, fiche client, activité d'un agent) : requêtes FetchXML paginées, exécutées avec les
// droits de l'utilisateur (chacun ne voit que son périmètre), et calculs sans accès au CRM (testés).

const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const guid = s => { const g = String(s || '').replace(/[{}]/g, ''); if (!/^[0-9a-f-]{36}$/i.test(g)) throw new Error('Identifiant invalide'); return g; };
const entier = s => { const n = Number(s); if (!Number.isInteger(n)) throw new Error('Valeur invalide'); return n; };
const jour = d => esc(d.toISOString().substring(0, 10));
const cond = (attr, op, val) => '<condition attribute="' + attr + '" operator="' + op + '"' + (val === undefined ? '' : ' value="' + val + '"') + '/>';
const lienEntite = (nom, from, to, alias, attributs, filtres) =>
  '<link-entity name="' + nom + '" from="' + from + '" to="' + to + '" link-type="' + (filtres ? 'inner' : 'outer') + '" alias="' + alias + '">'
  + attributs.map(a => '<attribute name="' + a + '"/>').join('') + (filtres ? '<filter>' + filtres + '</filter>' : '') + '</link-entity>';

/** Conditions sur le contact lié : agence et nom (texte). */
function filtresContact(f) {
  return (f.agence ? cond('owningbusinessunit', 'eq', guid(f.agence)) : '')
    + (String(f.clientTexte || '').trim() ? cond('fullname', 'like', '%' + esc(String(f.clientTexte).trim()) + '%') : '');
}

function entete(opts, distinct) {
  const page = Math.max(1, Number.isInteger(+opts.page) ? +opts.page : 1);
  const taille = Math.min(250, Math.max(10, Number.isInteger(+opts.taille) ? +opts.taille : 50));
  return '<fetch' + (distinct ? ' distinct="true"' : '') + ' page="' + page + '" count="' + taille + '" returntotalrecordcount="true">';
}

function ordre(opts, permis) {
  const col = permis.includes(opts.tri) ? opts.tri : 'createdon';
  return '<order attribute="' + col + '" descending="' + (opts.croissant ? 'false' : 'true') + '"/>';
}

function periode(f) {
  return (f.du ? cond('createdon', 'on-or-after', jour(f.du)) : '') + (f.au ? cond('createdon', 'on-or-before', jour(f.au)) : '');
}

export const TRIS_REPONSES = ['createdon', 'inet_npsbrut', 'inet_csatnote', 'inet_ces', 'inet_canal'];
export const TRIS_INVITATIONS = ['createdon', 'inet_statut', 'inet_nbrelances', 'inet_ouvertle', 'inet_canal'];

/**
 * Réponses. f : {du, au: Date, statut (1|2), canal, agent, contact, enquete, campagne, agence: id, clientTexte,
 * nps: 'promoteur'|'passif'|'detracteur', csat: 'satisfait'|'insatisfait', ces: 'faible'|'eleve', avecRetour: bool}
 */
export function fetchReponses(f = {}, opts = {}) {
  let c = periode(f);
  if (f.statut) c += cond('inet_statut', 'eq', entier(f.statut));
  if (f.canal) c += cond('inet_canal', 'eq', entier(f.canal));
  if (f.agent) c += cond('inet_agent', 'eq', guid(f.agent));
  if (f.contact) c += cond('inet_contact', 'eq', guid(f.contact));
  if (f.compte) c += cond('inet_compte', 'eq', guid(f.compte));
  if (f.nps === 'promoteur') c += cond('inet_npsbrut', 'ge', 9);
  if (f.nps === 'passif') c += cond('inet_npsbrut', 'ge', 7) + cond('inet_npsbrut', 'le', 8);
  if (f.nps === 'detracteur') c += cond('inet_npsbrut', 'le', 6);
  if (f.csat === 'satisfait') c += cond('inet_csatcontribution', 'eq', 100);
  if (f.csat === 'insatisfait') c += cond('inet_csatcontribution', 'eq', 0);
  if (f.ces === 'faible') c += cond('inet_ces', 'le', 2);
  if (f.ces === 'eleve') c += cond('inet_ces', 'ge', 4);
  return entete(opts, !!f.avecRetour) + '<entity name="inet_reponse">'
    + ['inet_reponseid', 'createdon', 'inet_statut', 'inet_canal', 'inet_npsbrut', 'inet_csatnote', 'inet_ces', 'inet_contact', 'inet_compte', 'inet_agent', 'inet_invitation', 'inet_version']
      .map(a => '<attribute name="' + a + '"/>').join('')
    + ordre(opts, TRIS_REPONSES)
    + (c ? '<filter>' + c + '</filter>' : '')
    + lienEntite('inet_enqueteversion', 'inet_enqueteversionid', 'inet_version', 'v', ['inet_enquete'], f.enquete ? cond('inet_enquete', 'eq', guid(f.enquete)) : '')
    + lienEntite('inet_invitation', 'inet_invitationid', 'inet_invitation', 'i', ['inet_campagne'], f.campagne ? cond('inet_campagne', 'eq', guid(f.campagne)) : '')
    + lienEntite('contact', 'contactid', 'inet_contact', 'c', ['owningbusinessunit'], filtresContact(f))
    + (f.avecRetour ? '<link-entity name="inet_retour" from="inet_reponse" to="inet_reponseid" link-type="inner" alias="rt"/>' : '')
    + '</entity></fetch>';
}

function filtresInvitation(f) {
  let c = periode(f);
  if (f.statut) c += cond('inet_statut', 'eq', entier(f.statut));
  if (f.motif) c += cond('inet_motifignore', 'eq', entier(f.motif));
  if (f.canal) c += cond('inet_canal', 'eq', entier(f.canal));
  if (f.enquete) c += cond('inet_enquete', 'eq', guid(f.enquete));
  if (f.campagne) c += cond('inet_campagne', 'eq', guid(f.campagne));
  if (f.contact) c += cond('inet_contact', 'eq', guid(f.contact));
  if (f.compte) c += cond('inet_compte', 'eq', guid(f.compte));
  if (f.relances === '0') c += '<filter type="or">' + cond('inet_nbrelances', 'null') + cond('inet_nbrelances', 'eq', 0) + '</filter>';
  if (f.relances === '1') c += cond('inet_nbrelances', 'eq', 1);
  if (f.relances === '2+') c += cond('inet_nbrelances', 'ge', 2);
  return c;
}

/** Invitations. f : {du, au, statut, motif, canal, enquete, campagne, contact, agence, clientTexte, relances: '0'|'1'|'2+'} */
export function fetchInvitations(f = {}, opts = {}) {
  const c = filtresInvitation(f);
  return entete(opts, false) + '<entity name="inet_invitation">'
    + ['inet_invitationid', 'createdon', 'inet_statut', 'inet_canal', 'inet_enquete', 'inet_campagne', 'inet_contact', 'inet_compte', 'inet_motifignore',
      'inet_nbrelances', 'inet_derniererelance', 'inet_ouvertle', 'inet_expiration', 'inet_objetlie'].map(a => '<attribute name="' + a + '"/>').join('')
    + ordre(opts, TRIS_INVITATIONS)
    + (c ? '<filter>' + c + '</filter>' : '')
    + (filtresContact(f) ? lienEntite('contact', 'contactid', 'inet_contact', 'c', [], filtresContact(f)) : '')
    + '</entity></fetch>';
}

/** Nombre d'invitations par statut, avec les mêmes filtres sauf le statut (l'entonnoir les montre tous). */
export function fetchEntonnoir(f = {}) {
  const c = filtresInvitation({ ...f, statut: null });
  return '<fetch aggregate="true"><entity name="inet_invitation"><attribute name="inet_invitationid" alias="n" aggregate="count"/>'
    + '<attribute name="inet_statut" alias="s" groupby="true"/>'
    + (c ? '<filter>' + c + '</filter>' : '')
    + (filtresContact(f) ? lienEntite('contact', 'contactid', 'inet_contact', 'c', [], filtresContact(f)) : '')
    + '</entity></fetch>';
}

/** Statuts : Créée 1, Envoyée 2, Ouverte 3, Répondue 4, Expirée 5, Ignorée 6, Injoignable 7, Refus 8, Rebond 9. */
export function entonnoir(rows) {
  const nb = s => (rows || []).filter(r => Number(r.s) === s).reduce((t, r) => t + (Number(r.n) || 0), 0);
  const total = (rows || []).reduce((t, r) => t + (Number(r.n) || 0), 0);
  const creees = nb(1), ignorees = nb(6);
  const envoyees = total - creees - ignorees;
  const repondues = nb(4), ouvertes = nb(3) + repondues;
  const pct = (a, b) => b > 0 ? Math.round(100 * a / b) : null;
  return { total, creees, ignorees, envoyees, ouvertes, repondues, tauxOuverture: pct(ouvertes, envoyees), tauxReponse: pct(repondues, envoyees) };
}

export function categorieNps(note) {
  if (note == null || note === '') return null;
  const n = Number(note);
  return n >= 9 ? 'promoteur' : n >= 7 ? 'passif' : 'detracteur';
}

/** CSV pour Excel (français) : BOM UTF-8, « ; », CRLF ; une cellule commençant par = + - @ est neutralisée (sauf un nombre). */
export function csv(colonnes, lignes) {
  const cellule = v => {
    if (v == null) return '';
    if (typeof v === 'number') return String(v);
    let s = String(v);
    if (/^[=+\-@\t\r]/.test(s)) s = "'" + s;
    return /[";\r\n']/.test(s) ? '"' + s.replace(/"/g, '""') + '"' : s;
  };
  const ligne = vals => vals.map(cellule).join(';') + '\r\n';
  return '\uFEFF' + ligne(colonnes.map(c => c.titre)) + lignes.map(r => ligne(colonnes.map(c => c.val(r)))).join('');
}

/** Filtre OData de recherche d'un client (nom, e-mail, téléphones), ou null si le texte est vide. */
export function filtreRechercheContact(texte) {
  const t = String(texte || '').trim();
  if (!t) return null;
  const v = "'" + t.replace(/'/g, "''") + "'";
  return '(' + ['fullname', 'emailaddress1', 'telephone1', 'mobilephone'].map(a => 'contains(' + a + ',' + v + ')').join(' or ') + ')';
}

/** Filtre OData de recherche d'un compte (nom, téléphone, e-mail, numéro), ou null si le texte est vide. */
export function filtreRechercheCompte(texte) {
  const t = String(texte || '').trim();
  if (!t) return null;
  const v = "'" + t.replace(/'/g, "''") + "'";
  return '(' + ['name', 'telephone1', 'emailaddress1', 'accountnumber'].map(a => 'contains(' + a + ',' + v + ')').join(' or ') + ')';
}

/** Chronologie d'un client, du plus récent au plus ancien. */
export function chronologie({ invitations = [], reponses = [], retours = [] }) {
  return [
    ...invitations.map(x => ({ type: 'invitation', id: x.inet_invitationid, date: x.createdon, ligne: x })),
    ...reponses.map(x => ({ type: 'reponse', id: x.inet_reponseid, date: x.createdon, ligne: x })),
    ...retours.map(x => ({ type: 'retour', id: x.inet_retourid, date: x.createdon, ligne: x })),
  ].sort((a, b) => new Date(b.date) - new Date(a.date));
}

/** Réponse de la Web API à une requête FetchXML paginée. */
export function lirePage(r) {
  const total = r && r['@Microsoft.Dynamics.CRM.totalrecordcount'];
  return { lignes: (r && r.value) || [], total: total >= 0 ? total : null, plus: !!(r && r['@Microsoft.Dynamics.CRM.morerecords']) };
}

/** Réponses brutes ({cle: valeur}, JSON ou objet) → [{cle, question, reponse}] dans l'ordre des questions. */
export function reponsesLisibles(donnees, questions = [], langue = 'fr') {
  let d = donnees;
  if (typeof d === 'string') { try { d = JSON.parse(d); } catch (e) { return []; } }
  if (!d || typeof d !== 'object') return [];
  const texte = o => (o && (o[langue] || o.fr || o.en || o.ar)) || '';
  const parCle = new Map(questions.map(q => [q.cle, q]));
  const lire = (q, v) => {
    const opt = x => { const o = q && (q.options || []).find(p => String(p.valeur) === String(x)); return o ? texte(o) || String(x) : String(x); };
    if (v == null) return '';
    if (typeof v === 'boolean') return v ? { fr: 'Oui', ar: 'نعم', en: 'Yes' }[langue] || 'Oui' : { fr: 'Non', ar: 'لا', en: 'No' }[langue] || 'Non';
    if (Array.isArray(v)) return v.map(opt).join(', ');
    if (typeof v === 'object') return Object.entries(v).map(([k, x]) => k + ' : ' + (typeof x === 'object' ? JSON.stringify(x) : opt(x))).join('\n');
    return opt(v);
  };
  const ordre = [...questions.map(q => q.cle).filter(c => c in d), ...Object.keys(d).filter(c => !parCle.has(c))];
  return ordre.map(c => ({ cle: c, question: texte(parCle.get(c) && parCle.get(c).libelle) || c, reponse: lire(parCle.get(c), d[c]) }));
}
