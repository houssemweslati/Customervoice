using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Web;
using System.Web.Hosting;
using System.Web.Mvc;
using System.Web.Routing;
using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using Microsoft.Xrm.Tooling.Connector;

namespace CustomerVoice.Portal
{
    /// <summary>
    /// Démarrage du portail : routes, connexion au CRM (CrmServiceClient, chaîne « CustomerVoice.Crm » du Web.config, à chiffrer
    /// avec aspnet_regiis -pe "connectionStrings"), file locale, et chaque minute : rejeu de la file + supervision.
    /// Le pool IIS doit être en démarrage « AlwaysRunning » avec le préchargement activé (fait par l'installateur).
    /// </summary>
    public class MvcApplication : HttpApplication
    {
        static readonly object Verrou = new object();
        static CrmServiceClient _client;
        static Timer _minuteur;
        public static FileAttente File { get; private set; }
        public static LimiteDebit Lecture { get; private set; }
        public static LimiteDebit Ecriture { get; private set; }
        public const string Version = "portail 2.0.0";

        /// <summary>Service CRM partagé ; reconstruit si la connexion est tombée.</summary>
        public static IEnquetesStore Store()
        {
            lock (Verrou)
            {
                if (_client == null || !_client.IsReady)
                {
                    var cs = ConfigurationManager.ConnectionStrings["CustomerVoice.Crm"];
                    if (cs == null || string.IsNullOrWhiteSpace(cs.ConnectionString)) throw new CrmIndisponibleException("Chaîne de connexion « CustomerVoice.Crm » absente du Web.config.");
                    var c = new CrmServiceClient(cs.ConnectionString);
                    if (!c.IsReady) throw new CrmIndisponibleException("Connexion au CRM impossible : " + c.LastCrmError, c.LastCrmException);
                    _client = c;
                }
                return new SdkStore(_client);
            }
        }

        public static PortailService Portail()
        {
            return new PortailService(Store(), File, () => DateTime.UtcNow, (m, e) => Trace.TraceWarning(m + (e == null ? "" : " : " + e.Message)));
        }

        protected void Application_Start()
        {
            MvcHandler.DisableMvcResponseHeader = true;
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            var dossier = ConfigurationManager.AppSettings["CustomerVoice:DossierFile"];
            File = new FileAttente(string.IsNullOrWhiteSpace(dossier) ? Path.Combine(HostingEnvironment.MapPath("~/App_Data"), "file-attente") : dossier);
            int parMinute;
            if (!int.TryParse(ConfigurationManager.AppSettings["CustomerVoice:RequetesParMinute"], out parMinute)) parMinute = 60;
            Lecture = new LimiteDebit(parMinute);
            Ecriture = new LimiteDebit(Math.Max(5, parMinute / 6));
            _minuteur = new Timer(_ => Tic(), null, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1));
        }

        static int _enCours;

        /// <summary>Rejoue la file locale et écrit l'état du portail dans la configuration CRM (supervision).</summary>
        static void Tic()
        {
            if (Interlocked.Exchange(ref _enCours, 1) == 1) return;
            try
            {
                var store = Store();
                var restants = new PortailService(store, File, () => DateTime.UtcNow).Rejouer();
                var cfg = store.Configuration();
                if (cfg.Id.HasValue) store.Supervision(cfg.Id.Value, DateTime.UtcNow, Version, restants, null);
            }
            catch (Exception e) { Trace.TraceError("Supervision du portail : " + e.Message); }
            finally { Interlocked.Exchange(ref _enCours, 0); }
        }

        protected void Application_End() { if (_minuteur != null) _minuteur.Dispose(); }

        protected void Application_PreSendRequestHeaders()
        {
            Response.Headers.Remove("Server");
            Response.Headers.Remove("X-AspNet-Version");
        }
    }
}
