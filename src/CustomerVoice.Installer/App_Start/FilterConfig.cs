using System.Configuration;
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
    /// Sans authentification Windows : l'installateur ne répond qu'aux requêtes du poste où il tourne, sauf si
    /// « CustomerVoice:AccesDistant » vaut true. Les droits dans le CRM restent ceux du compte saisi à la connexion.
    /// </summary>
    public sealed class AccesInstallateurAttribute : FilterAttribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationContext c)
        {
            if (c.HttpContext.Request.IsLocal) return;
            bool distant;
            if (bool.TryParse(ConfigurationManager.AppSettings["CustomerVoice:AccesDistant"], out distant) && distant) return;
            c.HttpContext.Response.TrySkipIisCustomErrors = true;
            c.HttpContext.Response.StatusCode = 403;
            c.Result = new ContentResult
            {
                Content = "Installateur accessible uniquement depuis le serveur où il est installé (réglage CustomerVoice:AccesDistant du Web.config).",
                ContentType = "text/plain",
            };
        }
    }
}
