using System.Web.Mvc;
using System.Web.Routing;

namespace CustomerVoice.Installer
{
    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");
            routes.MapRoute("Installation", "installation/{action}", new { controller = "Installation" });
            routes.MapRoute("Accueil", "", new { controller = "Accueil", action = "Index" });
        }
    }
}
