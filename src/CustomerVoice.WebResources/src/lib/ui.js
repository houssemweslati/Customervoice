// Petits outils d'interface, sans framework : création d'éléments, styles communs, barre de navigation,
// messages, boîtes de dialogue (jamais alert/confirm : bloquants dans l'interface unifiée).
import { L, getLangue, setLangue, detecterLangue } from './i18n.js';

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
:root{--c:#0f6cbd;--c2:#115ea3;--fond:#f5f6f8;--bord:#d6d9de;--txt:#1f2328;--gris:#5f6b7a;--ok:#107c10;--err:#c4314b;--att:#bc4b09}
*{box-sizing:border-box}
body{margin:0;font:14px/1.45 "Segoe UI",Tahoma,Arial,sans-serif;color:var(--txt);background:var(--fond)}
header.bar{display:flex;align-items:center;gap:4px;flex-wrap:wrap;background:#fff;border-bottom:1px solid var(--bord);padding:6px 12px;position:sticky;top:0;z-index:5}
header.bar .titre{font-weight:600;margin-inline-end:12px}
header.bar a{color:var(--txt);text-decoration:none;padding:6px 10px;border-radius:4px}
header.bar a.actif,header.bar a:hover{background:#e8f1fb;color:var(--c2)}
header.bar .esp{flex:1}
main{padding:16px;max-width:1280px;margin:0 auto}
h1{font-size:20px;margin:0 0 12px} h2{font-size:16px;margin:16px 0 8px} h3{font-size:14px;margin:12px 0 6px}
.carte{background:#fff;border:1px solid var(--bord);border-radius:6px;padding:12px;margin-bottom:12px}
.grille{display:grid;gap:12px;grid-template-columns:repeat(auto-fill,minmax(260px,1fr))}
.ligne{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.pile>*+*{margin-top:8px}
label{display:block;font-size:12px;color:var(--gris);margin-bottom:2px}
input[type=text],input[type=number],input[type=url],input[type=datetime-local],input[type=date],select,textarea{font:inherit;padding:6px 8px;border:1px solid var(--bord);border-radius:4px;background:#fff;width:100%}
textarea{min-height:60px;resize:vertical}
input[dir=rtl],textarea[dir=rtl]{text-align:right}
button{font:inherit;padding:6px 12px;border:1px solid var(--bord);border-radius:4px;background:#fff;cursor:pointer}
button:hover{background:#f0f2f5} button:disabled{opacity:.5;cursor:default}
button.p{background:var(--c);border-color:var(--c);color:#fff} button.p:hover{background:var(--c2)}
button.d{color:var(--err)} button.lien{border:0;background:none;color:var(--c);padding:2px 4px}
table{border-collapse:collapse;width:100%;background:#fff}
th,td{text-align:start;padding:6px 8px;border-bottom:1px solid var(--bord);vertical-align:top}
th{font-size:12px;color:var(--gris);font-weight:600;background:#fafbfc}
tr.clic{cursor:pointer} tr.clic:hover td{background:#f5f9fe}
.badge{display:inline-block;padding:1px 8px;border-radius:10px;font-size:12px;background:#eef0f3}
.badge.ok{background:#dff6dd;color:var(--ok)} .badge.err{background:#fde7e9;color:var(--err)} .badge.att{background:#fff4ce;color:var(--att)} .badge.c{background:#e8f1fb;color:var(--c2)}
.onglets{display:flex;gap:2px;border-bottom:1px solid var(--bord);margin-bottom:12px;flex-wrap:wrap}
.onglets button{border:0;border-bottom:2px solid transparent;border-radius:0;background:none;padding:8px 14px}
.onglets button.actif{border-bottom-color:var(--c);color:var(--c2);font-weight:600}
.msg{position:fixed;inset-inline-end:16px;bottom:16px;max-width:420px;padding:10px 14px;border-radius:6px;color:#fff;background:#323130;z-index:20;white-space:pre-line}
.msg.err{background:var(--err)} .msg.ok{background:var(--ok)}
.voile{position:fixed;inset:0;background:rgba(0,0,0,.35);display:flex;align-items:center;justify-content:center;z-index:30}
.dialogue{background:#fff;border-radius:8px;padding:16px;width:min(720px,94vw);max-height:90vh;overflow:auto}
.dialogue .pied{display:flex;gap:8px;justify-content:flex-end;margin-top:16px}
.vide{color:var(--gris);padding:24px;text-align:center}
.kpi{font-size:28px;font-weight:600} .petit{font-size:12px;color:var(--gris)}
.err-liste{color:var(--err);margin:8px 0;padding-inline-start:18px}
.colonnes{display:grid;grid-template-columns:repeat(4,minmax(200px,1fr));gap:12px;overflow-x:auto}
.colonne{background:#eef0f3;border-radius:6px;padding:8px;min-height:200px}
.colonne .carte{cursor:pointer;margin-bottom:8px}
.retard{border-inline-start:4px solid var(--err)}
.barre{height:10px;background:#e8eaed;border-radius:5px;overflow:hidden}.barre>div{height:100%;background:var(--c)}
`;

/** Prépare la page : langue, sens d'écriture, styles, barre de navigation. Renvoie l'élément <main>. */
export function page(actif, titre) {
  setLangue(detecterLangue());
  document.title = titre;
  document.head.append(h('meta', { charset: 'utf-8' }), h('style', {}, CSS));
  const liens = [
    ['accueil', L('Enquêtes', 'الاستبيانات', 'Surveys')],
    ['campagnes', L('Campagnes', 'الحملات', 'Campaigns')],
    ['retours', L('Retours à traiter', 'ملاحظات للمعالجة', 'Follow-ups')],
    ['questionnaire', L('Questionnaire agent', 'استبيان الوكيل', 'Agent survey')],
    ['tableau', L('Tableau de bord', 'لوحة القيادة', 'Dashboard')],
    ['admin', L('Administration', 'الإدارة', 'Administration')],
  ];
  const lang = h('select', { style: { width: 'auto' }, onchange: e => { const u = new URL(location.href); u.searchParams.set('lang', e.target.value); location.href = u.toString(); } },
    ['fr', 'ar', 'en'].map(l => h('option', { value: l, selected: l === getLangue() }, { fr: 'Français', ar: 'العربية', en: 'English' }[l])));
  const barre = h('header', { class: 'bar' },
    h('span', { class: 'titre' }, L('Enquêtes CRM', 'استبيانات CRM', 'CRM Surveys')),
    liens.map(([p, t]) => h('a', { href: lien(p), class: p === actif ? 'actif' : null }, t)),
    h('span', { class: 'esp' }), lang);
  const main = h('main');
  document.body.append(barre, main);
  return main;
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

export function chargement(el) { vider(el).append(h('div', { class: 'vide' }, L('Chargement…', 'جار التحميل…', 'Loading…'))); }
