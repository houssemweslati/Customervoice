// Règles d'une enquête : conditions sur les réponses et action (incident, tâche, notification, retour à traiter),
// avec le journal des exécutions.
import { api, ref, lookupId, formatted } from '../lib/api.js';
import { L, lib, dateHeure } from '../lib/i18n.js';
import { h, page, data, lien, dialogue, champ, texte, liste, tableau, erreur, message, confirmer, vider, chargement, bouton, boutonIcone } from '../lib/ui.js';
import { svgIcone } from '../lib/icones.js';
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
    const ET = L(' et ', ' و ', ' and '), OU = L(' ou ', ' أو ', ' or ');
    const ton = { 1: 'err', 2: 'c', 3: 'c', 4: 'att' };
    const carte = r => {
      const p = M.parseRegle(r.inet_conditions);
      const qui = r.inet_attribution === 2 ? formatted(r, '_inet_attribueutilisateur_value') : r.inet_attribution === 3 ? formatted(r, '_inet_attribueequipe_value')
        : r.inet_typeaction === 1 && r._inet_file_value ? formatted(r, '_inet_file_value') : lib(ATTRIBUTIONS.find(a => a.v === r.inet_attribution) || ATTRIBUTIONS[0]);
      const delai = r.inet_delaiheures ? L('Délai ', 'المهلة ', 'Due in ') + r.inet_delaiheures + ' h' + (r.inet_escaladeheures ? L(', escalade après ', '، تصعيد بعد ', ', escalation after ') + r.inet_escaladeheures + ' h' : '') : null;
      return h('div', { class: 'carte rg-carte', tabindex: '0', role: 'button', 'aria-label': L('Modifier la règle ', 'تعديل القاعدة ', 'Edit rule ') + r.inet_name,
        onclick: () => editer(r), onkeydown: e => { if (e.key === 'Enter') editer(r); } },
        h('div', { class: 'ligne', style: { flexWrap: 'nowrap', gap: '12px' } },
          h('span', { class: 'pastille-ic', style: { background: 'var(--att-cont)', color: '#5a2b00', width: '40px', height: '40px' }, html: svgIcone('regle', 22) }),
          h('h3', { style: { margin: '0', flex: '1', minWidth: '0' } }, r.inet_name),
          h('span', { class: 'badge ' + (r.inet_active ? 'ok' : '') }, r.inet_active ? L('Active', 'نشطة', 'Active') : L('Inactive', 'غير نشطة', 'Inactive')),
          boutonIcone('horloge', L('Journal des exécutions', 'سجل التنفيذ', 'Run log'), { onclick: e => { e.stopPropagation(); journal(r); } }),
          boutonIcone('supprimer', L('Supprimer', 'حذف', 'Delete'), { onclick: e => { e.stopPropagation(); supprimer(r); } })),
        h('div', { class: 'rg-ligne' }, h('span', { class: 'rg-mot' }, L('SI', 'إذا', 'IF')), h('span', {}, p.conditions.map(decrireCondition).join(p.logique === 'ou' ? OU : ET) || '—')),
        h('div', { class: 'rg-ligne' }, h('span', { class: 'rg-mot' }, L('ALORS', 'إذن', 'THEN')),
          h('span', { class: 'badge ' + (ton[r.inet_typeaction] || 'c') }, lib(ACTIONS.find(a => a.v === r.inet_typeaction) || ACTIONS[0]))),
        h('div', { class: 'ligne petit', style: { gap: '16px' } },
          h('span', { class: 'ligne', style: { gap: '6px' } }, h('span', { html: svgIcone('personne', 18), style: { display: 'flex' } }), qui || '—'),
          delai ? h('span', { class: 'ligne', style: { gap: '6px' } }, h('span', { html: svgIcone('horloge', 18), style: { display: 'flex' } }), delai) : null));
    };
    vider(zone).append(
      h('style', {}, '.rg-carte{cursor:pointer;display:flex;flex-direction:column;gap:12px}.rg-carte:hover,.rg-carte:focus-visible{border-color:var(--c);outline:none}'
        + '.rg-ligne{display:flex;align-items:center;gap:12px;flex-wrap:wrap;font-size:15px}.rg-mot{font-weight:500;color:var(--gris);width:56px;font-size:13px}'),
      h('div', { class: 'entete' },
        boutonIcone('retour', L('Retour à l\'éditeur', 'العودة إلى المحرر', 'Back to editor'), { href: lien('editeur', enqueteId) }),
        h('div', { style: { flex: '1 1 300px', minWidth: '0' } }, h('h1', { style: { margin: '0' } }, L('Règles', 'القواعد', 'Rules')),
          h('p', { class: 'sous-titre' }, enquete.inet_name + ' — ' + L('actions déclenchées à chaque réponse terminée, une seule fois par réponse.', 'إجراءات تُنفَّذ مرة واحدة لكل إجابة.', 'actions run once per completed response.'))),
        bouton(L('Nouvelle règle', 'قاعدة جديدة', 'New rule'), { icone: 'ajouter', p: true, onclick: () => editer(null) })),
      regles.length ? h('div', { style: { display: 'flex', flexDirection: 'column', gap: '0' } }, regles.map(carte))
        : h('div', { class: 'carte vide' }, L('Aucune règle. Créez-en une pour agir sur les réponses insatisfaites.', 'لا توجد قواعد.', 'No rules yet.')));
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
      boutonIcone('fermer', L('Retirer la condition', 'إزالة الشرط', 'Remove condition'), { onclick: () => { conds.splice(i, 1); rendreConds(); } }))));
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
