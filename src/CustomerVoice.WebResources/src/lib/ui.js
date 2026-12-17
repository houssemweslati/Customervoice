// Petits outils d'interface, sans framework : création d'éléments, styles communs, barre de navigation,
// messages, boîtes de dialogue (jamais alert/confirm : bloquants dans l'interface unifiée).
import { L, getLangue, setLangue, detecterLangue, choisirLangue } from './i18n.js';
import { svgIcone } from './icones.js';
import { api } from './api.js';
import { appliquerTheme, couleurValide, lireThemeOrganisation } from './theme.js';

/** h('div', {class: 'x', onclick: f}, 'texte', enfant…) */
export function h(tag, attrs, ...children) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === null || v === undefined || v === false) continue;
    if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.substring(2), v);
    else if (k === 'class') el.className = v;
    else if (k === 'style' && typeof v === 'object') Object.assign(el.style, v);
    else if (k === 'value') el.value = v;
    else if (k === 'checked') el.checked = !!v;
    else if (k === 'html') el.innerHTML = v; // réservé aux contenus produits par le code (jamais de données CRM)
    else el.setAttribute(k, v === true ? '' : v);
  }
  for (const c of children.flat(Infinity)) {
    if (c === null || c === undefined || c === false) continue;
    el.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
  return el;
}

export function vider(el) { while (el.firstChild) el.removeChild(el.firstChild); return el; }

export const CSS = `
:root{--c:#0f6cbd;--c2:#0c5aa0;--sur-c:#fff;--c-cont:#e8f1fb;--sur-c-cont:#0b3f73;--sec-cont:#e8f1fb;--sur-sec-cont:#0b3f73;
--fond:#f4f6f9;--surf:#fff;--surf-cont:#f7f8fa;--surf-haut:#eef1f5;--bord:#e3e6eb;--contour:#c8ccd2;--txt:#1b1f24;--gris:#5d6470;
--ok:#107c41;--ok-cont:#dff6e7;--err:#c4314b;--err-cont:#fde7ea;--att:#a35200;--att-cont:#fff1dc;
--ombre:0 1px 2px rgba(16,24,40,.05),0 1px 3px rgba(16,24,40,.06);--ombre2:0 8px 24px rgba(16,24,40,.12);--r:10px}
*{box-sizing:border-box}
body{margin:0;font:14px/1.5 "Segoe UI","Segoe UI Web (West European)",-apple-system,system-ui,Roboto,Tahoma,Arial,sans-serif;color:var(--txt);background:var(--fond);-webkit-font-smoothing:antialiased}
:lang(ar) body,body:lang(ar){font-family:"Segoe UI","Noto Sans Arabic",Tahoma,Arial,sans-serif}
a{color:var(--c);text-underline-offset:2px}
.appli{display:flex;min-height:100vh}
nav.rail{flex:0 0 92px;display:flex;flex-direction:column;align-items:center;gap:4px;padding:14px 0;background:var(--surf);border-inline-end:1px solid var(--bord);position:sticky;top:0;height:100vh;overflow-y:auto}
nav.rail .marque{width:48px;height:48px;border-radius:12px;background:linear-gradient(135deg,var(--c),var(--c2));color:var(--sur-c);display:flex;align-items:center;justify-content:center;margin-bottom:14px;overflow:hidden;box-shadow:0 2px 6px rgba(15,108,189,.3)}
nav.rail .marque.avec-logo{background:var(--surf);border:1px solid var(--bord);box-shadow:none}nav.rail .marque img{max-width:40px;max-height:40px}
nav.rail a{display:flex;flex-direction:column;align-items:center;gap:4px;padding:6px 0;width:84px;border-radius:8px;text-align:center;text-decoration:none;color:var(--gris);font-size:11.5px;line-height:15px;font-weight:500}
nav.rail a .pastille{display:flex;align-items:center;justify-content:center;width:38px;height:38px;border-radius:10px;background:var(--surf-cont);color:var(--gris);transition:background .15s,color .15s,box-shadow .15s}
nav.rail a:hover{color:var(--txt)}nav.rail a:hover .pastille{background:var(--c-cont);color:var(--c)}
nav.rail a.actif{color:var(--c);font-weight:600}nav.rail a.actif .pastille{background:var(--c);color:var(--sur-c);box-shadow:0 2px 6px rgba(15,108,189,.35)}
.zone{flex:1;min-width:0;display:flex;flex-direction:column}
header.haut{display:flex;align-items:center;gap:16px;flex-wrap:wrap;min-height:56px;padding:8px 24px;border-bottom:1px solid var(--bord);background:var(--surf);position:sticky;top:0;z-index:5}
header.haut .titre{font-size:17px;font-weight:600;flex:1;min-width:0;letter-spacing:-.1px}
.segment{display:flex;background:var(--surf-haut);border-radius:8px;padding:3px;gap:2px;height:36px}
.segment a{display:flex;align-items:center;gap:4px;padding:0 12px;border-radius:6px;color:var(--gris);text-decoration:none;font-weight:600;font-size:13px}
.segment a.actif{background:var(--surf);color:var(--txt);box-shadow:var(--ombre)}
main{padding:24px 28px;max-width:1400px;width:100%;margin:0}
h1{font-size:24px;line-height:32px;font-weight:600;margin:0 0 16px;letter-spacing:-.2px} h2{font-size:16px;font-weight:600;margin:20px 0 10px} h3{font-size:14px;font-weight:600;margin:12px 0 6px}
.carte{background:var(--surf);border:1px solid var(--bord);border-radius:var(--r);padding:18px 20px;margin-bottom:16px;box-shadow:var(--ombre)}
.carte>h2:first-child,.carte>.carte-tete:first-child{margin-top:0}
.carte-tete{display:flex;align-items:center;gap:8px;margin-bottom:12px}.carte-tete h2,.carte-tete .t{flex:1;margin:0;font-size:15px;font-weight:600}
.grille{display:grid;gap:16px;grid-template-columns:repeat(auto-fill,minmax(260px,1fr))}
.ligne{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.pile>*+*{margin-top:12px}
label{display:block;font-size:12px;font-weight:600;color:var(--gris);margin-bottom:4px}
input[type=text],input[type=search],input[type=number],input[type=url],input[type=email],input[type=datetime-local],input[type=date],input[type=time],select,textarea{font:inherit;font-size:14px;min-height:36px;padding:6px 10px;border:1px solid var(--contour);border-bottom-color:#8a9099;border-radius:6px;background:var(--surf);color:var(--txt);width:100%;transition:border-color .15s,box-shadow .15s}
input:hover,select:hover,textarea:hover{border-color:#9aa1ab}
input:focus,select:focus,textarea:focus{outline:none;border-color:var(--c);box-shadow:0 0 0 3px rgba(15,108,189,.15)}
input[type=checkbox],input[type=radio]{width:16px;height:16px;accent-color:var(--c);vertical-align:middle}
textarea{min-height:72px;resize:vertical}
input[dir=rtl],textarea[dir=rtl]{text-align:right}
button{font:inherit;font-size:14px;font-weight:600;min-height:34px;padding:0 14px;border:1px solid var(--contour);border-radius:6px;background:var(--surf);color:var(--txt);cursor:pointer;white-space:nowrap;transition:background .15s,border-color .15s,box-shadow .15s}
button:hover{background:var(--surf-cont);border-color:#9aa1ab} button:focus-visible,a:focus-visible{outline:2px solid var(--c);outline-offset:2px}
button:disabled{opacity:.45;cursor:default}
button.p{background:var(--c);border-color:var(--c);color:var(--sur-c);box-shadow:0 1px 2px rgba(15,108,189,.3)} button.p:hover{background:var(--c2);border-color:var(--c2)}
button.d{border-color:transparent;background:transparent;color:var(--err)} button.d:hover{background:var(--err-cont)}
button.lien{border:0;background:none;color:var(--c);padding:0 10px;min-height:32px}button.lien:hover{text-decoration:underline;background:none}
table{border-collapse:separate;border-spacing:0;width:100%;background:var(--surf);border:1px solid var(--bord);border-radius:var(--r);overflow:hidden}
th,td{text-align:start;padding:11px 14px;border-bottom:1px solid var(--bord);vertical-align:middle}
tbody tr:last-child td{border-bottom:0}
.carte table{border:0;border-radius:0}.carte:has(>table){padding:0;overflow:hidden}
td a{text-decoration:none;font-weight:600}td a:hover{text-decoration:underline}
td button.lien{min-height:28px;padding:0 6px}
th{font-size:12px;color:var(--gris);font-weight:600;background:var(--surf-cont);text-transform:none;letter-spacing:.1px}
tr.clic{cursor:pointer} tr.clic:hover td{background:#f5f9fe}
.badge{display:inline-flex;align-items:center;gap:4px;height:22px;padding:0 10px;border-radius:11px;font-size:12px;font-weight:600;background:var(--surf-haut);color:var(--txt);white-space:nowrap}
.badge.ok{background:var(--ok-cont);color:#0b5a2f} .badge.err{background:var(--err-cont);color:#9b1c34} .badge.att{background:var(--att-cont);color:#7a3d00} .badge.c{background:var(--c-cont);color:var(--sur-c-cont)}
.onglets{display:flex;gap:4px;border-bottom:1px solid var(--bord);margin-bottom:20px;flex-wrap:wrap}
.onglets button{border:0;border-bottom:3px solid transparent;border-radius:0;background:none;color:var(--gris);padding:0 12px;min-height:42px;font-weight:600}
.onglets button:hover{color:var(--txt);background:none}
.onglets button.actif{border-bottom-color:var(--c);color:var(--txt)}
.msg{position:fixed;inset-inline-start:50%;transform:translateX(-50%);bottom:24px;max-width:560px;padding:12px 16px;border-radius:8px;color:#fff;background:#242a31;z-index:20;white-space:pre-line;box-shadow:var(--ombre2)}
[dir=rtl] .msg{transform:translateX(50%)}
.msg.err{background:#9b1c34} .msg.ok{background:#0b5a2f}
.voile{position:fixed;inset:0;background:rgba(17,24,39,.4);display:flex;align-items:center;justify-content:center;z-index:30;backdrop-filter:blur(2px)}
.dialogue{background:var(--surf);border-radius:12px;padding:22px 24px;width:min(720px,94vw);max-height:90vh;overflow:auto;box-shadow:var(--ombre2)}
.dialogue>h2{font-size:20px;font-weight:600;margin:0 0 16px}
.dialogue .pied{display:flex;gap:8px;justify-content:flex-end;margin-top:24px}
.vide{color:var(--gris);padding:32px;text-align:center}
.kpi{font-size:32px;line-height:40px;font-weight:600;letter-spacing:-.5px} .petit{font-size:12px;color:var(--gris)}
.err-liste{color:var(--err);margin:8px 0;padding-inline-start:18px}
.colonnes{display:grid;grid-template-columns:repeat(4,minmax(200px,1fr));gap:14px;overflow-x:auto}
.colonne{background:var(--surf-haut);border-radius:var(--r);padding:12px;min-height:200px}
.colonne .carte{cursor:pointer;margin-bottom:10px;padding:14px;border-radius:8px}
.colonne .carte:hover{box-shadow:var(--ombre2)}
.retard{border-inline-start:4px solid var(--err)}
.barre{height:6px;background:var(--surf-haut);border-radius:3px;overflow:hidden}.barre>div{height:100%;background:var(--c);border-radius:3px}
.entete{display:flex;flex-wrap:wrap;align-items:center;gap:12px;margin-bottom:20px}.entete>div:first-child{flex:1 1 300px;min-width:0}.entete h1{margin:0}.entete .sous-titre{margin:4px 0 0;color:var(--gris)}
button.ic,a.ic{display:inline-flex;align-items:center;justify-content:center;gap:8px;padding:0 14px 0 12px}a.ic{min-height:34px;border-radius:6px;text-decoration:none;font-weight:600;color:var(--txt);background:var(--surf)}a.ic.p{background:var(--c);color:var(--sur-c);border:1px solid var(--c)}a.ic:not(.p){border:1px solid var(--contour)}
.btn-icone{width:32px;height:32px;min-height:32px;padding:0;border:0;border-radius:6px;display:inline-flex;align-items:center;justify-content:center;color:var(--gris);background:transparent;text-decoration:none}.btn-icone:hover{background:var(--surf-haut);color:var(--txt)}
.puces{display:flex;flex-wrap:wrap;gap:6px;margin-bottom:16px}.puces button{min-height:30px;border-radius:15px;padding:0 12px;color:var(--gris);font-size:13px;display:inline-flex;align-items:center;gap:6px}.puces button.actif{background:var(--c);border-color:var(--c);color:var(--sur-c)}
.pastille-ic{width:44px;height:44px;border-radius:10px;background:var(--c-cont);color:var(--c);display:flex;align-items:center;justify-content:center}
.bandeau{background:#eef5fd;border:1px solid #cfe2f7;border-top:3px solid var(--c);border-radius:var(--r);padding:14px 18px;margin-bottom:16px;color:#1b3a5c}
.tuiles{display:grid;gap:14px;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));margin-bottom:16px}
.tuile{position:relative;background:var(--surf);border:1px solid var(--bord);border-radius:var(--r);padding:16px 18px;box-shadow:var(--ombre);display:flex;flex-direction:column;gap:6px;min-height:128px;overflow:hidden}
.tuile .tt{display:flex;align-items:center;gap:8px;font-weight:600;font-size:14px}.tuile .tt span{flex:1}
.tuile .tt .btn-icone{width:26px;height:26px;min-height:26px;color:inherit;opacity:.6}.tuile .tt .btn-icone:hover{opacity:1;background:rgba(127,127,127,.15)}
.tuile .corps{border-inline-start:3px solid var(--accent,var(--c));padding-inline-start:12px;margin-top:4px}
.tuile .v{font-size:30px;line-height:38px;font-weight:600;letter-spacing:-.5px;color:var(--valeur,inherit)}
.tuile .s{font-size:13px;opacity:.85}
.tuile.cliquable{cursor:pointer;transition:transform .15s,box-shadow .15s}.tuile.cliquable:hover{transform:translateY(-1px);box-shadow:var(--ombre2)}
.tuile.plein{color:#fff;border:0;background:linear-gradient(135deg,var(--t1,#1976d2),var(--t2,#0d47a1))}.tuile.plein .corps{border-inline-start-color:rgba(255,255,255,.55)}.tuile.plein .s{opacity:.9}
.tuile.teinte{background:var(--fond-t,#f2f7fd);border-color:var(--bord-t,#d6e6f7)}
.t-bleu{--t1:#1e88e5;--t2:#0d47a1;--accent:#1e88e5;--fond-t:#eef5fd;--bord-t:#d3e4f7}
.t-vert{--t1:#26a69a;--t2:#00796b;--accent:#16a34a;--fond-t:#eefaf3;--bord-t:#cdeedb}
.t-orange{--t1:#fb8c00;--t2:#e65100;--accent:#f59e0b;--fond-t:#fff8ee;--bord-t:#fde3bd}
.t-rouge{--t1:#e53935;--t2:#b71c1c;--accent:#dc2626;--fond-t:#fdf2f2;--bord-t:#f7d4d4}
.t-violet{--t1:#7e57c2;--t2:#4527a0;--accent:#7c3aed;--fond-t:#f5f1fd;--bord-t:#e2d8f8}
.t-gris{--t1:#607d8b;--t2:#37474f;--accent:#94a3b8;--fond-t:#f6f7f9;--bord-t:#e3e6eb}
.avatar{width:72px;height:72px;border-radius:50%;flex:0 0 auto;display:flex;align-items:center;justify-content:center;font-size:26px;font-weight:600;color:#fff;background:linear-gradient(135deg,#2e7d32,#1b5e20);box-shadow:0 0 0 4px #fff,0 0 0 5px var(--bord)}
.avatar.petit-av{width:44px;height:44px;font-size:16px;box-shadow:none}
.etoiles{display:inline-flex;gap:4px;color:#f5b301;font-size:20px;line-height:1}.etoiles .off{color:#d5d9df}
.frise{position:relative;display:flex;flex-direction:column;gap:2px}
.frise>div{position:relative;display:flex;gap:14px;align-items:flex-start;padding:8px 0}
.frise>div::before{content:"";position:absolute;inset-inline-start:17px;top:44px;bottom:-10px;width:2px;background:var(--bord)}.frise>div:last-child::before{display:none}
.frise .pt{flex:0 0 36px;width:36px;height:36px;border-radius:50%;display:flex;align-items:center;justify-content:center;color:#fff;background:var(--accent,var(--c));box-shadow:0 0 0 4px var(--surf)}
.frise .pt svg{width:18px;height:18px}
.frise .t{flex:1;min-width:0}.frise .d{font-size:12px;color:var(--gris)}
.infos{display:flex;flex-wrap:wrap;gap:6px 22px;color:var(--txt)}.infos>span{display:inline-flex;align-items:center;gap:8px}.infos svg{color:var(--ok);width:16px;height:16px}
@media (max-width:640px){.appli{flex-direction:column}nav.rail{flex-direction:row;height:auto;position:static;padding:8px;overflow-x:auto;justify-content:flex-start;border-inline-end:0;border-bottom:1px solid var(--bord)}nav.rail .marque{display:none}main{padding:16px}header.haut{padding:8px 16px}}
`;

/** Prépare la page : langue, sens d'écriture, styles, barre latérale et barre du haut. Renvoie l'élément <main>. */
/** Page ouverte dans l'onglet d'un formulaire CRM (le formulaire transmet typename et id) ? */
export function dansUnFormulaire(search) {
  return new URLSearchParams(search || '').has('typename');
}

export function page(actif, titre) {
  setLangue(detecterLangue());
  document.title = titre;
  document.head.append(h('meta', { charset: 'utf-8' }), h('style', {}, CSS));
  const liens = [
    ['tableau', 'tableau', L('Tableau', 'اللوحة', 'Dashboard')],
    ['reponses', 'reponses', L('Réponses', 'الإجابات', 'Responses')],
    ['invitations', 'invitations', L('Invitations', 'الدعوات', 'Invitations')],
    ['clients', 'clients', L('Clients', 'العملاء', 'Customers')],
    ['retours', 'retours', L('Retours', 'الملاحظات', 'Follow-ups')],
    ['activite', 'activite', L('Activité', 'النشاط', 'Activity')],
    ['questionnaire', 'agent', L('Agent', 'الوكيل', 'Agent')],
    ['accueil', 'enquetes', L('Enquêtes', 'الاستبيانات', 'Surveys')],
    ['campagnes', 'campagnes', L('Campagnes', 'الحملات', 'Campaigns')],
    ['admin', 'admin', L('Admin', 'الإدارة', 'Admin')],
  ];
  const rail = h('nav', { class: 'rail', 'aria-label': L('Navigation Enquêtes CRM', 'التنقل', 'Navigation') },
    h('span', { class: 'marque', title: L('Enquêtes CRM', 'استبيانات CRM', 'CRM Surveys'), html: svgIcone('logo', 26) }),
    liens.map(([p, ico, t]) => h('a', { href: lien(p), class: p === actif ? 'actif' : null, 'aria-current': p === actif ? 'page' : null },
      h('span', { class: 'pastille', html: svgIcone(ico) }), t)));
  const langue = h('div', { class: 'segment', role: 'group', 'aria-label': L('Langue', 'اللغة', 'Language') },
    ['fr', 'ar', 'en'].map(l => {
      // Pas de ?lang= dans l'adresse : le CRM répond 500 à une web resource appelée avec un paramètre inconnu.
      const u = new URL(location.href); u.searchParams.delete('lang');
      const on = l === getLangue();
      return h('a', { href: u.toString(), class: on ? 'actif' : null, lang: l, 'aria-current': on ? 'true' : null,
        onclick: e => { e.preventDefault(); choisirLangue(l); location.replace(u.toString()); } },
        on ? h('span', { html: svgIcone('verifie', 18), style: { display: 'flex' } }) : null, { fr: 'FR', ar: 'ع', en: 'EN' }[l]);
    }));
  const haut = h('header', { class: 'haut' }, h('div', { class: 'titre' }, L('Enquêtes CRM', 'استبيانات CRM', 'CRM Surveys')), langue);
  const main = h('main');
  // Dans un formulaire CRM (questionnaire agent sur un contact ou un incident) : ni barre de navigation ni titre, la page
  // se limite à sa tâche ; les autres pages s'ouvrent depuis l'application.
  const formulaire = dansUnFormulaire(location.search);
  if (formulaire) haut.querySelector('.titre').textContent = '';
  document.body.append(h('div', { class: 'appli' + (formulaire ? ' formulaire' : '') }, formulaire ? null : rail, h('div', { class: 'zone' }, haut, main)));
  themeOrganisation(rail.querySelector('.marque'));
  return main;
}

/** Couleur et logo de l'organisation (Administration › Thème) ; la couleur mémorisée évite un changement visible au chargement. */
function themeOrganisation(marque) {
  try { const c = sessionStorage.getItem('cv.couleur'); if (couleurValide(c)) appliquerTheme(c); } catch (e) { /* stockage indisponible */ }
  lireThemeOrganisation(api()).then(t => {
    appliquerTheme(t.couleur);
    try { if (t.couleur) sessionStorage.setItem('cv.couleur', t.couleur); else sessionStorage.removeItem('cv.couleur'); } catch (e) { /* stockage indisponible */ }
    if (t.logo && marque) { marque.classList.add('avec-logo'); vider(marque).append(h('img', { src: t.logo, alt: '' })); }
  }).catch(() => { /* droits insuffisants ou CRM lent : thème par défaut */ });
}

/** Lien vers une autre page de la solution (même dossier inet_/enquetes/), avec un paramètre « data ». */
export function lien(pageName, data) {
  const params = new URLSearchParams();
  if (data) params.set('data', typeof data === 'string' ? data : JSON.stringify(data));
  const q = params.toString();
  return pageName + '.html' + (q ? '?' + q : '');
}

/** Paramètre « data » transmis à la web resource (texte brut, ou objet JSON). */
export function data() {
  const raw = new URLSearchParams(location.search).get('data');
  if (!raw) return null;
  try { return JSON.parse(raw); } catch (e) { return raw; }
}

let minuteur = null;
export function message(texte, genre = '') {
  document.querySelectorAll('.msg').forEach(m => m.remove());
  const m = h('div', { class: 'msg ' + genre, role: 'status' }, texte);
  document.body.append(m);
  clearTimeout(minuteur);
  minuteur = setTimeout(() => m.remove(), genre === 'err' ? 9000 : 3500);
}

export function erreur(e) { console.error(e); message((e && e.message) || String(e), 'err'); }

/** Boîte de dialogue. boutons : [{texte, p:true, action: async () => fermer?}] ; renvoie {fermer, corps}. */
export function dialogue(titre, contenu, boutons) {
  const voile = h('div', { class: 'voile' });
  const fermer = () => voile.remove();
  const pied = h('div', { class: 'pied' });
  for (const b of boutons) {
    const btn = h('button', { class: b.p ? 'p' : (b.d ? 'd' : null) }, b.texte);
    btn.onclick = async () => {
      btn.disabled = true;
      try { const r = b.action ? await b.action() : true; if (r !== false) fermer(); }
      catch (e) { erreur(e); }
      finally { btn.disabled = false; }
    };
    pied.append(btn);
  }
  const corps = h('div', { class: 'pile' }, contenu);
  voile.append(h('div', { class: 'dialogue', role: 'dialog' }, h('h2', {}, titre), corps, pied));
  document.body.append(voile);
  return { fermer, corps };
}

export function confirmer(texte) {
  return new Promise(resolve => dialogue(L('Confirmation', 'تأكيد', 'Confirmation'), h('p', {}, texte), [
    { texte: L('Annuler', 'إلغاء', 'Cancel'), action: () => resolve(false) },
    { texte: L('Confirmer', 'تأكيد', 'Confirm'), p: true, action: () => resolve(true) },
  ]));
}

/** Champ libellé + saisie. */
export function champ(titre, input) { return h('div', {}, h('label', {}, titre), input); }

export function texte(value, attrs = {}) { return h('input', { type: 'text', value: value ?? '', ...attrs }); }

export function liste(options, selected, attrs = {}) {
  return h('select', attrs, options.map(o => h('option', { value: o.value, selected: String(o.value) === String(selected) }, o.label)));
}

/** Saisie des trois langues d'un libellé ; renvoie {el, valeur()} */
export function saisieTrilingue(valeur, langues, { multi = false } = {}) {
  const inputs = {};
  const el = h('div', { class: 'grille', style: { gridTemplateColumns: 'repeat(auto-fill,minmax(200px,1fr))' } },
    langues.map(lg => {
      const attrs = { dir: lg === 'ar' ? 'rtl' : 'ltr', lang: lg };
      inputs[lg] = multi ? h('textarea', attrs) : h('input', { type: 'text', ...attrs });
      inputs[lg].value = (valeur && valeur[lg]) || '';
      return champ({ fr: 'Français', ar: 'العربية', en: 'English' }[lg], inputs[lg]);
    }));
  return { el, valeur: () => Object.fromEntries(['fr', 'ar', 'en'].map(lg => [lg, inputs[lg] ? inputs[lg].value.trim() : ((valeur && valeur[lg]) || '')])) };
}

/** Tableau simple. colonnes : [{titre, val: row => texte|Node}] */
export function tableau(colonnes, lignes, onclick) {
  if (!lignes.length) return h('div', { class: 'vide' }, L('Aucun élément.', 'لا توجد عناصر.', 'No items.'));
  return h('table', {},
    h('thead', {}, h('tr', {}, colonnes.map(c => h('th', {}, c.titre)))),
    h('tbody', {}, lignes.map(r => h('tr', { class: onclick ? 'clic' : null, onclick: onclick ? () => onclick(r) : null },
      colonnes.map(c => h('td', {}, c.val(r)))))));
}

/** Onglets : [{titre, rendu: el => void}] */
export function onglets(conteneur, liste, initial = 0) {
  const barre = h('div', { class: 'onglets', role: 'tablist' });
  const zone = h('div');
  const boutons = liste.map((o, i) => h('button', { role: 'tab', onclick: () => choisir(i) }, o.titre));
  barre.append(...boutons);
  conteneur.append(barre, zone);
  async function choisir(i) {
    boutons.forEach((b, j) => b.classList.toggle('actif', i === j));
    vider(zone);
    try { await liste[i].rendu(zone); } catch (e) { erreur(e); }
  }
  choisir(initial);
  return { choisir };
}

/** Bouton avec icône Material à gauche du texte. */
export function bouton(texte, { icone, p = false, onclick, titre } = {}) {
  return h('button', { class: 'ic' + (p ? ' p' : ''), onclick, title: titre }, icone ? h('span', { html: svgIcone(icone, 18), style: { display: 'flex' } }) : null, texte);
}

/** Bouton (ou lien si href) réduit à une icône ; le libellé sert d'aria-label et d'infobulle. */
export function boutonIcone(icone, libelle, { onclick, href } = {}) {
  const attrs = { class: 'btn-icone', 'aria-label': libelle, title: libelle, html: svgIcone(icone, 20) };
  return href ? h('a', { ...attrs, href }) : h('button', { ...attrs, onclick });
}

/** En-tête de page : titre, sous-titre et actions à droite. */
export function entete(titre, sousTitre, ...actions) {
  return h('div', { class: 'entete' }, h('div', {}, h('h1', {}, titre), sousTitre ? h('p', { class: 'sous-titre' }, sousTitre) : null), actions);
}

/** Puces de filtre : [{cle, titre, nombre}] ; onchange(cle). */
export function puces(filtres, actif, onchange) {
  const el = h('div', { class: 'puces', role: 'group' });
  const dessiner = (cle) => {
    vider(el).append(...filtres.map(f => h('button', { class: f.cle === cle ? 'actif' : null, 'aria-pressed': f.cle === cle ? 'true' : 'false',
      onclick: () => { dessiner(f.cle); onchange(f.cle); } },
      f.cle === cle ? h('span', { html: svgIcone('verifie', 18), style: { display: 'flex' } }) : null,
      f.titre + (f.nombre !== undefined ? ' · ' + f.nombre : ''))));
  };
  dessiner(actif);
  return el;
}

export function chargement(el) { vider(el).append(h('div', { class: 'vide' }, L('Chargement…', 'جار التحميل…', 'Loading…'))); }

/**
 * Tuile d'indicateur (style Vue 360) : style 'plein' (dégradé), 'teinte' (fond pastel + barre) ou 'standard' ;
 * ton : bleu, vert, orange, rouge, violet, gris. onActualiser ajoute le bouton ↻, onclick rend la tuile cliquable.
 */
export function tuile({ titre, valeur, sous, style = 'standard', ton = 'bleu', couleurValeur, onActualiser, onclick, titreInfo } = {}) {
  const t = h('div', { class: 'tuile ' + style + ' t-' + ton + (onclick ? ' cliquable' : ''), onclick: onclick || null, role: onclick ? 'button' : null, tabindex: onclick ? '0' : null,
    onkeydown: onclick ? e => { if (e.key === 'Enter') onclick(e); } : null, title: titreInfo || null },
    h('div', { class: 'tt' }, h('span', {}, titre),
      onActualiser ? h('button', { class: 'btn-icone', 'aria-label': L('Actualiser', 'تحديث', 'Refresh'), onclick: e => { e.stopPropagation(); onActualiser(); }, html: svgIcone('actualiser', 16) }) : null),
    h('div', { class: 'corps' }, h('div', { class: 'v', style: couleurValeur ? { color: couleurValeur } : null }, valeur == null || valeur === '' ? '—' : valeur), sous ? h('div', { class: 's' }, sous) : null));
  return t;
}

/** Note sur 5 en étoiles (demi-étoile arrondie à l'unité la plus proche). */
export function etoiles(note, max = 5) {
  const n = note == null ? 0 : Math.round(Number(note));
  return h('span', { class: 'etoiles', role: 'img', 'aria-label': note == null ? '—' : (Math.round(note * 10) / 10) + ' / ' + max },
    Array.from({ length: max }, (_, i) => h('span', { class: i < n ? null : 'off', 'aria-hidden': 'true' }, '★')));
}

/** Avatar rond avec les initiales. */
export function avatar(nom, petit) {
  const ini = String(nom || '?').trim().split(/\s+/).map(m => m[0] || '').slice(0, 2).join('').toUpperCase() || '?';
  return h('span', { class: 'avatar' + (petit ? ' petit-av' : ''), 'aria-hidden': 'true' }, ini);
}

/** En-tête de carte : titre à gauche, actions à droite. */
export function carteTete(titre, ...actions) {
  return h('div', { class: 'carte-tete' }, h('h2', {}, titre), ...actions);
}
