import { test } from 'node:test';
import assert from 'node:assert/strict';
import { parametres } from '../src/lib/vues.js';

test('paramètres de page : seuls les identifiants GUID sont gardés (pas d\'injection dans les filtres OData)', () => {
  const p = parametres({ contact: '{11111111-2222-3333-4444-555555555555}', reponse: "x' or 1 eq 1", agentNom: 'Sana', tout: true });
  assert.equal(p.contact, '11111111-2222-3333-4444-555555555555');
  assert.equal(p.reponse, undefined);
  assert.equal(p.agentNom, 'Sana');
  assert.deepEqual(parametres('texte'), {});
  assert.deepEqual(parametres(null), {});
});
