// Éditeur d'enquête : Questions, Logique, Réglages et thème, Traductions, Indicateurs, Versions (publication et aperçu).
import { api, lookupId, formatted } from '../lib/api.js';
import { L, lib, dateHeure, getLangue } from '../lib/i18n.js';
import { h, page, data, lien, onglets, dialogue, champ, texte, liste, saisieTrilingue, tableau, erreur, message, confirmer, vider, chargement, bouton, boutonIcone } from '../lib/ui.js';
import { svgIcone } from '../lib/icones.js';
import * as M from '../lib/model.js';
import { saisieCondition, decrireCondition } from '../lib/conditions.js';
import * as E from '../lib/enquetes.js';
import { afficherEnquete } from '../lib/survey.js';
import { choixTheme } from '../lib/choixTheme.js';
import { lireLogo, lireThemeOrganisation, couleurEffective } from '../lib/theme.js';

const id = data();
const main = page('accueil', L('Éditeur d\'enquête', 'محرر الاستبيان', 'Survey editor'));
let enquete = null;
let questions = [];
let langues = ['fr'];

const entete = h('div', { class: 'entete' });
main.append(h('style', {}, `
.ed-grille{display:flex;flex-wrap:wrap;gap:24px;align-items:flex-start}
.ed-pages{flex:0 1 220px;display:flex;flex-direction:column;gap:4px;position:sticky;top:88px}
.ed-pages a{display:flex;align-items:center;gap:12px;padding:10px 12px;border-radius:12px;color:var(--txt);text-decoration:none}
.ed-pages a:hover{background:var(--surf-cont)}
.ed-num{width:28px;height:28px;border-radius:14px;background:var(--c);color:#fff;font-size:13px;font-weight:500;display:flex;align-items:center;justify-content:center;flex:0 0 auto}
.ed-questions{flex:1 1 480px;min-width:0;display:flex;flex-direction:column;gap:12px}
.ed-page-titre{display:flex;align-items:center;gap:8px;margin:12px 0 0;scroll-margin-top:96px}
.q-carte{background:var(--surf);border:1px solid var(--bord);border-radius:16px;padding:16px 20px;cursor:pointer;display:flex;flex-direction:column;gap:8px}
.q-carte:hover,.q-carte:focus-visible{border-color:var(--c);box-shadow:0 1px 3px rgba(0,0,0,.12);outline:none}
.q-haut{display:flex;align-items:center;gap:8px;flex-wrap:wrap;font-size:12px;color:var(--gris)}
.q-texte{font-size:16px;line-height:23px}
.ed-apercu{flex:0 1 316px;display:flex;flex-direction:column;gap:12px;align-items:center;position:sticky;top:88px}
.telephone{width:300px;border:8px solid #1f1f1f;border-radius:36px;background:#fff;overflow:hidden}
.telephone .tete{background:var(--c);color:#fff;padding:14px 16px;font-weight:500}
.telephone .corps{padding:18px 16px;display:flex;flex-direction:column;gap:12px;min-height:280px}
.tel-notes{display:grid;grid-template-columns:repeat(6,minmax(0,1fr));gap:6px}.tel-notes span{height:34px;border:1px solid #c4c7c5;border-radius:8px;display:flex;align-items:center;justify-content:center;font-size:13px}
.tel-choix{display:flex;align-items:center;gap:10px;min-height:40px;padding:0 12px;border:1px solid var(--bord);border-radius:10px;font-size:14px}
.tel-suivant{height:44px;border-radius:22px;background:var(--c);color:#fff;display:flex;align-items:center;justify-content:center;font-weight:500;margin-top:auto}
`));
const corps = h('div');
main.append(entete, corps);

async function charger() {
  chargement(corps);
  try {
    if (!id) throw new Error(L('Aucune enquête indiquée.', 'لم يتم تحديد استبيان.', 'No survey specified.'));
    [enquete, questions] = await Promise.all([E.chargerEnquete(api(), id), E.chargerQuestions(api(), id)]);
    langues = M.parseLangues(enquete.inet_langues);
    vider(entete).append(
      boutonIcone('retour', L('Retour aux enquêtes', 'العودة إلى الاستبيانات', 'Back to surveys'), { href: lien('accueil') }),
      h('div', { style: { flex: '1 1 300px', minWidth: '0' } }, h('h1', { style: { margin: '0', fontSize: '24px' } }, enquete.inet_name),
        h('div', { class: 'ligne', style: { marginTop: '6px' } },
          h('span', { class: 'badge ' + (enquete.inet_statut === E.STATUT.Publiee ? 'ok' : 'att') }, formatted(enquete, 'inet_statut') || ''),
          h('span', { class: 'badge' }, langues.join(' · ').toUpperCase()))),
      h('a', { class: 'ic', href: lien('regles', id) }, h('span', { html: svgIcone('regle', 18), style: { display: 'flex' } }), L('Règles', 'القواعد', 'Rules')),
      bouton(L('Publier', 'نشر', 'Publish'), { icone: 'publier', p: true, onclick: () => publierMaintenant() }));
    vider(corps);
    onglets(corps, [
      { titre: L('Questions', 'الأسئلة', 'Questions'), rendu: ongletQuestions },
      { titre: L('Logique', 'المنطق', 'Logic'), rendu: ongletLogique },
      { titre: L('Réglages et thème', 'الإعدادات والمظهر', 'Settings & theme'), rendu: ongletReglages },
      { titre: L('Traductions', 'الترجمات', 'Translations'), rendu: ongletTraductions },
      { titre: L('Indicateurs', 'المؤشرات', 'Indicators'), rendu: ongletIndicateurs },
      { titre: L('Versions et aperçu', 'النسخ والمعاينة', 'Versions & preview'), rendu: ongletVersions },
    ]);
  } catch (e) { vider(corps); erreur(e); }
}

async function rechargerQuestions() { questions = await E.chargerQuestions(api(), id); }

// ---------- Questions ----------

function libelle(q) { return q.libelle[getLangue()] || q.libelle.fr; }

function apercuQuestion(q) {
  const t = M.type(q.type).code;
  let rep;
  if (t === 'Nps') rep = h('div', { class: 'tel-notes' }, Array.from({ length: 11 }, (_, i) => h('span', {}, String(i))));
  else if (t === 'Etoiles' || t === 'Emoticones') rep = h('div', { class: 'ligne', style: { gap: '2px', color: '#f9ab00' } }, Array.from({ length: 5 }, () => h('span', { html: svgIcone('etoile', 30), style: { display: 'flex' } })));
  else if (t === 'OuiNon') rep = h('div', { class: 'pile' }, h('div', { class: 'tel-choix' }, L('Oui', 'نعم', 'Yes')), h('div', { class: 'tel-choix' }, L('Non', 'لا', 'No')));
  else if ((q.options || []).length) rep = h('div', { class: 'pile', style: { gap: '8px' } }, q.options.slice(0, 5).map(o => h('div', { class: 'tel-choix' }, o[getLangue()] || o.fr || o.valeur)));
  else rep = h('div', { style: { minHeight: '72px', border: '1px solid #747775', borderRadius: '8px' } });
  return h('div', { class: 'telephone', 'aria-label': L('Aperçu mobile', 'معاينة الهاتف', 'Mobile preview') },
    h('div', { class: 'tete' }, enquete.inet_name),
    h('div', { class: 'corps' }, h('div', { class: 'petit' }, L('Page ', 'الصفحة ', 'Page ') + q.page),
      h('div', { style: { fontSize: '16px', lineHeight: '22px' } }, libelle(q)), rep,
      h('div', { class: 'tel-suivant' }, L('Suivant', 'التالي', 'Next'))));
}

async function ongletQuestions(el) {
  const pages = [...new Set(questions.map(q => q.page))].sort((a, b) => a - b);
  el.append(h('div', { class: 'ligne', style: { marginBottom: '16px' } },
    bouton(L('Ajouter une question', 'إضافة سؤال', 'Add question'), { icone: 'ajouter', p: true, onclick: () => editerQuestion(null, el) }),
    bouton(L('Depuis la bibliothèque', 'من المكتبة', 'From library'), { icone: 'copier', onclick: () => depuisBibliotheque(el) })));
  if (!questions.length) { el.append(h('div', { class: 'vide carte' }, L('Aucune question. Commencez par en ajouter une.', 'لا توجد أسئلة.', 'No questions yet.'))); return; }
  const apercu = h('div', { class: 'ed-apercu' });
  const montrer = q => vider(apercu).append(h('h2', { style: { margin: '0', alignSelf: 'flex-start' } }, L('Aperçu mobile', 'معاينة الهاتف', 'Mobile preview')), apercuQuestion(q));
  const sommaire = h('nav', { class: 'ed-pages', 'aria-label': L('Pages', 'الصفحات', 'Pages') }, h('h2', { style: { margin: '0 0 8px' } }, L('Pages', 'الصفحات', 'Pages')),
    pages.map(p => {
      const qs = questions.filter(q => q.page === p);
      const cond = qs.find(q => q.condition);
      return h('a', { href: '#page-' + p }, h('span', { class: 'ed-num' }, String(p)),
        h('span', { style: { minWidth: '0' } }, h('span', { style: { display: 'block', fontWeight: '500' } }, L('Page ', 'الصفحة ', 'Page ') + p),
          h('span', { class: 'petit', style: { display: 'block' } }, cond ? L('si ', 'إذا ', 'if ') + decrireCondition(cond.condition) : qs.length + ' ' + L('question(s)', 'سؤال', 'question(s)'))));
    }));
  const liste = h('div', { class: 'ed-questions' });
  for (const p of pages) {
    liste.append(h('h2', { class: 'ed-page-titre', id: 'page-' + p }, L('Page ', 'الصفحة ', 'Page ') + p));
    for (const q of questions.filter(x => x.page === p)) {
      const carte = h('div', { class: 'q-carte', tabindex: '0', role: 'button', 'aria-label': L('Modifier la question ', 'تعديل السؤال ', 'Edit question ') + q.cle,
        onclick: () => editerQuestion(q, el), onmouseenter: () => montrer(q), onfocus: () => montrer(q),
        onkeydown: e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); editerQuestion(q, el); } } },
        h('div', { class: 'q-haut' }, h('code', {}, q.cle), '·', lib(M.type(q.type)), q.obligatoire ? h('span', {}, '· ' + L('obligatoire', 'إجباري', 'required')) : null,
          h('span', { style: { flex: '1' } }),
          q.indicateur > 1 ? h('span', { class: 'badge c' }, lib(M.INDICATEURS[q.indicateur - 1])) : null,
          boutonIcone('retour', L('Monter', 'أعلى', 'Move up'), { onclick: e => { e.stopPropagation(); deplacer(q, -1, el); } }),
          boutonIcone('retour', L('Descendre', 'أسفل', 'Move down'), { onclick: e => { e.stopPropagation(); deplacer(q, 1, el); } }),
          boutonIcone('supprimer', L('Supprimer', 'حذف', 'Delete'), { onclick: e => { e.stopPropagation(); supprimer(q, el); } })),
        h('div', { class: 'q-texte' }, libelle(q)),
        q.condition ? h('div', { class: 'petit' }, L('Affichée si ', 'تظهر إذا ', 'Shown if ') + decrireCondition(q.condition)) : null);
      carte.querySelector('[aria-label="' + L('Monter', 'أعلى', 'Move up') + '"] svg').style.transform = 'rotate(90deg)';
      carte.querySelector('[aria-label="' + L('Descendre', 'أسفل', 'Move down') + '"] svg').style.transform = 'rotate(-90deg)';
      liste.append(carte);
    }
  }
  el.append(h('div', { class: 'ed-grille' }, sommaire, liste, apercu));
  montrer(questions[0]);
}

async function rafraichir(el) { await rechargerQuestions(); vider(el); await ongletQuestions(el); }

async function deplacer(q, sens, el) {
  const meme = questions.filter(x => x.page === q.page).sort((a, b) => a.ordre - b.ordre);
  const i = meme.indexOf(q), j = i + sens;
  if (j < 0 || j >= meme.length) return;
  try {
    // Renumérote toute la page : les ordres restent uniques même s'ils ne l'étaient pas.
    [meme[i], meme[j]] = [meme[j], meme[i]];
    for (let k = 0; k < meme.length; k++) if (meme[k].ordre !== k + 1) await api().update('inet_question', meme[k].id, { inet_ordre: k + 1 });
    await rafraichir(el);
  } catch (e) { erreur(e); }
}

async function supprimer(q, el) {
  const dependantes = questions.filter(x => x.condition && x.condition.champ && x.condition.champ.replace(/^q:/, '').split('.')[0] === q.cle);
  const avert = dependantes.length ? '\n' + L('Attention : ces questions en dépendent : ', 'تنبيه: تعتمد عليه: ', 'Warning: these questions depend on it: ') + dependantes.map(x => x.cle).join(', ') : '';
  if (!await confirmer(L('Supprimer la question « ' + q.cle + ' » ?', 'حذف السؤال « ' + q.cle + ' »؟', 'Delete question "' + q.cle + '"?') + avert)) return;
  try { await E.supprimerQuestion(api(), q); message(L('Question supprimée.', 'تم الحذف.', 'Question deleted.'), 'ok'); await rafraichir(el); }
  catch (e) { erreur(e); }
}

function editeurLignes(titre, items, { valeurLibre = true } = {}) {
  // Options ou lignes de matrice : valeur + libellés par langue.
  const liste = items.map(x => ({ ...x }));
  const box = h('div', { class: 'pile' });
  function rendre() {
    vider(box);
    box.append(h('label', {}, titre));
    liste.forEach((o, i) => {
      const val = h('input', { type: 'text', value: o.valeur, placeholder: L('valeur', 'القيمة', 'value'), style: { width: '120px' }, oninput: e => { o.valeur = e.target.value.trim(); } });
      if (!valeurLibre) val.disabled = true;
      const libs = langues.map(lg => h('input', { type: 'text', dir: lg === 'ar' ? 'rtl' : 'ltr', value: o[lg] || '', placeholder: lg, oninput: e => {
        o[lg] = e.target.value;
        if (lg === 'fr' && !o.valeurTouchee && !o.id) { o.valeur = M.cleDepuis(e.target.value, liste.filter(x => x !== o).map(x => x.valeur)); val.value = o.valeur; }
      } }));
      val.addEventListener('input', () => { o.valeurTouchee = true; });
      box.append(h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, val, libs,
        h('button', { class: 'lien', onclick: () => { if (i > 0) { [liste[i - 1], liste[i]] = [liste[i], liste[i - 1]]; rendre(); } } }, '↑'),
        boutonIcone('fermer', L('Retirer', 'إزالة', 'Remove'), { onclick: () => { liste.splice(i, 1); rendre(); } })));
    });
    box.append(h('button', { class: 'lien', onclick: () => { liste.push({ valeur: '', fr: '', ar: '', en: '' }); rendre(); } }, '+ ' + L('Ajouter', 'إضافة', 'Add')));
  }
  rendre();
  return { el: box, valeur: () => liste.map(({ valeurTouchee, ...o }) => o) };
}

function editerQuestion(q, el) {
  const nouvelle = !q;
  const pageMax = Math.max(1, ...questions.map(x => x.page));
  const src = q ? JSON.parse(JSON.stringify(q)) : { cle: '', page: pageMax, ordre: 0, libelle: {}, type: 1, obligatoire: true, indicateur: 1, condition: null, options: [], lignes: [] };
  const typeSel = liste(M.TYPES.map(t => ({ value: t.v, label: lib(t) })), src.type);
  const cle = texte(src.cle, { placeholder: 'satisfaction' });
  let cleTouchee = !nouvelle;
  cle.addEventListener('input', () => { cleTouchee = true; });
  const pageIn = h('input', { type: 'number', min: 1, value: src.page, style: { width: '80px' } });
  const libs = saisieTrilingue(src.libelle, langues, { multi: true });
  const autres = questions.filter(x => x.id !== src.id).map(x => x.cle);
  libs.el.querySelector('textarea[lang=fr]').addEventListener('input', e => { if (!cleTouchee) cle.value = M.cleDepuis(e.target.value, autres); });
  const oblig = h('input', { type: 'checkbox', checked: src.obligatoire });
  const biblio = h('input', { type: 'checkbox', checked: src.bibliotheque });
  const indicSel = h('select');
  const zoneOptions = h('div');
  const zoneCondition = h('div');
  let opts = null, lignes = null, cond = null;

  function majType() {
    const t = M.type(typeSel.value);
    const permis = M.indicateursPermis(t.v);
    vider(indicSel).append(...M.INDICATEURS.filter(i => permis.includes(i.v)).map(i => h('option', { value: i.v, selected: i.v === Number(src.indicateur) }, lib(i))));
    vider(zoneOptions);
    opts = lignes = null;
    if (t.lignes) {
      lignes = editeurLignes(L('Lignes (critères)', 'الأسطر', 'Rows'), src.lignes);
      opts = editeurLignes(L('Colonnes (échelle)', 'الأعمدة', 'Columns'), src.options);
      zoneOptions.append(lignes.el, opts.el);
    } else if (t.options) {
      opts = editeurLignes(L('Options', 'الخيارات', 'Options'), src.options);
      zoneOptions.append(opts.el);
    }
  }
  function majCondition() {
    const p = Number(pageIn.value) || 1;
    const ordre = src.id ? src.ordre : 1e9;
    const dispo = M.champs(questions.filter(x => x.id !== src.id), { avant: { page: p, ordre } });
    cond = saisieCondition(dispo, cond ? cond.valeur() : src.condition);
    vider(zoneCondition).append(h('label', {}, L('Afficher seulement si (question précédente)', 'إظهار فقط إذا', 'Show only if (previous question)')), cond.el);
  }
  typeSel.addEventListener('change', () => { src.options = opts ? opts.valeur() : src.options; src.lignes = lignes ? lignes.valeur() : src.lignes; majType(); });
  pageIn.addEventListener('change', majCondition);
  majType(); majCondition();

  const erreurs = h('ul', { class: 'err-liste' });
  dialogue(nouvelle ? L('Nouvelle question', 'سؤال جديد', 'New question') : L('Question ', 'السؤال ', 'Question ') + src.cle, [
    h('div', { class: 'grille' }, champ(L('Type', 'النوع', 'Type'), typeSel), champ(L('Clé (pour les règles et rapports)', 'المفتاح', 'Key (for rules and reports)'), cle),
      champ(L('Page', 'الصفحة', 'Page'), pageIn), champ(L('Indicateur', 'المؤشر', 'Indicator'), indicSel)),
    h('div', {}, h('label', {}, L('Libellé', 'نص السؤال', 'Label')), libs.el,
      h('div', { class: 'petit' }, L('Variables possibles : {contact.prenom}, {contact.nom}, {compte.nom}, {incident.numero}, {incident.titre}, {agence}, {date.intervention}, {enquete.nom}', 'متغيرات ممكنة: {contact.prenom} …', 'Available variables: {contact.prenom}, {contact.nom}, {compte.nom}, {incident.numero}, {incident.titre}, {agence}, {date.intervention}, {enquete.nom}'))),
    zoneOptions, zoneCondition,
    h('div', { class: 'ligne' }, h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, oblig, L('Obligatoire', 'إجباري', 'Required')),
      h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, biblio, L('Ajouter à la bibliothèque', 'إضافة إلى المكتبة', 'Add to library'))),
    erreurs,
  ], [
    { texte: L('Annuler', 'إلغاء', 'Cancel') },
    { texte: L('Enregistrer', 'حفظ', 'Save'), p: true, action: async () => {
      const p = Number(pageIn.value) || 1;
      const memePage = questions.filter(x => x.page === p && x.id !== src.id);
      const nq = {
        id: src.id, cle: cle.value.trim(), page: p,
        ordre: src.id && src.page === p ? src.ordre : Math.max(0, ...memePage.map(x => x.ordre)) + 1,
        libelle: libs.valeur(), type: Number(typeSel.value), obligatoire: oblig.checked, indicateur: Number(indicSel.value || 1),
        condition: cond.valeur(), options: opts ? opts.valeur() : [], lignes: lignes ? lignes.valeur() : [], bibliotheque: biblio.checked,
      };
      const errs = M.verifierQuestion(nq, langues, autres);
      for (const o of nq.options.concat(nq.lignes)) if (!o.valeur) { errs.push(L('Chaque option doit avoir une valeur.', 'لكل خيار قيمة.', 'Each option needs a value.')); break; }
      vider(erreurs).append(...errs.map(x => h('li', {}, x)));
      if (errs.length) return false;
      await E.enregistrerQuestion(api(), id, nq, src.id ? (q.options || []) : []);
      message(L('Question enregistrée.', 'تم الحفظ.', 'Question saved.'), 'ok');
      await rafraichir(el);
    } },
  ]);
}

async function depuisBibliotheque(el) {
  try {
    const rows = await api().list('inet_question', '$select=inet_questionid,inet_cle,inet_libelle_fr,inet_libelle_ar,inet_libelle_en,inet_type,inet_page,inet_ordre,inet_obligatoire,inet_indicateur,inet_lignes,inet_conditionaffichage,inet_bibliotheque,_inet_enquete_value'
      + '&$filter=inet_bibliotheque eq true and statecode eq 0');
    const choix = rows.filter(r => lookupId(r, 'inet_enquete') !== id);
    if (!choix.length) { message(L('La bibliothèque est vide.', 'المكتبة فارغة.', 'The library is empty.')); return; }
    const d = dialogue(L('Bibliothèque de questions', 'مكتبة الأسئلة', 'Question library'), tableau([
      { titre: L('Clé', 'المفتاح', 'Key'), val: r => r.inet_cle },
      { titre: L('Question', 'السؤال', 'Question'), val: r => lib(r, 'inet_libelle') },
      { titre: L('Type', 'النوع', 'Type'), val: r => lib(M.type(r.inet_type)) },
    ], choix, async r => {
      try {
        const opts = (await E.chargerQuestions(api(), lookupId(r, 'inet_enquete'))).find(x => x.id === r.inet_questionid);
        const pageMax = Math.max(1, ...questions.map(x => x.page));
        const q = { ...opts, id: null, condition: null, bibliotheque: false, page: pageMax,
          cle: M.cleDepuis(opts.cle, questions.map(x => x.cle)), ordre: Math.max(0, ...questions.filter(x => x.page === pageMax).map(x => x.ordre)) + 1,
          options: opts.options.map(o => ({ ...o, id: null })) };
        await E.enregistrerQuestion(api(), id, q);
        d.fermer(); message(L('Question ajoutée.', 'تمت الإضافة.', 'Question added.'), 'ok'); await rafraichir(el);
      } catch (e) { erreur(e); }
    }), [{ texte: L('Fermer', 'إغلاق', 'Close') }]);
  } catch (e) { erreur(e); }
}

// ---------- Logique ----------

async function ongletLogique(el) {
  const logique = M.parseLogique(enquete.inet_logique);
  const pages = [...new Set(questions.map(q => q.page))].sort((a, b) => a - b);
  const tous = M.champs(questions);
  const saisiesPages = pages.map(p => {
    const pl = logique.pages.find(x => x.numero === p) || { numero: p, titre: {}, condition: null };
    const titre = saisieTrilingue(pl.titre, langues);
    const cond = saisieCondition(M.champs(questions, { pagesAvant: p }), pl.condition);
    return { p, titre, cond };
  });
  const blocMessages = (items, titreBloc, aide) => {
    const liste = items.map(x => ({ cond: saisieCondition(tous, x.condition, { vide: false }), msg: saisieTrilingue(x.message, langues, { multi: true }) }));
    const box = h('div', { class: 'carte pile' });
    const rendre = () => {
      vider(box).append(h('h3', {}, titreBloc), h('div', { class: 'petit' }, aide));
      liste.forEach((x, i) => box.append(h('div', { class: 'pile', style: { borderTop: '1px solid var(--bord)', paddingTop: '8px' } },
        h('div', { class: 'ligne' }, h('strong', {}, '#' + (i + 1)), h('button', { class: 'lien d', onclick: () => { liste.splice(i, 1); rendre(); } }, L('Retirer', 'إزالة', 'Remove'))),
        h('label', {}, L('Si', 'إذا', 'If')), x.cond.el, h('label', {}, L('Message', 'الرسالة', 'Message')), x.msg.el)));
      box.append(h('button', { class: 'lien', onclick: () => { liste.push({ cond: saisieCondition(tous, null, { vide: false }), msg: saisieTrilingue({}, langues, { multi: true }) }); rendre(); } }, '+ ' + L('Ajouter', 'إضافة', 'Add')));
    };
    rendre();
    return { el: box, valeur: () => liste.map(x => ({ condition: x.cond.valeur(), message: x.msg.valeur() })) };
  };
  const disq = blocMessages(logique.disqualifications, L('Disqualifications', 'الاستبعاد', 'Disqualifications'),
    L('L\'enquête s\'arrête immédiatement et affiche le message.', 'ينتهي الاستبيان فورا مع الرسالة.', 'The survey ends immediately and shows the message.'));
  const fins = blocMessages(logique.fins, L('Fins conditionnelles', 'نهايات شرطية', 'Conditional endings'),
    L('Message de fin affiché selon les réponses (le premier qui s\'applique).', 'رسالة النهاية حسب الإجابات.', 'End message shown depending on answers (first match).'));

  el.append(
    h('div', { class: 'carte pile' }, h('h3', {}, L('Pages', 'الصفحات', 'Pages')),
      h('div', { class: 'petit' }, L('Une page masquée est sautée. La condition porte sur une question d\'une page précédente.', 'الصفحة المخفية تُتخطى.', 'A hidden page is skipped. The condition must use a question from an earlier page.')),
      saisiesPages.map(s => h('div', { class: 'pile', style: { borderTop: '1px solid var(--bord)', paddingTop: '8px' } },
        h('strong', {}, L('Page ', 'الصفحة ', 'Page ') + s.p), h('label', {}, L('Titre', 'العنوان', 'Title')), s.titre.el,
        s.p > 1 ? [h('label', {}, L('Afficher seulement si', 'إظهار فقط إذا', 'Show only if')), s.cond.el] : null))),
    disq.el, fins.el,
    h('button', { class: 'p', onclick: async () => {
      try {
        const l = {
          pages: saisiesPages.map(s => ({ numero: s.p, titre: s.titre.valeur(), condition: s.p > 1 ? s.cond.valeur() : null }))
            .filter(p => p.condition || p.titre.fr || p.titre.ar || p.titre.en),
          disqualifications: disq.valeur(), fins: fins.valeur(),
        };
        const json = M.serializeLogique(l);
        await api().update('inet_enquete', id, { inet_logique: json });
        enquete.inet_logique = json;
        message(L('Logique enregistrée. Publiez pour l\'appliquer.', 'تم الحفظ. انشر للتطبيق.', 'Logic saved. Publish to apply it.'), 'ok');
      } catch (e) { erreur(e); }
    } }, L('Enregistrer la logique', 'حفظ المنطق', 'Save logic')));
}

// ---------- Réglages et thème ----------

async function ongletReglages(el) {
  const nom = texte(enquete.inet_name);
  const desc = h('textarea', {}); desc.value = enquete.inet_description || '';
  const cases = ['fr', 'ar', 'en'].map(l => h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } },
    h('input', { type: 'checkbox', value: l, checked: langues.includes(l), disabled: l === 'fr' }), { fr: 'Français', ar: 'العربية', en: 'English' }[l]));
  const org = await lireThemeOrganisation(api()).catch(() => ({ couleur: null, logo: null }));
  const logoPropre = await lireLogo(api(), 'inet_enquete', id).catch(() => null);
  const theme = choixTheme({ couleur: enquete.inet_couleur, logo: logoPropre ? logoPropre.url : null, titre: enquete.inet_name,
    couleurOrganisation: org.couleur, logoOrganisation: org.logo });
  nom.addEventListener('input', () => theme.titre(nom.value));
  // Ancien réglage : logo par adresse https. Il reste utilisé par le portail tant qu'aucun fichier n'est joint.
  let retirerAdresse = false;
  const ancienLogo = enquete.inet_logo ? h('div', { class: 'ligne petit' },
    L('Ancien logo par adresse : ', 'شعار قديم عبر رابط: ', 'Old logo by address: ') + enquete.inet_logo,
    h('button', { type: 'button', onclick: (ev) => { retirerAdresse = true; ev.currentTarget.parentElement.remove(); } }, L('Ne plus l\'utiliser', 'إيقاف استعماله', 'Stop using it'))) : null;
  const fin = saisieTrilingue({ fr: enquete.inet_messagefin_fr, ar: enquete.inet_messagefin_ar, en: enquete.inet_messagefin_en }, langues, { multi: true });
  const validite = h('input', { type: 'number', min: 1, value: enquete.inet_validiteliensjours || 30 });
  const delai = h('input', { type: 'number', min: 0, value: enquete.inet_delaisollicitationjours ?? 30 });
  const code = texte(enquete.inet_code || '', { placeholder: 'SAT-AGENCE' });
  const modele = h('input', { type: 'checkbox', checked: enquete.inet_estmodele });
  const categorie = texte(enquete.inet_categorie || '');
  const modeles = await api().list('template', "$select=templateid,title&$filter=templatetypecode eq 'contact'&$orderby=title").catch(() => []);
  const modeleEmail = liste([{ value: '', label: L('— e-mail par défaut —', '— البريد الافتراضي —', '— default e-mail —') }].concat(modeles.map(t => ({ value: t.templateid, label: t.title }))), enquete.inet_modeleemail || '');
  const autres = (await E.listerEnquetes(api())).filter(x => x.inet_enqueteid !== id);
  const suivi = liste([{ value: '', label: L('— aucune —', '— بدون —', '— none —') }].concat(autres.map(x => ({ value: x.inet_enqueteid, label: x.inet_name }))), lookupId(enquete, 'inet_enquetesuivi') || '');

  el.append(h('div', { class: 'carte pile' },
    h('h2', { style: { marginTop: 0 } }, L('Thème', 'المظهر', 'Theme')),
    h('div', { class: 'petit' }, L('Sans choix propre, l\'enquête prend la couleur et le logo de l\'organisation (Administration › Thème).',
      'بدون اختيار، يأخذ الاستبيان لون وشعار المؤسسة.', 'Without its own choice, the survey uses the organisation colour and logo (Administration › Theme).')),
    theme.el, ancienLogo),
    h('div', { class: 'carte pile' },
    h('div', { class: 'grille' }, champ(L('Nom', 'الاسم', 'Name'), nom), champ(L('Catégorie', 'الفئة', 'Category'), categorie),
      champ(L('Code (lien permanent / QR)', 'الرمز (رابط دائم / QR)', 'Code (permanent link / QR)'), code)),
    champ(L('Description', 'الوصف', 'Description'), desc),
    champ(L('Langues', 'اللغات', 'Languages'), h('div', { class: 'ligne' }, cases)),
    h('div', {}, h('label', {}, L('Message de fin', 'رسالة النهاية', 'End message')), fin.el),
    h('div', { class: 'grille' },
      champ(L('Validité des liens (jours)', 'صلاحية الروابط (أيام)', 'Link validity (days)'), validite),
      champ(L('Délai entre deux sollicitations (jours)', 'المدة بين طلبين (أيام)', 'Days between two requests'), delai),
      champ(L('Modèle d\'e-mail d\'invitation', 'نموذج البريد', 'Invitation e-mail template'), modeleEmail),
      champ(L('Enquête de suivi (clôture d\'un retour)', 'استبيان المتابعة', 'Follow-up survey (closing a follow-up)'), suivi)),
    h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, modele, L('Utiliser comme modèle', 'استعمال كنموذج', 'Use as template')),
    h('div', { class: 'petit' }, L('Le modèle d\'e-mail doit contenir {{lien}} à l\'endroit du lien ; sinon le lien est ajouté à la fin. {{logo}} place le logo.', 'يجب أن يحتوي النموذج على {{lien}}.', 'The e-mail template should contain {{lien}} where the link goes; otherwise the link is appended.')),
    h('button', { class: 'p', onclick: async () => {
      try {
        const lg = cases.map(c => c.querySelector('input')).filter(i => i.checked).map(i => i.value).join(',');
        const couleur = theme.couleur();
        if (code.value && !/^[A-Za-z0-9_-]{2,20}$/.test(code.value)) throw new Error(L('Code : 2 à 20 lettres, chiffres, - ou _.', 'الرمز: 2 إلى 20 حرفا.', 'Code: 2 to 20 letters, digits, - or _.'));
        const f = fin.valeur();
        const cols = {
          inet_name: nom.value.trim() || enquete.inet_name, inet_description: desc.value, inet_langues: lg,
          inet_couleur: couleur, inet_messagefin_fr: f.fr, inet_messagefin_ar: f.ar, inet_messagefin_en: f.en,
          inet_validiteliensjours: Number(validite.value) || 30, inet_delaisollicitationjours: Math.max(0, Number(delai.value) || 0),
          inet_code: code.value || null, inet_estmodele: modele.checked, inet_categorie: categorie.value || null,
          inet_modeleemail: modeleEmail.value || null,
        };
        if (retirerAdresse) cols.inet_logo = null;
        if (suivi.value) cols.inet_enquetesuivi = { $ref: true, entity: 'inet_enquete', id: suivi.value };
        else if (lookupId(enquete, 'inet_enquetesuivi')) cols['inet_enquetesuivi@lookup'] = null;
        await api().update('inet_enquete', id, cols);
        await theme.enregistrerLogo(api(), 'inet_enquete', id);
        message(L('Réglages enregistrés.', 'تم الحفظ.', 'Settings saved.'), 'ok');
        await charger();
      } catch (e) { erreur(e); }
    } }, L('Enregistrer', 'حفظ', 'Save'))));
}

// ---------- Traductions ----------

async function ongletTraductions(el) {
  const cibles = langues.filter(l => l !== 'fr');
  if (!cibles.length) { el.append(h('div', { class: 'vide carte' }, L('L\'enquête n\'est qu\'en français. Ajoutez l\'arabe ou l\'anglais dans les réglages.', 'الاستبيان بالفرنسية فقط.', 'The survey is French only. Add Arabic or English in settings.'))); return; }
  const lignes = [];
  for (const q of questions) {
    lignes.push({ titre: q.cle, obj: q.libelle, kind: 'q', q });
    for (const o of q.options) lignes.push({ titre: q.cle + ' › ' + o.valeur, obj: o, kind: 'o', q });
    for (const r of q.lignes) lignes.push({ titre: q.cle + ' › ' + r.valeur, obj: r, kind: 'l', q });
  }
  const fin = { fr: enquete.inet_messagefin_fr || '', ar: enquete.inet_messagefin_ar || '', en: enquete.inet_messagefin_en || '' };
  lignes.push({ titre: L('Message de fin', 'رسالة النهاية', 'End message'), obj: fin, kind: 'fin' });
  const logique = M.parseLogique(enquete.inet_logique);
  logique.pages.forEach(p => lignes.push({ titre: L('Titre page ', 'عنوان الصفحة ', 'Page title ') + p.numero, obj: p.titre, kind: 'logique' }));
  logique.disqualifications.forEach((d, i) => lignes.push({ titre: L('Disqualification ', 'استبعاد ', 'Disqualification ') + (i + 1), obj: d.message, kind: 'logique' }));
  logique.fins.forEach((d, i) => lignes.push({ titre: L('Fin ', 'نهاية ', 'Ending ') + (i + 1), obj: d.message, kind: 'logique' }));

  const manquants = lignes.reduce((n, x) => n + cibles.filter(l => x.obj.fr && !(x.obj[l] || '').trim()).length, 0);
  el.append(h('p', {}, manquants ? h('span', { class: 'badge err' }, manquants + L(' traductions manquantes', ' ترجمات ناقصة', ' missing translations')) : h('span', { class: 'badge ok' }, L('Tout est traduit', 'كل شيء مترجم', 'Everything is translated'))));
  const table = h('table', {}, h('thead', {}, h('tr', {}, h('th', {}, ''), h('th', {}, 'Français'), cibles.map(l => h('th', {}, { ar: 'العربية', en: 'English' }[l])))));
  const tbody = h('tbody');
  for (const x of lignes) {
    tbody.append(h('tr', {}, h('td', { class: 'petit' }, x.titre), h('td', {}, x.obj.fr || ''),
      cibles.map(l => h('td', {}, h('input', { type: 'text', dir: l === 'ar' ? 'rtl' : 'ltr', value: x.obj[l] || '',
        style: { borderColor: x.obj.fr && !(x.obj[l] || '').trim() ? 'var(--err)' : null },
        oninput: e => { x.obj[l] = e.target.value; x.modifie = true; } })))));
  }
  table.append(tbody);
  el.append(h('div', { class: 'carte', style: { padding: 0, overflowX: 'auto' } }, table),
    h('button', { class: 'p', onclick: async () => {
      try {
        const qs = new Set(lignes.filter(x => x.modifie && x.q).map(x => x.q));
        for (const q of qs) await E.enregistrerQuestion(api(), id, q, q.options);
        const cols = {};
        if (lignes.some(x => x.modifie && x.kind === 'fin')) Object.assign(cols, { inet_messagefin_ar: fin.ar, inet_messagefin_en: fin.en });
        if (lignes.some(x => x.modifie && x.kind === 'logique')) cols.inet_logique = M.serializeLogique(logique);
        if (Object.keys(cols).length) await api().update('inet_enquete', id, cols);
        message(L('Traductions enregistrées.', 'تم حفظ الترجمات.', 'Translations saved.'), 'ok');
        await charger();
      } catch (e) { erreur(e); }
    } }, L('Enregistrer les traductions', 'حفظ الترجمات', 'Save translations')));
}

// ---------- Indicateurs ----------

async function ongletIndicateurs(el) {
  el.append(h('p', { class: 'petit' }, L('NPS : question NPS (0 à 10). CSAT et CES : question étoiles ou émoticônes (1 à 5). Une seule question par indicateur est conseillée.',
    'NPS: سؤال من 0 إلى 10. CSAT و CES: نجوم أو وجوه.', 'NPS: NPS question (0 to 10). CSAT and CES: stars or emoticons (1 to 5). One question per indicator is recommended.')));
  const eligibles = questions.filter(q => M.indicateursPermis(q.type).length > 1);
  if (!eligibles.length) { el.append(h('div', { class: 'vide carte' }, L('Aucune question NPS, étoiles ou émoticônes.', 'لا توجد أسئلة مناسبة.', 'No NPS, star or emoticon question.'))); return; }
  el.append(h('div', { class: 'carte', style: { padding: 0 } }, tableau([
    { titre: L('Question', 'السؤال', 'Question'), val: q => q.cle + ' — ' + libelle(q) },
    { titre: L('Type', 'النوع', 'Type'), val: q => lib(M.type(q.type)) },
    { titre: L('Indicateur', 'المؤشر', 'Indicator'), val: q => {
      const s = liste(M.INDICATEURS.filter(i => M.indicateursPermis(q.type).includes(i.v)).map(i => ({ value: i.v, label: lib(i) })), q.indicateur, { style: { width: 'auto' } });
      s.onchange = async () => {
        try { await api().update('inet_question', q.id, { inet_indicateur: Number(s.value) }); q.indicateur = Number(s.value); message(L('Indicateur enregistré.', 'تم الحفظ.', 'Indicator saved.'), 'ok'); }
        catch (e) { erreur(e); }
      };
      return s;
    } },
  ], eligibles)));
  const doublons = ['2', '3', '4'].filter(v => eligibles.filter(q => String(q.indicateur) === v).length > 1);
  if (doublons.length) el.append(h('p', { class: 'badge att' }, L('Plusieurs questions portent le même indicateur : la moyenne de leurs notes est utilisée.', 'عدة أسئلة لنفس المؤشر.', 'Several questions carry the same indicator: their average is used.')));
}

// ---------- Versions, publication, aperçu ----------

async function ongletVersions(el) {
  const vs = await E.versions(api(), id);
  const couleurApercu = couleurEffective(enquete.inet_couleur, (await lireThemeOrganisation(api()).catch(() => ({}))).couleur);
  const apercu = h('div', { class: 'carte' });
  const langueApercu = liste(langues.map(l => ({ value: l, label: { fr: 'Français', ar: 'العربية', en: 'English' }[l] })), getLangue(), { style: { width: 'auto' } });
  const montrer = v => {
    vider(apercu);
    if (!v) { apercu.append(h('div', { class: 'vide' }, L('Publiez l\'enquête pour la prévisualiser.', 'انشر الاستبيان لمعاينته.', 'Publish the survey to preview it.'))); return; }
    afficherEnquete(apercu, v.inet_definition, {
      langue: langueApercu.value, couleur: couleurApercu,
      variables: { 'contact.prenom': 'Amira', 'contact.nom': 'Ben Salah', 'compte.nom': 'Contoso SARL', 'incident.numero': 'CAS-01234', 'incident.titre': 'Intervention', agence: 'Tunis Centre', 'date.intervention': '05/12/2026', 'enquete.nom': enquete.inet_name },
      onComplete: () => message(L('Aperçu : rien n\'est enregistré.', 'معاينة: لا يُحفظ شيء.', 'Preview: nothing is saved.')),
    });
  };
  langueApercu.onchange = () => montrer(vs[0]);
  el.append(
    h('div', { class: 'carte pile' },
      h('div', { class: 'ligne', style: { justifyContent: 'space-between' } },
        h('strong', {}, L('Versions publiées', 'النسخ المنشورة', 'Published versions')),
        h('button', { class: 'p', onclick: () => publierMaintenant() }, L('Publier une nouvelle version', 'نشر نسخة جديدة', 'Publish new version'))),
      tableau([
        { titre: 'N°', val: v => String(v.inet_numero) },
        { titre: L('Publiée le', 'تاريخ النشر', 'Published'), val: v => dateHeure(v.inet_publieele) },
        { titre: '', val: v => v.inet_enqueteversionid === lookupId(enquete, 'inet_versionpubliee') ? h('span', { class: 'badge ok' }, L('en ligne', 'منشورة', 'live')) : '' },
      ], vs, v => montrer(v)),
      h('div', { class: 'petit' }, L('Les réponses restent liées à la version qu\'elles ont reçue.', 'تبقى الإجابات مرتبطة بنسختها.', 'Responses stay linked to the version they answered.'))),
    h('div', { class: 'ligne' }, h('strong', {}, L('Aperçu', 'معاينة', 'Preview')), langueApercu),
    apercu);
  montrer(vs[0]);
}

async function publierMaintenant() {
  try {
    await E.publier(api(), id);
    message(L('Enquête publiée.', 'تم النشر.', 'Survey published.'), 'ok');
    await charger();
  } catch (e) {
    const errs = E.erreursPublication(e.message);
    dialogue(L('Publication refusée', 'رُفض النشر', 'Publication refused'),
      [h('p', {}, L('Corrigez ces points puis publiez à nouveau :', 'صحح هذه النقاط:', 'Fix these points and publish again:')), h('ul', { class: 'err-liste' }, errs.map(x => h('li', {}, x)))],
      [{ texte: L('Fermer', 'إغلاق', 'Close'), p: true }]);
  }
}

charger();
