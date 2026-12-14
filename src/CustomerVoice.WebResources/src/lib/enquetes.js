// Lecture et écriture des enquêtes, questions et options (tables inet_).
import { L } from './i18n.js';
import { ref, lookupId } from './api.js';
import { parseLignes, serializeLignes, parseCondition, serializeCondition, parseLangues } from './model.js';

export const STATUT = { Brouillon: 1, Publiee: 2, Archivee: 3 };

const COLS_ENQUETE = ['inet_enqueteid', 'inet_name', 'inet_description', 'inet_langues', 'inet_statut', '_inet_versionpubliee_value',
  'inet_logo', 'inet_couleur', 'inet_messagefin_fr', 'inet_messagefin_ar', 'inet_messagefin_en', 'inet_code',
  'inet_validiteliensjours', 'inet_delaisollicitationjours', 'inet_modeleemail', 'inet_logique', 'inet_estmodele',
  'inet_categorie', '_inet_enquetesuivi_value', 'modifiedon'];

const COLS_QUESTION = ['inet_questionid', 'inet_cle', 'inet_page', 'inet_ordre', 'inet_libelle_fr', 'inet_libelle_ar', 'inet_libelle_en',
  'inet_type', 'inet_obligatoire', 'inet_conditionaffichage', 'inet_indicateur', 'inet_lignes', 'inet_bibliotheque'];

export async function listerEnquetes(api) {
  return api.list('inet_enquete', '$select=' + COLS_ENQUETE.join(',') + '&$filter=statecode eq 0&$orderby=modifiedon desc');
}

export async function chargerEnquete(api, id) {
  return api.get('inet_enquete', id, COLS_ENQUETE);
}

/** Questions de l'enquête, triées, avec leurs options ; format de travail de l'éditeur. */
export async function chargerQuestions(api, enqueteId) {
  const rows = await api.list('inet_question', '$select=' + COLS_QUESTION.join(',')
    + '&$filter=_inet_enquete_value eq ' + enqueteId + ' and statecode eq 0&$orderby=inet_page asc,inet_ordre asc');
  const ids = rows.map(r => r.inet_questionid);
  const options = ids.length ? await chargerOptions(api, ids) : [];
  return rows.map(r => versQuestion(r, options.filter(o => o.questionId === r.inet_questionid)));
}

async function chargerOptions(api, questionIds) {
  const out = [];
  // Par paquets : l'URL reste courte.
  for (let i = 0; i < questionIds.length; i += 25) {
    const f = questionIds.slice(i, i + 25).map(id => '_inet_question_value eq ' + id).join(' or ');
    const rows = await api.list('inet_optionreponse', '$select=inet_optionreponseid,inet_valeur,inet_libelle_fr,inet_libelle_ar,inet_libelle_en,inet_ordre,_inet_question_value'
      + '&$filter=statecode eq 0 and (' + f + ')&$orderby=inet_ordre asc');
    out.push(...rows.map(o => ({
      id: o.inet_optionreponseid, questionId: lookupId(o, 'inet_question'), valeur: o.inet_valeur || '',
      fr: o.inet_libelle_fr || '', ar: o.inet_libelle_ar || '', en: o.inet_libelle_en || '', ordre: o.inet_ordre || 0,
    })));
  }
  return out;
}

export function versQuestion(r, options) {
  return {
    id: r.inet_questionid, cle: r.inet_cle || '', page: r.inet_page || 1, ordre: r.inet_ordre || 0,
    libelle: { fr: r.inet_libelle_fr || '', ar: r.inet_libelle_ar || '', en: r.inet_libelle_en || '' },
    type: r.inet_type || 1, obligatoire: !!r.inet_obligatoire, indicateur: r.inet_indicateur || 1,
    condition: parseCondition(r.inet_conditionaffichage), lignes: parseLignes(r.inet_lignes),
    bibliotheque: !!r.inet_bibliotheque,
    options: (options || []).sort((a, b) => a.ordre - b.ordre).map(o => ({ id: o.id, valeur: o.valeur, fr: o.fr, ar: o.ar, en: o.en })),
  };
}

function colonnesQuestion(q) {
  return {
    inet_name: q.cle, inet_cle: q.cle, inet_page: Number(q.page), inet_ordre: Number(q.ordre),
    inet_libelle_fr: q.libelle.fr || '', inet_libelle_ar: q.libelle.ar || '', inet_libelle_en: q.libelle.en || '',
    inet_type: Number(q.type), inet_obligatoire: !!q.obligatoire, inet_indicateur: Number(q.indicateur || 1),
    inet_conditionaffichage: serializeCondition(q.condition), inet_lignes: q.lignes && q.lignes.length ? serializeLignes(q.lignes) : null,
    inet_bibliotheque: !!q.bibliotheque,
  };
}

/** Crée ou met à jour la question et synchronise ses options (création, mise à jour, suppression). */
export async function enregistrerQuestion(api, enqueteId, q, anciennes = []) {
  const cols = colonnesQuestion(q);
  let id = q.id;
  if (id) await api.update('inet_question', id, cols);
  else id = await api.create('inet_question', { ...cols, inet_enquete: ref('inet_enquete', enqueteId) });
  const gardees = new Set();
  for (let i = 0; i < (q.options || []).length; i++) {
    const o = q.options[i];
    const oc = { inet_name: o.valeur, inet_valeur: o.valeur, inet_libelle_fr: o.fr || '', inet_libelle_ar: o.ar || '', inet_libelle_en: o.en || '', inet_ordre: i + 1 };
    if (o.id) { await api.update('inet_optionreponse', o.id, oc); gardees.add(o.id); }
    else await api.create('inet_optionreponse', { ...oc, inet_question: ref('inet_question', id) });
  }
  for (const o of anciennes) if (o.id && !gardees.has(o.id)) await api.remove('inet_optionreponse', o.id);
  return id;
}

export async function supprimerQuestion(api, q) {
  for (const o of q.options || []) if (o.id) await api.remove('inet_optionreponse', o.id);
  await api.remove('inet_question', q.id);
}

/** Copie d'une enquête (questions, options, logique, réglages), en brouillon. Les règles sont copiées aussi. */
export async function dupliquer(api, sourceId, nom) {
  const e = await chargerEnquete(api, sourceId);
  const copie = {
    inet_name: nom, inet_description: e.inet_description, inet_langues: e.inet_langues, inet_statut: STATUT.Brouillon,
    inet_logo: e.inet_logo, inet_couleur: e.inet_couleur, inet_messagefin_fr: e.inet_messagefin_fr, inet_messagefin_ar: e.inet_messagefin_ar,
    inet_messagefin_en: e.inet_messagefin_en, inet_validiteliensjours: e.inet_validiteliensjours,
    inet_delaisollicitationjours: e.inet_delaisollicitationjours, inet_modeleemail: e.inet_modeleemail, inet_logique: e.inet_logique,
    inet_estmodele: false, inet_categorie: e.inet_categorie,
  };
  const id = await api.create('inet_enquete', copie);
  for (const q of await chargerQuestions(api, sourceId)) {
    await enregistrerQuestion(api, id, { ...q, id: null, options: q.options.map(o => ({ ...o, id: null })) });
  }
  const regles = await api.list('inet_regle', '$select=inet_name,inet_conditions,inet_typeaction,inet_titremodele,inet_priorite,inet_active,inet_delaiheures,inet_attribution,inet_escaladeheures'
    + '&$filter=_inet_enquete_value eq ' + sourceId);
  for (const r of regles) {
    const c = { ...r, inet_enquete: ref('inet_enquete', id) };
    for (const k of Object.keys(c)) if (k.startsWith('@') || k.includes('@OData') || k === 'inet_regleid') delete c[k];
    await api.create('inet_regle', c);
  }
  return id;
}

/**
 * Publication : Custom API inet_PublierEnquete quand elle existe (online), sinon déclencheur de colonne (on-prem 9.0).
 * Dans les deux cas le plugin compile, contrôle et crée la version, ou renvoie la liste des erreurs.
 */
export async function publier(api, enqueteId) {
  try {
    return await api.action('inet_PublierEnquete', { EnqueteId: enqueteId });
  } catch (e) {
    if (e.status !== 404 && !/inet_PublierEnquete|Resource not found|not found for the segment/i.test(e.message || '')) throw e;
  }
  await api.update('inet_enquete', enqueteId, { inet_demandepublication: true });
  return null;
}

/** Erreurs de publication : le plugin les renvoie dans un seul message, une par ligne. */
export function erreursPublication(message) {
  return String(message || '').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
}

export async function versions(api, enqueteId) {
  return api.list('inet_enqueteversion', '$select=inet_enqueteversionid,inet_numero,inet_publieele,inet_definition'
    + '&$filter=_inet_enquete_value eq ' + enqueteId + '&$orderby=inet_numero desc');
}

export async function definitionPubliee(api, enquete) {
  const v = lookupId(enquete, 'inet_versionpubliee');
  if (!v) return null;
  const r = await api.get('inet_enqueteversion', v, ['inet_enqueteversionid', 'inet_definition', 'inet_numero']);
  return r;
}

export { parseLangues };

/** Puces de filtre du catalogue : Toutes / Publiées / Brouillons / Archivées, avec leur nombre. */
export function filtresStatut(enquetes) {
  const defs = [
    ['toutes', () => true, L('Toutes', 'الكل', 'All')],
    ['publiees', e => e.inet_statut === STATUT.Publiee, L('Publiées', 'منشورة', 'Published')],
    ['brouillons', e => e.inet_statut === STATUT.Brouillon, L('Brouillons', 'مسودات', 'Drafts')],
    ['archivees', e => e.inet_statut === STATUT.Archivee, L('Archivées', 'مؤرشفة', 'Archived')],
  ];
  return defs.map(([cle, garder, titre]) => ({ cle, garder, titre, nombre: enquetes.filter(garder).length }));
}
