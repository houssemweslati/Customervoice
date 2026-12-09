using CustomerVoice;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CustomerVoice.Installer.Logique
{
    public enum ModeConnexion
    {
        /// <summary>On-prem : compte Windows de la session (Negotiate / NTLM).</summary>
        AdUtilisateurCourant,
        /// <summary>On-prem : domaine, utilisateur et mot de passe (NTLM).</summary>
        AdIdentifiants,
        /// <summary>Online : connexion interactive (MFA) par code d'appareil.</summary>
        OAuth,
        /// <summary>Online : application Entra ID et secret client.</summary>
        SecretClient,
        /// <summary>Online : application Entra ID et certificat (magasin Windows).</summary>
        Certificat,
    }

    /// <summary>Profil de connexion. Les secrets ne sont jamais journalisés ; sur disque ils sont protégés (DPAPI).</summary>
    public sealed class ProfilConnexion
    {
        public string Nom { get; set; } = "";
        public ModeConnexion Mode { get; set; }
        public string Url { get; set; } = "";
        public string Domaine { get; set; }
        public string Utilisateur { get; set; }
        public string MotDePasse { get; set; }
        /// <summary>Identifiant d'application Entra ID. Vide en OAuth : application publique de Microsoft.</summary>
        public string ClientId { get; set; }
        public string SecretClient { get; set; }
        /// <summary>Entra : locataire (domaine ou GUID).</summary>
        public string Autorite { get; set; }
        public string Empreinte { get; set; }
        public bool MarqueProduction { get; set; }
        /// <summary>Empreinte du certificat HTTPS du CRM approuvée explicitement (autorité interne non reconnue par ce poste).</summary>
        public string CertificatApprouve { get; set; }

        /// <summary>Application publique utilisée par les exemples Microsoft pour Dynamics 365.</summary>
        public const string ClientPublic = "51f81489-12ee-4a9e-aaae-a2591f45987d";

        public string UrlOrganisation { get { return (Url ?? "").Trim().TrimEnd('/'); } }

        /// <summary>Description sûre pour le journal : jamais de mot de passe ni de secret.</summary>
        public string Masque()
        {
            var p = new List<string> { "Mode=" + Mode, "Url=" + UrlOrganisation };
            if (!string.IsNullOrEmpty(Domaine)) p.Add("Domaine=" + Domaine);
            if (!string.IsNullOrEmpty(Utilisateur)) p.Add("Utilisateur=" + Utilisateur);
            if (!string.IsNullOrEmpty(MotDePasse)) p.Add("MotDePasse=****");
            if (!string.IsNullOrEmpty(ClientId)) p.Add("ClientId=" + ClientId);
            if (!string.IsNullOrEmpty(SecretClient)) p.Add("SecretClient=****");
            if (!string.IsNullOrEmpty(Autorite)) p.Add("Autorite=" + Autorite);
            if (!string.IsNullOrEmpty(Empreinte)) p.Add("Certificat=" + Empreinte);
            return string.Join(" ; ", p);
        }

        public IReadOnlyList<string> Erreurs()
        {
            var e = new List<string>();
            Uri u;
            if (!Uri.TryCreate(UrlOrganisation, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) e.Add("URL de l'organisation invalide.");
            switch (Mode)
            {
                case ModeConnexion.AdIdentifiants:
                    if (string.IsNullOrWhiteSpace(Utilisateur)) e.Add("Utilisateur obligatoire.");
                    if (string.IsNullOrEmpty(MotDePasse)) e.Add("Mot de passe obligatoire.");
                    break;
                case ModeConnexion.SecretClient:
                case ModeConnexion.Certificat:
                    if (string.IsNullOrWhiteSpace(ClientId)) e.Add("Identifiant d'application obligatoire.");
                    if (string.IsNullOrWhiteSpace(Autorite)) e.Add("Locataire (tenant) obligatoire.");
                    if (Mode == ModeConnexion.SecretClient && string.IsNullOrEmpty(SecretClient)) e.Add("Secret client obligatoire.");
                    if (Mode == ModeConnexion.Certificat && string.IsNullOrWhiteSpace(Empreinte)) e.Add("Empreinte du certificat obligatoire.");
                    break;
            }
            return e;
        }
    }

    /// <summary>Garde-fou : une organisation de production demande de recopier son nom exact.</summary>
    public static class GardeFouProduction
    {
        public static bool ConfirmationRequise(string organisation, string url, bool marque)
        {
            return marque || Contient(organisation, "prod") || Contient(url, "prod");
        }

        public static bool Confirme(string saisie, string organisation)
        {
            return !string.IsNullOrEmpty(organisation) && string.Equals((saisie ?? "").Trim(), organisation, StringComparison.Ordinal);
        }

        static bool Contient(string s, string x) { return s != null && s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    public interface IProtecteur
    {
        string Proteger(string clair);
        string Deproteger(string protege);
    }

    /// <summary>Un fichier JSON par profil ; mots de passe et secrets protégés par IProtecteur (DPAPI sous Windows).</summary>
    public sealed class MagasinProfils
    {
        readonly string _dossier;
        readonly IProtecteur _p;
        public MagasinProfils(string dossier, IProtecteur p) { _dossier = dossier; _p = p; Directory.CreateDirectory(dossier); }

        static string Fichier(string nom) { return new string(nom.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray()) + ".json"; }

        public void Enregistrer(ProfilConnexion x)
        {
            var o = new Dictionary<string, object>
            {
                { "nom", x.Nom }, { "mode", x.Mode.ToString() }, { "url", x.Url }, { "domaine", x.Domaine }, { "utilisateur", x.Utilisateur },
                { "motDePasse", string.IsNullOrEmpty(x.MotDePasse) ? null : _p.Proteger(x.MotDePasse) }, { "clientId", x.ClientId },
                { "secretClient", string.IsNullOrEmpty(x.SecretClient) ? null : _p.Proteger(x.SecretClient) }, { "autorite", x.Autorite },
                { "empreinte", x.Empreinte }, { "production", x.MarqueProduction }, { "certificatApprouve", x.CertificatApprouve },
            };
            File.WriteAllText(Path.Combine(_dossier, Fichier(x.Nom)), Json.Ecrire(o));
        }

        public IReadOnlyList<ProfilConnexion> Tous()
        {
            var r = new List<ProfilConnexion>();
            foreach (var f in Directory.GetFiles(_dossier, "*.json"))
            {
                try
                {
                    var o = Json.Objet(File.ReadAllText(f));
                    ModeConnexion m;
                    // Ancien mode « Ifd » (ADFS) retiré : relu en authentification AD (domaine, utilisateur, mot de passe).
                    if (string.Equals(o.S("mode"), "Ifd", StringComparison.OrdinalIgnoreCase)) m = ModeConnexion.AdIdentifiants;
                    else Enum.TryParse(o.S("mode"), out m);
                    r.Add(new ProfilConnexion
                    {
                        Nom = o.S("nom"), Mode = m, Url = o.S("url"), Domaine = o.S("domaine"), Utilisateur = o.S("utilisateur"),
                        MotDePasse = o.S("motDePasse") == null ? null : _p.Deproteger(o.S("motDePasse")), ClientId = o.S("clientId"),
                        SecretClient = o.S("secretClient") == null ? null : _p.Deproteger(o.S("secretClient")), Autorite = o.S("autorite"),
                        Empreinte = o.S("empreinte"), MarqueProduction = o.B("production"), CertificatApprouve = o.S("certificatApprouve"),
                    });
                }
                catch (Exception) { /* profil illisible (autre utilisateur Windows) : ignoré */ }
            }
            return r.OrderBy(x => x.Nom).ToList();
        }
    }

    /// <summary>Authentification : gestionnaire HTTP (Windows) ou jeton porteur (OAuth), selon le mode.</summary>
    public sealed class Authentification
    {
        readonly ProfilConnexion _p;
        readonly Action<string> _messageCode;
        readonly SemaphoreSlim _verrou = new SemaphoreSlim(1, 1);
        string _jeton, _rafraichissement;
        DateTime _expiration;

        /// <param name="messageCode">Connexion interactive : affiche à l'utilisateur l'adresse et le code à saisir.</param>
        public Authentification(ProfilConnexion p, Action<string> messageCode) { _p = p; _messageCode = messageCode ?? (m => { }); }

        /// <summary>Certificat présenté par le serveur lors de la dernière connexion refusée (pour proposer de l'approuver).</summary>
        public System.Security.Cryptography.X509Certificates.X509Certificate2 CertificatRefuse { get; private set; }

        public HttpMessageHandler Gestionnaire()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var h = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, PreAuthenticate = true };
            if (_p.Mode == ModeConnexion.AdUtilisateurCourant) h.UseDefaultCredentials = true;
            else if (_p.Mode == ModeConnexion.AdIdentifiants) h.Credentials = Identifiants.Construire(_p.Domaine, _p.Utilisateur, _p.MotDePasse);
            h.ServerCertificateCustomValidationCallback = (req, cert, chaine, erreurs) =>
            {
                if (CertificatServeur.Accepter(erreurs, cert == null ? null : cert.Thumbprint, _p.CertificatApprouve)) return true;
                CertificatRefuse = cert == null ? null : new System.Security.Cryptography.X509Certificates.X509Certificate2(cert);
                return false;
            };
            return h;
        }

        string Ressource { get { var u = new Uri(_p.UrlOrganisation); return u.GetLeftPart(UriPartial.Authority); } }

        public async Task<string> Jeton(HttpClient http, CancellationToken ct)
        {
            if (_p.Mode == ModeConnexion.AdUtilisateurCourant || _p.Mode == ModeConnexion.AdIdentifiants) return null;
            if (_jeton != null && DateTime.UtcNow < _expiration) return _jeton;
            await _verrou.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (_jeton != null && DateTime.UtcNow < _expiration) return _jeton;
                Dictionary<string, object> r;
                switch (_p.Mode)
                {
                    case ModeConnexion.SecretClient:
                        r = await Poster(http, Entra("token"), new Dictionary<string, string>
                        {
                            { "grant_type", "client_credentials" }, { "client_id", _p.ClientId }, { "client_secret", _p.SecretClient }, { "scope", Ressource + "/.default" },
                        }, ct).ConfigureAwait(false);
                        break;
                    case ModeConnexion.Certificat:
                        r = await Poster(http, Entra("token"), new Dictionary<string, string>
                        {
                            { "grant_type", "client_credentials" }, { "client_id", _p.ClientId }, { "scope", Ressource + "/.default" },
                            { "client_assertion_type", "urn:ietf:params:oauth:client-assertion-type:jwt-bearer" },
                            { "client_assertion", Assertion(_p.ClientId, Entra("token"), Certificat(_p.Empreinte)) },
                        }, ct).ConfigureAwait(false);
                        break;
                    default:
                        r = _rafraichissement != null
                            ? await Poster(http, Entra("token"), new Dictionary<string, string> { { "grant_type", "refresh_token" }, { "client_id", ClientInteractif }, { "refresh_token", _rafraichissement }, { "scope", Ressource + "/.default offline_access" } }, ct).ConfigureAwait(false)
                            : await CodeAppareil(http, ct).ConfigureAwait(false);
                        break;
                }
                _jeton = r.S("access_token");
                _rafraichissement = r.S("refresh_token") ?? _rafraichissement;
                var duree = r.I("expires_in") ?? (int.TryParse(r.S("expires_in"), out var d) ? d : 3600);
                _expiration = DateTime.UtcNow.AddSeconds(Math.Max(60, duree - 300));
                return _jeton;
            }
            finally { _verrou.Release(); }
        }

        string ClientInteractif { get { return string.IsNullOrWhiteSpace(_p.ClientId) ? ProfilConnexion.ClientPublic : _p.ClientId; } }

        string Entra(string point)
        {
            var locataire = string.IsNullOrWhiteSpace(_p.Autorite) ? "organizations" : _p.Autorite.Trim();
            return "https://login.microsoftonline.com/" + Uri.EscapeDataString(locataire) + "/oauth2/v2.0/" + point;
        }

        async Task<Dictionary<string, object>> CodeAppareil(HttpClient http, CancellationToken ct)
        {
            var c = await Poster(http, Entra("devicecode"), new Dictionary<string, string> { { "client_id", ClientInteractif }, { "scope", Ressource + "/.default offline_access" } }, ct).ConfigureAwait(false);
            _messageCode(c.S("message") ?? ("Ouvrez " + c.S("verification_uri") + " et saisissez le code " + c.S("user_code")));
            var intervalle = Math.Max(2, c.I("interval") ?? 5);
            var fin = DateTime.UtcNow.AddSeconds(c.I("expires_in") ?? 900);
            while (DateTime.UtcNow < fin)
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalle), ct).ConfigureAwait(false);
                using (var rep = await http.PostAsync(Entra("token"), new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    { "grant_type", "urn:ietf:params:oauth:grant-type:device_code" }, { "client_id", ClientInteractif }, { "device_code", c.S("device_code") },
                }), ct).ConfigureAwait(false))
                {
                    var o = Json.Objet(await rep.Content.ReadAsStringAsync().ConfigureAwait(false));
                    if (rep.IsSuccessStatusCode) { _messageCode(""); return o; }
                    var err = o.S("error");
                    if (err == "authorization_pending") continue;
                    if (err == "slow_down") { intervalle += 5; continue; }
                    throw new InvalidOperationException("Connexion refusée : " + (o.S("error_description") ?? err));
                }
            }
            throw new TimeoutException("Code de connexion expiré : recommencez.");
        }

        static async Task<Dictionary<string, object>> Poster(HttpClient http, string url, Dictionary<string, string> corps, CancellationToken ct)
        {
            using (var rep = await http.PostAsync(url, new FormUrlEncodedContent(corps), ct).ConfigureAwait(false))
            {
                var txt = await rep.Content.ReadAsStringAsync().ConfigureAwait(false);
                Dictionary<string, object> o;
                try { o = Json.Objet(txt); } catch (FormatException) { o = new Dictionary<string, object>(); }
                // Le corps envoyé (secrets) n'est jamais repris dans le message.
                if (!rep.IsSuccessStatusCode) throw new InvalidOperationException("Authentification refusée : " + (o.S("error_description") ?? ((int)rep.StatusCode).ToString()));
                return o;
            }
        }

        static X509Certificate2 Certificat(string empreinte)
        {
            var e = new string((empreinte ?? "").Where(Uri.IsHexDigit).ToArray());
            foreach (var lieu in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                var magasin = new X509Store(StoreName.My, lieu);
                magasin.Open(OpenFlags.ReadOnly);
                try
                {
                    var c = magasin.Certificates.Find(X509FindType.FindByThumbprint, e, false);
                    if (c.Count > 0) return c[0];
                }
                finally { magasin.Close(); }
            }
            throw new InvalidOperationException("Certificat " + e + " introuvable dans le magasin « Personnel ».");
        }

        /// <summary>Assertion JWT signée (RS256) pour l'authentification par certificat.</summary>
        public static string Assertion(string clientId, string audience, X509Certificate2 cert)
        {
            Func<byte[], string> b64 = b => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var maintenant = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            var entete = Json.Ecrire(new Dictionary<string, object> { { "alg", "RS256" }, { "typ", "JWT" }, { "x5t", b64(cert.GetCertHash()) } });
            var charge = Json.Ecrire(new Dictionary<string, object>
            {
                { "aud", audience }, { "iss", clientId }, { "sub", clientId }, { "jti", Guid.NewGuid().ToString() }, { "nbf", maintenant }, { "exp", maintenant + 600 },
            });
            var aSigner = b64(Encoding.UTF8.GetBytes(entete)) + "." + b64(Encoding.UTF8.GetBytes(charge));
            using (var rsa = cert.GetRSAPrivateKey())
            {
                if (rsa == null) throw new InvalidOperationException("Le certificat n'a pas de clé privée RSA accessible.");
                return aSigner + "." + b64(rsa.SignData(Encoding.UTF8.GetBytes(aSigner), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            }
        }
    }
}
