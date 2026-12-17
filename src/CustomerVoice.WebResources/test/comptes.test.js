import { test } from 'node:test';
import assert from 'node:assert/strict';
import { interlocuteurs } from '../src/lib/comptes.js';
import { variablesDepuis } from '../src/lib/variables.js';

const P = '11111111-1111-1111-1111-111111111111', A = '22222222-2222-2222-2222-222222222222', B = '33333333-3333-3333-3333-333333333333';

test('interlocuteurs : contact principal en premier et choisi par défaut, puis les autres, puis « au nom du compte »', () => {
  const r = interlocuteurs({ _primarycontactid_value: P }, [{ contactid: B, fullname: 'Zied' }, { contactid: P, fullname: 'Sana' }, { contactid: A, fullname: 'Ali' }], 'fr');
  assert.deepEqual(r.options.map(o => o.value), [P, A, B, '']);
  assert.equal(r.options[0].label, 'Sana (contact principal)');
  assert.equal(r.options[3].label, 'Au nom du compte (sans contact)');
  assert.equal(r.defaut, P);
});

test('interlocuteurs : sans contact principal, le premier contact ; sans contact du tout, au nom du compte', () => {
  assert.equal(interlocuteurs({}, [{ contactid: B, fullname: 'Zied' }, { contactid: A, fullname: 'Ali' }], 'fr').defaut, A);
  const vide = interlocuteurs({ _primarycontactid_value: P }, [], 'fr');
  assert.deepEqual(vide.options.map(o => o.value), ['']);
  assert.equal(vide.defaut, '');
});

test('variable {compte.nom}', () => {
  assert.equal(variablesDepuis({ compte: { name: 'Contoso SARL' } })['compte.nom'], 'Contoso SARL');
  assert.equal(variablesDepuis({})['compte.nom'], undefined);
});
