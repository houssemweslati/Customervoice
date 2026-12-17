// Petits outils d'interface, sans framework : création d'éléments, styles communs, barre de navigation,
// messages, boîtes de dialogue (jamais alert/confirm : bloquants dans l'interface unifiée).
import { L, getLangue, setLangue, detecterLangue } from './i18n.js';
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
:root{--c:#0b57d0;--c2:#0842a0;--sur-c:#fff;--c-cont:#d3e3fd;--sur-c-cont:#041e49;--sec-cont:#c2e7ff;--sur-sec-cont:#001d35;
--fond:#f8fafd;--surf:#fff;--surf-cont:#f0f4f9;--surf-haut:#e9eef6;--bord:#e1e3e1;--contour:#747775;--txt:#1f1f1f;--gris:#444746;
--ok:#146c2e;--ok-cont:#c4eed0;--err:#b3261e;--err-cont:#f9dedc;--att:#8c4a00;--att-cont:#ffdcc1}
*{box-sizing:border-box}
body{margin:0;font:14px/1.5 Roboto,"Segoe UI",system-ui,-apple-system,Tahoma,Arial,sans-serif;color:var(--txt);background:var(--fond)}
:lang(ar) body,body:lang(ar){font-family:"Noto Sans Arabic","Segoe UI",Tahoma,Arial,sans-serif}
a{color:var(--c)}
.appli{display:flex;min-height:100vh}
nav.rail{flex:0 0 88px;display:flex;flex-direction:column;align-items:center;gap:12px;padding:16px 0;background:var(--surf-cont);position:sticky;top:0;height:100vh;overflow-y:auto}
nav.rail .marque{width:56px;height:56px;border-radius:16px;background:var(--c);color:var(--sur-c);display:flex;align-items:center;justify-content:center;margin-bottom:12px;overflow:hidden}
nav.rail .marque.avec-logo{background:var(--surf);border:1px solid var(--bord)}nav.rail .marque img{max-width:48px;max-height:48px}
nav.rail a{display:flex;flex-direction:column;align-items:center;gap:4px;min-height:56px;width:80px;text-align:center;text-decoration:none;color:var(--txt);font-size:12px;line-height:16px}
nav.rail a .pastille{display:flex;align-items:center;justify-content:center;width:56px;height:32px;border-radius:16px;color:var(--gris);transition:background .15s}
nav.rail a:hover .pastille{background:var(--surf-haut)}
nav.rail a.actif{font-weight:500}nav.rail a.actif .pastille{background:var(--sec-cont);color:var(--sur-sec-cont)}
.zone{flex:1;min-width:0;display:flex;flex-direction:column}
header.haut{display:flex;align-items:center;gap:16px;flex-wrap:wrap;padding:12px 24px;border-bottom:1px solid var(--bord);background:var(--fond);position:sticky;top:0;z-index:5}
header.haut .titre{font-size:22px;flex:1;min-width:0}
.segment{display:flex;border:1px solid var(--contour);border-radius:20px;overflow:hidden;height:40px}
.segment a{display:flex;align-items:center;gap:4px;padding:0 14px;color:var(--txt);text-decoration:none;font-weight:500}
.segment a+a{border-inline-start:1px solid var(--contour)}.segment a.actif{background:var(--sec-cont);color:var(--sur-sec-cont)}
main{padding:24px;max-width:1352px;width:100%;margin:0}
h1{font-size:28px;line-height:36px;font-weight:400;margin:0 0 16px} h2{font-size:18px;font-weight:500;margin:20px 0 10px} h3{font-size:15px;font-weight:500;margin:12px 0 6px}
.carte{background:var(--surf);border:1px solid var(--bord);border-radius:16px;padding:20px;margin-bottom:16px}
.grille{display:grid;gap:16px;grid-template-columns:repeat(auto-fill,minmax(260px,1fr))}
.ligne{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.pile>*+*{margin-top:12px}
label{display:block;font-size:12px;color:var(--gris);margin-bottom:4px}
input[type=text],input[type=search],input[type=number],input[type=url],input[type=email],input[type=datetime-local],input[type=date],input[type=time],select,textarea{font:inherit;font-size:14px;min-height:40px;padding:8px 12px;border:1px solid var(--contour);border-radius:4px;background:var(--surf);color:var(--txt);width:100%}
input:focus,select:focus,textarea:focus{outline:none;border-color:var(--c);box-shadow:inset 0 0 0 1px var(--c)}
input[type=checkbox],input[type=radio]{width:18px;height:18px;accent-color:var(--c);vertical-align:middle}
textarea{min-height:72px;resize:vertical}
input[dir=rtl],textarea[dir=rtl]{text-align:right}
button{font:inherit;font-size:14px;font-weight:500;min-height:36px;padding:0 16px;border:1px solid var(--contour);border-radius:18px;background:transparent;color:var(--c);cursor:pointer;white-space:nowrap}
button:hover{background:rgba(11,87,208,.08)} button:focus-visible,a:focus-visible{outline:2px solid var(--c);outline-offset:2px}
button:disabled{opacity:.38;cursor:default}
button.p{background:var(--c);border-color:var(--c);color:var(--sur-c)} button.p:hover{background:var(--c2);box-shadow:0 1px 3px rgba(0,0,0,.2)}
button.d{border-color:transparent;color:var(--err)} button.d:hover{background:rgba(179,38,30,.08)}
button.lien{border:0;background:none;color:var(--c);padding:0 12px;min-height:36px}
table{border-collapse:separate;border-spacing:0;width:100%;background:var(--surf);border:1px solid var(--bord);border-radius:16px;overflow:hidden}
th,td{text-align:start;padding:12px 16px;border-bottom:1px solid var(--bord);vertical-align:middle}
tbody tr:last-child td{border-bottom:0}
.carte table{border:0;border-radius:0}.carte:has(>table){padding:0;overflow:hidden}
td a{text-decoration:none;font-weight:500}td a:hover{text-decoration:underline}
td button.lien{min-height:32px;padding:0 8px}
th{font-size:13px;color:var(--gris);font-weight:500;background:var(--surf-cont)}
tr.clic{cursor:pointer} tr.clic:hover td{background:#f3f6fc}
.badge{display:inline-flex;align-items:center;height:24px;padding:0 10px;border-radius:8px;font-size:12px;font-weight:500;background:var(--surf-haut);color:var(--txt);white-space:nowrap}
.badge.ok{background:var(--ok-cont);color:#0a3818} .badge.err{background:var(--err-cont);color:#8c1d18} .badge.att{background:var(--att-cont);color:#5a2b00} .badge.c{background:var(--c-cont);color:var(--sur-c-cont)}
.onglets{display:flex;gap:0;border-bottom:1px solid var(--bord);margin-bottom:20px;flex-wrap:wrap}
.onglets button{border:0;border-bottom:3px solid transparent;border-radius:0;background:none;color:var(--gris);padding:0 16px;min-height:44px}
.onglets button:hover{background:var(--surf-cont)}
.onglets button.actif{border-bottom-color:var(--c);color:var(--c)}
.msg{position:fixed;inset-inline-start:50%;transform:translateX(-50%);bottom:24px;max-width:560px;padding:14px 16px;border-radius:8px;color:#f2f2f2;background:#313033;z-index:20;white-space:pre-line;box-shadow:0 4px 12px rgba(0,0,0,.25)}
[dir=rtl] .msg{transform:translateX(50%)}
.msg.err{background:#8c1d18} .msg.ok{background:#0a3818}
.voile{position:fixed;inset:0;background:rgba(0,0,0,.32);display:flex;align-items:center;justify-content:center;z-index:30}
.dialogue{background:var(--surf-cont);border-radius:24px;padding:20px;width:min(720px,94vw);max-height:90vh;overflow:auto;box-shadow:0 8px 24px rgba(0,0,0,.2)}
.dialogue>h2{font-size:24px;font-weight:400;margin:0 0 16px}
.dialogue .pied{display:flex;gap:8px;justify-content:flex-end;margin-top:24px}
.vide{color:var(--gris);padding:32px;text-align:center}
.kpi{font-size:36px;line-height:44px;font-weight:400} .petit{font-size:12px;color:var(--gris)}
.err-liste{color:var(--err);margin:8px 0;padding-inline-start:18px}
.colonnes{display:grid;grid-template-columns:repeat(4,minmax(190px,1fr));gap:12px;overflow-x:auto}
.colonne{background:var(--surf-cont);border-radius:16px;padding:12px;min-height:200px}
.colonne .carte{cursor:pointer;margin-bottom:10px;padding:14px;border-radius:12px}
.colonne .carte:hover{box-shadow:0 1px 3px rgba(0,0,0,.15)}
.retard{border-inline-start:4px solid var(--err)}
.barre{height:4px;background:var(--c-cont);border-radius:2px;overflow:hidden}.barre>div{height:100%;background:var(--c)}
.entete{display:flex;flex-wrap:wrap;align-items:center;gap:12px;margin-bottom:20px}.entete>div:first-child{flex:1 1 300px;min-width:0}.entete h1{margin:0}.entete .sous-titre{margin:4px 0 0;color:var(--gris)}
button.ic,a.ic{display:inline-flex;align-items:center;justify-content:center;gap:8px;padding:0 20px 0 16px}a.ic{min-height:40px;border-radius:20px;text-decoration:none;font-weight:500}a.ic.p{background:var(--c);color:var(--sur-c)}a.ic:not(.p){border:1px solid var(--contour)}
.btn-icone{width:40px;height:40px;min-height:40px;padding:0;border:0;border-radius:20px;display:inline-flex;align-items:center;justify-content:center;color:var(--gris);background:transparent;text-decoration:none}.btn-icone:hover{background:var(--surf-haut);color:var(--txt)}
.puces{display:flex;flex-wrap:wrap;gap:8px;margin-bottom:16px}.puces button{min-height:32px;border-radius:8px;padding:0 12px;color:var(--gris);font-size:14px;display:inline-flex;align-items:center;gap:6px}.puces button.actif{background:var(--sec-cont);border-color:var(--sec-cont);color:var(--sur-sec-cont)}
.pastille-ic{width:48px;height:48px;border-radius:12px;background:var(--c-cont);color:var(--sur-c-cont);display:flex;align-items:center;justify-content:center}
@media (max-width:640px){.appli{flex-direction:column}nav.rail{flex-direction:row;height:auto;position:static;padding:8px;overflow-x:auto;justify-content:flex-start}nav.rail .marque{display:none}main{padding:16px}header.haut{padding:8px 16px}}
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
      const u = new URL(location.href); u.searchParams.set('lang', l);
      const on = l === getLangue();
      return h('a', { href: u.toString(), class: on ? 'actif' : null, lang: l, 'aria-current': on ? 'true' : null },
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
  const lang = new URLSearchParams(location.search).get('lang');
  if (lang) params.set('lang', lang);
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
