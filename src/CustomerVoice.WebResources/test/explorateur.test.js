import { test } from 'node:test';
import assert from 'node:assert/strict';
import * as X from '../src/lib/explorateur.js';

const G = '11111111-2222-3333-4444-555555555555';

test('réponses : période, statut, canal, agent, client et pagination', () => {
  const x = X.fetchReponses({ du: new Date('2026-01-01T00:00:00Z'), au: new Date('2026-03-31T00:00:00Z'), statut: 2, canal: 1, agent: '{' + G + '}', contact: G }, { page: 3, taille: 25 });
  assert.match(x, /^<fetch [^>]*page="3"[^>]*count="25"[^>]*returntotalrecordcount="true"/);
  assert.match(x, /attribute="createdon" operator="on-or-after" value="2026-01-01"/);
  assert.match(x, /attribute="createdon" operator="on-or-before" value="2026-03-31"/);
  assert.match(x, /attribute="inet_statut" operator="eq" value="2"/);
  assert.match(x, /attribute="inet_canal" operator="eq" value="1"/);
  assert.match(x, new RegExp('attribute="inet_agent" operator="eq" value="' + G + '"'));
  assert.match(x, new RegExp('attribute="inet_contact" operator="eq" value="' + G + '"'));
  assert.match(x, /<order attribute="createdon" descending="true"\/>/);
});

test('réponses : enquête, campagne et agence filtrent par les tables liées (jointure interne)', () => {
  const x = X.fetchReponses({ enquete: G, campagne: G, agence: G });
  assert.match(x, new RegExp('<link-entity name="inet_enqueteversion"[^>]*link-type="inner"[^>]*>.*inet_enquete" operator="eq" value="' + G));
  assert.match(x, new RegExp('<link-entity name="inet_invitation"[^>]*link-type="inner"[^>]*>.*inet_campagne" operator="eq" value="' + G));
  assert.match(x, new RegExp('<link-entity name="contact"[^>]*link-type="inner"[^>]*>.*owningbusinessunit" operator="eq" value="' + G));
  // Sans filtre : jointures externes (les réponses sans contact ou sans invitation restent visibles).
  assert.match(X.fetchReponses({}), /<link-entity name="contact"[^>]*link-type="outer"/);
});

test('réponses : catégories NPS, CSAT, CES et « avec retour »', () => {
  assert.match(X.fetchReponses({ nps: 'promoteur' }), /inet_npsbrut" operator="ge" value="9"/);
  const passif = X.fetchReponses({ nps: 'passif' });
  assert.match(passif, /inet_npsbrut" operator="ge" value="7"/);
  assert.match(passif, /inet_npsbrut" operator="le" value="8"/);
  assert.match(X.fetchReponses({ nps: 'detracteur' }), /inet_npsbrut" operator="le" value="6"/);
  assert.match(X.fetchReponses({ csat: 'insatisfait' }), /inet_csatcontribution" operator="eq" value="0"/);
  assert.match(X.fetchReponses({ ces: 'eleve' }), /inet_ces" operator="ge" value="4"/);
  const r = X.fetchReponses({ avecRetour: true });
  assert.match(r, /<fetch [^>]*distinct="true"/);
  assert.match(r, /<link-entity name="inet_retour" from="inet_reponse" to="inet_reponseid" link-type="inner"/);
});

test('tri limité aux colonnes prévues ; identifiants et valeurs contrôlés (pas d\'injection)', () => {
  assert.match(X.fetchReponses({}, { tri: 'inet_npsbrut', croissant: true }), /<order attribute="inet_npsbrut" descending="false"\/>/);
  assert.match(X.fetchReponses({}, { tri: 'inet_donnees"/><x' }), /<order attribute="createdon" descending="true"\/>/);
  assert.throws(() => X.fetchReponses({ agent: '"/><condition' }), /invalide/);
  assert.throws(() => X.fetchInvitations({ statut: '1"/>' }), /invalide/);
  assert.doesNotThrow(() => X.fetchReponses({ nps: 'inconnu', taille: 'x' }));
});

test('invitations : filtres, relances et entonnoir', () => {
  const x = X.fetchInvitations({ statut: 6, motif: 2, canal: 2, enquete: G, campagne: G, contact: G, relances: '2+' }, { page: 2, taille: 50 });
  assert.match(x, /page="2"/);
  assert.match(x, /attribute="inet_statut" operator="eq" value="6"/);
  assert.match(x, /attribute="inet_motifignore" operator="eq" value="2"/);
  assert.match(x, new RegExp('attribute="inet_enquete" operator="eq" value="' + G));
  assert.match(x, new RegExp('attribute="inet_campagne" operator="eq" value="' + G));
  assert.match(x, /inet_nbrelances" operator="ge" value="2"/);
  assert.match(X.fetchInvitations({ relances: '0' }), /<filter type="or"><condition attribute="inet_nbrelances" operator="null"\/><condition attribute="inet_nbrelances" operator="eq" value="0"\/><\/filter>/);
  const e = X.fetchEntonnoir({ campagne: G });
  assert.match(e, /aggregate="true"/);
  assert.match(e, /attribute name="inet_statut" alias="s" groupby="true"/);
  assert.doesNotMatch(e, /attribute="inet_statut" operator/);   // l'entonnoir compte tous les statuts
});

test('entonnoir : envoyées, ouvertes, répondues et taux', () => {
  const k = X.entonnoir([{ s: 1, n: 5 }, { s: 2, n: 40 }, { s: 3, n: 20 }, { s: 4, n: 30 }, { s: 5, n: 5 }, { s: 6, n: 10 }, { s: 9, n: 5 }]);
  assert.deepEqual(k, { total: 115, creees: 5, ignorees: 10, envoyees: 100, ouvertes: 50, repondues: 30, tauxOuverture: 50, tauxReponse: 30 });
  assert.equal(X.entonnoir([]).tauxReponse, null);
});

test('catégorie NPS d\'une note', () => {
  assert.equal(X.categorieNps(10), 'promoteur');
  assert.equal(X.categorieNps(7), 'passif');
  assert.equal(X.categorieNps(0), 'detracteur');
  assert.equal(X.categorieNps(null), null);
});

test('CSV : séparateur point-virgule, guillemets, sauts de ligne et protection contre les formules', () => {
  const csv = X.csv([{ titre: 'Client', val: r => r.c }, { titre: 'Note', val: r => r.n }], [{ c: 'Ben "Ali"; Sana', n: 9 }, { c: '=HYPERLINK("x")', n: null }, { c: 'a\nb', n: -3 }]);
  assert.ok(csv.startsWith('\uFEFFClient;Note\r\n'));
  assert.match(csv, /"Ben ""Ali""; Sana";9\r\n/);
  assert.match(csv, /"'=HYPERLINK\(""x""\)";\r\n/);
  assert.match(csv, /"a\nb";-3\r\n$/);   // un nombre négatif n'est pas une formule
});

test('recherche de clients : nom, e-mail, téléphones ; apostrophes échappées', () => {
  const f = X.filtreRechercheContact("O'Brien");
  assert.equal(f, "(contains(fullname,'O''Brien') or contains(emailaddress1,'O''Brien') or contains(telephone1,'O''Brien') or contains(mobilephone,'O''Brien'))");
  assert.equal(X.filtreRechercheContact('  '), null);
});

test('chronologie client : invitations, réponses et retours, du plus récent au plus ancien', () => {
  const c = X.chronologie({
    invitations: [{ inet_invitationid: 'i1', createdon: '2026-01-01T10:00:00Z' }],
    reponses: [{ inet_reponseid: 'r1', createdon: '2026-01-03T10:00:00Z' }],
    retours: [{ inet_retourid: 't1', createdon: '2026-01-02T10:00:00Z' }],
  });
  assert.deepEqual(c.map(x => x.type + ':' + x.id), ['reponse:r1', 'retour:t1', 'invitation:i1']);
});

test('page de résultats lue depuis la Web API', () => {
  const p = X.lirePage({ value: [{ a: 1 }], '@Microsoft.Dynamics.CRM.totalrecordcount': 120, '@Microsoft.Dynamics.CRM.morerecords': true });
  assert.deepEqual(p, { lignes: [{ a: 1 }], total: 120, plus: true });
  assert.deepEqual(X.lirePage({ value: [], '@Microsoft.Dynamics.CRM.totalrecordcount': -1 }), { lignes: [], total: null, plus: false });
});

test('filtre par nom de client (texte) : jointure interne sur le contact, caractères XML échappés', () => {
  const x = X.fetchReponses({ clientTexte: 'Ben <Ali>' });
  assert.match(x, /<link-entity name="contact"[^>]*link-type="inner"[^>]*>.*<condition attribute="fullname" operator="like" value="%Ben &lt;Ali>%"\/>/);
  assert.match(X.fetchInvitations({ clientTexte: 'Nour' }), /<link-entity name="contact"[^>]*link-type="inner"[^>]*>.*fullname" operator="like" value="%Nour%"/);
});

test('réponses lisibles : ordre des questions, libellés d\'options, listes, matrices, clés inconnues à la fin', () => {
  const questions = [
    { cle: 'note', libelle: { fr: 'Note ?', en: 'Score?' }, options: [] },
    { cle: 'motif', libelle: { fr: 'Motif ?' }, options: [{ valeur: 'm0', fr: 'Retard', en: 'Late' }, { valeur: 'm1', fr: 'Prix' }] },
    { cle: 'grille', libelle: { fr: 'Grille' }, options: [] },
  ];
  const r = X.reponsesLisibles({ autre: 'x', grille: { accueil: 4 }, motif: ['m0', 'm1'], note: 3 }, questions, 'en');
  assert.deepEqual(r, [
    { cle: 'note', question: 'Score?', reponse: '3' },
    { cle: 'motif', question: 'Motif ?', reponse: 'Late, Prix' },
    { cle: 'grille', question: 'Grille', reponse: 'accueil : 4' },
    { cle: 'autre', question: 'autre', reponse: 'x' },
  ]);
  assert.deepEqual(X.reponsesLisibles('{"note":true}', [], 'fr'), [{ cle: 'note', question: 'note', reponse: 'Oui' }]);
  assert.deepEqual(X.reponsesLisibles('pas du json', [], 'fr'), []);
});

test('filtre par compte : réponses et invitations ; colonne compte demandée', () => {
  const r = X.fetchReponses({ compte: G });
  assert.match(r, new RegExp('attribute="inet_compte" operator="eq" value="' + G));
  assert.match(r, /<attribute name="inet_compte"\/>/);
  const i = X.fetchInvitations({ compte: '{' + G + '}' });
  assert.match(i, new RegExp('attribute="inet_compte" operator="eq" value="' + G));
  assert.match(i, /<attribute name="inet_compte"\/>/);
  assert.match(X.fetchEntonnoir({ compte: G }), /inet_compte" operator="eq"/);
  assert.throws(() => X.fetchReponses({ compte: 'x' }), /invalide/);
});

test('filtre de recherche de comptes : nom, téléphone, e-mail, numéro', () => {
  assert.equal(X.filtreRechercheCompte("L'Atelier"), "(contains(name,'L''Atelier') or contains(telephone1,'L''Atelier') or contains(emailaddress1,'L''Atelier') or contains(accountnumber,'L''Atelier'))");
  assert.equal(X.filtreRechercheCompte(''), null);
});
