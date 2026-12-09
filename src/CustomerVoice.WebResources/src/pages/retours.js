// Retours à traiter : tableau en colonnes (Nouveau, En cours, Client rappelé, Clôturé) et fiche de traitement.
import { api, ref, lookupId, formatted } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, dialogue, champ, liste, erreur, message, vider, chargement } from '../lib/ui.js';
import { STATUT_RETOUR as S, parStatut, enRetard, indicateursRetours, restant } from '../lib/retours.js';

const main = page('retours', L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups'));
const filtres = h('div', { class: 'ligne' });
const kpis = h('div', { class: 'grille', style: { margin: '12px 0' } });
const zone = h('div');
main.append(h('h1', {}, L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups')), filtres, kpis, zone);

let moi = null, filtre = 'tous', causes = [];
const COLS = '$select=inet_retourid,inet_name,inet_statut,inet_echeance,inet_escalade,_inet_causeracine_value,inet_compterendu,inet_rappelele,inet_cloturele,'
  + 'inet_envoyersuivi,inet_suivienvoye,inet_notesuivi,_inet_contact_value,_inet_enquete_value,_inet_reponse_value,_ownerid_value,createdon';

const TITRES = {
  [S.Nouveau]: L('Nouveau', 'جديد', 'New'), [S.EnCours]: L('En cours', 'قيد المعالجة', 'In progress'),
  [S.ClientRappele]: L('Client rappelé', 'تم الاتصال بالعميل', 'Customer called back'), [S.Cloture]: L('Clôturé', 'مغلق', 'Closed'),
};

async function charger() {
  chargement(zone);
  try {
    if (!moi) {
      moi = (await api().whoAmI()).UserId;
      causes = await api().list('inet_causeracine', '$select=inet_causeracineid,inet_name&$filter=statecode eq 0 and inet_active eq true&$orderby=inet_name');
      vider(filtres).append(...[['tous', L('Tous', 'الكل', 'All')], ['moi', L('Les miens', 'الخاصة بي', 'Mine')], ['retard', L('En retard', 'متأخرة', 'Overdue')]]
        .map(([k, t]) => h('button', { class: k === filtre ? 'p' : null, onclick: () => { filtre = k; vider(filtres); moi = null; charger(); } }, t)));
    }
    const depuis = new Date(Date.now() - 30 * 864e5).toISOString();
    let f = '(inet_statut ne ' + S.Cloture + ' or inet_cloturele ge ' + depuis + ')';
    if (filtre === 'moi') f += ' and _ownerid_value eq ' + moi;
    if (filtre === 'retard') f += ' and inet_statut ne ' + S.Cloture + ' and inet_echeance lt ' + new Date().toISOString();
    const retours = await api().list('inet_retour', COLS + '&$filter=' + f + '&$orderby=inet_echeance asc');
    const k = indicateursRetours(retours);
    vider(kpis).append(
      h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('Ouverts', 'مفتوحة', 'Open')), h('div', { class: 'kpi' }, String(k.ouverts))),
      h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('Hors délai', 'متأخرة', 'Overdue')), h('div', { class: 'kpi', style: { color: k.horsDelai ? 'var(--err)' : null } }, String(k.horsDelai))),
      h('div', { class: 'carte' }, h('div', { class: 'petit' }, L('Clôturés dans le délai (30 j)', 'مغلقة في الموعد', 'Closed on time (30 d)')), h('div', { class: 'kpi' }, k.pctDansDelai == null ? '—' : k.pctDansDelai + ' %')));
    const g = parStatut(retours);
    vider(zone).append(h('div', { class: 'colonnes' }, [S.Nouveau, S.EnCours, S.ClientRappele, S.Cloture].map(s => h('div', { class: 'colonne' },
      h('h3', { style: { marginTop: 0 } }, TITRES[s] + ' (' + g[s].length + ')'),
      g[s].map(r => h('div', { class: 'carte' + (enRetard(r) ? ' retard' : ''), onclick: () => fiche(r) },
        h('strong', {}, formatted(r, '_inet_contact_value') || r.inet_name),
        h('div', { class: 'petit' }, r.inet_name),
        h('div', { class: 'ligne petit', style: { justifyContent: 'space-between' } },
          h('span', {}, formatted(r, '_ownerid_value') || ''),
          s === S.Cloture ? h('span', {}, r.inet_notesuivi != null ? L('suivi ', 'متابعة ', 'follow-up ') + r.inet_notesuivi : '')
            : h('span', { class: 'badge ' + (enRetard(r) ? 'err' : 'att') }, restant(r.inet_echeance))),
        r.inet_escalade ? h('span', { class: 'badge err' }, L('escaladé', 'مصعّد', 'escalated')) : null))))));
  } catch (e) { vider(zone); erreur(e); }
}

function ouvrirFiche(entity, id) {
  try {
    const x = window.parent && window.parent.Xrm ? window.parent.Xrm : window.Xrm;
    if (x && x.Navigation) return x.Navigation.openForm({ entityName: entity, entityId: id, openInNewWindow: true });
  } catch (e) { /* hors CRM */ }
  return null;
}

async function fiche(r) {
  try {
    const reponseId = lookupId(r, 'inet_reponse');
    const lignes = reponseId ? await api().list('inet_reponsequestion', '$select=inet_cle,inet_valeurtexte,inet_valeurnombre&$filter=_inet_reponse_value eq ' + reponseId + '&$orderby=inet_cle') : [];
    const statut = liste([S.Nouveau, S.EnCours, S.ClientRappele, S.Cloture].map(s => ({ value: s, label: TITRES[s] })), r.inet_statut);
    const cause = liste([{ value: '', label: '—' }].concat(causes.map(c => ({ value: c.inet_causeracineid, label: c.inet_name }))), lookupId(r, 'inet_causeracine') || '');
    const cr = h('textarea', { maxlength: 4000, style: { minHeight: '100px' } }); cr.value = r.inet_compterendu || '';
    const suivi = h('input', { type: 'checkbox', checked: r.inet_envoyersuivi, disabled: r.inet_suivienvoye });
    const contactId = lookupId(r, 'inet_contact');
    dialogue(r.inet_name, [
      h('div', { class: 'ligne' },
        contactId ? h('button', { class: 'lien', onclick: () => ouvrirFiche('contact', contactId) }, '👤 ' + (formatted(r, '_inet_contact_value') || '')) : null,
        h('span', { class: 'petit' }, formatted(r, '_inet_enquete_value') || ''),
        h('span', { class: 'badge ' + (enRetard(r) ? 'err' : 'att') }, L('Échéance ', 'الموعد ', 'Due ') + dateHeure(r.inet_echeance)),
        r.inet_escalade ? h('span', { class: 'badge err' }, L('escaladé', 'مصعّد', 'escalated')) : null),
      h('div', { class: 'carte' }, h('strong', {}, L('Réponse du client', 'إجابة العميل', 'Customer answer')),
        lignes.length ? h('table', {}, h('tbody', {}, lignes.map(l => h('tr', {}, h('td', { class: 'petit' }, l.inet_cle), h('td', {}, l.inet_valeurtexte || (l.inet_valeurnombre ?? '')))))) : h('div', { class: 'petit' }, '—')),
      h('div', { class: 'grille' }, champ(L('Statut', 'الحالة', 'Status'), statut), champ(L('Cause racine (obligatoire pour clôturer)', 'السبب الجذري', 'Root cause (required to close)'), cause)),
      champ(L('Compte rendu', 'التقرير', 'Report'), cr),
      h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px' } }, suivi,
        r.inet_suivienvoye ? L('Enquête de suivi envoyée', 'تم إرسال استبيان المتابعة', 'Follow-up survey sent') + (r.inet_notesuivi != null ? ' — ' + L('note ', 'التقييم ', 'score ') + r.inet_notesuivi : '')
          : L('Envoyer l\'enquête de suivi à la clôture', 'إرسال استبيان المتابعة عند الإغلاق', 'Send the follow-up survey when closing')),
      r.inet_rappelele ? h('div', { class: 'petit' }, L('Client rappelé le ', 'تم الاتصال في ', 'Called back on ') + dateHeure(r.inet_rappelele)) : null,
    ], [
      { texte: L('Annuler', 'إلغاء', 'Cancel') },
      { texte: L('Enregistrer', 'حفظ', 'Save'), p: true, action: async () => {
        const s = Number(statut.value);
        if (s === S.Cloture && !cause.value) { message(L('La cause racine est obligatoire pour clôturer un retour.', 'السبب الجذري إجباري للإغلاق.', 'A root cause is required to close a follow-up.'), 'err'); return false; }
        const cols = { inet_compterendu: cr.value, inet_envoyersuivi: suivi.checked };
        if (cause.value) cols.inet_causeracine = ref('inet_causeracine', cause.value);
        else if (lookupId(r, 'inet_causeracine')) cols['inet_causeracine@lookup'] = null;
        // Statut en dernier, dans la même requête : le plugin contrôle la cause racine avec les valeurs envoyées.
        if (s !== r.inet_statut) cols.inet_statut = s;
        await api().update('inet_retour', r.inet_retourid, cols);
        message(s === S.Cloture ? L('Retour clôturé.', 'تم الإغلاق.', 'Follow-up closed.') : L('Retour enregistré.', 'تم الحفظ.', 'Follow-up saved.'), 'ok');
        charger();
      } },
    ]);
  } catch (e) { erreur(e); }
}

charger();
