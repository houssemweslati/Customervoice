// Thème : palettes, contraste (WCAG), couleurs dérivées, et logo stocké dans le CRM (note « inet_logo » avec pièce jointe,
// sur l'enquête ou sur la configuration). Le portail lit les mêmes notes ; il ne sert que du PNG, JPEG ou GIF réel.
import { ref } from './api.js';

export const COULEUR_DEFAUT = '#0b57d0';
export const SUJET_LOGO = 'inet_logo';
export const TAILLE_MAX_LOGO = 512 * 1024;

/** Palettes proposées : toutes lisibles avec un texte blanc (contraste ≥ 4,5). */
export const PALETTES = [
  { id: 'bleu', couleur: '#0b57d0', nom: { fr: 'Bleu', ar: 'أزرق', en: 'Blue' } },
  { id: 'sarcelle', couleur: '#006a6a', nom: { fr: 'Sarcelle', ar: 'أزرق مخضر', en: 'Teal' } },
  { id: 'vert', couleur: '#146c2e', nom: { fr: 'Vert', ar: 'أخضر', en: 'Green' } },
  { id: 'violet', couleur: '#6750a4', nom: { fr: 'Violet', ar: 'بنفسجي', en: 'Purple' } },
  { id: 'bordeaux', couleur: '#9c2b45', nom: { fr: 'Bordeaux', ar: 'عنابي', en: 'Burgundy' } },
  { id: 'rouge', couleur: '#b3261e', nom: { fr: 'Rouge', ar: 'أحمر', en: 'Red' } },
  { id: 'orange', couleur: '#8c4a00', nom: { fr: 'Ambre', ar: 'كهرماني', en: 'Amber' } },
  { id: 'ardoise', couleur: '#455a64', nom: { fr: 'Ardoise', ar: 'رمادي', en: 'Slate' } },
];

export function couleurValide(c) { return typeof c === 'string' && /^#[0-9a-f]{6}$/i.test(c); }

function rgb(hex) { return [1, 3, 5].map(i => parseInt(hex.substr(i, 2), 16)); }
function hexa(c) { return '#' + c.map(x => Math.round(Math.max(0, Math.min(255, x))).toString(16).padStart(2, '0')).join(''); }
function luminance(hex) {
  const [r, g, b] = rgb(hex).map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** Rapport de contraste WCAG entre deux couleurs (1 à 21). */
export function contraste(a, b) {
  const [l1, l2] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (l1 + 0.05) / (l2 + 0.05);
}

/** Texte blanc lisible sur cette couleur (boutons) : contraste AA ≥ 4,5. */
export function lisibleSurBlanc(c) { return couleurValide(c) && contraste(c, '#ffffff') >= 4.5; }

/** Couleur de l'enquête, à défaut celle de l'organisation, à défaut le bleu de la solution. */
export function couleurEffective(enquete, organisation) {
  if (couleurValide(enquete)) return enquete;
  if (couleurValide(organisation)) return organisation;
  return COULEUR_DEFAUT;
}

function melange(hex, vers, t) { const a = rgb(hex), b = rgb(vers); return hexa(a.map((x, i) => x + (b[i] - x) * t)); }

/** Variables CSS des pages (voir ui.js) dérivées de la couleur principale. */
export function variablesTheme(c) {
  const p = couleurValide(c) ? c.toLowerCase() : COULEUR_DEFAUT;
  return {
    '--c': p,
    '--c2': melange(p, '#000000', 0.2),
    '--c-cont': melange(p, '#ffffff', 0.85),
    '--sur-c-cont': melange(p, '#000000', 0.7),
    '--sec-cont': melange(p, '#ffffff', 0.78),
    '--sur-sec-cont': melange(p, '#000000', 0.75),
  };
}

/** Applique la couleur aux pages (variables CSS sur <html>). */
export function appliquerTheme(c, racine = globalThis.document && document.documentElement) {
  if (!racine) return;
  for (const [k, v] of Object.entries(variablesTheme(c))) racine.style.setProperty(k, v);
}

/** Type réel d'une image d'après ses premiers octets ; null pour tout le reste (SVG compris, qui peut contenir du script). */
export function typeImage(o) {
  if (!o || o.length < 4) return null;
  if (o[0] === 0x89 && o[1] === 0x50 && o[2] === 0x4e && o[3] === 0x47) return 'image/png';
  if (o[0] === 0xff && o[1] === 0xd8 && o[2] === 0xff) return 'image/jpeg';
  if (o[0] === 0x47 && o[1] === 0x49 && o[2] === 0x46 && o[3] === 0x38) return 'image/gif';
  return null;
}

/** Vérifie un logo avant envoi ; renvoie son type MIME ou lève une erreur lisible. */
export function verifierLogo(octets) {
  const mime = typeImage(octets);
  if (!mime) throw new Error('Le logo doit être une image PNG, JPEG ou GIF.');
  if (octets.length > TAILLE_MAX_LOGO) throw new Error('Le logo ne doit pas dépasser 512 Ko.');
  return mime;
}

export function base64(octets) {
  let s = '';
  for (let i = 0; i < octets.length; i += 0x8000) s += String.fromCharCode.apply(null, octets.subarray(i, i + 0x8000));
  return btoa(s);
}

function idPropre(id) { return String(id).replace(/[{}]/g, ''); }

async function notesLogo(api, id, select) {
  return api.list('annotation', '$select=' + select + '&$filter=_objectid_value eq ' + idPropre(id)
    + " and subject eq '" + SUJET_LOGO + "' and isdocument eq true&$orderby=modifiedon desc");
}

/** Logo d'une enquête ou de la configuration : { annotationid, mimetype, filename, url (data:) } ou null. */
export async function lireLogo(api, entite, id) {
  const n = (await notesLogo(api, id, 'annotationid,mimetype,documentbody,filename,modifiedon'))[0];
  if (!n || !n.documentbody) return null;
  return { annotationid: n.annotationid, mimetype: n.mimetype, filename: n.filename, url: 'data:' + n.mimetype + ';base64,' + n.documentbody };
}

/** Remplace le logo (une seule note « inet_logo » par enregistrement). */
export async function enregistrerLogo(api, entite, id, { nom, octets }) {
  const mime = verifierLogo(octets);
  const corps = { mimetype: mime, filename: String(nom || 'logo').slice(0, 200), documentbody: base64(octets) };
  const [premiere, ...autres] = await notesLogo(api, id, 'annotationid');
  if (premiere) await api.update('annotation', premiere.annotationid, corps);
  else await api.create('annotation', { subject: SUJET_LOGO, isdocument: true, objectid: ref(entite, idPropre(id)), ...corps });
  for (const n of autres) await api.remove('annotation', n.annotationid);
}

export async function supprimerLogo(api, entite, id) {
  for (const n of await notesLogo(api, id, 'annotationid')) await api.remove('annotation', n.annotationid);
}

/** Lit un fichier choisi par l'utilisateur. */
export async function lireFichier(fichier) { return new Uint8Array(await fichier.arrayBuffer()); }

let themeOrg = null;

/** Thème de l'organisation (configuration active) : { id, couleur, logo (data:) } ; lu une fois par page. */
export function lireThemeOrganisation(api) {
  if (!themeOrg) {
    themeOrg = (async () => {
      const c = (await api.list('inet_configuration', '$select=inet_configurationid,inet_couleur&$filter=statecode eq 0&$top=1'))[0];
      if (!c) return { id: null, couleur: null, logo: null };
      const l = await lireLogo(api, 'inet_configuration', c.inet_configurationid).catch(() => null);
      return { id: c.inet_configurationid, couleur: couleurValide(c.inet_couleur) ? c.inet_couleur : null, logo: l ? l.url : null };
    })();
    themeOrg.catch(() => { themeOrg = null; });
  }
  return themeOrg;
}

export function oublierThemeOrganisation() { themeOrg = null; }

/** Couleurs SurveyJS (questionnaire agent, aperçu de l'éditeur) pour la couleur de l'enquête. */
export function variablesSurvey(c) {
  const v = variablesTheme(c);
  const [r, g, b] = rgb(v['--c']);
  return { '--sjs-primary-backcolor': v['--c'], '--sjs-primary-backcolor-dark': v['--c2'], '--sjs-primary-backcolor-light': `rgba(${r}, ${g}, ${b}, 0.1)` };
}
