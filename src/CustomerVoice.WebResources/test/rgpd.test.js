import { test } from 'node:test';
import assert from 'node:assert/strict';
import { effacer, etatService } from '../src/lib/rgpd.js';

function fakeApi(db) {
  const ops = [];
  return {
    ops,
    async list(entity, q) {
      const m = /eq ([0-9a-z-]+)/.exec(q);
      return (db[entity] || []).filter(r => Object.values(r).includes(m[1]));
    },
    async update(entity, id, cols) { ops.push(['update', entity, id, cols]); },
    async remove(entity, id) { ops.push(['remove', entity, id]); },
  };
}

test('effacement : textes libres vidés, notes conservées, fichiers supprimés, contact détaché et désinscrit', async () => {
  const api = fakeApi({
    inet_reponse: [{ inet_reponseid: 'r1', c: 'c1' }],
    inet_reponsequestion: [{ inet_reponsequestionid: 'l1', inet_valeurnombre: 4, r: 'r1' }, { inet_reponsequestionid: 'l2', inet_valeurnombre: null, r: 'r1' }],
    annotation: [{ annotationid: 'a1', o: 'r1' }],
    inet_invitation: [{ inet_invitationid: 'i1', c: 'c1' }],
  });
  assert.equal(await effacer(api, 'c1'), 1);
  const s = JSON.stringify(api.ops);
  assert.ok(s.includes('["update","inet_reponsequestion","l2",{"inet_valeurtexte":null}]'));
  assert.ok(!s.includes('"l1"'));
  assert.ok(s.includes('["remove","annotation","a1"]'));
  assert.ok(s.includes('"inet_contact@lookup":null'));
  assert.ok(s.includes('["update","inet_invitation","i1",{"inet_variables":null}]'));
  const dernier = api.ops.at(-1);
  assert.equal(dernier[1], 'contact');
  assert.equal(dernier[3].inet_desinscrit, true);
});

test('service hors ligne après 5 minutes', () => {
  const t = new Date('2026-12-07T10:00:00Z');
  assert.equal(etatService('2026-12-07T09:57:00Z', t), 'ok');
  assert.equal(etatService('2026-12-07T09:54:00Z', t), 'horsligne');
  assert.equal(etatService(null, t), 'inconnu');
});
