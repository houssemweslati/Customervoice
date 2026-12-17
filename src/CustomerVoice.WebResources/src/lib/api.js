import { lirePage } from './explorateur.js';

// Accès au CRM par la Web API OData v9.0, avec la session de l'utilisateur (ses droits s'appliquent).
// Fonctionne dans l'interface unifiée, le web client 9.0, on-prem et online, sans ressource externe.
// Les noms d'ensembles d'entités et de propriétés de navigation sont lus dans les métadonnées :
// aucune hypothèse sur la casse des noms de schéma (inet_Enquete…).

/** URL de l'organisation déduite de l'adresse d'une web resource. */
export function deriveClientUrl(href) {
  const i = href.toLowerCase().indexOf('/webresources/');
  if (i < 0) return new URL(href).origin;
  let base = href.substring(0, i);
  // Segment de cache « /%7B636…%7D » ajouté par le CRM devant WebResources.
  base = base.replace(/\/(%7B|\{)[0-9]+(%7D|\})$/i, '');
  return base;
}

/** URL de l'organisation : contexte Xrm si disponible, sinon l'adresse de la page. */
export function clientUrl(win = globalThis.window) {
  const tries = [
    () => win.parent && win.parent.Xrm && win.parent.Xrm.Utility.getGlobalContext().getClientUrl(),
    () => win.Xrm && win.Xrm.Utility.getGlobalContext().getClientUrl(),
    () => typeof win.GetGlobalContext === 'function' && win.GetGlobalContext().getClientUrl(),
  ];
  for (const t of tries) {
    try { const u = t(); if (u) return u.replace(/\/$/, ''); } catch (e) { /* contexte absent */ }
  }
  return deriveClientUrl(win.location.href);
}

/** Id de l'utilisateur connecté (contexte Xrm), sans accolades, ou null. */
export function utilisateurId(win = globalThis.window) {
  const tries = [
    () => win.parent && win.parent.Xrm && win.parent.Xrm.Utility.getGlobalContext().userSettings.userId,
    () => win.Xrm && win.Xrm.Utility.getGlobalContext().userSettings.userId,
    () => typeof win.GetGlobalContext === 'function' && win.GetGlobalContext().userSettings.userId,
  ];
  for (const t of tries) {
    try { const u = t(); if (u) return String(u).replace(/[{}]/g, '').toLowerCase(); } catch (e) { /* contexte absent */ }
  }
  return null;
}

export class ApiError extends Error {
  constructor(message, status) { super(message); this.status = status; }
}

function guidFromEntityId(header) {
  const m = /\(([0-9a-f-]{36})\)\s*$/i.exec(header || '');
  return m ? m[1] : null;
}

/** Lien vers un enregistrement, pour les colonnes de recherche : <c>ref('contact', id)</c>. */
export function ref(entity, id) { return id ? { $ref: true, entity, id: String(id).replace(/[{}]/g, '') } : null; }

export function createApi({ baseUrl, fetchImpl = globalThis.fetch.bind(globalThis) }) {
  const root = baseUrl.replace(/\/$/, '') + '/api/data/v9.0/';
  const setNames = new Map();
  const navProps = new Map();

  async function http(method, path, body, extraHeaders = {}) {
    const headers = {
      'Accept': 'application/json',
      'OData-MaxVersion': '4.0',
      'OData-Version': '4.0',
      'Prefer': 'odata.include-annotations="*"',
      ...extraHeaders,
    };
    if (body !== undefined) headers['Content-Type'] = 'application/json; charset=utf-8';
    const res = await fetchImpl(root + path, {
      method, headers, credentials: 'same-origin', body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (!res.ok) {
      let msg = res.status + ' ' + (res.statusText || '');
      try { const j = await res.json(); if (j && j.error && j.error.message) msg = j.error.message; } catch (e) { /* corps vide */ }
      throw new ApiError(msg, res.status);
    }
    return res;
  }

  async function json(res) { return res.status === 204 ? null : res.json(); }

  async function entitySet(entity) {
    if (setNames.has(entity)) return setNames.get(entity);
    const r = await json(await http('GET', "EntityDefinitions(LogicalName='" + entity + "')?$select=EntitySetName"));
    setNames.set(entity, r.EntitySetName);
    return r.EntitySetName;
  }

  /** Propriété de navigation d'une colonne de recherche (ex. inet_enquete → inet_Enquete). */
  async function navProp(entity, attribute, target) {
    const key = entity + '|' + attribute + '|' + (target || '');
    if (navProps.has(key)) return navProps.get(key);
    const r = await json(await http('GET', "EntityDefinitions(LogicalName='" + entity + "')/ManyToOneRelationships"
      + "?$select=ReferencingAttribute,ReferencedEntity,ReferencingEntityNavigationPropertyName"
      + "&$filter=ReferencingAttribute eq '" + attribute + "'"));
    const rels = r.value || [];
    const rel = rels.find(x => !target || x.ReferencedEntity === target) || rels[0];
    if (!rel) throw new ApiError('Colonne de recherche inconnue : ' + entity + '.' + attribute, 0);
    navProps.set(key, rel.ReferencingEntityNavigationPropertyName);
    return rel.ReferencingEntityNavigationPropertyName;
  }

  /** Transforme les valeurs ref(...) en liaisons OData ; null efface la recherche (par une requête séparée). */
  async function payload(entity, data) {
    const out = {};
    const clears = [];
    for (const [k, v] of Object.entries(data)) {
      if (v && v.$ref) {
        const nav = await navProp(entity, k, v.entity);
        out[nav + '@odata.bind'] = '/' + (await entitySet(v.entity)) + '(' + v.id + ')';
      } else if (v === null && k.endsWith('@lookup')) {
        clears.push(k.replace('@lookup', ''));
      } else {
        out[k] = v;
      }
    }
    return { out, clears };
  }

  const api = {
    root,
    entitySet,
    navProp,

    async get(entity, id, select) {
      const q = select ? '?$select=' + select.join(',') : '';
      return json(await http('GET', (await entitySet(entity)) + '(' + clean(id) + ')' + q));
    },

    /** Requête OData : options = '$select=…&$filter=…'. Toutes les pages sont lues (max 50 000 lignes). */
    async list(entity, options = '') {
      let url = (await entitySet(entity)) + (options ? '?' + options : '');
      const rows = [];
      for (let page = 0; page < 10 && url; page++) {
        const r = await json(await http('GET', url, undefined, { 'Prefer': 'odata.maxpagesize=5000,odata.include-annotations="*"' }));
        rows.push(...(r.value || []));
        const next = r['@odata.nextLink'];
        url = next ? next.substring(next.indexOf('/api/data/v9.0/') + '/api/data/v9.0/'.length) : null;
      }
      return rows;
    },

    async fetchXml(entity, xml) {
      const r = await json(await http('GET', (await entitySet(entity)) + '?fetchXml=' + encodeURIComponent(xml)));
      return r.value || [];
    },

    /** Une page d'une requête FetchXML (page / count / returntotalrecordcount) : {lignes, total, plus}. */
    async fetchXmlPage(entity, xml) {
      return lirePage(await json(await http('GET', (await entitySet(entity)) + '?fetchXml=' + encodeURIComponent(xml))));
    },

    async create(entity, data) {
      const { out } = await payload(entity, data);
      const res = await http('POST', await entitySet(entity), out);
      return guidFromEntityId(res.headers.get('OData-EntityId'));
    },

    async update(entity, id, data) {
      const { out, clears } = await payload(entity, data);
      if (Object.keys(out).length) await http('PATCH', (await entitySet(entity)) + '(' + clean(id) + ')', out, { 'If-Match': '*' });
      for (const attr of clears) {
        const nav = await navProp(entity, attr);
        await http('DELETE', (await entitySet(entity)) + '(' + clean(id) + ')/' + nav + '/$ref');
      }
    },

    async remove(entity, id) {
      await http('DELETE', (await entitySet(entity)) + '(' + clean(id) + ')');
    },

    /** Action ou Custom API non liée (POST), renvoie la réponse JSON. */
    async action(nom, corps) {
      return json(await http('POST', nom, corps || {}));
    },

    /** Utilisateur connecté. */
    async whoAmI() { return json(await http('GET', 'WhoAmI')); },

    /** Requête brute (métadonnées, audit…). */
    async raw(path) { return json(await http('GET', path)); },
  };
  return api;
}

function clean(id) { return String(id).replace(/[{}]/g, ''); }

/** Valeur formatée d'une colonne (libellé d'un choix, nom d'une recherche). */
export function formatted(row, attr) {
  return row[attr + '@OData.Community.Display.V1.FormattedValue'] ?? row[attr];
}

/** Identifiant d'une colonne de recherche lue par la Web API. */
export function lookupId(row, attr) { return row['_' + attr + '_value'] || null; }

let defaultApi = null;
export function api() {
  if (!defaultApi) defaultApi = createApi({ baseUrl: clientUrl() });
  return defaultApi;
}
