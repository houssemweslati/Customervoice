using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Helpers;
using System.Web.Hosting;
using System.Web.Mvc;
using CustomerVoice.Installer.Logique;
using CustomerVoice.Installer.Models;
using Microsoft.Xrm.Tooling.Connector;

namespace CustomerVoice.Installer.Controllers
{
    /// <summary>Jeton anti-falsification envoyé par la page dans l'en-tête « RequestVerificationToken » (appels JSON).</summary>
    public sealed class ValiderJetonAttribute : FilterAttribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationContext c)
        {
            var cookie = c.HttpContext.Request.Cookies[AntiForgeryConfig.CookieName];
            AntiForgery.Validate(cookie == null ? null : cookie.Value, c.HttpContext.Request.Headers["RequestVerificationToken"]);
        }
    }

    /// <summary>API JSON de l'assistant : connexion, options, plan, installation (en arrière-plan), portail, solution, démo.</summary>
    [ValiderJeton]
    public class InstallationController : Controller
    {
        static readonly Schema LeSchema = Schema.Charger();

        SessionInstallateur Courant { get { return SessionInstallateur.De(Session); } }

        static string DossierPaquet()
        {
            var d = ConfigurationManager.AppSettings["CustomerVoice:Paquet"];
            return string.IsNullOrWhiteSpace(d) ? HostingEnvironment.MapPath("~/App_Data/paquet") : Environment.ExpandEnvironmentVariables(d);
        }

        JsonResult J(object o) { return new JsonResult { Data = o, MaxJsonLength = int.MaxValue, JsonRequestBehavior = JsonRequestBehavior.AllowGet }; }
        JsonResult Erreur(string m) { Response.StatusCode = 400; Response.TrySkipIisCustomErrors = true; return J(new { erreur = m }); }

        // ---------- 1. Connexion ----------

        [HttpPost]
        public async Task<ActionResult> Connexion(RequeteConnexion r)
        {
            var e = Courant;
            if (e.Travail.EnCours) return Erreur("Une installation est en cours.");
            e.Fermer();
            var p = new ProfilConnexion
            {
                Nom = "web", Mode = (ModeConnexion)r.Mode, Url = (r.Url ?? "").Trim(), Domaine = r.Domaine, Utilisateur = r.Utilisateur, MotDePasse = r.MotDePasse,
                ClientId = r.ClientId, SecretClient = r.SecretClient, Empreinte = r.Empreinte,
            };
            var erreurs = p.Erreurs();
            if (erreurs.Count > 0) return Erreur(string.Join("\n", erreurs));
            var hote = new Uri(p.UrlOrganisation).Host;
            if (!string.IsNullOrWhiteSpace(r.CertificatApprouve))
            {
                // Approuvé pour ce serveur (et pour les appels dont le serveur n'est pas identifiable : même certificat exigé).
                Certificats.Approuves[hote] = CertificatServeur.Normaliser(r.CertificatApprouve);
                Certificats.Approuves["*"] = CertificatServeur.Normaliser(r.CertificatApprouve);
            }
            X509Refuse(hote, effacer: true);
            CrmServiceClient client = null;
            try
            {
                // AD avec identifiants : un CRM en authentification Windows attend le compte seul, un CRM avec ADFS
                // (revendications) DOMAINE\compte ; certains acceptent les deux. Forme annoncée par le serveur d'abord, puis l'autre.
                var essais = p.Mode == ModeConnexion.AdIdentifiants ? ProfilConnexion.Essais(await FormeAnnoncee(p.UrlOrganisation)) : new[] { p.Forme };
                var erreursEssais = new List<string>();
                foreach (var forme in essais)
                {
                    p.Forme = forme;
                    client = await Task.Run(() => new CrmServiceClient(p.Chaine()));
                    if (client.IsReady) break;
                    var c = X509Refuse(hote, effacer: false);
                    if (c != null) return J(new { certificat = new { sujet = c.Subject, emetteur = c.Issuer, debut = c.NotBefore.ToString("d"), fin = c.NotAfter.ToString("d"), empreinte = c.Thumbprint } });
                    erreursEssais.Add((essais.Count > 1 ? (forme == FormeLogin.Windows ? "[compte seul + domaine] " : "[DOMAINE\\compte] ") : "")
                        + Diagnostic.Message(new InvalidOperationException(client.LastCrmError ?? "", client.LastCrmException)));
                    client.Dispose(); client = null;
                }
                if (client == null) return Erreur("Connexion impossible : " + string.Join("\n", erreursEssais));
                var url = UrlOrganisation(client, p.UrlOrganisation);
                var backend = new BackendSdk(client, LeSchema, url);
                var infos = await backend.Connecter(CancellationToken.None);
                p.MotDePasse = null; p.SecretClient = null;   // la connexion est ouverte : rien n'est gardé
                e.Profil = p; e.Client = client; e.Backend = backend; e.Infos = infos;
                client = null;
                return J(new
                {
                    organisation = infos.Organisation, url = infos.Url, version = infos.Version, enLigne = infos.EnLigne, utilisateur = infos.Utilisateur,
                    administrateur = infos.AdministrateurSysteme, versionSupportee = infos.VersionSupportee, versionInstallee = infos.VersionInstallee,
                    production = GardeFouProduction.ConfirmationRequise(infos.Organisation, url, false),
                });
            }
            catch (Exception ex) { return Erreur("Connexion impossible : " + Diagnostic.Message(ex)); }
            finally { if (client != null) client.Dispose(); }
        }

        /// <summary>Type d'authentification annoncé par le CRM (WSDL de Organization.svc, lisible sans compte) ; null si illisible.</summary>
        static async Task<FormeLogin?> FormeAnnoncee(string urlOrganisation)
        {
            try
            {
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(urlOrganisation.TrimEnd('/') + "/XRMServices/2011/Organization.svc?wsdl=wsdl0");
                req.Timeout = 10000; req.UseDefaultCredentials = false;
                using (var r = (System.Net.HttpWebResponse)await req.GetResponseAsync())
                using (var s = new System.IO.StreamReader(r.GetResponseStream()))
                    return ProfilConnexion.FormeDepuisWsdl(await s.ReadToEndAsync());
            }
            catch (Exception) { return null; }
        }

        static System.Security.Cryptography.X509Certificates.X509Certificate2 X509Refuse(string hote, bool effacer)
        {
            System.Security.Cryptography.X509Certificates.X509Certificate2 c;
            if (effacer) { Certificats.Refuses.TryRemove(hote, out c); Certificats.Refuses.TryRemove("*", out c); return null; }
            return Certificats.Refuses.TryGetValue(hote, out c) || Certificats.Refuses.TryGetValue("*", out c) ? c : null;
        }

        /// <summary>Adresse réelle de l'organisation (l'URL saisie peut ne pas la nommer : CrmServiceClient l'a trouvée).</summary>
        static string UrlOrganisation(CrmServiceClient c, string saisie)
        {
            var u = c.CrmConnectOrgUriActual;
            if (u == null) return saisie;
            var s = u.ToString();
            var i = s.IndexOf("/XRMServices/", StringComparison.OrdinalIgnoreCase);
            return (i > 0 ? s.Substring(0, i) : u.GetLeftPart(UriPartial.Authority)).TrimEnd('/');
        }

        // ---------- 2. Options ----------

        [HttpPost]
        public async Task<ActionResult> Options()
        {
            var e = Courant;
            if (e.Backend == null) return Erreur("Connectez-vous d'abord.");
            var files = new List<object>();
            try { files.AddRange((await e.Backend.Files(CancellationToken.None)).Select(f => (object)new { id = f.Key, nom = f.Value })); }
            catch (Exception) { /* droits de lecture des files : la liste reste vide */ }
            var editeurs = new List<object>();
            var actuel = Schema.Editeur;
            try
            {
                editeurs.AddRange((await e.Backend.Editeurs(CancellationToken.None)).Select(x => (object)new { nom = x.NomUnique, libelle = x.Libelle, prefixe = x.Prefixe }));
                actuel = await e.Backend.EditeurSolution(CancellationToken.None) ?? Schema.Editeur;
            }
            catch (Exception) { /* droits de lecture des éditeurs : « inet » seulement */ }
            var formulaires = new List<object>();
            try
            {
                formulaires.AddRange((await e.Backend.ListeFormulaires(CancellationToken.None))
                    .Select(f => (object)new { id = f.Id, table = f.Table, nom = f.Nom, aOnglet = f.AOnglet, parDefaut = f.ParDefaut }));
            }
            catch (Exception) { /* lecture des formulaires impossible : liste vide, aucun onglet ajouté */ }
            var paquet = Paquet.Trouver(DossierPaquet(), HostingEnvironment.MapPath("~/"));
            return J(new { files, editeurs, editeurActuel = actuel, formulaires, paquet = paquet.Description, enLigne = e.Infos.EnLigne });
        }

        // ---------- 3. Plan ----------

        [HttpPost]
        public async Task<ActionResult> Plan(RequetePlan r)
        {
            var e = Courant;
            if (e.Backend == null) return Erreur("Connectez-vous d'abord.");
            if (e.Travail.EnCours) return Erreur("Une installation est en cours.");
            if (GardeFouProduction.ConfirmationRequise(e.Infos.Organisation, e.Infos.Url, false) && !GardeFouProduction.Confirme(r.ConfirmationProduction, e.Infos.Organisation))
                return Erreur("Organisation de production : recopiez exactement son nom (" + e.Infos.Organisation + ") pour autoriser l'installation.");
            e.ProductionConfirmee = true;
            Guid file;
            var editeur = (r.Editeur ?? "").Trim();
            if (editeur.Length > 0 && !string.Equals(editeur, Schema.Editeur, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    if (!(await e.Backend.Editeurs(CancellationToken.None)).Any(x => string.Equals(x.NomUnique, editeur, StringComparison.OrdinalIgnoreCase)))
                        return Erreur("Éditeur « " + editeur + " » introuvable ou en lecture seule dans le CRM.");
                }
                catch (Exception ex) { return Erreur("Lecture des éditeurs impossible : " + Diagnostic.Message(ex)); }
            }
            var paquet = Paquet.Trouver(DossierPaquet(), HostingEnvironment.MapPath("~/"));
            e.Options = new OptionsInstallation
            {
                UrlPortail = (r.UrlPortail ?? "").Trim(), FileExpeditrice = Guid.TryParse(r.FileExpeditrice, out file) ? (Guid?)file : null,
                ChargerDemo = r.ChargerDemo, OngletsFormulaires = r.Onglets, CompteService = (r.CompteService ?? "").Trim(), Editeur = editeur,
                Formulaires = r.Formulaires == null ? null
                    : r.Formulaires.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => { Guid g; return Guid.TryParse(x.Trim(), out g) ? g : Guid.Empty; })
                        .Where(g => g != Guid.Empty).ToList(),
                AssemblyPlugins = paquet.AssemblyPlugins, VersionPlugins = paquet.VersionPlugins,
                WebResources = paquet.WebResources,
            };
            try
            {
                e.Plan = await Planificateur.Construire(e.Backend, LeSchema, e.Options, CancellationToken.None);
                var n = e.Plan.GroupBy(x => x.Action).ToDictionary(g => g.Key.ToString(), g => g.Count());
                return J(new
                {
                    resume = n,
                    elements = e.Plan.Select(x => new { categorie = x.Categorie.ToString(), cible = x.Cible, action = x.Action.ToString(), detail = x.Detail }),
                });
            }
            catch (Exception ex) { return Erreur("Lecture de l'existant impossible : " + Diagnostic.Message(ex)); }
        }

        // ---------- 4. Installation (arrière-plan) ----------

        [HttpPost]
        public ActionResult Demarrer()
        {
            var e = Courant;
            if (e.Plan == null || e.Backend == null || !e.ProductionConfirmee) return Erreur("Calculez d'abord le plan.");
            var plan = e.Plan; var b = e.Backend; var o = e.Options;
            try { e.Travail.Demarrer((j, ct) => { j.Report(new LigneJournal("info", "Connexion : " + e.Profil.Masque())); return Executeur.Executer(plan, b, o, j, ct); }); }
            catch (InvalidOperationException ex) { return Erreur(ex.Message); }
            return J(new { ok = true });
        }

        [HttpGet]
        public ActionResult Etat(int depuis = 0)
        {
            var t = Courant.Travail;
            return J(new
            {
                lignes = t.Lignes(depuis).Select(l => new { heure = l.Le.ToString("HH:mm:ss"), niveau = l.Niveau, texte = l.Texte }),
                enCours = t.EnCours, termine = t.Termine, reussi = t.Reussi, erreur = t.Erreur,
            });
        }

        // ---------- 5. Après l'installation ----------

        /// <summary>Script PowerShell d'installation du portail dans IIS (le mot de passe est demandé à l'exécution, jamais écrit).</summary>
        [HttpGet]
        public ActionResult ScriptPortail(string hote, string certificat, string dossier, string chaine)
        {
            var o = new OptionsPortail { Hote = (hote ?? "").Trim(), Certificat = certificat, ChaineConnexion = (chaine ?? "").Trim() };
            if (!string.IsNullOrWhiteSpace(dossier)) o.Dossier = dossier.Trim();
            var erreurs = PortailIis.Erreurs(o);
            if (erreurs.Count > 0) return Erreur(string.Join("\n", erreurs));
            return File(new UTF8Encoding(true).GetBytes(PortailIis.ScriptPowerShell(o)), "text/plain", "installer-portail.ps1");
        }

        /// <summary>Modèle de chaîne de connexion du portail (sans secret) : l'utilisateur CRM connecté dans l'installateur.</summary>
        [HttpGet]
        public ActionResult ModeleChaine(string compte = null)
        {
            var e = Courant;
            if (e.Profil == null) return Erreur("Connectez-vous d'abord.");
            var p = new ProfilConnexion { Mode = e.Profil.Mode, Url = e.Infos.Url, Domaine = e.Profil.Domaine, Utilisateur = e.Profil.Utilisateur, ClientId = e.Profil.ClientId };
            return J(new { chaine = PortailIis.ModeleChaine(p, compte) });
        }

        [HttpGet]
        public async Task<ActionResult> Exporter(bool geree = true)
        {
            var e = Courant;
            if (e.Backend == null) return Erreur("Connectez-vous d'abord.");
            try
            {
                var zip = await e.Backend.ExporterSolution(geree, CancellationToken.None);
                return File(zip, "application/zip", Schema.Solution + (geree ? "_managed" : "") + ".zip");
            }
            catch (Exception ex) { return Erreur("Export impossible : " + Diagnostic.Message(ex)); }
        }

        [HttpPost]
        public ActionResult Importer(HttpPostedFileBase fichier)
        {
            var e = Courant;
            if (e.Backend == null) return Erreur("Connectez-vous d'abord.");
            if (fichier == null || fichier.ContentLength == 0) return Erreur("Choisissez un fichier de solution (.zip).");
            if (GardeFouProduction.ConfirmationRequise(e.Infos.Organisation, e.Infos.Url, false) && !e.ProductionConfirmee)
                return Erreur("Organisation de production : confirmez d'abord son nom à l'étape « Options ».");
            byte[] zip;
            using (var m = new MemoryStream()) { fichier.InputStream.CopyTo(m); zip = m.ToArray(); }
            var nom = Path.GetFileName(fichier.FileName);
            var b = e.Backend;
            try
            {
                e.Travail.Demarrer(async (j, ct) =>
                {
                    j.Report(new LigneJournal("info", "Import de " + nom + "…"));
                    await b.ImporterSolution(zip, ct);
                    j.Report(new LigneJournal("ok", "Solution importée et publiée : " + nom));
                    return new ResultatInstallation { Reussi = true };
                });
            }
            catch (InvalidOperationException ex) { return Erreur(ex.Message); }
            return J(new { ok = true });
        }

        [HttpPost]
        public ActionResult SupprimerDemo()
        {
            var e = Courant;
            if (e.Backend == null) return Erreur("Connectez-vous d'abord.");
            var b = e.Backend;
            try
            {
                e.Travail.Demarrer(async (j, ct) => { await b.SupprimerDemo(j, ct); return new ResultatInstallation { Reussi = true }; });
            }
            catch (InvalidOperationException ex) { return Erreur(ex.Message); }
            return J(new { ok = true });
        }

        [HttpPost]
        public ActionResult Deconnexion()
        {
            var e = Courant;
            if (e.Travail.EnCours) return Erreur("Une opération est en cours.");
            e.Fermer();
            return J(new { ok = true });
        }
    }
}
