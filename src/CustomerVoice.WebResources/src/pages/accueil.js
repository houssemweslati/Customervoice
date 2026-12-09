// Accueil : enquêtes et modèles, création, duplication, archivage.
import { api, formatted } from '../lib/api.js';
import { L, dateCourte } from '../lib/i18n.js';
import { h, page, lien, tableau, dialogue, champ, texte, erreur, message, chargement, vider, confirmer } from '../lib/ui.js';
import { listerEnquetes, dupliquer, STATUT } from '../lib/enquetes.js';

const main = page('accueil', L('Enquêtes', 'الاستبيانات', 'Surveys'));
const zone = h('div');
main.append(
  h('div', { class: 'ligne', style: { justifyContent: 'space-between' } },
    h('h1', {}, L('Enquêtes', 'الاستبيانات', 'Surveys')),
    h('button', { class: 'p', onclick: () => nouvelle() }, L('Nouvelle enquête', 'استبيان جديد', 'New survey'))),
  zone);

function badgeStatut(e) {
  const s = e.inet_statut;
  const cls = s === STATUT.Publiee ? 'ok' : s === STATUT.Archivee ? '' : 'att';
  return h('span', { class: 'badge ' + cls }, formatted(e, 'inet_statut') || '');
}

async function nombresReponses() {
  const xml = '<fetch aggregate="true"><entity name="inet_reponse"><attribute name="inet_reponseid" alias="n" aggregate="count"/>'
    + '<filter><condition attribute="inet_statut" operator="eq" value="2"/></filter>'
    + '<link-entity name="inet_enqueteversion" from="inet_enqueteversionid" to="inet_version" alias="v">'
    + '<attribute name="inet_enquete" alias="e" groupby="true"/></link-entity></entity></fetch>';
  const m = new Map();
  try { for (const r of await api().fetchXml('inet_reponse', xml)) m.set(String(r.e).toLowerCase(), r.n); }
  catch (e) { console.warn(e); }
  return m;
}

async function afficher() {
  chargement(zone);
  try {
    const [enquetes, nb] = await Promise.all([listerEnquetes(api()), nombresReponses()]);
    vider(zone);
    const modeles = enquetes.filter(e => e.inet_estmodele);
    const autres = enquetes.filter(e => !e.inet_estmodele);
    const colonnes = [
      { titre: L('Nom', 'الاسم', 'Name'), val: e => h('a', { href: lien('editeur', e.inet_enqueteid) }, e.inet_name || '—') },
      { titre: L('Statut', 'الحالة', 'Status'), val: badgeStatut },
      { titre: L('Langues', 'اللغات', 'Languages'), val: e => e.inet_langues || 'fr' },
      { titre: L('Réponses', 'الإجابات', 'Responses'), val: e => String(nb.get(e.inet_enqueteid.toLowerCase()) || 0) },
      { titre: L('Modifiée le', 'آخر تعديل', 'Modified'), val: e => dateCourte(e.modifiedon) },
      { titre: '', val: e => h('span', { class: 'ligne' },
        h('a', { href: lien('regles', e.inet_enqueteid) }, L('Règles', 'القواعد', 'Rules')),
        h('a', { href: lien('campagnes', { enquete: e.inet_enqueteid }) }, L('Campagne', 'حملة', 'Campaign')),
        h('button', { class: 'lien', onclick: ev => { ev.stopPropagation(); copier(e); } }, L('Dupliquer', 'نسخ', 'Duplicate')),
        e.inet_statut !== STATUT.Archivee ? h('button', { class: 'lien', onclick: ev => { ev.stopPropagation(); archiver(e); } }, L('Archiver', 'أرشفة', 'Archive')) : null) },
    ];
    zone.append(h('div', { class: 'carte' }, tableau(colonnes, autres)));
    if (modeles.length) {
      zone.append(h('h2', {}, L('Modèles', 'النماذج', 'Templates')),
        h('div', { class: 'grille' }, modeles.map(m => h('div', { class: 'carte pile' },
          h('strong', {}, m.inet_name), h('div', { class: 'petit' }, m.inet_categorie || ''), h('div', { class: 'petit' }, m.inet_description || ''),
          h('div', { class: 'ligne' },
            h('button', { class: 'p', onclick: () => copier(m, true) }, L('Utiliser ce modèle', 'استعمال النموذج', 'Use template')),
            h('a', { href: lien('editeur', m.inet_enqueteid) }, L('Modifier', 'تعديل', 'Edit')))))));
    }
  } catch (e) { vider(zone); erreur(e); }
}

function nouvelle() {
  const nom = texte('', { placeholder: L('Ex. : Satisfaction après intervention', 'مثال: الرضا بعد التدخل', 'E.g. Satisfaction after visit') });
  const cases = ['fr', 'ar', 'en'].map(l => h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } },
    h('input', { type: 'checkbox', value: l, checked: true, disabled: l === 'fr' }), { fr: 'Français', ar: 'العربية', en: 'English' }[l]));
  dialogue(L('Nouvelle enquête', 'استبيان جديد', 'New survey'), [
    champ(L('Nom', 'الاسم', 'Name'), nom),
    champ(L('Langues', 'اللغات', 'Languages'), h('div', { class: 'ligne' }, cases)),
  ], [
    { texte: L('Annuler', 'إلغاء', 'Cancel') },
    { texte: L('Créer', 'إنشاء', 'Create'), p: true, action: async () => {
      if (!nom.value.trim()) { message(L('Le nom est obligatoire.', 'الاسم إجباري.', 'Name is required.'), 'err'); return false; }
      const langues = cases.map(c => c.querySelector('input')).filter(i => i.checked).map(i => i.value).join(',');
      const id = await api().create('inet_enquete', {
        inet_name: nom.value.trim(), inet_langues: langues, inet_statut: STATUT.Brouillon,
        inet_validiteliensjours: 30, inet_delaisollicitationjours: 30, inet_estmodele: false,
      });
      location.href = lien('editeur', id);
    } },
  ]);
}

function copier(e, depuisModele) {
  const nom = texte(depuisModele ? e.inet_name : e.inet_name + ' (' + L('copie', 'نسخة', 'copy') + ')');
  dialogue(L('Dupliquer', 'نسخ', 'Duplicate'), [champ(L('Nom de la nouvelle enquête', 'اسم الاستبيان الجديد', 'New survey name'), nom),
    h('p', { class: 'petit' }, L('Questions, logique, réglages et règles sont copiés. La copie est un brouillon.', 'تُنسخ الأسئلة والمنطق والقواعد. النسخة مسودة.', 'Questions, logic, settings and rules are copied. The copy is a draft.'))], [
    { texte: L('Annuler', 'إلغاء', 'Cancel') },
    { texte: L('Dupliquer', 'نسخ', 'Duplicate'), p: true, action: async () => {
      const id = await dupliquer(api(), e.inet_enqueteid, nom.value.trim() || e.inet_name);
      location.href = lien('editeur', id);
    } },
  ]);
}

async function archiver(e) {
  if (!await confirmer(L('Archiver « ' + e.inet_name + ' » ? Les liens déjà envoyés restent valables jusqu\'à expiration.', 'أرشفة « ' + e.inet_name + ' »؟', 'Archive "' + e.inet_name + '"? Links already sent stay valid until they expire.'))) return;
  try { await api().update('inet_enquete', e.inet_enqueteid, { inet_statut: STATUT.Archivee }); message(L('Enquête archivée.', 'تمت الأرشفة.', 'Survey archived.'), 'ok'); afficher(); }
  catch (err) { erreur(err); }
}

afficher();
