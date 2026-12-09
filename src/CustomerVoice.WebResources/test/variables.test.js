import { test } from 'node:test';
import assert from 'node:assert/strict';
import { appliquerVariables, variablesDepuis } from '../src/lib/variables.js';

const V = { 'contact.prenom': 'أميرة', 'incident.titre': '<a href="x">Clic</a> & "co"' };

test('texte : variables connues remplacées, accolades SurveyJS conservées', () => {
  const d = appliquerVariables({ title: { default: 'Bonjour {contact.prenom}, {sat} {inconnu.x}', ar: 'مرحبا {contact.prenom}' } }, V);
  assert.equal(d.title.default, 'Bonjour أميرة, {sat} {inconnu.x}');
  assert.equal(d.title.ar, 'مرحبا أميرة');
});

test('propriétés HTML : valeurs encodées (revue I4)', () => {
  const d = appliquerVariables({
    completedHtml: { default: '<p>{incident.titre}</p>' },
    completedHtmlOnCondition: [{ expression: '{nps} = 0', html: { default: 'Merci {incident.titre}' } }],
    pages: [{ elements: [{ title: '{incident.titre}', visibleIf: '{sat} <= 2' }] }],
  }, V);
  assert.equal(d.completedHtml.default, '<p>&lt;a href=&quot;x&quot;&gt;Clic&lt;/a&gt; &amp; &quot;co&quot;</p>');
  assert.equal(d.completedHtmlOnCondition[0].html.default, 'Merci &lt;a href=&quot;x&quot;&gt;Clic&lt;/a&gt; &amp; &quot;co&quot;');
  assert.equal(d.completedHtmlOnCondition[0].expression, '{nps} = 0');
  assert.equal(d.pages[0].elements[0].title, '<a href="x">Clic</a> & "co"');
  assert.equal(d.pages[0].elements[0].visibleIf, '{sat} <= 2');
});

test('variable connue absente : chaîne vide', () => {
  assert.equal(appliquerVariables({ t: 'N° {incident.numero}' }, {}).t, 'N° ');
});

test('variables d\'un contact et d\'un incident', () => {
  const v = variablesDepuis({ contact: { firstname: 'Amira', lastname: 'Ben Salah' }, incident: { ticketnumber: 'CAS-1', title: 'Fuite', modifiedon: '2026-12-05T23:30:00Z' }, enqueteNom: 'Après intervention' });
  assert.equal(v['date.intervention'], '05/12/2026');
  assert.equal(v['contact.nom'], 'Ben Salah');
  assert.equal(v['enquete.nom'], 'Après intervention');
});
