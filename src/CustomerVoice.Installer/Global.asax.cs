using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Web;
using System.Web.Helpers;
using System.Web.Mvc;
using System.Web.Routing;
using CustomerVoice.Installer.Logique;

namespace CustomerVoice.Installer
{
    public class MvcApplication : HttpApplication
    {
        protected void Application_Start()
        {
            MvcHandler.DisableMvcResponseHeader = true;
            AntiForgeryConfig.SuppressXFrameOptionsHeader = true;   // posé par le Web.config (DENY)
            ViewEngines.Engines.Clear();
            ViewEngines.Engines.Add(new RazorViewEngine());
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.ServerCertificateValidationCallback = Certificats.Valider;
        }

        protected void Application_PreSendRequestHeaders()
        {
            Response.Headers.Remove("Server");
            Response.Headers.Remove("X-AspNet-Version");
        }
    }

    /// <summary>
    /// Certificats HTTPS du CRM : validation Windows ; sinon seul le certificat dont un administrateur a approuvé l'empreinte
    /// pour ce serveur est accepté. Le dernier certificat refusé par serveur est gardé pour être montré à l'administrateur.
    /// </summary>
    public static class Certificats
    {
        public static readonly ConcurrentDictionary<string, string> Approuves = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static readonly ConcurrentDictionary<string, X509Certificate2> Refuses = new ConcurrentDictionary<string, X509Certificate2>(StringComparer.OrdinalIgnoreCase);

        public static bool Valider(object sender, X509Certificate cert, X509Chain chaine, SslPolicyErrors erreurs)
        {
            if (erreurs == SslPolicyErrors.None) return true;
            var req = sender as HttpWebRequest;
            var hote = req == null ? null : req.RequestUri.Host;
            string approuve = null;
            if (hote == null || !Approuves.TryGetValue(hote, out approuve)) Approuves.TryGetValue("*", out approuve);
            var c2 = cert == null ? null : new X509Certificate2(cert);
            if (CertificatServeur.Accepter(erreurs, c2 == null ? null : c2.Thumbprint, approuve)) return true;
            if (c2 != null) { Refuses[hote ?? "*"] = c2; Refuses["*"] = c2; }
            return false;
        }
    }
}
