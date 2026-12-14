import { test } from 'node:test';
import assert from 'node:assert/strict';
import { filtresStatut, STATUT } from '../src/lib/enquetes.js';

const E = [{ inet_statut: STATUT.Publiee }, { inet_statut: STATUT.Publiee }, { inet_statut: STATUT.Brouillon }, { inet_statut: STATUT.Archivee }];

test('filtres par statut : comptes et sélection', () => {
  const f = filtresStatut(E);
  assert.deepEqual(f.map(x => [x.cle, x.nombre]), [['toutes', 4], ['publiees', 2], ['brouillons', 1], ['archivees', 1]]);
  assert.equal(f.find(x => x.cle === 'publiees').garder(E[0]), true);
  assert.equal(f.find(x => x.cle === 'publiees').garder(E[2]), false);
  assert.equal(f[0].garder(E[3]), true);
});
