import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  PALETTES, COULEUR_DEFAUT, couleurValide, contraste, lisibleSurBlanc, couleurEffective, variablesTheme,
  typeImage, verifierLogo, TAILLE_MAX_LOGO, lireLogo, enregistrerLogo, supprimerLogo, base64,
} from '../src/lib/theme.js';

test('palettes : couleurs valides, toutes lisibles avec un texte blanc (WCAG AA)', () => {
  assert.ok(PALETTES.length >= 6);
  for (const p of PALETTES) {
    assert.ok(couleurValide(p.couleur), p.id);
    assert.ok(lisibleSurBlanc(p.couleur), p.id + ' ' + contraste(p.couleur, '#ffffff').toFixed(2));
    assert.ok(p.nom.fr && p.nom.ar && p.nom.en);
  }
  assert.equal(new Set(PALETTES.map(p => p.id)).size, PALETTES.length);
});

test('contraste WCAG : noir/blanc 21, blanc/blanc 1, jaune clair illisible', () => {
  assert.equal(Math.round(contraste('#000000', '#ffffff')), 21);
  assert.equal(contraste('#ffffff', '#ffffff'), 1);
  assert.equal(lisibleSurBlanc('#ffeb3b'), false);
  assert.equal(lisibleSurBlanc('#0b57d0'), true);
});

test('couleur valide : #rrggbb seulement', () => {
  assert.ok(couleurValide('#0B57d0'));
  for (const c of ['', null, '0b57d0', '#fff', 'red', '#0b57d0;}body{', '#0b57dz']) assert.equal(couleurValide(c), false, String(c));
});

test('couleur effective : enquête, sinon organisation, sinon défaut', () => {
  assert.equal(couleurEffective('#6750a4', '#146c2e'), '#6750a4');
  assert.equal(couleurEffective('', '#146c2e'), '#146c2e');
  assert.equal(couleurEffective(null, 'n\'importe quoi'), COULEUR_DEFAUT);
});

test('variables du thème : couleur, version foncée et conteneurs dérivés', () => {
  const v = variablesTheme('#146c2e');
  assert.equal(v['--c'], '#146c2e');
  for (const k of ['--c2', '--c-cont', '--sur-c-cont', '--sec-cont', '--sur-sec-cont']) assert.ok(couleurValide(v[k]), k);
  assert.ok(contraste(v['--c-cont'], '#ffffff') < 1.6, 'conteneur clair');
  assert.ok(contraste(v['--sur-c-cont'], v['--c-cont']) >= 7, 'texte sur conteneur lisible');
  assert.deepEqual(variablesTheme('pas une couleur'), variablesTheme(COULEUR_DEFAUT));
});

const PNG = new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0]);

test('type réel d\'une image d\'après ses premiers octets', () => {
  assert.equal(typeImage(PNG), 'image/png');
  assert.equal(typeImage(new Uint8Array([0xff, 0xd8, 0xff, 0xe0])), 'image/jpeg');
  assert.equal(typeImage(new Uint8Array([0x47, 0x49, 0x46, 0x38, 0x39, 0x61])), 'image/gif');
  assert.equal(typeImage(new TextEncoder().encode('<svg xmlns="http://www.w3.org/2000/svg">')), null);
  assert.equal(typeImage(new Uint8Array([])), null);
});

test('logo vérifié : type et taille', () => {
  assert.equal(verifierLogo(PNG), 'image/png');
  assert.throws(() => verifierLogo(new TextEncoder().encode('<svg>')), /PNG, JPEG ou GIF/);
  const gros = new Uint8Array(TAILLE_MAX_LOGO + 1); gros.set(PNG);
  assert.throws(() => verifierLogo(gros), /512 Ko/);
});

test('base64 d\'un tableau d\'octets', () => {
  assert.equal(base64(new Uint8Array([104, 105])), 'aGk=');
});

function fauxApi(notes = []) {
  const appels = [];
  return {
    appels, notes,
    async list(entite, options) { appels.push(['list', entite, options]); return notes.slice(); },
    async create(entite, data) { appels.push(['create', entite, data]); return 'n-nouvelle'; },
    async update(entite, id, data) { appels.push(['update', entite, id, data]); },
    async remove(entite, id) { appels.push(['remove', entite, id]); },
  };
}

test('lire le logo : dernière note « inet_logo » de l\'enregistrement', async () => {
  const a = fauxApi([{ annotationid: 'n1', mimetype: 'image/png', documentbody: 'iVBO', filename: 'l.png' }]);
  const l = await lireLogo(a, 'inet_enquete', '{ABC}');
  assert.equal(l.annotationid, 'n1');
  assert.equal(l.url, 'data:image/png;base64,iVBO');
  const opt = a.appels[0][2];
  assert.match(opt, /_objectid_value eq ABC/);
  assert.match(opt, /subject eq 'inet_logo'/);
  assert.match(opt, /isdocument eq true/);
  assert.match(opt, /\$orderby=modifiedon desc/);
  assert.equal(await lireLogo(fauxApi([]), 'inet_enquete', 'x'), null);
});

test('enregistrer le logo : crée la note liée, ou remplace la pièce jointe existante', async () => {
  const a = fauxApi([]);
  await enregistrerLogo(a, 'inet_configuration', 'C1', { nom: 'logo.png', octets: PNG });
  const [, entite, d] = a.appels.find(x => x[0] === 'create');
  assert.equal(entite, 'annotation');
  assert.equal(d.subject, 'inet_logo');
  assert.equal(d.isdocument, true);
  assert.equal(d.mimetype, 'image/png');
  assert.equal(d.filename, 'logo.png');
  assert.equal(d.documentbody, base64(PNG));
  assert.deepEqual(d.objectid, { $ref: true, entity: 'inet_configuration', id: 'C1' });

  const b = fauxApi([{ annotationid: 'n1' }, { annotationid: 'n0' }]);
  await enregistrerLogo(b, 'inet_enquete', 'E1', { nom: 'l.png', octets: PNG });
  assert.deepEqual(b.appels.filter(x => x[0] !== 'list').map(x => x[0] + ':' + x[2]), ['update:n1', 'remove:n0']);
  await assert.rejects(enregistrerLogo(b, 'inet_enquete', 'E1', { nom: 'x.svg', octets: new TextEncoder().encode('<svg>') }), /PNG, JPEG ou GIF/);
});

test('supprimer le logo : toutes les notes « inet_logo » de l\'enregistrement', async () => {
  const a = fauxApi([{ annotationid: 'n1' }, { annotationid: 'n2' }]);
  await supprimerLogo(a, 'inet_enquete', 'E1');
  assert.deepEqual(a.appels.filter(x => x[0] === 'remove').map(x => x[2]), ['n1', 'n2']);
});

test('thème de l\'organisation : couleur et logo de la configuration active, lus une seule fois', async () => {
  const { lireThemeOrganisation, oublierThemeOrganisation } = await import('../src/lib/theme.js');
  oublierThemeOrganisation();
  let lectures = 0;
  const a = {
    async list(entite) {
      lectures++;
      if (entite === 'inet_configuration') return [{ inet_configurationid: 'C1', inet_couleur: '#146c2e' }];
      return [{ annotationid: 'n', mimetype: 'image/png', documentbody: 'AAA' }];
    },
  };
  const t = await lireThemeOrganisation(a);
  assert.deepEqual(t, { id: 'C1', couleur: '#146c2e', logo: 'data:image/png;base64,AAA' });
  await lireThemeOrganisation(a);
  assert.equal(lectures, 2);
  oublierThemeOrganisation();
  const vide = await lireThemeOrganisation({ async list() { return []; } });
  assert.deepEqual(vide, { id: null, couleur: null, logo: null });
});

test('variables SurveyJS : couleur principale, foncée et voile clair', async () => {
  const { variablesSurvey } = await import('../src/lib/theme.js');
  const v = variablesSurvey('#146c2e');
  assert.equal(v['--sjs-primary-backcolor'], '#146c2e');
  assert.ok(couleurValide(v['--sjs-primary-backcolor-dark']));
  assert.equal(v['--sjs-primary-backcolor-light'], 'rgba(20, 108, 46, 0.1)');
  assert.equal(variablesSurvey('x')['--sjs-primary-backcolor'], COULEUR_DEFAUT);
});
