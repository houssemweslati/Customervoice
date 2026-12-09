// Règles d'une enquête : conditions sur les réponses et action (incident, tâche, notification, retour à traiter),
// avec le journal des exécutions.
import { api, ref, lookupId, formatted } from '../lib/api.js';
import { L, lib, dateHeure } from '../lib/i18n.js';
import { h, page, data, lien, dialogue, champ, texte, liste, tableau, erreur, message, confirmer, vider, chargement } from '../lib/ui.js';
import * as M from '../lib/model.js';
import { saisieCondition, decrireCondition } from '../lib/conditions.js';
import { chargerEnquete, chargerQuestions } from '../lib/enquetes.js';

const enqueteId = data();
const main = page('accueil', L('Règles', 'القواعد', 'Rules'));
const zone = h('div');
main.append(zone);

const ACTIONS = [
  { v: 1, fr: 'Créer un incident', ar: 'إنشاء حادثة', en: 'Create a case' },
  { v: 2, fr: 'Créer une tâche', ar: 'إنشاء مهمة', en: 'Create a task' },
  { v: 3, fr: 'Envoyer une notification', ar: 'إرسال إشعار', en: 'Send a notification' },
  { v: 4, fr: 'Créer un retour à traiter', ar: 'إنشاء ملاحظة للمعالجة', en: 'Create a follow-up' },
];
const ATTRIBUTIONS = [
  { v: 1, fr: 'Propriétaire du contact', ar: 'مالك جهة الاتصال', en: 'Contact owner' },
  { v: 2, fr: 'Utilisateur', ar: 'مستخدم', en: 'User' },
  { v: 3, fr: 'Équipe', ar: 'فريق', en: 'Team' },
];

let enquete, questions, utilisateurs = [], equipes = [], files = [];

async function charger() {
  chargement(zone);
  try {
    if (!enqueteId) throw new Error(L('Aucune enquête indiquée.', 'لم يتم تحديد استبيان.', 'No survey specified.'));
    [enquete, questions, utilisateurs, equipes, files] = await Promise.all([
      chargerEnquete(api(), enqueteId), chargerQuestions(api(), enqueteId),
      api().list('systemuser', '$select=systemuserid,fullname&$filter=isdisabled eq false and accessmode ne 3 and accessmode ne 5&$orderby=fullname'),
      api().list('team', '$select=teamid,name&$orderby=name'),
      api().list('queue', '$select=queueid,name&$filter=statecode eq 0&$orderby=name'),
    ]);
    const regles = await api().list('inet_regle', '$select=inet_regleid,inet_name,inet_conditions,inet_typeaction,inet_titremodele,_inet_file_value,inet_priorite,_inet_destinataire_value,inet_active,'
      + 'inet_delaiheures,inet_attribution,_inet_attribueutilisateur_value,_inet_attribueequipe_value,inet_escaladeheures,_inet_escaladeutilisateur_value'
      + '&$filter=_inet_enquete_value eq ' + enqueteId + '&$orderby=inet_name');
    vider(zone).append(
      h('div', { class: 'ligne', style: { justifyContent: 'space-between' } },
        h('div', {}, h('h1', { style: { marginBottom: 0 } }, L('Règles', 'القواعد', 'Rules')), h('a', { href: lien('editeur', enqueteId) }, '← ' + enquete.inet_name)),
        h('button', { class: 'p', onclick: () => editer(null) }, L('Nouvelle règle', 'قاعدة جديدة', 'New rule'))),
      h('p', { class: 'petit' }, L('Chaque règle est évaluée une fois par réponse terminée. Une règle vraie n\'est jamais exécutée deux fois pour la même réponse.',
        'تُقيَّم كل قاعدة مرة لكل إجابة.', 'Each rule is evaluated once per completed response and never runs twice for the same response.')),
      h('div', { class: 'carte', style: { padding: 0 } }, tableau([
        { titre: L('Nom', 'الاسم', 'Name'), val: r => r.inet_name },
        { titre: L('Si', 'إذا', 'If'), val: r => { const p = M.parseRegle(r.inet_conditions); return p.conditions.map(decrireCondition).join(p.logique === 'ou' ? L(' ou ', ' أو ', ' or ') : L(' et ', ' و ', ' and ')); } },
        { titre: L('Alors', 'إذن', 'Then'), val: r => lib(ACTIONS.find(a => a.v === r.inet_typeaction) || ACTIONS[0]) },
        { titre: L('Active', 'نشطة', 'Active'), val: r => h('span', { class: 'badge ' + (r.inet_active ? 'ok' : '') }, r.inet_active ? L('oui', 'نعم', 'yes') : L('non', 'لا', 'no')) },
        { titre: '', val: r => h('span', { class: 'ligne' },
          h('button', { class: 'lien', onclick: e => { e.stopPropagation(); journal(r); } }, L('Journal', 'السجل', 'Log')),
          h('button', { class: 'lien d', onclick: e => { e.stopPropagation(); supprimer(r); } }, L('Supprimer', 'حذف', 'Delete'))) },
      ], regles, r => editer(r))));
  } catch (e) { vider(zone); erreur(e); }
}

function choixRecherche(items, idKey, labelKey, selected) {
  return liste([{ value: '', label: '—' }].concat(items.map(x => ({ value: x[idKey], label: x[labelKey] }))), selected || '');
}

function editer(r) {
  const regle = r ? M.parseRegle(r.inet_conditions) : { logique: 'et', conditions: [{ champ: '', op: 'inferieurOuEgal', valeur: '' }] };
  const nom = texte(r ? r.inet_name : '');
  const active = h('input', { type: 'checkbox', checked: r ? r.inet_active : true });
  const logique = liste([{ value: 'et', label: L('toutes les conditions', 'كل الشروط', 'all conditions') }, { value: 'ou', label: L('au moins une condition', 'شرط واحد على الأقل', 'any condition') }], regle.logique);
  const dispo = M.champs(questions, { regle: true });
  const conds = regle.conditions.map(c => saisieCondition(dispo, c, { vide: false }));
  const zoneConds = h('div', { class: 'pile' });
  const rendreConds = () => {
    vider(zoneConds);
    conds.forEach((c, i) => zoneConds.append(h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('div', { style: { flex: 1 } }, c.el),
      h('button', { class: 'lien d', onclick: () => { conds.splice(i, 1); rendreConds(); } }, '✕'))));
    zoneConds.append(h('button', { class: 'lien', onclick: () => { conds.push(saisieCondition(dispo, null, { vide: false })); rendreConds(); } }, '+ ' + L('Condition', 'شرط', 'Condition')));
  };
  rendreConds();

  const type = liste(ACTIONS.map(a => ({ value: a.v, label: lib(a) })), r ? r.inet_typeaction : 1);
  const titre = texte(r ? r.inet_titremodele : '', { placeholder: L('Réponse à l\'enquête {enquete} — {contact}', 'رد على {enquete} — {contact}', 'Response to {enquete} — {contact}') });
  const file = choixRecherche(files, 'queueid', 'name', r && lookupId(r, 'inet_file'));
  const priorite = liste([{ value: '', label: '—' }, { value: 1, label: L('Haute', 'عالية', 'High') }, { value: 2, label: L('Normale', 'عادية', 'Normal') }, { value: 3, label: L('Basse', 'منخفضة', 'Low') }], r ? r.inet_priorite : '');
  const dest = choixRecherche(utilisateurs, 'systemuserid', 'fullname', r && lookupId(r, 'inet_destinataire'));
  const delai = h('input', { type: 'number', min: 1, value: r && r.inet_delaiheures ? r.inet_delaiheures : 24 });
  const attribution = liste(ATTRIBUTIONS.map(a => ({ value: a.v, label: lib(a) })), r ? (r.inet_attribution || 1) : 1);
  const attUser = choixRecherche(utilisateurs, 'systemuserid', 'fullname', r && lookupId(r, 'inet_attribueutilisateur'));
  const attTeam = choixRecherche(equipes, 'teamid', 'name', r && lookupId(r, 'inet_attribueequipe'));
  const escH = h('input', { type: 'number', min: 0, value: r && r.inet_escaladeheures != null ? r.inet_escaladeheures : '' });
  const escUser = choixRecherche(utilisateurs, 'systemuserid', 'fullname', r && lookupId(r, 'inet_escaladeutilisateur'));
  const zoneAction = h('div', { class: 'grille' });
  const majAction = () => {
    vider(zoneAction);
    const t = Number(type.value);
    zoneAction.append(champ(L('Titre ({contact} et {enquete} sont remplacés)', 'العنوان', 'Title ({contact} and {enquete} are replaced)'), titre));
    if (t === 1) zoneAction.append(champ(L('File d\'attente', 'قائمة الانتظار', 'Queue'), file), champ(L('Priorité', 'الأولوية', 'Priority'), priorite));
    if (t === 2 || t === 3) zoneAction.append(champ(t === 2 ? L('Attribuée à', 'مسندة إلى', 'Assigned to') : L('Destinataire', 'المستلم', 'Recipient'), dest));
    if (t === 4) {
      zoneAction.append(champ(L('Délai de traitement (heures)', 'مهلة المعالجة (ساعات)', 'Handling time (hours)'), delai), champ(L('Attribuer à', 'إسناد إلى', 'Assign to'), attribution));
      const a = Number(attribution.value);
      if (a === 2) zoneAction.append(champ(L('Utilisateur', 'المستخدم', 'User'), attUser));
      if (a === 3) zoneAction.append(champ(L('Équipe', 'الفريق', 'Team'), attTeam));
      zoneAction.append(champ(L('Escalade après l\'échéance (heures)', 'التصعيد بعد الموعد (ساعات)', 'Escalate after due date (hours)'), escH), champ(L('Escalader vers', 'التصعيد إلى', 'Escalate to'), escUser));
    }
  };
  type.onchange = majAction; attribution.onchange = majAction; majAction();

  const erreurs = h('ul', { class: 'err-liste' });
  dialogue(r ? r.inet_name : L('Nouvelle règle', 'قاعدة جديدة', 'New rule'), [
    h('div', { class: 'grille' }, champ(L('Nom', 'الاسم', 'Name'), nom), h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px', marginTop: '18px' } }, active, L('Active', 'نشطة', 'Active'))),
    h('div', { class: 'carte pile' }, h('div', { class: 'ligne' }, h('strong', {}, L('Si', 'إذا', 'If')), logique), zoneConds),
    h('div', { class: 'carte pile' }, h('div', { class: 'ligne' }, h('strong', {}, L('Alors', 'إذن', 'Then')), type), zoneAction),
    erreurs,
  ], [
    { texte: L('Annuler', 'إلغاء', 'Cancel') },
    { texte: L('Enregistrer', 'حفظ', 'Save'), p: true, action: async () => {
      const cs = conds.map(c => c.valeur()).filter(Boolean);
      const t = Number(type.value);
      const errs = [];
      if (!nom.value.trim()) errs.push(L('Le nom est obligatoire.', 'الاسم إجباري.', 'Name is required.'));
      if (!cs.length) errs.push(L('Ajoutez au moins une condition.', 'أضف شرطا واحدا على الأقل.', 'Add at least one condition.'));
      if (cs.some(c => c.valeur === '')) errs.push(L('Chaque condition doit avoir une valeur.', 'لكل شرط قيمة.', 'Each condition needs a value.'));
      if (t === 3 && !dest.value) errs.push(L('Choisissez le destinataire de la notification.', 'اختر المستلم.', 'Choose the notification recipient.'));
      if (t === 4 && Number(attribution.value) === 2 && !attUser.value) errs.push(L('Choisissez l\'utilisateur.', 'اختر المستخدم.', 'Choose the user.'));
      if (t === 4 && Number(attribution.value) === 3 && !attTeam.value) errs.push(L('Choisissez l\'équipe.', 'اختر الفريق.', 'Choose the team.'));
      vider(erreurs).append(...errs.map(x => h('li', {}, x)));
      if (errs.length) return false;
      const cols = {
        inet_name: nom.value.trim(), inet_active: active.checked, inet_conditions: M.serializeRegle({ logique: logique.value, conditions: cs }),
        inet_typeaction: t, inet_titremodele: titre.value.trim() || null,
        inet_priorite: t === 1 && priorite.value ? Number(priorite.value) : null,
        inet_delaiheures: t === 4 ? Number(delai.value) || 24 : null, inet_attribution: t === 4 ? Number(attribution.value) : null,
        inet_escaladeheures: t === 4 && escH.value !== '' ? Number(escH.value) : null,
      };
      const lk = (col, entity, val) => {
        if (val) cols[col] = ref(entity, val);
        else if (r && lookupId(r, col)) cols[col + '@lookup'] = null;
      };
      lk('inet_file', 'queue', t === 1 ? file.value : '');
      lk('inet_destinataire', 'systemuser', t === 2 || t === 3 ? dest.value : '');
      lk('inet_attribueutilisateur', 'systemuser', t === 4 && Number(attribution.value) === 2 ? attUser.value : '');
      lk('inet_attribueequipe', 'team', t === 4 && Number(attribution.value) === 3 ? attTeam.value : '');
      lk('inet_escaladeutilisateur', 'systemuser', t === 4 ? escUser.value : '');
      if (r) await api().update('inet_regle', r.inet_regleid, cols);
      else await api().create('inet_regle', { ...cols, inet_enquete: ref('inet_enquete', enqueteId) });
      message(L('Règle enregistrée.', 'تم الحفظ.', 'Rule saved.'), 'ok');
      charger();
    } },
  ]);
}

async function journal(r) {
  try {
    const lignes = await api().list('inet_regleexecution', '$select=inet_resultat,inet_enregistrementcree,inet_erreur,createdon,_inet_reponse_value'
      + '&$filter=_inet_regle_value eq ' + r.inet_regleid + '&$orderby=createdon desc&$top=100');
    dialogue(L('Journal : ', 'السجل: ', 'Log: ') + r.inet_name, tableau([
      { titre: L('Date', 'التاريخ', 'Date'), val: x => dateHeure(x.createdon) },
      { titre: L('Résultat', 'النتيجة', 'Result'), val: x => h('span', { class: 'badge ' + (x.inet_resultat === 1 ? 'ok' : x.inet_resultat === 2 ? 'err' : 'att') }, formatted(x, 'inet_resultat') || '') },
      { titre: L('Détail', 'التفاصيل', 'Detail'), val: x => x.inet_erreur || x.inet_enregistrementcree || '' },
    ], lignes), [{ texte: L('Fermer', 'إغلاق', 'Close'), p: true }]);
  } catch (e) { erreur(e); }
}

async function supprimer(r) {
  if (!await confirmer(L('Supprimer la règle « ' + r.inet_name + ' » ?', 'حذف القاعدة؟', 'Delete rule "' + r.inet_name + '"?'))) return;
  try { await api().remove('inet_regle', r.inet_regleid); charger(); } catch (e) { erreur(e); }
}

charger();
