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

test('dans un formulaire CRM (paramètre typename transmis par le formulaire) : pas de barre de navigation', async () => {
  const { dansUnFormulaire } = await import('../src/lib/ui.js');
  assert.equal(dansUnFormulaire('?typename=contact&id=%7B1%7D&orgname=CRMHW'), true);
  assert.equal(dansUnFormulaire('?data=x&lang=ar'), false);
  assert.equal(dansUnFormulaire(''), false);
});

test('contenu du panneau : les sections absentes (null, false) sont ignorées, les listes aplaties', async () => {
  const { contenuPanneau } = await import('../src/lib/vues.js');
  assert.deepEqual(contenuPanneau(['a', null, false, ['b', null], undefined, 'c']), ['a', 'b', 'c']);
});
