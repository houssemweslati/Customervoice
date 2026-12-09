using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>Accès Web API OData v9.0 (on-prem 9.0 et online), avec l'authentification du profil.</summary>
    public sealed class CrmApi : IDisposable
    {
        readonly HttpClient _http;
        readonly Authentification _auth;
        public string Racine { get; }
        public string Solution { get; set; } = Schema.Solution;

        public CrmApi(ProfilConnexion p, Action<string> messageCode)
        {
            _auth = new Authentification(p, messageCode);
            _http = new HttpClient(_auth.Gestionnaire()) { Timeout = TimeSpan.FromMinutes(10) };
            Racine = p.UrlOrganisation + "/api/data/v9.0/";
        }

        public void Dispose() { _http.Dispose(); }

        /// <summary>Certificat HTTPS refusé lors du dernier appel (null si aucun).</summary>
        public System.Security.Cryptography.X509Certificates.X509Certificate2 CertificatRefuse { get { return _auth.CertificatRefuse; } }

        public async Task<string> Envoyer(HttpMethod m, string chemin, object corps, CancellationToken ct, bool solution = false, IDictionary<string, string> entetes = null)
        {
            var req = new HttpRequestMessage(m, chemin.StartsWith("http", StringComparison.Ordinal) ? chemin : Racine + chemin);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.Add("OData-MaxVersion", "4.0");
            req.Headers.Add("OData-Version", "4.0");
            req.Headers.Add("Prefer", "odata.include-annotations=\"*\"");
            if (solution) req.Headers.Add("MSCRM.SolutionUniqueName", Solution);
            if (entetes != null) foreach (var e in entetes) req.Headers.Add(e.Key, e.Value);
            var jeton = await _auth.Jeton(_http, ct).ConfigureAwait(false);
            if (jeton != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
            if (corps != null) req.Content = new StringContent(corps as string ?? Json.Ecrire(corps), Encoding.UTF8, "application/json");
            using (var rep = await _http.SendAsync(req, ct).ConfigureAwait(false))
            {
                var txt = rep.Content == null ? "" : await rep.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (rep.IsSuccessStatusCode)
                {
                    IEnumerable<string> id;
                    if (txt.Length == 0 && rep.Headers.TryGetValues("OData-EntityId", out id)) return id.First();
                    return txt;
                }
                var msg = Diagnostic.Corps((int)rep.StatusCode, rep.ReasonPhrase, txt, rep.Headers.WwwAuthenticate.Select(h => h.Scheme));
                if (rep.StatusCode == HttpStatusCode.NotFound) throw new IntrouvableException(msg);
                throw new CrmException(msg, (int)rep.StatusCode);
            }
        }

        public async Task<Dictionary<string, object>> Get(string chemin, CancellationToken ct)
        {
            return Json.Objet(await Envoyer(HttpMethod.Get, chemin, null, ct).ConfigureAwait(false));
        }

        /// <summary>null si l'enregistrement ou la définition n'existe pas.</summary>
        public async Task<Dictionary<string, object>> GetOuNull(string chemin, CancellationToken ct)
        {
            try { return await Get(chemin, ct).ConfigureAwait(false); }
            catch (IntrouvableException) { return null; }
        }

        public async Task<List<Dictionary<string, object>>> Liste(string chemin, CancellationToken ct)
        {
            var r = new List<Dictionary<string, object>>();
            string url = chemin;
            for (int i = 0; i < 20 && url != null; i++)
            {
                var o = await Get(url, ct).ConfigureAwait(false);
                r.AddRange(o.A("value").OfType<Dictionary<string, object>>());
                url = o.S("@odata.nextLink");
            }
            return r;
        }

        /// <summary>Crée et renvoie l'identifiant (lu dans l'en-tête OData-EntityId).</summary>
        public async Task<Guid> Creer(string ensemble, object corps, CancellationToken ct, bool solution = false)
        {
            var lien = await Envoyer(HttpMethod.Post, ensemble, corps, ct, solution).ConfigureAwait(false);
            var d = lien.LastIndexOf('(');
            Guid g;
            if (d >= 0 && Guid.TryParse(lien.Substring(d + 1, lien.Length - d - 2), out g)) return g;
            return Guid.Empty;
        }

        public Task Patch(string chemin, object corps, CancellationToken ct, bool solution = false)
        {
            return Envoyer(new HttpMethod("PATCH"), chemin, corps, ct, solution);
        }

        public Task Put(string chemin, object corps, CancellationToken ct, bool solution = true)
        {
            return Envoyer(HttpMethod.Put, chemin, corps, ct, solution, new Dictionary<string, string> { { "MSCRM.MergeLabels", "true" } });
        }

        public Task Supprimer(string chemin, CancellationToken ct) { return Envoyer(HttpMethod.Delete, chemin, null, ct); }

        public Task<string> Action(string nom, object corps, CancellationToken ct) { return Envoyer(HttpMethod.Post, nom, corps ?? new Dictionary<string, object>(), ct); }

        public static string Echapper(string s) { return (s ?? "").Replace("'", "''"); }
    }

    public class CrmException : Exception
    {
        public CrmException(string message, int statut) : base(message) { Statut = statut; }
        public int Statut { get; }
    }

    public sealed class IntrouvableException : CrmException
    {
        public IntrouvableException(string message) : base(message, 404) { }
    }
}
