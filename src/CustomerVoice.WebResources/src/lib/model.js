// Modèle des enquêtes côté navigateur : types, indicateurs, conditions, logique et règles.
// Les formats JSON sont ceux du domaine C# (RuleJson, LogicJson, LignesJson) : le plugin de publication reste l'arbitre.
import { L, lib } from './i18n.js';

export const LANGUES = ['fr', 'ar', 'en'];
export const NOMS_LANGUES = { fr: 'français', ar: 'arabe', en: 'anglais' };

/** Valeurs CRM de inet_question.inet_type (index de QuestionType + 1). */
export const TYPES = [
  { v: 1, code: 'ChoixUnique', fr: 'Choix unique', ar: 'اختيار واحد', en: 'Single choice', options: true },
  { v: 2, code: 'ChoixMultiple', fr: 'Choix multiple', ar: 'اختيار متعدد', en: 'Multiple choice', options: true },
  { v: 3, code: 'Etoiles', fr: 'Étoiles (1 à 5)', ar: 'نجوم (1 إلى 5)', en: 'Stars (1 to 5)' },
  { v: 4, code: 'Nps', fr: 'NPS (0 à 10)', ar: 'NPS (0 إلى 10)', en: 'NPS (0 to 10)' },
  { v: 5, code: 'OuiNon', fr: 'Oui / Non', ar: 'نعم / لا', en: 'Yes / No' },
  { v: 6, code: 'TexteCourt', fr: 'Texte court', ar: 'نص قصير', en: 'Short text' },
  { v: 7, code: 'TexteLong', fr: 'Texte long', ar: 'نص طويل', en: 'Long text' },
  { v: 8, code: 'Date', fr: 'Date', ar: 'تاريخ', en: 'Date' },
  { v: 9, code: 'Matrice', fr: 'Matrice', ar: 'مصفوفة', en: 'Matrix', options: true, lignes: true },
  { v: 10, code: 'Classement', fr: 'Classement', ar: 'ترتيب', en: 'Ranking', options: true },
  { v: 11, code: 'Emoticones', fr: 'Émoticônes (1 à 5)', ar: 'وجوه تعبيرية (1 إلى 5)', en: 'Emoticons (1 to 5)' },
  { v: 12, code: 'Liste', fr: 'Liste déroulante', ar: 'قائمة منسدلة', en: 'Dropdown', options: true },
  { v: 13, code: 'Fichier', fr: 'Fichier joint', ar: 'ملف مرفق', en: 'File upload' },
];
export const type = v => TYPES.find(t => t.v === Number(v)) || TYPES[0];

/** Valeurs CRM de inet_question.inet_indicateur. */
export const INDICATEURS = [
  { v: 1, code: 'Aucun', fr: 'Aucun', ar: 'لا شيء', en: 'None' },
  { v: 2, code: 'Nps', fr: 'NPS', ar: 'NPS', en: 'NPS' },
  { v: 3, code: 'Csat', fr: 'CSAT', ar: 'CSAT', en: 'CSAT' },
  { v: 4, code: 'Ces', fr: 'CES', ar: 'CES', en: 'CES' },
];

/** Indicateurs permis pour un type de question (mêmes règles que PublicationValidator). */
export function indicateursPermis(typeV) {
  const t = Number(typeV);
  if (t === 4) return [1, 2];
  if (t === 3 || t === 11) return [1, 3, 4];
  return [1];
}

export const OPERATEURS = [
  { op: 'egal', fr: '=', ar: '=', en: '=' },
  { op: 'different', fr: '≠', ar: '≠', en: '≠' },
  { op: 'inferieur', fr: '<', ar: '<', en: '<' },
  { op: 'inferieurOuEgal', fr: '≤', ar: '≤', en: '≤' },
  { op: 'superieur', fr: '>', ar: '>', en: '>' },
  { op: 'superieurOuEgal', fr: '≥', ar: '≥', en: '≥' },
  { op: 'contient', fr: 'contient', ar: 'يحتوي', en: 'contains' },
];

export const CLE_VALIDE = /^[a-z][a-z0-9_]{0,49}$/;

/** Clé unique dérivée d'un libellé : « Délai d'intervention » → delai_d_intervention. */
export function cleDepuis(libelle, existantes = []) {
  let base = String(libelle || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
    .replace(/[^a-z0-9]+/g, '_').replace(/^_+|_+$/g, '').substring(0, 40);
  if (!/^[a-z]/.test(base)) base = 'q' + (base ? '_' + base : '');
  let cle = base, n = 2;
  while (existantes.includes(cle)) cle = base + '_' + n++;
  return cle;
}

/** Lignes de matrice : format CRM inet_lignes [{"valeur","fr","ar","en"}]. */
export function parseLignes(json) {
  if (!json) return [];
  try { const a = JSON.parse(json); return Array.isArray(a) ? a.map(x => ({ valeur: x.valeur || '', fr: x.fr || '', ar: x.ar || '', en: x.en || '' })) : []; }
  catch (e) { return []; }
}
export function serializeLignes(lignes) {
  return JSON.stringify((lignes || []).map(l => ({ valeur: l.valeur, fr: l.fr || '', ar: l.ar || '', en: l.en || '' })));
}

/** Condition {champ, op, valeur} (RuleJson.SerializeCondition) ou null. */
export function parseCondition(json) {
  if (!json) return null;
  try { const c = JSON.parse(json); return c && c.champ ? { champ: c.champ, op: c.op || 'egal', valeur: c.valeur == null ? '' : String(c.valeur) } : null; }
  catch (e) { return null; }
}
export function serializeCondition(c) {
  return c && c.champ ? JSON.stringify({ champ: c.champ, op: c.op, valeur: String(c.valeur ?? '') }) : null;
}

/** Règle : {"logique":"et"|"ou","conditions":[…]}. */
export function parseRegle(json) {
  try {
    const r = JSON.parse(json || '{}');
    return { logique: r.logique === 'ou' ? 'ou' : 'et', conditions: (r.conditions || []).map(c => ({ champ: c.champ, op: c.op, valeur: String(c.valeur ?? '') })) };
  } catch (e) { return { logique: 'et', conditions: [] }; }
}
export function serializeRegle(r) {
  return JSON.stringify({ logique: r.logique === 'ou' ? 'ou' : 'et', conditions: r.conditions.map(c => ({ champ: c.champ, op: c.op, valeur: String(c.valeur ?? '') })) });
}

/** Logique (inet_logique) : pages conditionnelles, disqualifications, fins conditionnelles. */
export function parseLogique(json) {
  const vide = { pages: [], disqualifications: [], fins: [] };
  if (!json) return vide;
  try {
    const d = JSON.parse(json);
    const txt = t => ({ fr: (t && t.fr) || '', ar: (t && t.ar) || '', en: (t && t.en) || '' });
    const cond = c => c && c.champ ? { champ: c.champ, op: c.op || 'egal', valeur: String(c.valeur ?? '') } : null;
    return {
      pages: (d.pages || []).map(p => ({ numero: Number(p.numero), titre: txt(p.titre), condition: cond(p.condition) })),
      disqualifications: (d.disqualifications || []).map(m => ({ condition: cond(m.condition), message: txt(m.message) })),
      fins: (d.fins || []).map(m => ({ condition: cond(m.condition), message: txt(m.message) })),
    };
  } catch (e) { return vide; }
}
export function serializeLogique(l) {
  const txt = t => ({ fr: t.fr || '', ar: t.ar || '', en: t.en || '' });
  const vide = t => !t || (!t.fr && !t.ar && !t.en);
  return JSON.stringify({
    pages: l.pages.map(p => {
      const o = { numero: Number(p.numero) };
      if (!vide(p.titre)) o.titre = txt(p.titre);
      if (p.condition && p.condition.champ) o.condition = p.condition;
      return o;
    }),
    disqualifications: l.disqualifications.map(m => ({ condition: m.condition, message: txt(m.message) })),
    fins: l.fins.map(m => ({ condition: m.condition, message: txt(m.message) })),
  });
}

/**
 * Champs utilisables dans une condition. questions : [{cle, page, ordre, libelle, type, lignes}].
 * avant : {page, ordre} → seulement les questions qui précèdent ; pagesAvant : n° de page → questions des pages précédentes.
 * regle : ajoute canal et scores.
 */
export function champs(questions, { avant = null, pagesAvant = null, regle = false } = {}) {
  const out = [];
  const tri = [...questions].sort((a, b) => a.page - b.page || a.ordre - b.ordre);
  for (const q of tri) {
    if (avant && (q.page > avant.page || (q.page === avant.page && q.ordre >= avant.ordre))) continue;
    if (pagesAvant != null && q.page >= pagesAvant) continue;
    if (Number(q.type) === 13) continue; // fichier : rien à comparer
    const texte = q.libelle && typeof q.libelle === 'object' ? (lib(q.libelle) || '') : (q.libelle || '');
    out.push({ champ: 'q:' + q.cle, label: q.cle + ' — ' + texte });
    if (Number(q.type) === 9) for (const l of q.lignes || []) out.push({ champ: 'q:' + q.cle + '.' + l.valeur, label: q.cle + '.' + l.valeur + ' — ' + (lib(l) || '') });
  }
  if (regle) {
    out.push({ champ: 'canal', label: L('Canal (email / telephone)', 'القناة (email / telephone)', 'Channel (email / telephone)') });
    out.push({ champ: 'score:nps', label: L('Score NPS (0–10)', 'مؤشر NPS (0–10)', 'NPS score (0–10)') });
    out.push({ champ: 'score:csat', label: L('Note CSAT (1–5)', 'تقييم CSAT (1–5)', 'CSAT rating (1–5)') });
    out.push({ champ: 'score:ces', label: L('Score CES (1–5)', 'مؤشر CES (1–5)', 'CES score (1–5)') });
  }
  return out;
}

/** Contrôles rapides avant enregistrement d'une question (le plugin de publication vérifie tout). */
export function verifierQuestion(q, langues, autresCles = []) {
  const e = [];
  if (!CLE_VALIDE.test(q.cle || '')) e.push(L('Clé invalide (minuscules, chiffres et _, commence par une lettre).', 'مفتاح غير صالح.', 'Invalid key (lowercase, digits and _, starting with a letter).'));
  if (autresCles.includes(q.cle)) e.push(L('Clé déjà utilisée.', 'المفتاح مستعمل.', 'Key already used.'));
  for (const lg of langues) if (!(q.libelle && q.libelle[lg] || '').trim()) e.push(L('Libellé ' + NOMS_LANGUES[lg] + ' manquant.', 'العنوان ناقص (' + lg + ').', 'Missing ' + lg + ' label.'));
  const t = type(q.type);
  if (t.lignes) {
    if ((q.lignes || []).length < 1) e.push(L('La matrice doit avoir au moins une ligne.', 'يجب سطر واحد على الأقل.', 'The matrix needs at least one row.'));
    if ((q.options || []).length < 2) e.push(L('La matrice doit avoir au moins 2 colonnes.', 'يجب عمودان على الأقل.', 'The matrix needs at least 2 columns.'));
  } else if (t.options && (q.options || []).length < 2) {
    e.push(L('Au moins 2 options sont nécessaires.', 'يجب خياران على الأقل.', 'At least 2 options are required.'));
  }
  if (!indicateursPermis(q.type).includes(Number(q.indicateur || 1))) e.push(L('Indicateur incompatible avec ce type de question.', 'المؤشر غير متوافق مع نوع السؤال.', 'Indicator not allowed for this question type.'));
  return e;
}

/** Langues d'une enquête : « fr,ar,en » → ['fr','ar','en'] (fr toujours présent). */
export function parseLangues(s) {
  const l = String(s || 'fr').split(',').map(x => x.trim()).filter(x => LANGUES.includes(x));
  if (!l.includes('fr')) l.unshift('fr');
  return [...new Set(l)];
}
