using System;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using CustomerVoice.Portal.Logique;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Tooling.Connector;

namespace CustomerVoice.Portal.Controllers
{
    /// <summary>
    /// Supervision du portail (/admin) : réservée aux comptes CRM ayant le rôle Administrateur système ou Enquêtes – Responsable.
    /// Les identifiants servent uniquement à ouvrir une connexion CRM de vérification (WhoAmI), jamais gardés ni journalisés.
    /// HTTPS obligatoire, sauf depuis le serveur lui-même ; 5 échecs en 15 minutes bloquent l'adresse et le compte.
    /// </summary>
    public class AdminController : Controller
    {
        const string NomCookie = "cv_admin";

        bool HttpsRequis { get { return !Request.IsSecureConnection && !Request.IsLocal; } }
        string Accueil { get { return Pages.Racine + "/admin"; } }

        SessionAdmin SessionCourante()
        {
            var c = Request.Cookies[NomCookie];
            return MvcApplication.SessionsAdmin.Valider(c == null ? null : c.Value);
        }

        ActionResult Html(string html)
        {
            Response.Cache.SetCacheability(HttpCacheability.NoCache);
            Response.Cache.SetNoStore();
            Response.AddHeader("X-Frame-Options", "DENY");
            Response.AddHeader("X-Content-Type-Options", "nosniff");
            Response.AddHeader("Referrer-Policy", "no-referrer");
            Response.AddHeader("Content-Security-Policy", "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'");
            return Content(html, "text/html", Encoding.UTF8);
        }

        [HttpGet]
        public ActionResult Index(string jour, string niveau, string ok)
        {
            var s = SessionCourante();
            if (s == null) return Redirect(Accueil + "/connexion");
            var m = new TableauAdmin { Utilisateur = s.Nom, Version = MvcApplication.Version, Csrf = s.Csrf, Message = Message(ok) };
            try
            {
                var store = MvcApplication.Store();
                var cfg = store.Configuration();
                m.CrmConnecte = true;
                m.UrlPortail = cfg.UrlPortail;
                m.Aujourdhui = store.Activite(DateTime.Today.ToUniversalTime());
                m.SeptJours = store.Activite(DateTime.Today.AddDays(-6).ToUniversalTime());
                m.Campagnes = store.CampagnesEnCours().ToList();
            }
            catch (Exception e) { m.CrmConnecte = false; m.ErreurCrm = JournalPortail.Decrire(e); }
            m.DernierTicUtc = MvcApplication.DernierTicUtc; m.DureeTicMs = MvcApplication.DureeTicMs; m.ErreurTic = MvcApplication.ErreurTic;
            m.FileAttente = MvcApplication.File == null ? 0 : MvcApplication.File.Nombre;
            var pool = MvcApplication.Pool;
            if (pool != null) { m.ConnexionsMax = pool.Max; m.ConnexionsLibres = pool.Max - pool.Occupees; }
            m.CacheEntrees = MvcApplication.Cache.Nombre;

            DateTime j;
            m.JourChoisi = DateTime.TryParseExact(jour ?? "", "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out j) ? j : DateTime.Today;
            m.NiveauChoisi = new[] { "ERREUR", "ATTENTION", "INFO" }.Contains(niveau) ? niveau : "";
            var journal = MvcApplication.Journal;
            if (journal != null)
            {
                m.Jours = journal.Jours();
                m.Journal = journal.Lire(m.JourChoisi, m.NiveauChoisi, 200);
            }
            return Html(PagesAdmin.Tableau(m));
        }

        static string Message(string ok)
        {
            switch (ok)
            {
                case "planificateur": return "Planificateur exécuté.";
                case "file": return "File d'attente rejouée.";
                case "cache": return "Cache du thème vidé : logos et couleurs relus dans le CRM.";
                default: return null;
            }
        }

        [HttpGet]
        public ActionResult Connexion()
        {
            if (SessionCourante() != null) return Redirect(Accueil);
            return Html(PagesAdmin.Connexion(null, HttpsRequis));
        }

        [HttpPost, ValidateInput(false)]   // un mot de passe peut contenir « < »
        public async Task<ActionResult> Connexion(string login, string motdepasse)
        {
            if (HttpsRequis) return Html(PagesAdmin.Connexion(null, true));
            login = (login ?? "").Trim();
            var ip = Request.UserHostAddress ?? "?";
            var limite = MvcApplication.LimiteAdmin;
            if (limite.Bloque(ip, login))
            {
                MvcApplication.Noter("ATTENTION", "Supervision : connexion bloquée (trop d'essais) pour « " + login + " » depuis " + ip);
                return Html(PagesAdmin.Connexion("Trop d'essais : réessayez dans 15 minutes.", false));
            }
            var cs = ConfigurationManager.ConnectionStrings["CustomerVoice.Crm"];
            var chaine = AdminAcces.ChaineUtilisateur(cs == null ? null : cs.ConnectionString, login, motdepasse);
            if (chaine == null)
                return Html(PagesAdmin.Connexion(string.IsNullOrEmpty(login) || string.IsNullOrEmpty(motdepasse)
                    ? "Saisissez le compte et le mot de passe."
                    : "Le portail se connecte au CRM sans compte utilisateur (secret client ou certificat) : la connexion par compte n'est pas possible.", false));

            Guid? id;
            try
            {
                id = await Task.Run(() =>
                {
                    using (var c = new CrmServiceClient(chaine))
                    {
                        if (!c.IsReady) return (Guid?)null;
                        return (Guid?)((WhoAmIResponse)c.Execute(new WhoAmIRequest())).UserId;
                    }
                });
            }
            catch (Exception e)
            {
                MvcApplication.Noter("ERREUR", "Supervision : vérification du compte impossible : " + JournalPortail.Decrire(e));
                return Html(PagesAdmin.Connexion("Le CRM n'a pas pu vérifier le compte. Réessayez plus tard.", false));
            }
            if (!id.HasValue)
            {
                limite.Echec(ip, login);
                MvcApplication.Noter("ATTENTION", "Supervision : identifiants refusés pour « " + login + " » depuis " + ip);
                return Html(PagesAdmin.Connexion("Compte ou mot de passe refusé par le CRM.", false));
            }
            bool autorise;
            try { autorise = MvcApplication.Store().AccesSupervision(id.Value); }
            catch (Exception e)
            {
                MvcApplication.Noter("ERREUR", "Supervision : lecture des rôles impossible : " + JournalPortail.Decrire(e));
                return Html(PagesAdmin.Connexion("Le CRM n'a pas pu vérifier les rôles du compte. Réessayez plus tard.", false));
            }
            if (!autorise)
            {
                limite.Echec(ip, login);
                MvcApplication.Noter("ATTENTION", "Supervision : accès refusé à « " + login + " » (rôle manquant) depuis " + ip);
                return Html(PagesAdmin.Connexion("Ce compte n'a ni le rôle Administrateur système ni le rôle Enquêtes – Responsable.", false));
            }
            limite.Reussite(ip, login);
            var s = MvcApplication.SessionsAdmin.Ouvrir(id.Value, login);
            Response.Cookies.Add(new HttpCookie(NomCookie, s.Cle)
            {
                HttpOnly = true, Secure = Request.IsSecureConnection, Path = Accueil, SameSite = SameSiteMode.Strict,
            });
            MvcApplication.Noter("INFO", "Supervision : connexion de « " + login + " » depuis " + ip);
            return Redirect(Accueil);
        }

        [HttpPost]
        public ActionResult Deconnexion(string csrf)
        {
            var c = Request.Cookies[NomCookie];
            var cle = c == null ? null : c.Value;
            if (MvcApplication.SessionsAdmin.CsrfValide(cle, csrf)) MvcApplication.SessionsAdmin.Fermer(cle);
            Response.Cookies.Add(new HttpCookie(NomCookie, "") { Expires = DateTime.UtcNow.AddDays(-1), Path = Accueil, HttpOnly = true, Secure = Request.IsSecureConnection });
            return Redirect(Accueil + "/connexion");
        }

        [HttpPost]
        public async Task<ActionResult> Action(string nom, string csrf)
        {
            var s = SessionCourante();
            if (s == null || !MvcApplication.SessionsAdmin.CsrfValide(s.Cle, csrf)) return Redirect(Accueil + "/connexion");
            switch (nom)
            {
                case "planificateur": await Task.Run(() => MvcApplication.LancerTic()); break;
                case "file": await Task.Run(() => MvcApplication.Portail().Rejouer()); break;
                case "cache": MvcApplication.Cache.Vider(); break;
                default: return Redirect(Accueil);
            }
            MvcApplication.Noter("INFO", "Supervision : action « " + nom + " » par « " + s.Nom + " »");
            return Redirect(Accueil + "?ok=" + nom);
        }
    }
}
