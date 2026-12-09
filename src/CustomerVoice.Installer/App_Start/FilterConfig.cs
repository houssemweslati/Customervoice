using System.Configuration;
using System.Web;
using System.Web.Mvc;

namespace CustomerVoice.Installer
{
    public static class FilterConfig
    {
        public static void RegisterGlobalFilters(GlobalFilterCollection filters)
        {
            filters.Add(new AccesInstallateurAttribute());
        }
    }

    /// <summary>
    /// Accès à l'installateur : compte Windows authentifié ; depuis un autre poste, membre du groupe « CustomerVoice:GroupeAutorise »
    /// (par défaut les administrateurs du serveur). Depuis le serveur lui-même (Visual Studio, IIS Express) : tout compte authentifié.
    /// Les droits dans le CRM restent ceux du compte saisi à la connexion (Administrateur système requis).
    /// </summary>
    public sealed class AccesInstallateurAttribute : AuthorizeAttribute
    {
        protected override bool AuthorizeCore(HttpContextBase c)
        {
            if (c.User == null || !c.User.Identity.IsAuthenticated) return false;
            if (c.Request.IsLocal) return true;
            var groupe = ConfigurationManager.AppSettings["CustomerVoice:GroupeAutorise"];
            return c.User.IsInRole(string.IsNullOrWhiteSpace(groupe) ? @"BUILTIN\Administrators" : groupe.Trim());
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext c)
        {
            if (c.HttpContext.User != null && c.HttpContext.User.Identity.IsAuthenticated)
            {
                c.HttpContext.Response.TrySkipIisCustomErrors = true;
                c.Result = new ContentResult { Content = "Accès refusé : " + c.HttpContext.User.Identity.Name + " n'est pas membre du groupe autorisé (CustomerVoice:GroupeAutorise du Web.config).", ContentType = "text/plain" };
                c.HttpContext.Response.StatusCode = 403;
                return;
            }
            base.HandleUnauthorizedRequest(c);
        }
    }
}
