import { test } from 'node:test';
import assert from 'node:assert/strict';
import * as M from '../src/lib/model.js';

test('logique : aller-retour au format LogicJson, titre et condition omis si vides', () => {
  const json = '{"pages":[{"numero":2,"titre":{"fr":"Motif","ar":"السبب","en":"Reason"},"condition":{"champ":"q:sat","op":"inferieurOuEgal","valeur":"2"}},{"numero":3}],'
    + '"disqualifications":[{"condition":{"champ":"q:nps","op":"egal","valeur":"0"},"message":{"fr":"Merci","ar":"شكرا","en":"Thanks"}}],"fins":[]}';
  const l = M.parseLogique(json);
  assert.equal(l.pages[0].condition.op, 'inferieurOuEgal');
  assert.equal(l.pages[1].condition, null);
  assert.deepEqual(JSON.parse(M.serializeLogique(l)), JSON.parse(json));
  assert.deepEqual(M.parseLogique(null), { pages: [], disqualifications: [], fins: [] });
  assert.deepEqual(M.parseLogique('pas du json'), { pages: [], disqualifications: [], fins: [] });
});

test('règle : logique et/ou et conditions', () => {
  const r = M.parseRegle('{"logique":"ou","conditions":[{"champ":"score:nps","op":"inferieurOuEgal","valeur":6}]}');
  assert.equal(r.logique, 'ou');
  assert.equal(r.conditions[0].valeur, '6');
  assert.equal(M.serializeRegle(r), '{"logique":"ou","conditions":[{"champ":"score:nps","op":"inferieurOuEgal","valeur":"6"}]}');
});

test('clé dérivée du libellé, unique', () => {
  assert.equal(M.cleDepuis("Délai d'intervention"), 'delai_d_intervention');
  assert.equal(M.cleDepuis('Satisfaction', ['satisfaction']), 'satisfaction_2');
  assert.equal(M.cleDepuis('رضا'), 'q');
  assert.equal(M.cleDepuis('2e visite'), 'q_2e_visite');
});

test('champs de condition : questions précédentes seulement, lignes de matrice, pas de fichier', () => {
  const qs = [
    { cle: 'sat', page: 1, ordre: 1, type: 3, libelle: 'Satisfaction' },
    { cle: 'crit', page: 1, ordre: 2, type: 9, libelle: 'Critères', lignes: [{ valeur: 'delai', fr: 'Délai' }] },
    { cle: 'piece', page: 1, ordre: 3, type: 13, libelle: 'Photo' },
    { cle: 'com', page: 2, ordre: 1, type: 7, libelle: 'Commentaire' },
  ];
  assert.deepEqual(M.champs(qs, { avant: { page: 1, ordre: 2 } }).map(c => c.champ), ['q:sat']);
  assert.deepEqual(M.champs(qs, { pagesAvant: 2 }).map(c => c.champ), ['q:sat', 'q:crit', 'q:crit.delai']);
  assert.ok(M.champs(qs, { regle: true }).some(c => c.champ === 'score:nps'));
});

test('vérification d\'une question avant enregistrement', () => {
  const ok = { cle: 'sat', type: 3, indicateur: 3, libelle: { fr: 'Sat', ar: 'رضا', en: 'Sat' } };
  assert.deepEqual(M.verifierQuestion(ok, ['fr', 'ar', 'en']), []);
  assert.equal(M.verifierQuestion({ ...ok, indicateur: 2 }, ['fr']).length, 1);
  assert.equal(M.verifierQuestion({ ...ok, libelle: { fr: 'Sat' } }, ['fr', 'ar']).length, 1);
  assert.equal(M.verifierQuestion({ cle: 'm', type: 9, indicateur: 1, libelle: { fr: 'M' }, lignes: [], options: [{}] }, ['fr']).length, 2);
  assert.equal(M.verifierQuestion({ ...ok, cle: 'Sat' }, ['fr']).length, 1);
});

test('langues et lignes', () => {
  assert.deepEqual(M.parseLangues('ar,en'), ['fr', 'ar', 'en']);
  assert.deepEqual(M.parseLignes('[{"valeur":"delai","fr":"Délai"}]'), [{ valeur: 'delai', fr: 'Délai', ar: '', en: '' }]);
  assert.deepEqual(M.parseLignes('{'), []);
  assert.deepEqual(M.indicateursPermis(11), [1, 3, 4]);
});

test('champs de condition : libellé trilingue affiché en texte', () => {
  const c = M.champs([{ cle: 'sat', page: 1, ordre: 1, type: 3, libelle: { fr: 'Satisfaction', ar: 'رضا' } }, { cle: 'x', page: 1, ordre: 2, type: 3, libelle: 'Texte' }]);
  assert.equal(c[0].label, 'sat — Satisfaction');
  assert.equal(c[1].label, 'x — Texte');
});
