import { test } from 'node:test';
import assert from 'node:assert/strict';
import { detecterLangue, choisirLangue } from '../src/lib/i18n.js';

const stockage = (v) => { const m = new Map(v ? [['cv.langue', v]] : []); return { getItem: k => m.get(k) ?? null, setItem: (k, x) => m.set(k, x), m }; };
const fenetre = (search, st, lcid) => ({ location: { search }, localStorage: st, Xrm: lcid ? { Utility: { getGlobalContext: () => ({ userSettings: { languageId: lcid } }) } } : undefined, parent: {} });

test('langue choisie gardée dans le navigateur (pas dans l\'adresse : le CRM refuse ?lang= sur une web resource)', () => {
  assert.equal(detecterLangue(fenetre('', stockage('ar'), 1036)), 'ar');
  assert.equal(detecterLangue(fenetre('', stockage(null), 1033)), 'en');
  assert.equal(detecterLangue(fenetre('', stockage('xx'), 1036)), 'fr');
  assert.equal(detecterLangue(fenetre('?lang=en', stockage('ar'), 1036)), 'en');   // portail / démo : le paramètre reste prioritaire
  const st = stockage(null);
  choisirLangue('ar', { localStorage: st });
  assert.equal(st.m.get('cv.langue'), 'ar');
  assert.doesNotThrow(() => choisirLangue('ar', { get localStorage() { throw new Error('bloqué'); } }));
});
