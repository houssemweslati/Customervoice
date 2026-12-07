using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Enquetes.Service.Portail;

namespace Enquetes.Service.Crm;

/// <summary>Réglages de connexion (appsettings.json, section « Crm »). Aucun secret dans le fichier : voir README du service.</summary>
public sealed class CrmOptions
{
    /// <summary>URL de l'organisation, ex. https://crm.exemple.tn/Contoso ou https://org.crm4.dynamics.com</summary>
    public string Url { get; set; } = "";
    /// <summary>Windows (Negotiate/NTLM), ClientSecret (Entra ID) ou Adfs (OAuth ADFS, IFD).</summary>
    public string Authentification { get; set; } = "Windows";
    /// <summary>Windows : vide = compte du pool IIS / du service ; sinon DOMAINE\utilisateur (mot de passe : Crm__MotDePasse).</summary>
    public string? Utilisateur { get; set; }
    public string? MotDePasse { get; set; }
    public string? ClientId { get; set; }
    /// <summary>Ne jamais l'écrire dans appsettings.json : variable d'environnement Crm__ClientSecret.</summary>
    public string? ClientSecret { get; set; }
    /// <summary>Entra : identifiant du locataire. ADFS : URL du serveur ADFS (https://adfs.exemple.tn).</summary>
    public string? Autorite { get; set; }
    public int DelaiSecondes { get; set; } = 60;
}

/// <summary>Référence vers un enregistrement pour une colonne de recherche.</summary>
public sealed record CrmRef(string Entite, Guid Id);

/// <summary>Efface une colonne de recherche.</summary>
public sealed record CrmEffacer
{
    public static readonly CrmEffacer Valeur = new();
}

/// <summary>Client Web API OData v9.0. Erreurs réseau et 5xx → CrmIndisponibleException ; 4xx → InvalidOperationException.</summary>
public sealed class WebApiClient
{
    readonly HttpClient _http;
    readonly CrmOptions _o;
    readonly string _racine;
    readonly ConcurrentDictionary<string, string> _ensembles = new();
    readonly ConcurrentDictionary<string, string> _navigations = new();
    readonly SemaphoreSlim _verrouJeton = new(1, 1);
    string? _jeton;
    DateTime _expiration;

    public WebApiClient(HttpClient http, CrmOptions o)
    {
        _http = http; _o = o;
        _racine = o.Url.TrimEnd('/') + "/api/data/v9.0/";
        _http.Timeout = TimeSpan.FromSeconds(o.DelaiSecondes);
    }

    /// <summary>Gestionnaire HTTP selon le mode d'authentification.</summary>
    public static HttpMessageHandler Gestionnaire(CrmOptions o)
    {
        var h = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10), AutomaticDecompression = DecompressionMethods.All };
        if (string.Equals(o.Authentification, "Windows", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(o.Utilisateur)) h.Credentials = CredentialCache.DefaultNetworkCredentials;
            else
            {
                var p = o.Utilisateur.Split('\\', 2);
                h.Credentials = p.Length == 2 ? new NetworkCredential(p[1], o.MotDePasse, p[0]) : new NetworkCredential(o.Utilisateur, o.MotDePasse);
            }
        }
        return h;
    }

    async Task<string?> Jeton(CancellationToken ct)
    {
        if (string.Equals(_o.Authentification, "Windows", StringComparison.OrdinalIgnoreCase)) return null;
        if (_jeton != null && DateTime.UtcNow < _expiration) return _jeton;
        await _verrouJeton.WaitAsync(ct);
        try
        {
            if (_jeton != null && DateTime.UtcNow < _expiration) return _jeton;
            if (string.IsNullOrEmpty(_o.ClientId) || string.IsNullOrEmpty(_o.ClientSecret) || string.IsNullOrEmpty(_o.Autorite))
                throw new InvalidOperationException("Connexion OAuth incomplète : ClientId, Autorite et le secret (variable Crm__ClientSecret) sont obligatoires.");
            var ressource = new Uri(_o.Url).GetLeftPart(UriPartial.Authority);
            string url; Dictionary<string, string> corps;
            if (string.Equals(_o.Authentification, "Adfs", StringComparison.OrdinalIgnoreCase))
            {
                url = _o.Autorite.TrimEnd('/') + "/adfs/oauth2/token";
                corps = new() { ["grant_type"] = "client_credentials", ["client_id"] = _o.ClientId, ["client_secret"] = _o.ClientSecret, ["resource"] = ressource };
            }
            else
            {
                url = "https://login.microsoftonline.com/" + Uri.EscapeDataString(_o.Autorite) + "/oauth2/v2.0/token";
                corps = new() { ["grant_type"] = "client_credentials", ["client_id"] = _o.ClientId, ["client_secret"] = _o.ClientSecret, ["scope"] = ressource + "/.default" };
            }
            using var rep = await _http.PostAsync(url, new FormUrlEncodedContent(corps), ct);
            var txt = await rep.Content.ReadAsStringAsync(ct);
            if (!rep.IsSuccessStatusCode)
            {
                // Le message d'erreur du fournisseur ne contient pas le secret ; on n'écrit jamais le corps de la requête.
                var err = JsonNode.Parse(txt)?["error_description"]?.GetValue<string>() ?? ((int)rep.StatusCode).ToString();
                if ((int)rep.StatusCode >= 500) throw new CrmIndisponibleException("Fournisseur d'identité indisponible : " + err);
                throw new InvalidOperationException("Authentification refusée : " + err);
            }
            var j = JsonNode.Parse(txt)!;
            _jeton = j["access_token"]!.GetValue<string>();
            var duree = j["expires_in"] is JsonNode e ? (e.GetValueKind() == JsonValueKind.String ? int.Parse(e.GetValue<string>()) : e.GetValue<int>()) : 3600;
            _expiration = DateTime.UtcNow.AddSeconds(Math.Max(60, duree - 300));
            return _jeton;
        }
        finally { _verrouJeton.Release(); }
    }

    async Task<HttpResponseMessage> Envoyer(HttpMethod m, string chemin, JsonNode? corps, CancellationToken ct, string? prefer = null)
    {
        var req = new HttpRequestMessage(m, chemin.StartsWith("http") ? chemin : _racine + chemin);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.Add("OData-MaxVersion", "4.0");
        req.Headers.Add("OData-Version", "4.0");
        req.Headers.Add("Prefer", prefer ?? "odata.include-annotations=\"*\"");
        if (m == HttpMethod.Patch) req.Headers.Add("If-Match", "*");
        var jeton = await Jeton(ct);
        if (jeton != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        if (corps != null) req.Content = new StringContent(corps.ToJsonString(), Encoding.UTF8, "application/json");
        HttpResponseMessage rep;
        try { rep = await _http.SendAsync(req, ct); }
        catch (HttpRequestException e) { throw new CrmIndisponibleException("CRM injoignable : " + e.Message, e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested) { throw new CrmIndisponibleException("CRM : délai dépassé.", e); }
        if (rep.IsSuccessStatusCode) return rep;
        var txt = await rep.Content.ReadAsStringAsync(ct);
        string msg;
        try { msg = JsonNode.Parse(txt)?["error"]?["message"]?.GetValue<string>() ?? ((int)rep.StatusCode).ToString(); }
        catch (JsonException) { msg = ((int)rep.StatusCode) + " " + rep.ReasonPhrase; }
        rep.Dispose();
        if ((int)rep.StatusCode >= 500 || rep.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout) throw new CrmIndisponibleException("CRM : " + msg);
        if (rep.StatusCode == HttpStatusCode.Unauthorized) { _jeton = null; throw new CrmIndisponibleException("CRM : accès refusé (401), vérifier le compte du service."); }
        throw new InvalidOperationException(msg);
    }

    static async Task<JsonObject> Json(HttpResponseMessage r, CancellationToken ct)
    {
        using (r) return (JsonNode.Parse(await r.Content.ReadAsStringAsync(ct)) as JsonObject) ?? new JsonObject();
    }

    public async Task<string> Ensemble(string entite, CancellationToken ct)
    {
        if (_ensembles.TryGetValue(entite, out var s)) return s;
        var r = await Json(await Envoyer(HttpMethod.Get, "EntityDefinitions(LogicalName='" + entite + "')?$select=EntitySetName", null, ct), ct);
        return _ensembles[entite] = r["EntitySetName"]!.GetValue<string>();
    }

    async Task<string> Navigation(string entite, string attribut, string cible, CancellationToken ct)
    {
        var cle = entite + "|" + attribut + "|" + cible;
        if (_navigations.TryGetValue(cle, out var s)) return s;
        var r = await Json(await Envoyer(HttpMethod.Get, "EntityDefinitions(LogicalName='" + entite + "')/ManyToOneRelationships"
            + "?$select=ReferencingAttribute,ReferencedEntity,ReferencingEntityNavigationPropertyName&$filter=ReferencingAttribute eq '" + attribut + "'", null, ct), ct);
        var rel = r["value"]!.AsArray().OfType<JsonObject>().FirstOrDefault(x => x["ReferencedEntity"]?.GetValue<string>() == cible)
            ?? r["value"]!.AsArray().OfType<JsonObject>().FirstOrDefault()
            ?? throw new InvalidOperationException("Recherche inconnue : " + entite + "." + attribut);
        return _navigations[cle] = rel["ReferencingEntityNavigationPropertyName"]!.GetValue<string>();
    }

    async Task<(JsonObject corps, List<string> effacer)> Preparer(string entite, IDictionary<string, object?> colonnes, CancellationToken ct)
    {
        var o = new JsonObject();
        var effacer = new List<string>();
        foreach (var (k, v) in colonnes)
        {
            switch (v)
            {
                case CrmRef r: o[await Navigation(entite, k, r.Entite, ct) + "@odata.bind"] = "/" + await Ensemble(r.Entite, ct) + "(" + r.Id + ")"; break;
                case CrmEffacer: effacer.Add(k); break;
                case null: o[k] = null; break;
                case JsonNode n: o[k] = n.DeepClone(); break;
                case DateTime d: o[k] = d.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"); break;
                default: o[k] = JsonValue.Create(v); break;
            }
        }
        return (o, effacer);
    }

    public async Task<JsonObject?> Lire(string entite, Guid id, string select, CancellationToken ct)
    {
        try { return await Json(await Envoyer(HttpMethod.Get, await Ensemble(entite, ct) + "(" + id + ")?$select=" + select, null, ct), ct); }
        catch (InvalidOperationException e) when (e.Message.Contains("Does Not Exist", StringComparison.OrdinalIgnoreCase) || e.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase)) { return null; }
    }

    /// <summary>Requête OData ; toutes les pages (au plus 50 000 lignes).</summary>
    public async Task<List<JsonObject>> Lister(string entite, string requete, CancellationToken ct)
    {
        var res = new List<JsonObject>();
        string? url = await Ensemble(entite, ct) + "?" + requete;
        for (var page = 0; page < 10 && url != null; page++)
        {
            var r = await Json(await Envoyer(HttpMethod.Get, url, null, ct, "odata.maxpagesize=5000,odata.include-annotations=\"*\""), ct);
            res.AddRange(r["value"]!.AsArray().OfType<JsonObject>());
            url = r["@odata.nextLink"]?.GetValue<string>();
        }
        return res;
    }

    public async Task<List<JsonObject>> FetchXml(string entite, string fetchXml, CancellationToken ct)
    {
        var r = await Json(await Envoyer(HttpMethod.Get, await Ensemble(entite, ct) + "?fetchXml=" + Uri.EscapeDataString(fetchXml), null, ct), ct);
        return r["value"]!.AsArray().OfType<JsonObject>().ToList();
    }

    public async Task<Guid> Creer(string entite, IDictionary<string, object?> colonnes, CancellationToken ct)
    {
        var (corps, _) = await Preparer(entite, colonnes, ct);
        using var rep = await Envoyer(HttpMethod.Post, await Ensemble(entite, ct), corps, ct);
        var lien = rep.Headers.TryGetValues("OData-EntityId", out var v) ? v.First() : "";
        var debut = lien.LastIndexOf('(');
        return Guid.Parse(lien.Substring(debut + 1, lien.Length - debut - 2));
    }

    public async Task MettreAJour(string entite, Guid id, IDictionary<string, object?> colonnes, CancellationToken ct)
    {
        var (corps, effacer) = await Preparer(entite, colonnes, ct);
        var chemin = await Ensemble(entite, ct) + "(" + id + ")";
        if (corps.Count > 0) (await Envoyer(HttpMethod.Patch, chemin, corps, ct)).Dispose();
        foreach (var a in effacer) (await Envoyer(HttpMethod.Delete, chemin + "/" + await Navigation(entite, a, "", ct) + "/$ref", null, ct)).Dispose();
    }

    public async Task Supprimer(string entite, Guid id, CancellationToken ct) =>
        (await Envoyer(HttpMethod.Delete, await Ensemble(entite, ct) + "(" + id + ")", null, ct)).Dispose();

    public async Task Action(string chemin, JsonObject corps, CancellationToken ct) => (await Envoyer(HttpMethod.Post, chemin, corps, ct)).Dispose();

    public async Task<Guid> MoiMeme(CancellationToken ct) => Guid.Parse((await Json(await Envoyer(HttpMethod.Get, "WhoAmI", null, ct), ct))["UserId"]!.GetValue<string>());
}
