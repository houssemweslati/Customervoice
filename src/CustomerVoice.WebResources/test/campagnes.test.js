import { test } from 'node:test';
import assert from 'node:assert/strict';
import { verifierCampagne, compteurs, pourcent } from '../src/lib/campagnes.js';

const T0 = new Date('2026-12-07T10:00:00Z');
const ok = { nom: 'Déc.', canaux: ['email'], envoi: new Date('2026-12-08T08:00:00Z'), heureDebut: 9, heureFin: 19, relance1: 3, relance2: 7, vue: { id: 'v' } };

test('campagne valide', () => assert.deepEqual(verifierCampagne(ok, T0), []));
test('plage horaire et relances incohérentes refusées', () => {
  assert.equal(verifierCampagne({ ...ok, heureDebut: 19, heureFin: 9 }, T0).length, 1);
  assert.equal(verifierCampagne({ ...ok, relance1: 7, relance2: 3 }, T0).length, 1);
  assert.equal(verifierCampagne({ ...ok, relance1: 0, relance2: 3 }, T0).length, 1);
  assert.equal(verifierCampagne({ ...ok, envoi: new Date('2026-12-01T00:00:00Z') }, T0).length, 1);
  assert.equal(verifierCampagne({ ...ok, canaux: [], vue: null, nom: '' }, T0).length, 3);
});
test('compteurs et pourcentages', () => {
  assert.deepEqual(compteurs({ inet_nbcibles: 50, inet_nbexclus: 5 }).exclus, 5);
  assert.equal(pourcent(1, 3), 33);
  assert.equal(pourcent(4, 0), 0);
});
