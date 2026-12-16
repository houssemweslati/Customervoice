using System.Web.Mvc;
using System.Web.Routing;

namespace CustomerVoice.Portal
{
    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
            routes.LowercaseUrls = true;
            // Les routes précises d'abord : /survey/{jeton} attrape tout le reste.
            routes.MapRoute("Sante", "sante", new { controller = "Survey", action = "Sante" });
            routes.MapRoute("AdminConnexion", "admin/connexion", new { controller = "Admin", action = "Connexion" });
            routes.MapRoute("AdminDeconnexion", "admin/deconnexion", new { controller = "Admin", action = "Deconnexion" });
            routes.MapRoute("AdminAction", "admin/action/{nom}", new { controller = "Admin", action = "Action" });
            routes.MapRoute("Admin", "admin", new { controller = "Admin", action = "Index" });
            routes.MapRoute("Pixel", "survey/o/{fichier}", new { controller = "Survey", action = "Pixel" });
            routes.MapRoute("Logo", "survey/logo/{id}", new { controller = "Survey", action = "Logo" });
            routes.MapRoute("Desinscription", "survey/desinscription/{jeton}", new { controller = "Survey", action = "Desinscription" });
            routes.MapRoute("Permanent", "survey/q/{code}", new { controller = "Survey", action = "Permanent" });
            // / et /survey sans jeton : page d'accueil explicite plutôt qu'un 404 IIS.
            routes.MapRoute("Accueil", "", new { controller = "Survey", action = "Accueil" });
            routes.MapRoute("AccueilSurvey", "survey", new { controller = "Survey", action = "Accueil" });
            routes.MapRoute("Enquete", "survey/{jeton}", new { controller = "Survey", action = "Enquete" });
        }
    }
}
