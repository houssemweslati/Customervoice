// Retours à traiter : regroupement par statut, retards et respect des délais.
export const STATUT_RETOUR = { Nouveau: 1, EnCours: 2, ClientRappele: 3, Cloture: 4 };

/** Un retour non clôturé dont l'échéance est passée. */
export function enRetard(r, maintenant = new Date()) {
  return r.inet_statut !== STATUT_RETOUR.Cloture && !!r.inet_echeance && new Date(r.inet_echeance) < maintenant;
}

export function parStatut(retours) {
  const g = { 1: [], 2: [], 3: [], 4: [] };
  for (const r of retours) (g[r.inet_statut] || g[1]).push(r);
  // Les plus urgents d'abord ; les clôturés, les plus récents d'abord.
  for (const k of [1, 2, 3]) g[k].sort((a, b) => new Date(a.inet_echeance || 8.64e15) - new Date(b.inet_echeance || 8.64e15));
  g[4].sort((a, b) => new Date(b.inet_cloturele || 0) - new Date(a.inet_cloturele || 0));
  return g;
}

/** Indicateurs : ouverts, hors délai, % clôturés dans le délai. */
export function indicateursRetours(retours, maintenant = new Date()) {
  const ouverts = retours.filter(r => r.inet_statut !== STATUT_RETOUR.Cloture);
  const clos = retours.filter(r => r.inet_statut === STATUT_RETOUR.Cloture && r.inet_cloturele && r.inet_echeance);
  const dansDelai = clos.filter(r => new Date(r.inet_cloturele) <= new Date(r.inet_echeance)).length;
  return {
    ouverts: ouverts.length,
    horsDelai: ouverts.filter(r => enRetard(r, maintenant)).length,
    pctDansDelai: clos.length ? Math.round(100 * dansDelai / clos.length) : null,
  };
}

/** Temps restant lisible : « 3 h », « 2 j », négatif si en retard. */
export function restant(echeance, maintenant = new Date()) {
  if (!echeance) return '';
  const ms = new Date(echeance) - maintenant;
  const h = Math.round(Math.abs(ms) / 36e5);
  const txt = h >= 48 ? Math.round(h / 24) + ' j' : h + ' h';
  return ms < 0 ? '−' + txt : txt;
}
