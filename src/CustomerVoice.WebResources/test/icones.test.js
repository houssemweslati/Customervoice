import { test } from 'node:test';
import assert from 'node:assert/strict';
import { ICONES, svgIcone } from '../src/lib/icones.js';

test('chaque entrée de la navigation a son icône', () => {
  for (const n of ['enquetes', 'campagnes', 'retours', 'agent', 'tableau', 'admin', 'logo', 'reponses', 'invitations', 'clients', 'activite', 'exporter', 'recherche'])
    assert.ok(ICONES[n] && ICONES[n].startsWith('M'), n);
});
test('icône SVG Material : viewBox 24, décorative, couleur du texte', () => {
  const s = svgIcone('admin', 20);
  assert.match(s, /^<svg [^>]*viewBox="0 0 24 24"/);
  assert.match(s, /width="20" height="20"/);
  assert.match(s, /aria-hidden="true"/);
  assert.match(s, /fill="currentColor"/);
});
test('icône inconnue : rien', () => { assert.equal(svgIcone('inexistante'), ''); });
