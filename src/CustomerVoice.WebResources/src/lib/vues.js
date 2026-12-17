// Éléments communs aux explorateurs : panneau de détail, pagination, export CSV, pastilles de score, listes de référence.
import { api, formatted } from './api.js';
import { L, dateHeure } from './i18n.js';
import { h, vider, liste, message } from './ui.js';
import { categorieNps, csv } from './explorateur.js';

export const CSS_EXPLORATEUR = '.ex-filtres{display:grid;grid-template-columns:repeat(auto-fill,minmax(160px,1fr));gap:12px;margin-bottom:12px;align-items:end}'
  + '.ex-actions{display:flex;flex-wrap:wrap;gap:8px;align-items:center;justify-content:space-between;margin-bottom:12px}'
  + '.ex-corps{display:flex;flex-wrap:wrap;gap:16px;align-items:flex-start}.ex-liste{flex:1 1 560px;min-width:0}'
  + '.ex-liste .carte{padding:0;overflow-x:auto}.ex-liste tr.sel td{background:var(--sec-cont)}'
  + '.ex-panneau{flex:0 1 380px;position:sticky;top:72px;margin:0;box-shadow:0 4px 12px rgba(0,0,0,.08);display:flex;flex-direction:column;gap:12px;max-height:calc(100vh - 96px);overflow-y:auto}'
  + '.ex-panneau[hidden]{display:none}.ex-panneau h3{margin:0}.ex-dl{display:grid;grid-template-columns:auto 1fr;gap:4px 16px;margin:0}.ex-dl dt{color:var(--gris)}.ex-dl dd{margin:0;min-width:0;overflow-wrap:anywhere}'
  + '.ex-qr{border-top:1px solid var(--bord);padding-top:8px}.ex-qr .q{color:var(--gris);font-size:13px}.ex-qr .r{white-space:pre-wrap}'
  + '.ex-pages{display:flex;gap:8px;align-items:center;justify-content:flex-end;padding:8px 12px}'
  + '.ex-kpis{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:12px;margin-bottom:16px}.ex-kpis .carte{margin:0}.ex-kpis .v{font-size:26px;line-height:32px}'
  + '.nps-promoteur{background:#c4eed0;color:#0b5a26}.nps-passif{background:#fdefc3;color:#6b4e00}.nps-detracteur{background:#ffdad6;color:#93000a}'
  + '.ex-case{display:flex;gap:8px;align-items:center;min-height:40px}';

/** Paramètres de la page (data=JSON) dont les identifiants sont des GUID valides ; les autres identifiants sont ignorés. */
export function parametres(brut) {
  const p = brut && typeof brut === 'object' ? { ...brut } : {};
  for (const k of ['reponse', 'invitation', 'contact', 'compte', 'agent', 'enquete', 'campagne']) {
    if (p[k] != null && !/^\{?[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\}?$/i.test(String(p[k]))) delete p[k];
    else if (p[k] != null) p[k] = String(p[k]).replace(/[{}]/g, '');
  }
  return p;
}

/** Pastille de note NPS colorée selon la catégorie (promoteur, passif, détracteur). */
export function pastilleNps(note) {
  const c = categorieNps(note);
  if (!c) return h('span', { class: 'petit' }, '—');
  const titre = { promoteur: L('Promoteur', 'مروّج', 'Promoter'), passif: L('Passif', 'محايد', 'Passive'), detracteur: L('Détracteur', 'منتقد', 'Detractor') }[c];
  return h('span', { class: 'badge nps-' + c, title: titre }, String(note));
}

export const nombre = v => v == null || v === '' ? '—' : String(Math.round(Number(v) * 10) / 10);

/** Pagination : « 1–50 sur 1 248 » + précédent / suivant. */
export function pagination(etat, aller) {
  const debut = (etat.page - 1) * etat.taille + 1, fin = debut + etat.lignes - 1;
  const txt = etat.lignes ? debut + '–' + fin + (etat.total != null ? ' ' + L('sur', 'من', 'of') + ' ' + etat.total.toLocaleString() : '') : '';
  return h('div', { class: 'ex-pages' }, h('span', { class: 'petit' }, txt),
    h('button', { disabled: etat.page <= 1, onclick: () => aller(etat.page - 1) }, L('Précédent', 'السابق', 'Previous')),
    h('button', { disabled: !etat.plus, onclick: () => aller(etat.page + 1) }, L('Suivant', 'التالي', 'Next')));
}

/** Lit toutes les pages d'une requête (au plus « max » lignes) pour l'export. */
export async function toutesLesLignes(entite, construire, max = 5000) {
  const lignes = [];
  for (let page = 1; lignes.length < max; page++) {
    const p = await api().fetchXmlPage(entite, construire({ page, taille: 250 }));
    lignes.push(...p.lignes);
    if (!p.plus) break;
  }
  return lignes.slice(0, max);
}

/** Téléchargement d'un CSV (Excel). */
export function telechargerCsv(nom, colonnes, lignes) {
  const blob = new Blob([csv(colonnes, lignes)], { type: 'text/csv;charset=utf-8' });
  const a = h('a', { href: URL.createObjectURL(blob), download: nom + '-' + new Date().toISOString().substring(0, 10) + '.csv' });
  document.body.append(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(a.href), 5000);
  message(L(lignes.length + ' lignes exportées.', 'تم تصدير ' + lignes.length + ' سطرا.', lignes.length + ' rows exported.'), 'ok');
}

/** Liste déroulante avec un premier choix « Tous / Toutes ». */
export function listeRef(tous, valeurs) {
  const l = liste([], '');
  l.append(h('option', { value: '' }, tous), ...valeurs.map(([v, t]) => h('option', { value: v }, t)));
  return l;
}

/** Références pour les filtres : enquêtes, campagnes, agences (selon les droits de l'utilisateur). */
export async function references() {
  const lire = (e, q) => api().list(e, q).catch(() => []);
  const [enquetes, campagnes, agences, agents] = await Promise.all([
    lire('inet_enquete', '$select=inet_enqueteid,inet_name&$filter=statecode eq 0 and inet_estmodele ne true&$orderby=inet_name'),
    lire('inet_campagne', '$select=inet_campagneid,inet_name&$orderby=createdon desc'),
    lire('businessunit', '$select=businessunitid,name&$filter=isdisabled eq false&$orderby=name'),
    api().fetchXml('inet_reponse', '<fetch aggregate="true"><entity name="inet_reponse"><attribute name="inet_reponseid" alias="n" aggregate="count"/>'
      + '<attribute name="inet_agent" alias="a" groupby="true"/><filter><condition attribute="inet_agent" operator="not-null"/></filter></entity></fetch>').catch(() => []),
  ]);
  return {
    enquetes: enquetes.map(e => [e.inet_enqueteid, e.inet_name]),
    campagnes: campagnes.map(c => [c.inet_campagneid, c.inet_name]),
    agences: agences.map(b => [b.businessunitid, b.name]),
    agents: agents.filter(a => a.a).map(a => [a.a, formatted(a, 'a') || a.a]).sort((x, y) => String(x[1]).localeCompare(String(y[1]))),
  };
}

/** Liste de définitions <dl> (libellé, valeur), lignes vides omises. */
export function definitions(paires) {
  return h('dl', { class: 'ex-dl' }, paires.filter(([, v]) => v != null && v !== '').flatMap(([t, v]) => [h('dt', {}, t), h('dd', {}, v)]));
}

export function quand(d) { return d ? dateHeure(d) : '—'; }

/** Éléments à afficher dans le panneau : listes aplaties, sections absentes (null, false) ignorées. */
export function contenuPanneau(contenu) {
  return contenu.flat(Infinity).filter(x => x != null && x !== false);
}

/** Panneau de détail à droite de la liste. */
export function panneau(libelle) {
  const p = h('aside', { class: 'carte ex-panneau', 'aria-label': libelle, hidden: true });
  p.ouvrir = (...contenu) => { vider(p).append(h('div', { style: { display: 'flex', justifyContent: 'flex-end' } },
    h('button', { onclick: () => p.fermer() }, L('Fermer', 'إغلاق', 'Close'))), ...contenuPanneau(contenu)); p.hidden = false; };
  p.fermer = () => { p.hidden = true; vider(p); if (p.onfermer) p.onfermer(); };
  return p;
}
