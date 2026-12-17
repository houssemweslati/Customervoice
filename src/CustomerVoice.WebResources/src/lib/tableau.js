// Tableau de bord : requêtes FetchXML agrégées (exécutées avec les droits de l'utilisateur) et calculs.

const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const guid = s => { const g = String(s || '').replace(/[{}]/g, ''); if (!/^[0-9a-f-]{36}$/i.test(g)) throw new Error('Identifiant invalide'); return g; };

/** f : {du: Date, au: Date, enquete, canal (1|2), agence, agent, compte} */
function filtresReponse(f) {
  let x = '<filter><condition attribute="inet_statut" operator="eq" value="2"/>';
  if (f.du) x += '<condition attribute="createdon" operator="on-or-after" value="' + esc(f.du.toISOString().substring(0, 10)) + '"/>';
  if (f.au) x += '<condition attribute="createdon" operator="on-or-before" value="' + esc(f.au.toISOString().substring(0, 10)) + '"/>';
  if (f.canal) x += '<condition attribute="inet_canal" operator="eq" value="' + Number(f.canal) + '"/>';
  if (f.agent) x += '<condition attribute="inet_agent" operator="eq" value="' + guid(f.agent) + '"/>';
  if (f.compte) x += '<condition attribute="inet_compte" operator="eq" value="' + guid(f.compte) + '"/>';
  x += '</filter>';
  if (f.enquete) x += '<link-entity name="inet_enqueteversion" from="inet_enqueteversionid" to="inet_version" link-type="inner" alias="fv"><filter><condition attribute="inet_enquete" operator="eq" value="' + guid(f.enquete) + '"/></filter></link-entity>';
  return x;
}

function lienAgence(f, groupby) {
  if (!f.agence && !groupby) return '';
  return '<link-entity name="contact" from="contactid" to="inet_contact" link-type="inner" alias="c">'
    + (groupby ? '<attribute name="owningbusinessunit" alias="agence" groupby="true"/>' : '')
    + (f.agence ? '<filter><condition attribute="owningbusinessunit" operator="eq" value="' + guid(f.agence) + '"/></filter>' : '')
    + '</link-entity>';
}

const MESURES = '<attribute name="inet_reponseid" alias="n" aggregate="count"/>'
  + '<attribute name="inet_npsbrut" alias="nnps" aggregate="countcolumn"/>'
  + '<attribute name="inet_npscontribution" alias="nps" aggregate="avg"/>'
  + '<attribute name="inet_csatcontribution" alias="csat" aggregate="avg"/>'
  + '<attribute name="inet_ces" alias="ces" aggregate="avg"/>';

export function fetchTotaux(f) {
  return '<fetch aggregate="true"><entity name="inet_reponse">' + MESURES + filtresReponse(f) + lienAgence(f, false) + '</entity></fetch>';
}

export function fetchParMois(f) {
  return '<fetch aggregate="true"><entity name="inet_reponse">' + MESURES
    + '<attribute name="createdon" alias="annee" groupby="true" dategrouping="year"/>'
    + '<attribute name="createdon" alias="mois" groupby="true" dategrouping="month"/>'
    + filtresReponse(f) + lienAgence(f, false) + '</entity></fetch>';
}

export function fetchParAgence(f) {
  return '<fetch aggregate="true"><entity name="inet_reponse">' + MESURES + filtresReponse(f) + lienAgence(f, true) + '</entity></fetch>';
}

/** Indicateurs par compte (réponses liées à un compte), pour le classement des comptes. */
export function fetchParCompte(f) {
  const filtre = filtresReponse(f).replace('</filter>', '<condition attribute="inet_compte" operator="not-null"/></filter>');
  return '<fetch aggregate="true"><entity name="inet_reponse">' + MESURES + '<attribute name="inet_compte" alias="compte" groupby="true"/>' + filtre + lienAgence(f, false) + '</entity></fetch>';
}

/** Invitations envoyées (hors ignorées), pour le taux de réponse. */
export function fetchEnvoyees(f) {
  let x = '<fetch aggregate="true"><entity name="inet_invitation"><attribute name="inet_invitationid" alias="n" aggregate="count"/>'
    + '<filter><condition attribute="inet_statut" operator="not-in"><value>1</value><value>6</value></condition>';
  if (f.du) x += '<condition attribute="createdon" operator="on-or-after" value="' + esc(f.du.toISOString().substring(0, 10)) + '"/>';
  if (f.au) x += '<condition attribute="createdon" operator="on-or-before" value="' + esc(f.au.toISOString().substring(0, 10)) + '"/>';
  if (f.canal) x += '<condition attribute="inet_canal" operator="eq" value="' + Number(f.canal) + '"/>';
  if (f.enquete) x += '<condition attribute="inet_enquete" operator="eq" value="' + guid(f.enquete) + '"/>';
  x += '</filter>';
  if (f.agence) x += '<link-entity name="contact" from="contactid" to="inet_contact" link-type="inner"><filter><condition attribute="owningbusinessunit" operator="eq" value="' + guid(f.agence) + '"/></filter></link-entity>';
  return x + '</entity></fetch>';
}

/** Ligne agrégée → indicateurs lisibles. NPS = moyenne des contributions (+100/0/−100). CSAT % = moyenne des contributions 100/0. */
export function indicateurs(row) {
  const num = v => v == null || v === '' ? null : Number(v);
  const nps = num(row && row.nps), csat = num(row && row.csat), ces = num(row && row.ces);
  return {
    reponses: num(row && row.n) || 0,
    nps: nps == null ? null : Math.round(nps),
    csat: csat == null ? null : Math.round(csat),
    ces: ces == null ? null : Math.round(ces * 10) / 10,
    reponsesNps: num(row && row.nnps) || 0,
  };
}

export function tauxReponse(terminees, envoyees) {
  return envoyees > 0 ? Math.min(100, Math.round(100 * terminees / envoyees)) : null;
}

/** Lignes par mois triées, avec une clé « 2026-12 ». */
export function serieMensuelle(rows) {
  return rows.map(r => ({ cle: r.annee + '-' + String(r.mois).padStart(2, '0'), ...indicateurs(r) }))
    .sort((a, b) => a.cle.localeCompare(b.cle));
}

/** Nombre de notes NPS par contribution (+100 promoteur, 0 passif, −100 détracteur). */
export function fetchRepartitionNps(f) {
  return '<fetch aggregate="true"><entity name="inet_reponse"><attribute name="inet_reponseid" alias="n" aggregate="count"/>'
    + '<attribute name="inet_npscontribution" alias="c" groupby="true"/>'
    + '<filter><condition attribute="inet_npscontribution" operator="not-null"/></filter>'
    + filtresReponse(f) + lienAgence(f, false) + '</entity></fetch>';
}

/** Répartition NPS ; pourcentages arrondis au plus fort reste (leur somme fait 100). */
export function repartitionNps(rows) {
  const nb = c => (rows || []).filter(r => Number(r.c) === c).reduce((s, r) => s + (Number(r.n) || 0), 0);
  const promoteurs = nb(100), passifs = nb(0), detracteurs = nb(-100), total = promoteurs + passifs + detracteurs;
  const parts = [promoteurs, passifs, detracteurs].map(v => total ? 100 * v / total : 0);
  const ent = parts.map(Math.floor);
  let reste = total ? 100 - ent.reduce((a, b) => a + b, 0) : 0;
  parts.map((v, i) => [v - ent[i], i]).sort((a, b) => b[0] - a[0]).forEach(([, i]) => { if (reste > 0) { ent[i]++; reste--; } });
  return { promoteurs, passifs, detracteurs, total, pctPromoteurs: ent[0], pctPassifs: ent[1], pctDetracteurs: ent[2] };
}
