// Interface fr / ar / en. L'arabe s'affiche de droite à gauche.

let langue = 'fr';

/** Langue de l'interface : paramètre ?lang=, sinon langue de l'utilisateur CRM (1036 fr, 1025 ar, 1033 en), sinon fr. */
export function detecterLangue(win = globalThis.window) {
  try {
    const p = new URLSearchParams(win.location.search).get('lang');
    if (p && ['fr', 'ar', 'en'].includes(p)) return p;
  } catch (e) { /* pas d'URL */ }
  const ids = { 1036: 'fr', 1025: 'ar', 1033: 'en' };
  for (const get of [
    () => win.parent.Xrm.Utility.getGlobalContext().userSettings.languageId,
    () => win.Xrm.Utility.getGlobalContext().userSettings.languageId,
    () => win.GetGlobalContext().userSettings.languageId,
  ]) {
    try { const id = get(); if (ids[id]) return ids[id]; } catch (e) { /* contexte absent */ }
  }
  return 'fr';
}

export function setLangue(l, doc = globalThis.document) {
  langue = ['fr', 'ar', 'en'].includes(l) ? l : 'fr';
  if (doc && doc.documentElement) {
    doc.documentElement.lang = langue;
    doc.documentElement.dir = langue === 'ar' ? 'rtl' : 'ltr';
  }
}

export function getLangue() { return langue; }

/** Texte dans la langue de l'interface. */
export function L(fr, ar, en) { return langue === 'ar' ? (ar || fr) : langue === 'en' ? (en || fr) : fr; }

/** Libellé localisé d'un objet {fr, ar, en} ou d'un enregistrement (préfixe de colonne). */
export function lib(obj, prefixe) {
  if (!obj) return '';
  const g = k => prefixe ? obj[prefixe + '_' + k] : obj[k];
  return g(langue) || g('fr') || '';
}

export function dateCourte(d) {
  if (!d) return '';
  const x = d instanceof Date ? d : new Date(d);
  if (isNaN(x)) return '';
  return x.toLocaleDateString(langue === 'ar' ? 'ar-TN' : langue === 'en' ? 'en-GB' : 'fr-FR');
}

export function dateHeure(d) {
  if (!d) return '';
  const x = d instanceof Date ? d : new Date(d);
  if (isNaN(x)) return '';
  return x.toLocaleString(langue === 'ar' ? 'ar-TN' : langue === 'en' ? 'en-GB' : 'fr-FR', { dateStyle: 'short', timeStyle: 'short' });
}
