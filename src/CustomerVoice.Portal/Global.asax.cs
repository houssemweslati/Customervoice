using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Web;
using System.Web.Hosting;
using System.Web.Mvc;
using System.Web.Routing;
using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Tooling.Connector;

namespace CustomerVoice.Portal
{
    /// <summary>
    /// Démarrage du portail : routes, pool de connexions au CRM (CrmServiceClient, chaîne « CustomerVoice.Crm » du Web.config, à chiffrer
    /// avec aspnet_regiis -pe "connectionStrings"), file locale, et chaque minute : rejeu de la file + supervision.
    /// Le pool IIS doit être en démarrage « AlwaysRunning » avec le préchargement activé (fait par l'installateur).
    /// </summary>
    public class MvcApplication : HttpApplication
    {
        static readonly object Verrou = new object();
        static PoolCrm _pool;
        static Timer _minuteur;
        public static FileAttente File { get; private set; }
        public static LimiteDebit Lecture { get; private set; }
        public static LimiteDebit Ecriture { get; private set; }
        public const string Version = "portail 2.0.0";
        /// <summary>Logos et configuration gardés quelques minutes, partagés par toutes les requêtes.</summary>
        public static readonly CacheTheme Cache = new CacheTheme();

        /// <summary>Accès CRM partagé : un pool de connexions (voir <see cref="PoolCrm"/>) créé au premier besoin.</summary>
        public static IEnquetesStore Store()
        {
            lock (Verrou)
            {
                if (_pool == null)
                {
                    var cs = ConfigurationManager.ConnectionStrings["CustomerVoice.Crm"];
                    if (cs == null || string.IsNullOrWhiteSpace(cs.ConnectionString)) throw new CrmIndisponibleException("Chaîne de connexion « CustomerVoice.Crm » absente du Web.config.");
                    var chaine = cs.ConnectionString;
                    _pool = new PoolCrm("CustomerVoice.Crm", PoolCrm.Taille(ConfigurationManager.AppSettings["CustomerVoice:ConnexionsCrm"]), () => Connecter(chaine));
                }
                return new SdkStore(_pool);
            }
        }

        /// <summary>
        /// Ouvre UNE connexion indépendante (RequireNewInstance=True : sans cela le SDK partage la connexion sous-jacente entre
        /// clients, et en libérer un coupe les autres). La validation des certificats TLS reste celle de Windows.
        /// </summary>
        static ConnexionCrm Connecter(string chaine)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            if (chaine.IndexOf("RequireNewInstance", StringComparison.OrdinalIgnoreCase) < 0) chaine = chaine.TrimEnd(';') + ";RequireNewInstance=True";
            var client = new CrmServiceClient(chaine);
            if (!client.IsReady)
            {
                var erreur = client.LastCrmError;
                client.Dispose();
                throw new CrmIndisponibleException("Connexion au CRM impossible : " + PoolCrm.Masquer(erreur));
            }
            var service = (IOrganizationService)client.OrganizationWebProxyClient ?? client.OrganizationServiceProxy;
            if (service == null) { client.Dispose(); throw new CrmIndisponibleException("Connexion au CRM sans proxy de service."); }
            return new ConnexionCrm(service, client);
        }

        /// <summary>Journal lisible sur le serveur : App_Data\journal\portail-AAAAMMJJ.log (7 jours, secrets masqués).</summary>
        public static JournalPortail Journal { get; private set; }
        /// <summary>Supervision (/admin) : sessions, essais de connexion, dernier passage du planificateur.</summary>
        public static readonly SessionsAdmin SessionsAdmin = new SessionsAdmin(() => DateTime.UtcNow);
        public static readonly LimiteConnexions LimiteAdmin = new LimiteConnexions(() => DateTime.UtcNow);
        public static DateTime? DernierTicUtc { get; private set; }
        public static long DureeTicMs { get; private set; }
        public static string ErreurTic { get; private set; }
        public static PoolCrm Pool { get { lock (Verrou) return _pool; } }

        /// <summary>Exécute tout de suite les tâches de fond (bouton de la supervision) ; sans effet si elles tournent déjà.</summary>
        public static void LancerTic() { Tic(); }

        public static void Noter(string niveau, string message)
        {
            Trace.WriteLine("Portail " + niveau + " : " + message);
            var j = Journal;
            if (j != null) j.Ecrire(niveau, message);
        }

        public static PortailService Portail()
        {
            return new PortailService(Store(), File, () => DateTime.UtcNow, (m, e) => Noter("ATTENTION", m + (e == null ? "" : " : " + JournalPortail.Decrire(e))), Cache);
        }

        protected void Application_Start()
        {
            MvcHandler.DisableMvcResponseHeader = true;
            Journal = new JournalPortail(Path.Combine(HostingEnvironment.MapPath("~/App_Data"), "journal"), () => DateTime.Now);
            Noter("INFO", "Démarrage " + Version);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            Pages.Racine = Pages.NormaliserRacine(HttpRuntime.AppDomainAppVirtualPath);   // portail dans un sous-dossier IIS
            var dossier = ConfigurationManager.AppSettings["CustomerVoice:DossierFile"];
            var chemin = string.IsNullOrWhiteSpace(dossier) ? Path.Combine(HostingEnvironment.MapPath("~/App_Data"), "file-attente") : dossier;
            try { File = new FileAttente(chemin); }
            catch (UnauthorizedAccessException e)
            {
                // Ce n'est pas un dossier manquant : le compte du pool IIS n'a pas le droit d'écrire.
                throw new InvalidOperationException("Accès refusé à " + chemin + " : donnez le droit Modification au compte du pool IIS "
                    + "(« IIS AppPool\\<nom du pool> ») sur App_Data — l'installateur le fait (icacls).", e);
            }
            int parMinute;
            if (!int.TryParse(ConfigurationManager.AppSettings["CustomerVoice:RequetesParMinute"], out parMinute)) parMinute = 60;
            Lecture = new LimiteDebit(parMinute);
            Ecriture = new LimiteDebit(Math.Max(5, parMinute / 6));
            _minuteur = new Timer(_ => Tic(), null, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1));
        }

        static int _enCours;

        /// <summary>Rejoue la file locale, exécute les tâches de fond (campagnes…) et écrit l'état du portail dans la configuration CRM (supervision).</summary>
        static void Tic()
        {
            if (Interlocked.Exchange(ref _enCours, 1) == 1) return;
            var chrono = Stopwatch.StartNew();
            string erreurTic = null;
            try
            {
                var store = Store();
                var restants = new PortailService(store, File, () => DateTime.UtcNow).Rejouer();
                // Envoi des campagnes, relances, expirations, escalades et anonymisation : le portail est le planificateur.
                var erreur = new PlanificateurPortail(store, () => DateTime.UtcNow, ConfigurationManager.AppSettings["CustomerVoice:Fuseau"]).Executer();
                if (erreur != null) { Noter("ERREUR", "Planificateur : " + erreur); erreurTic = erreur; }
                var cfg = store.Configuration();
                if (cfg.Id.HasValue) store.Supervision(cfg.Id.Value, DateTime.UtcNow, Version, restants, erreur);
            }
            catch (Exception e) { erreurTic = JournalPortail.Decrire(e); Noter("ERREUR", "Tâches de fond (connexion CRM, file, supervision) : " + erreurTic); }
            finally
            {
                DernierTicUtc = DateTime.UtcNow; DureeTicMs = chrono.ElapsedMilliseconds; ErreurTic = erreurTic;
                Interlocked.Exchange(ref _enCours, 0);
            }
        }

        protected void Application_End() { if (_minuteur != null) _minuteur.Dispose(); lock (Verrou) if (_pool != null) _pool.Dispose(); }

        protected void Application_PreSendRequestHeaders()
        {
            Response.Headers.Remove("Server");
            Response.Headers.Remove("X-AspNet-Version");
            // Politique de sécurité des pages (celles qui fixent la leur, comme /admin et les logos, la gardent).
            if (Response.Headers["Content-Security-Policy"] == null)
            {
                var origines = Securite.OriginesCadre(ConfigurationManager.AppSettings["CustomerVoice:IntegrationCrm"]);
                Response.Headers.Set("Content-Security-Policy", Securite.Csp(origines));
                var xfo = Securite.XFrame(origines);
                if (xfo != null && Response.Headers["X-Frame-Options"] == null) Response.Headers.Set("X-Frame-Options", xfo);
            }
        }
    }
}
