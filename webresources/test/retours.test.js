import { test } from 'node:test';
import assert from 'node:assert/strict';
import { enRetard, parStatut, indicateursRetours, restant } from '../src/lib/retours.js';

const T0 = new Date('2026-12-07T10:00:00Z');
const R = [
  { inet_statut: 1, inet_echeance: '2026-12-07T08:00:00Z' },
  { inet_statut: 2, inet_echeance: '2026-12-08T10:00:00Z' },
  { inet_statut: 1, inet_echeance: '2026-12-09T10:00:00Z' },
  { inet_statut: 4, inet_echeance: '2026-12-05T10:00:00Z', inet_cloturele: '2026-12-05T09:00:00Z' },
  { inet_statut: 4, inet_echeance: '2026-12-05T10:00:00Z', inet_cloturele: '2026-12-06T09:00:00Z' },
];

test('retard : échéance passée et non clôturé', () => {
  assert.equal(enRetard(R[0], T0), true);
  assert.equal(enRetard(R[1], T0), false);
  assert.equal(enRetard(R[4], T0), false);
});
test('regroupement trié par échéance', () => {
  const g = parStatut(R);
  assert.equal(g[1][0], R[0]);
  assert.equal(g[4][0], R[4]);
});
test('indicateurs : ouverts, hors délai, % dans le délai', () => {
  assert.deepEqual(indicateursRetours(R, T0), { ouverts: 3, horsDelai: 1, pctDansDelai: 50 });
  assert.equal(indicateursRetours([], T0).pctDansDelai, null);
});
test('temps restant', () => {
  assert.equal(restant('2026-12-07T13:00:00Z', T0), '3 h');
  assert.equal(restant('2026-12-10T10:00:00Z', T0), '3 j');
  assert.equal(restant('2026-12-07T08:00:00Z', T0), '−2 h');
});
