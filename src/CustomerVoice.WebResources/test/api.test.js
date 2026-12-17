import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createApi, deriveClientUrl, ref } from '../src/lib/api.js';

test('URL de l\'organisation déduite de la web resource', () => {
  assert.equal(deriveClientUrl('https://crm.exemple.tn/Contoso/%7B638912%7D/WebResources/inet_/enquetes/accueil.html?data=x'), 'https://crm.exemple.tn/Contoso');
  assert.equal(deriveClientUrl('https://org.crm4.dynamics.com/WebResources/inet_/enquetes/accueil.html'), 'https://org.crm4.dynamics.com');
});

function fakeFetch(routes) {
  const calls = [];
  const f = async (url, init) => {
    calls.push({ url, init });
    for (const [pattern, handler] of routes) {
      if (url.includes(pattern)) {
        const r = handler(url, init);
        return {
          ok: (r.status || 200) < 400, status: r.status || 200, statusText: '',
          headers: { get: k => (r.headers || {})[k] },
          json: async () => r.body,
        };
      }
    }
    return { ok: false, status: 404, statusText: 'Not Found', headers: { get: () => null }, json: async () => ({ error: { message: 'introuvable ' + url } }) };
  };
  f.calls = calls;
  return f;
}

test('création avec recherche : nom d\'ensemble et propriété de navigation lus dans les métadonnées', async () => {
  const f = fakeFetch([
    ["EntityDefinitions(LogicalName='inet_question')?$select", () => ({ body: { EntitySetName: 'inet_questions' } })],
    ["EntityDefinitions(LogicalName='inet_enquete')?$select", () => ({ body: { EntitySetName: 'inet_enquetes' } })],
    ['ManyToOneRelationships', () => ({ body: { value: [{ ReferencingAttribute: 'inet_enquete', ReferencedEntity: 'inet_enquete', ReferencingEntityNavigationPropertyName: 'inet_Enquete' }] } })],
    ['api/data/v9.0/inet_questions', () => ({ status: 204, headers: { 'OData-EntityId': 'https://x/api/data/v9.0/inet_questions(11111111-2222-3333-4444-555555555555)' } })],
  ]);
  const api = createApi({ baseUrl: 'https://x', fetchImpl: f });
  const id = await api.create('inet_question', { inet_cle: 'sat', inet_enquete: ref('inet_enquete', '{AAAAAAAA-0000-0000-0000-000000000000}') });
  assert.equal(id, '11111111-2222-3333-4444-555555555555');
  const post = f.calls.find(c => c.init.method === 'POST');
  assert.deepEqual(JSON.parse(post.init.body), { inet_cle: 'sat', 'inet_Enquete@odata.bind': '/inet_enquetes(AAAAAAAA-0000-0000-0000-000000000000)' });
});

test('message d\'erreur du CRM remonté tel quel', async () => {
  const f = fakeFetch([
    ["EntityDefinitions(LogicalName='inet_enquete')?$select", () => ({ body: { EntitySetName: 'inet_enquetes' } })],
    ['inet_enquetes(', () => ({ status: 400, body: { error: { message: 'Question « sat » : libellé arabe manquant.' } } })],
  ]);
  const api = createApi({ baseUrl: 'https://x', fetchImpl: f });
  await assert.rejects(api.update('inet_enquete', 'e', { inet_demandepublication: true }), /libellé arabe manquant/);
});

test('publication : uniquement par le champ déclencheur (plus de Custom API)', async () => {
  const { publier } = await import('../src/lib/enquetes.js');
  const appels = [];
  const faux = { action: async () => assert.fail('aucune Custom API'), update: async (t, id, c) => appels.push(['update', t, id, c]) };
  assert.equal(await publier(faux, 'e1'), null);
  assert.deepEqual(appels, [['update', 'inet_enquete', 'e1', { inet_demandepublication: true }]]);
  const refus = { update: async () => { const e = new Error('Question « sat » : libellé arabe manquant.'); e.status = 400; throw e; } };
  await assert.rejects(publier(refus, 'e1'), /libellé arabe/);
});

test('page FetchXML : total et « encore des lignes » lus dans les annotations', async () => {
  const f = fakeFetch([
    ["EntityDefinitions(LogicalName='inet_reponse')", () => ({ body: { EntitySetName: 'inet_reponses' } })],
    ['inet_reponses?fetchXml=', () => ({ body: { value: [{ a: 1 }], '@Microsoft.Dynamics.CRM.totalrecordcount': 75, '@Microsoft.Dynamics.CRM.morerecords': true } })],
  ]);
  const api = createApi({ baseUrl: 'https://x', fetchImpl: f });
  const p = await api.fetchXmlPage('inet_reponse', '<fetch page="1" count="50"><entity name="inet_reponse"/></fetch>');
  assert.deepEqual(p, { lignes: [{ a: 1 }], total: 75, plus: true });
  assert.match(f.calls[1].init.headers.Prefer, /odata\.include-annotations="\*"/);
});
