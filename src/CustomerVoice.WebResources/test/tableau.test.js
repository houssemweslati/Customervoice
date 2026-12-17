import { test } from 'node:test';
import assert from 'node:assert/strict';
import * as T from '../src/lib/tableau.js';

const F = { du: new Date('2026-01-01T00:00:00Z'), au: new Date('2026-12-31T00:00:00Z'), enquete: '{11111111-2222-3333-4444-555555555555}', canal: 2 };

test('FetchXML : filtres de période, canal et enquête', () => {
  const x = T.fetchTotaux(F);
  assert.match(x, /operator="on-or-after" value="2026-01-01"/);
  assert.match(x, /attribute="inet_canal" operator="eq" value="2"/);
  assert.match(x, /inet_enquete" operator="eq" value="11111111-2222-3333-4444-555555555555"/);
  assert.match(T.fetchParAgence({}), /owningbusinessunit" alias="agence" groupby="true"/);
  assert.match(T.fetchParMois({}), /dategrouping="month"/);
});

test('identifiant invalide refusé (pas d\'injection dans le FetchXML)', () => {
  assert.throws(() => T.fetchTotaux({ enquete: '"/><condition' }), /invalide/);
});

test('indicateurs : NPS et CSAT depuis les moyennes de contributions', () => {
  assert.deepEqual(T.indicateurs({ n: 40, nnps: 30, nps: 23.333, csat: 81.6, ces: 2.345 }), { reponses: 40, nps: 23, csat: 82, ces: 2.3, reponsesNps: 30 });
  assert.equal(T.indicateurs({ n: 0 }).nps, null);
  assert.equal(T.tauxReponse(30, 120), 25);
  assert.equal(T.tauxReponse(3, 0), null);
});

test('série mensuelle triée', () => {
  assert.deepEqual(T.serieMensuelle([{ annee: 2026, mois: 11, n: 1 }, { annee: 2026, mois: 2, n: 2 }]).map(x => x.cle), ['2026-02', '2026-11']);
});

import { repartitionNps, fetchRepartitionNps } from '../src/lib/tableau.js';

test('répartition NPS : promoteurs, passifs, détracteurs en % (somme 100)', () => {
  const r = repartitionNps([{ c: 100, n: 58 }, { c: 0, n: 26 }, { c: -100, n: 16 }]);
  assert.deepEqual([r.promoteurs, r.passifs, r.detracteurs, r.total], [58, 26, 16, 100]);
  assert.deepEqual([r.pctPromoteurs, r.pctPassifs, r.pctDetracteurs], [58, 26, 16]);
  const s = repartitionNps([{ c: 100, n: 1 }, { c: 0, n: 1 }, { c: -100, n: 1 }]);
  assert.equal(s.pctPromoteurs + s.pctPassifs + s.pctDetracteurs, 100);
  assert.equal(repartitionNps([]).total, 0);
});
test('requête de répartition : groupée par contribution NPS, notes NPS seulement', () => {
  const x = fetchRepartitionNps({ du: null, au: null });
  assert.match(x, /alias="c" groupby="true"/);
  assert.match(x, /inet_npscontribution/);
  assert.match(x, /operator="not-null"/);
});

test('filtre par agent (vue Activité)', () => {
  assert.match(T.fetchTotaux({ agent: '{11111111-2222-3333-4444-555555555555}' }), /attribute="inet_agent" operator="eq" value="11111111-2222-3333-4444-555555555555"/);
  assert.throws(() => T.fetchTotaux({ agent: 'x" or' }), /invalide/);
});

test('filtre par compte et scores par compte', () => {
  assert.match(T.fetchTotaux({ compte: '11111111-2222-3333-4444-555555555555' }), /attribute="inet_compte" operator="eq" value="11111111-2222-3333-4444-555555555555"/);
  const x = T.fetchParCompte({});
  assert.match(x, /aggregate="true"/);
  assert.match(x, /<attribute name="inet_compte" alias="compte" groupby="true"\/>/);
  assert.match(x, /<condition attribute="inet_compte" operator="not-null"\/>/);
});
