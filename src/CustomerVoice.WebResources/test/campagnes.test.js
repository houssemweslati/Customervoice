import { test } from 'node:test';
import assert from 'node:assert/strict';
import { verifierCampagne, compteurs, pourcent, figerFetch, requeteComptage, tableDeLaVue } from '../src/lib/campagnes.js';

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

test('vue « Mes contacts » : l\'utilisateur courant est figé dans la requête', () => {
  const u = '11111111-2222-3333-4444-555555555555';
  const xml = '<fetch><entity name="contact"><filter><condition attribute="ownerid" operator="eq-userid"/><condition attribute="createdby" operator="ne-userid"/></filter></entity></fetch>';
  const r = figerFetch(xml, '{' + u.toUpperCase() + '}');
  assert.match(r, /attribute="ownerid" operator="eq" value="11111111-2222-3333-4444-555555555555"/);
  assert.match(r, /attribute="createdby" operator="ne" value="11111111-2222-3333-4444-555555555555"/);
  assert.doesNotMatch(r, /-userid/);
});
test('vue sans filtre utilisateur : requête inchangée', () => {
  const xml = '<fetch><entity name="contact"><filter><condition attribute="statecode" operator="eq" value="0"/></filter></entity></fetch>';
  assert.equal(figerFetch(xml, 'x'), xml);
});
test('compter les contacts : requête d\'agrégat sur la vue', () => {
  const r = requeteComptage('<fetch version="1.0" mapping="logical"><entity name="contact"><attribute name="fullname"/><order attribute="fullname"/><filter><condition attribute="statecode" operator="eq" value="0"/></filter></entity></fetch>');
  assert.match(r, /<fetch[^>]*aggregate="true"/);
  assert.match(r, /<attribute name="contactid" alias="n" aggregate="countcolumn" distinct="true"\/>/);
  assert.doesNotMatch(r, /fullname/);
  assert.match(r, /condition attribute="statecode"/);
});

test('lien permanent : route /survey/q/{code} du portail, quel que soit le / final', async () => {
  const { lienPermanent } = await import('../src/lib/campagnes.js');
  assert.equal(lienPermanent('https://enquetes.contoso.com', 'DEMO'), 'https://enquetes.contoso.com/survey/q/DEMO');
  assert.equal(lienPermanent('http://localhost:89/portail/', 'SAT 1'), 'http://localhost:89/portail/survey/q/SAT%201');
});

test('comptage d\'une vue de comptes : contacts principaux actifs distincts de comptes actifs', () => {
  const r = requeteComptage('<fetch><entity name="account"><attribute name="name"/><filter><condition attribute="address1_city" operator="eq" value="Tunis"/></filter></entity></fetch>');
  assert.match(r, /<attribute name="primarycontactid" alias="n" aggregate="countcolumn" distinct="true"\/>/);
  assert.match(r, /<link-entity name="contact" from="contactid" to="primarycontactid" link-type="inner"><filter><condition attribute="statecode" operator="eq" value="0"\/><\/filter><\/link-entity>/);
  assert.match(r, /address1_city/);
  assert.equal(tableDeLaVue(r), 'account');
  assert.equal(tableDeLaVue('<fetch><entity name="contact"/></fetch>'), 'contact');
});
