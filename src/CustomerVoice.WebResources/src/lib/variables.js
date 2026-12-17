// Variables CRM dans une définition SurveyJS publiée : mêmes noms que VariableTemplate (C#).
// Les valeurs sont insérées telles quelles dans les textes, et encodées en HTML dans les propriétés HTML
// (completedHtml, completedHtmlOnCondition, html…) : un titre d'incident ne peut pas injecter de balise.

export const NOMS = ['contact.prenom', 'contact.nom', 'compte.nom', 'incident.numero', 'incident.titre', 'agence', 'date.intervention', 'enquete.nom'];

export function encoderHtml(s) {
  return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');
}

const MARQUEUR = /\{([a-z]+(?:\.[a-z]+)?)\}/g;

export function remplacer(texte, valeurs, html) {
  return texte.replace(MARQUEUR, (m, nom) => {
    if (!NOMS.includes(nom)) return m; // {sat} appartient à SurveyJS
    const v = valeurs && valeurs[nom] != null ? String(valeurs[nom]) : '';
    return html ? encoderHtml(v) : v;
  });
}

/** Copie de la définition avec les variables remplacées. */
export function appliquerVariables(def, valeurs) {
  const marche = (x, html) => {
    if (typeof x === 'string') return remplacer(x, valeurs, html);
    if (Array.isArray(x)) return x.map(v => marche(v, html));
    if (x && typeof x === 'object') {
      const o = {};
      for (const [k, v] of Object.entries(x)) {
        // Les expressions (visibleIf, expression…) ne sont jamais modifiées.
        if (k === 'visibleIf' || k === 'expression' || k === 'enableIf' || k === 'requiredIf') { o[k] = v; continue; }
        o[k] = marche(v, html || /html/i.test(k));
      }
      return o;
    }
    return x;
  };
  return marche(def, false);
}

/** Variables d'un contact et, le cas échéant, d'un incident (pour le questionnaire agent). */
export function variablesDepuis({ contact, incident, agence, enqueteNom, compte }) {
  const v = {};
  if (contact) { v['contact.prenom'] = contact.firstname || ''; v['contact.nom'] = contact.lastname || ''; }
  if (compte && compte.name) v['compte.nom'] = compte.name;
  if (incident) {
    v['incident.numero'] = incident.ticketnumber || '';
    v['incident.titre'] = incident.title || '';
    if (incident.modifiedon) {
      const d = new Date(incident.modifiedon);
      v['date.intervention'] = String(d.getUTCDate()).padStart(2, '0') + '/' + String(d.getUTCMonth() + 1).padStart(2, '0') + '/' + d.getUTCFullYear();
    }
  }
  if (agence) v.agence = agence;
  if (enqueteNom) v['enquete.nom'] = enqueteNom;
  return v;
}
