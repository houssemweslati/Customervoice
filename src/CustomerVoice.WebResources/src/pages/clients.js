// Fiche client 360 : recherche (nom, e-mail, téléphone), consentement, scores, chronologie des invitations, réponses et retours.
import { api, formatted } from '../lib/api.js';
import { L, dateHeure, dateCourte } from '../lib/i18n.js';
import { h, page, texte, erreur, vider, chargement, entete, lien, data, tuile, etoiles, avatar, carteTete } from '../lib/ui.js';
import { filtreRechercheContact, chronologie } from '../lib/explorateur.js';
import { svgIcone } from '../lib/icones.js';
import * as V from '../lib/vues.js';

const main = page('clients', L('Clients', 'العملاء', 'Customers'));
const recherche = texte('', { type: 'search', placeholder: L('Nom, e-mail ou téléphone', 'الاسم أو البريد أو الهاتف', 'Name, e-mail or phone'), 'aria-label': L('Rechercher un client', 'بحث عن عميل', 'Search a customer') });
const resultats = h('div', { class: 'carte', style: { padding: '0' } });
const fiche = h('div', { style: { flex: '2 1 560px', minWidth: '0' } });
main.append(h('style', {}, V.CSS_EXPLORATEUR + '.cl-res button{display:block;width:100%;text-align:start;border:0;border-bottom:1px solid var(--bord);border-radius:0;padding:10px 14px;min-height:0;color:var(--txt)}'
  + '.cl-res button.sel{background:var(--sec-cont)}.cl-profil{display:flex;gap:20px;align-items:center;flex-wrap:wrap}.cl-profil .nom{font-size:22px;font-weight:600;color:#1b5e20;margin:0}'
  + '.cl-profil .id{flex:1;min-width:240px;display:flex;flex-direction:column;gap:10px}.cl-res{border-radius:var(--r);overflow:hidden}'),
  entete(L('Clients', 'العملاء', 'Customers'), L('Tout ce que le client a reçu, répondu et signalé, au même endroit.', 'كل ما تلقاه العميل وأجاب عنه في مكان واحد.', 'Everything the customer received, answered and reported, in one place.')),
  h('div', { class: 'ex-corps' },
    h('div', { style: { flex: '1 1 280px', minWidth: '0', display: 'flex', flexDirection: 'column', gap: '12px' } },
      h('label', { class: 'ligne', style: { flexWrap: 'nowrap' } }, h('span', { html: svgIcone('recherche'), style: { display: 'flex' } }), recherche), resultats),
    fiche));

let choisi = null;
let attente;
recherche.addEventListener('input', () => { clearTimeout(attente); attente = setTimeout(chercher, 350); });

async function chercher() {
  const f = filtreRechercheContact(recherche.value);
  if (!f) { vider(resultats).append(h('div', { class: 'vide' }, L('Saisissez au moins un nom, un e-mail ou un téléphone.', 'أدخل اسما أو بريدا أو هاتفا.', 'Type a name, an e-mail or a phone number.'))); return; }
  chargement(resultats);
  try {
    const rows = await api().list('contact', '$select=contactid,fullname,emailaddress1,telephone1,mobilephone&$filter=statecode eq 0 and ' + f + '&$orderby=fullname&$top=30');
    vider(resultats).append(rows.length ? h('div', { class: 'cl-res' }, rows.map(c => h('button', { class: choisi === c.contactid ? 'sel' : null, onclick: () => ouvrir(c.contactid) },
      h('div', {}, c.fullname || '—'), h('div', { class: 'petit' }, [c.emailaddress1, c.telephone1 || c.mobilephone].filter(Boolean).join(' · ')))))
      : h('div', { class: 'vide' }, L('Aucun client trouvé.', 'لا يوجد عميل.', 'No customer found.')));
  } catch (e) { vider(resultats); erreur(e); }
}

const ICONES = { invitation: 'invitations', reponse: 'reponses', retour: 'retours' };

async function ouvrir(id) {
  choisi = id;
  for (const b of resultats.querySelectorAll('button')) b.classList.remove('sel');
  chargement(fiche);
  try {
    const filtre = '&$filter=_inet_contact_value eq ' + id;
    const [c, invitations, reponses, retours] = await Promise.all([
      api().get('contact', id, ['contactid', 'fullname', 'emailaddress1', 'telephone1', 'mobilephone', 'inet_consentementenquete', 'inet_desinscrit', 'inet_desinscritle',
        'inet_langue', 'inet_dernieresollicitation', '_owningbusinessunit_value', '_ownerid_value']),
      api().list('inet_invitation', '$select=inet_invitationid,createdon,inet_statut,inet_canal,inet_motifignore,_inet_enquete_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_reponse', '$select=inet_reponseid,createdon,inet_statut,inet_canal,inet_npsbrut,inet_csatnote,inet_ces,_inet_agent_value,_inet_version_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
      api().list('inet_retour', '$select=inet_retourid,inet_name,createdon,inet_statut,inet_echeance,_ownerid_value&$orderby=createdon desc&$top=200' + filtre).catch(() => []),
    ]);
    if (!recherche.value.trim() && c.fullname) { recherche.value = c.fullname; chercher(); }
    const terminees = reponses.filter(r => r.inet_statut === 2);
    const notes = terminees.filter(r => r.inet_npsbrut != null);
    const moy = (xs, k) => { const v = xs.map(x => x[k]).filter(x => x != null); return v.length ? v.reduce((a, b) => a + Number(b), 0) / v.length : null; };
    const ouverts = retours.filter(r => r.inet_statut !== 4).length;
    const consentement = c.inet_desinscrit
      ? h('span', { class: 'badge err' }, L('Désinscrit', 'ألغى الاشتراك', 'Unsubscribed') + (c.inet_desinscritle ? ' — ' + dateCourte(c.inet_desinscritle) : ''))
      : c.inet_consentementenquete ? h('span', { class: 'badge ok' }, L('Consentement aux enquêtes', 'موافق على الاستبيانات', 'Consents to surveys'))
        : h('span', { class: 'badge att' }, L('Consentement non donné', 'لا موافقة', 'No consent recorded'));
    const info = (icone, texte) => texte ? h('span', {}, h('span', { html: svgIcone(icone, 16), style: { display: 'flex' } }), texte) : null;
    const nomPourFiltres = { contact: id, contactNom: c.fullname, tout: true };
    const derniere = notes.length ? notes[0].inet_npsbrut : null;
    const csatMoy = moy(terminees, 'inet_csatnote');
    vider(fiche).append(
      h('div', { class: 'carte cl-profil' },
        avatar(c.fullname),
        h('div', { class: 'id' },
          h('div', { class: 'ligne', style: { gap: '10px' } }, h('h2', { class: 'nom' }, c.fullname || '—'), consentement),
          h('div', { class: 'infos' },
            info('appel', c.telephone1), info('appel', c.mobilephone && c.mobilephone !== c.telephone1 ? c.mobilephone : null), info('invitations', c.emailaddress1),
            info('lieu', formatted(c, '_owningbusinessunit_value')), info('calendrier', c.inet_dernieresollicitation ? L('Sollicité le ', 'آخر دعوة ', 'Surveyed ') + dateHeure(c.inet_dernieresollicitation) : null)),
          h('div', { class: 'ligne' },
            h('a', { class: 'ic p', href: lien('reponses', nomPourFiltres) }, L('Toutes ses réponses', 'كل إجاباته', 'All their responses')),
            h('a', { class: 'ic', href: lien('invitations', nomPourFiltres) }, L('Toutes ses invitations', 'كل دعواته', 'All their invitations'))))),
      h('div', { class: 'tuiles' },
        tuile({ titre: L('Dernière note NPS', 'آخر تقييم NPS', 'Last NPS score'), valeur: derniere == null ? '—' : String(derniere), sous: notes.length ? dateCourte(notes[0].createdon) : L('aucune note', 'لا تقييم', 'no score'),
          style: 'plein', ton: derniere == null ? 'gris' : derniere >= 9 ? 'vert' : derniere >= 7 ? 'orange' : 'rouge', onActualiser: () => ouvrir(id) }),
        tuile({ titre: L('Note NPS moyenne', 'متوسط NPS', 'Average NPS score'), valeur: V.nombre(moy(notes, 'inet_npsbrut')), sous: L(notes.length + ' notes', notes.length + ' تقييمات', notes.length + ' scores'), style: 'plein', ton: 'bleu' }),
        h('div', { class: 'tuile' }, h('div', { class: 'tt' }, h('span', {}, L('Satisfaction', 'الرضا', 'Satisfaction'))),
          h('div', { class: 'v' }, csatMoy == null ? '—' : V.nombre(csatMoy), h('span', { class: 'petit', style: { fontSize: '14px', fontWeight: '400' } }, ' / 5')), etoiles(csatMoy),
          h('div', { class: 'petit' }, L('CSAT moyen', 'متوسط CSAT', 'Average CSAT'))),
        tuile({ titre: L('Réponses', 'الإجابات', 'Responses'), valeur: String(terminees.length), sous: L(invitations.length + ' invitations', invitations.length + ' دعوات', invitations.length + ' invitations'), style: 'teinte', ton: 'violet' }),
        tuile({ titre: L('Retours ouverts', 'ملاحظات مفتوحة', 'Open follow-ups'), valeur: String(ouverts), sous: L(retours.length + ' au total', 'المجموع ' + retours.length, retours.length + ' in total'), style: 'teinte', ton: ouverts ? 'rouge' : 'gris' })),
      h('div', { class: 'carte' }, carteTete(L('Chronologie', 'التسلسل الزمني', 'Timeline')),
        h('div', { class: 'frise' }, chronologie({ invitations, reponses, retours }).slice(0, 100).map(x => elementChrono(x)))));
  } catch (e) { vider(fiche); erreur(e); }
}

const TONS = { invitation: '#1e88e5', reponse: '#16a34a', retour: '#f59e0b' };

function elementChrono(x) {
  const r = x.ligne;
  const [titre, sous, href, extra] = x.type === 'invitation'
    ? [L('Invitation', 'دعوة', 'Invitation') + ' — ' + (formatted(r, '_inet_enquete_value') || ''), [formatted(r, 'inet_statut'), formatted(r, 'inet_motifignore'), formatted(r, 'inet_canal')].filter(Boolean).join(' · '),
      lien('invitations', { invitation: r.inet_invitationid }), null]
    : x.type === 'reponse'
      ? [L('Réponse', 'إجابة', 'Response') + ' — ' + (formatted(r, '_inet_version_value') || ''), [formatted(r, 'inet_statut'), formatted(r, '_inet_agent_value')].filter(Boolean).join(' · '),
        lien('reponses', { reponse: r.inet_reponseid, tout: true }), V.pastilleNps(r.inet_npsbrut)]
      : [L('Retour à traiter', 'ملاحظة', 'Follow-up') + ' — ' + (r.inet_name || ''), [formatted(r, 'inet_statut'), formatted(r, '_ownerid_value')].filter(Boolean).join(' · '),
        lien('retours', r.inet_retourid), null];
  return h('div', {}, h('span', { class: 'pt', style: { background: TONS[x.type] }, html: svgIcone(ICONES[x.type], 18) }),
    h('div', { class: 't' }, h('div', { class: 'd' }, dateHeure(x.date)), h('div', { class: 'ligne', style: { gap: '8px' } }, h('a', { href, style: { fontWeight: '600', textDecoration: 'none' } }, titre), extra),
      sous ? h('div', { class: 'petit' }, sous) : null));
}

const p = V.parametres(data());
if (p.contact) ouvrir(p.contact);
else chercher();
