// Retours à traiter : tableau en colonnes (Nouveau, En cours, Client rappelé, Clôturé) et fiche de traitement.
import { api, ref, lookupId, formatted } from '../lib/api.js';
import { L, dateHeure } from '../lib/i18n.js';
import { h, page, champ, liste, erreur, message, vider, chargement, entete, puces, bouton, boutonIcone, lien, data } from '../lib/ui.js';
import { svgIcone } from '../lib/icones.js';
import { STATUT_RETOUR as S, parStatut, enRetard, indicateursRetours, restant } from '../lib/retours.js';

const main = page('retours', L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups'));
const filtres = h('div');
const kpis = h('div', { class: 'ligne', style: { gap: '24px', marginBottom: '16px' } });
const zone = h('div', { style: { flex: '1 1 640px', minWidth: '0' } });
const panneau = h('aside', { class: 'carte rt-panneau', 'aria-label': L('Détail du retour', 'تفاصيل الملاحظة', 'Follow-up detail'), hidden: true });
main.append(h('style', {}, '.rt-corps{display:flex;flex-wrap:wrap;gap:16px;align-items:flex-start}.rt-panneau{flex:0 1 360px;position:sticky;top:88px;margin:0;box-shadow:0 4px 12px rgba(0,0,0,.08);display:flex;flex-direction:column;gap:14px}'
  + '.rt-panneau[hidden]{display:none}.colonne h3{display:flex;justify-content:space-between}.colonne .carte{display:flex;flex-direction:column;gap:6px}.colonne .carte.sel{border-color:var(--c);box-shadow:inset 0 0 0 1px var(--c)}'
  + '.rt-citation{background:var(--surf-cont);border-radius:12px;padding:12px 14px}.rt-citation table{background:transparent;border:0}.rt-citation td{border:0;padding:4px 6px}'),
  entete(L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups'), L('Réponses insatisfaites à traiter dans les délais, avec rappel du client et cause racine.', 'إجابات غير راضية تُعالج في الموعد.', 'Unsatisfied answers to handle on time, with call-back and root cause.')),
  filtres, kpis, h('div', { class: 'rt-corps' }, zone, panneau));
let selection = null;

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
      vider(filtres).append(puces([['tous', L('Tous', 'الكل', 'All')], ['moi', L('Les miens', 'الخاصة بي', 'Mine')], ['retard', L('En retard', 'متأخرة', 'Overdue')]]
        .map(([cle, titre]) => ({ cle, titre })), filtre, cle => { filtre = cle; charger(); }));
    }
    const depuis = new Date(Date.now() - 30 * 864e5).toISOString();
    let f = '(inet_statut ne ' + S.Cloture + ' or inet_cloturele ge ' + depuis + ')';
    if (filtre === 'moi') f += ' and _ownerid_value eq ' + moi;
    if (filtre === 'retard') f += ' and inet_statut ne ' + S.Cloture + ' and inet_echeance lt ' + new Date().toISOString();
    const retours = await api().list('inet_retour', COLS + '&$filter=' + f + '&$orderby=inet_echeance asc');
    const k = indicateursRetours(retours);
    const kpi = (t, v, c) => h('div', {}, h('span', { style: { fontSize: '24px', color: c || null } }, v), ' ', h('span', { class: 'petit' }, t));
    vider(kpis).append(
      kpi(L('ouverts', 'مفتوحة', 'open'), String(k.ouverts)),
      kpi(L('hors délai', 'متأخرة', 'overdue'), String(k.horsDelai), k.horsDelai ? 'var(--err)' : null),
      kpi(L('clôturés dans le délai (30 j)', 'مغلقة في الموعد', 'closed on time (30 d)'), k.pctDansDelai == null ? '—' : k.pctDansDelai + ' %'));
    const g = parStatut(retours);
    vider(zone).append(h('div', { class: 'colonnes' }, [S.Nouveau, S.EnCours, S.ClientRappele, S.Cloture].map(s => h('div', { class: 'colonne' },
      h('h3', { style: { marginTop: 0 } }, h('span', {}, TITRES[s]), h('span', { class: 'petit' }, String(g[s].length))),
      g[s].map(r => h('div', { class: 'carte' + (enRetard(r) ? ' retard' : '') + (selection === r.inet_retourid ? ' sel' : ''), tabindex: '0', role: 'button',
        onclick: () => fiche(r), onkeydown: e => { if (e.key === 'Enter') fiche(r); } },
        h('strong', { style: { fontWeight: '500', fontSize: '15px' } }, formatted(r, '_inet_contact_value') || r.inet_name),
        h('div', { class: 'petit' }, formatted(r, '_inet_enquete_value') || r.inet_name),
        h('div', { class: 'ligne', style: { gap: '6px' } },
          s === S.Cloture ? (r.inet_notesuivi != null ? h('span', { class: 'badge ok' }, L('suivi ', 'متابعة ', 'follow-up ') + r.inet_notesuivi) : null)
            : h('span', { class: 'badge ' + (enRetard(r) ? 'err' : 'att') }, h('span', { html: svgIcone('horloge', 14), style: { display: 'flex', marginInlineEnd: '4px' } }), restant(r.inet_echeance)),
          r.inet_escalade ? h('span', { class: 'badge err' }, h('span', { html: svgIcone('alerte', 14), style: { display: 'flex', marginInlineEnd: '4px' } }), L('Escaladé', 'مصعّد', 'Escalated')) : null),
        h('div', { class: 'ligne petit', style: { gap: '6px' } }, h('span', { html: svgIcone('personne', 16), style: { display: 'flex' } }), formatted(r, '_ownerid_value') || '')))))));
  } catch (e) { vider(zone); erreur(e); }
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
    selection = r.inet_retourid;
    const fermer = () => { selection = null; panneau.hidden = true; vider(panneau); charger(); };
    const enregistrer = async () => {
      const s = Number(statut.value);
      if (s === S.Cloture && !cause.value) { message(L('La cause racine est obligatoire pour clôturer un retour.', 'السبب الجذري إجباري للإغلاق.', 'A root cause is required to close a follow-up.'), 'err'); return; }
      const cols = { inet_compterendu: cr.value, inet_envoyersuivi: suivi.checked };
      if (cause.value) cols.inet_causeracine = ref('inet_causeracine', cause.value);
      else if (lookupId(r, 'inet_causeracine')) cols['inet_causeracine@lookup'] = null;
      // Statut en dernier, dans la même requête : le plugin contrôle la cause racine avec les valeurs envoyées.
      if (s !== r.inet_statut) cols.inet_statut = s;
      try {
        await api().update('inet_retour', r.inet_retourid, cols);
        message(s === S.Cloture ? L('Retour clôturé.', 'تم الإغلاق.', 'Follow-up closed.') : L('Retour enregistré.', 'تم الحفظ.', 'Follow-up saved.'), 'ok');
        fermer();
      } catch (e) { erreur(e); }
    };
    vider(panneau).append(...[
      h('div', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('h2', { style: { margin: '0', flex: '1', minWidth: '0' } }, formatted(r, '_inet_contact_value') || r.inet_name),
        boutonIcone('fermer', L('Fermer', 'إغلاق', 'Close'), { onclick: fermer })),
      h('div', { class: 'ligne', style: { gap: '6px' } },
        h('span', { class: 'badge ' + (enRetard(r) ? 'err' : 'att') }, L('Échéance ', 'الموعد ', 'Due ') + dateHeure(r.inet_echeance)),
        r.inet_escalade ? h('span', { class: 'badge err' }, L('Escaladé', 'مصعّد', 'Escalated')) : null),
      h('div', { class: 'petit' }, formatted(r, '_inet_enquete_value') || r.inet_name),
      h('div', { class: 'rt-citation' }, h('div', { class: 'petit', style: { marginBottom: '4px' } }, L('Réponse du client', 'إجابة العميل', 'Customer answer')),
        lignes.length ? h('table', {}, h('tbody', {}, lignes.map(l => h('tr', {}, h('td', { class: 'petit' }, l.inet_cle), h('td', {}, l.inet_valeurtexte || (l.inet_valeurnombre ?? '')))))) : h('div', { class: 'petit' }, '—')),
      champ(L('Statut', 'الحالة', 'Status'), statut),
      champ(L('Cause racine (obligatoire pour clôturer)', 'السبب الجذري', 'Root cause (required to close)'), cause),
      champ(L('Compte rendu', 'التقرير', 'Report'), cr),
      h('label', { class: 'ligne', style: { color: 'inherit', fontSize: '14px', flexWrap: 'nowrap' } }, suivi,
        r.inet_suivienvoye ? L('Enquête de suivi envoyée', 'تم إرسال استبيان المتابعة', 'Follow-up survey sent') + (r.inet_notesuivi != null ? ' — ' + L('note ', 'التقييم ', 'score ') + r.inet_notesuivi : '')
          : L('Envoyer l\'enquête de suivi à la clôture', 'إرسال استبيان المتابعة عند الإغلاق', 'Send the follow-up survey when closing')),
      r.inet_rappelele ? h('div', { class: 'petit' }, L('Client rappelé le ', 'تم الاتصال في ', 'Called back on ') + dateHeure(r.inet_rappelele)) : null,
      h('div', { class: 'ligne', style: { justifyContent: 'flex-end' } },
        reponseId ? h('a', { href: lien('reponses', { reponse: reponseId, tout: true }) }, L('Voir la réponse', 'عرض الإجابة', 'View response')) : null,
        contactId ? h('a', { href: lien('clients', { contact: contactId }) }, L('Fiche client', 'بطاقة العميل', 'Customer profile')) : null,
        bouton(L('Enregistrer', 'حفظ', 'Save'), { icone: 'enregistrer', p: true, onclick: enregistrer }))].filter(Boolean));
    panneau.hidden = false;
    zone.querySelectorAll('.colonne .carte').forEach(c => c.classList.remove('sel'));
  } catch (e) { erreur(e); }
}

// Ouverture directe d'un retour (lien depuis Réponses ou la fiche client) : retours.html?data=<id>.
charger().then(async () => {
  const id = data();
  if (typeof id !== 'string' || !/^[0-9a-f-]{36}$/i.test(id.replace(/[{}]/g, ''))) return;
  try { fiche(await api().get('inet_retour', id.replace(/[{}]/g, ''), COLS.replace('$select=', '').split(','))); } catch (e) { erreur(e); }
});
