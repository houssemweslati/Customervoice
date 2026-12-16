using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Mvc;
using CustomerVoice.Portal.Logique;

namespace CustomerVoice.Portal.Controllers
{
    /// <summary>
    /// /survey/{jeton} (enquête), /survey/o/{jeton}.gif (ouverture), /survey/desinscription/{jeton}, /survey/q/{code} (lien permanent),
    /// /survey/logo/{enquête|organisation} (logo stocké dans le CRM), /sante.
    /// Toute la logique est dans PortailService ; le contrôleur traduit HTTP. Le jeton n'est jamais journalisé.
    /// </summary>
    public class SurveyController : Controller
    {
        string Langue()
        {
            var q = Request.QueryString["lang"];
            if (q == "fr" || q == "ar" || q == "en") return q;
            return PortailService.Choisir(null, null, null, Navigateur());
        }

        string[] Navigateur() { return (Request.UserLanguages ?? new string[0]).Select(x => x.Split(';')[0]).ToArray(); }

        /// <summary>Thème de l'organisation pour les pages sans enquête ; défaut si le CRM ne répond pas.</summary>
        static ThemePortail Theme()
        {
            try { return MvcApplication.Portail().ThemeOrganisation(); } catch (Exception) { return null; }
        }

        ActionResult Html(string html, int statut = 200)
        {
            Response.StatusCode = statut;
            Response.TrySkipIisCustomErrors = true;
            return Content(html, "text/html", Encoding.UTF8);
        }

        bool Trop(LimiteDebit l)
        {
            if (l.Autoriser(Request.UserHostAddress)) return false;
            Response.StatusCode = 429;
            return true;
        }

        string Corps() { Request.InputStream.Position = 0; using (var r = new StreamReader(Request.InputStream, Encoding.UTF8)) return r.ReadToEnd(); }

        ActionResult Reponse(Envoi e)
        {
            var lang = Langue();
            switch (e.Resultat)
            {
                case ResultatEnvoi.Enregistree: case ResultatEnvoi.MiseEnFile: case ResultatEnvoi.Robot:
                    return Json(new { ok = true });
                case ResultatEnvoi.Invalide: Response.StatusCode = 400; return Json(new { ok = false, message = e.Message });
                case ResultatEnvoi.Expire: Response.StatusCode = 410; return Json(new { ok = false, page = "?etat=expire&lang=" + lang });
                case ResultatEnvoi.DejaRepondu: Response.StatusCode = 409; return Json(new { ok = false, page = "?etat=repondu&lang=" + lang });
                default: Response.StatusCode = 404; return Json(new { ok = false, page = "?etat=invalide&lang=" + lang });
            }
        }

        protected override void OnException(ExceptionContext ctx)
        {
            // Jamais l'adresse demandée : elle contient le jeton d'invitation.
            MvcApplication.Noter("ERREUR", "Page « " + (ctx.RouteData.Values["action"] ?? "?") + " » : " + JournalPortail.Decrire(ctx.Exception));
            ctx.ExceptionHandled = true;
            ctx.HttpContext.Response.Clear();
            ctx.HttpContext.Response.StatusCode = 503;
            ctx.HttpContext.Response.TrySkipIisCustomErrors = true;
            ctx.Result = Content(Pages.Erreur(Langue()), "text/html", Encoding.UTF8); // pas de thème : le CRM est peut-être en cause
        }

        [HttpGet] public ActionResult Accueil() { return Html(Pages.Accueil(Langue(), Theme())); }

        /// <summary>Logo de l'enquête ou de l'organisation, lu dans le CRM et vérifié (PNG, JPEG, GIF). Sans logo : pixel transparent
        /// (les e-mails pointent toujours vers cette adresse).</summary>
        [HttpGet]
        public ActionResult Logo(string id)
        {
            if (Trop(MvcApplication.Lecture)) return new EmptyResult();
            LogoImage l = null;
            try { l = MvcApplication.Portail().Logo(id); } catch (Exception) { /* CRM injoignable : pixel */ }
            Response.AddHeader("X-Content-Type-Options", "nosniff");
            Response.AddHeader("Content-Security-Policy", "default-src 'none'");
            Response.Cache.SetCacheability(System.Web.HttpCacheability.Public);
            Response.Cache.SetMaxAge(TimeSpan.FromHours(l == null ? 0.1 : 1));
            return l == null ? File(Pages.Pixel, "image/gif") : File(l.Contenu, l.Mime);
        }

        /// <summary>« ok » pour la supervision. Depuis le serveur lui-même seulement, /sante?verifier=1 teste la connexion au CRM
        /// et affiche les dernières lignes du journal (secrets masqués).</summary>
        [HttpGet]
        public ActionResult Sante()
        {
            if (!Request.IsLocal || Request.QueryString["verifier"] != "1") return Content("ok", "text/plain");
            var t = new StringBuilder("ok\n" + MvcApplication.Version + "\n\nCRM : ");
            try
            {
                var c = MvcApplication.Store().Configuration();
                t.Append("connecté. Configuration " + (c.Id.HasValue ? "trouvée, URL du portail : " + (c.UrlPortail ?? "(vide)") : "absente : installez la solution avec l'installateur") + ".");
            }
            catch (Exception e) { t.Append("ERREUR " + JournalPortail.Decrire(e)); }
            t.Append("\n\nJournal du jour (App_Data\\journal), 30 dernières lignes :\n");
            var j = MvcApplication.Journal;
            if (j != null) foreach (var l in j.Dernieres(30)) t.Append(l).Append('\n');
            Response.Cache.SetCacheability(System.Web.HttpCacheability.NoCache);
            return Content(t.ToString(), "text/plain", Encoding.UTF8);
        }

        [HttpGet]
        public ActionResult Enquete(string jeton)
        {
            if (Trop(MvcApplication.Lecture)) return new EmptyResult();
            var lang = Langue();
            switch (Request.QueryString["etat"])
            {
                case "expire": return Html(Pages.Etat(EtatLien.Expire, lang, Theme()));
                case "repondu": return Html(Pages.Etat(EtatLien.DejaRepondu, lang, Theme()));
                case "invalide": return Html(Pages.Etat(EtatLien.Introuvable, lang, Theme()));
            }
            var a = MvcApplication.Portail().Ouvrir(jeton, Request.QueryString["lang"], Navigateur());
            return a.Etat == EtatLien.Valide ? Html(Pages.Enquete(a)) : Html(Pages.Etat(a.Etat, a.Langue, Theme()), a.Etat == EtatLien.Introuvable ? 404 : 410);
        }

        [HttpPost, ActionName("Enquete")]
        public ActionResult Repondre(string jeton)
        {
            if (Trop(MvcApplication.Ecriture)) return new EmptyResult();
            PortailService portail;
            try { portail = MvcApplication.Portail(); }
            catch (Exception e) when (PortailService.Indisponible(e))
            {
                // CRM injoignable au démarrage de la requête : la réponse part en file, le jeton sera vérifié au rejeu.
                portail = new PortailService(new StoreIndisponible(), MvcApplication.File, () => DateTime.UtcNow);
            }
            return Reponse(portail.Repondre(jeton, Corps()));
        }

        [HttpGet]
        public ActionResult Pixel(string fichier)
        {
            if (fichier != null && fichier.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
            {
                try { MvcApplication.Portail().Pixel(fichier.Substring(0, fichier.Length - 4)); } catch (Exception) { /* le pixel est toujours servi */ }
            }
            Response.Cache.SetNoStore();
            return File(Pages.Pixel, "image/gif");
        }

        [HttpGet]
        public ActionResult Desinscription(string jeton)
        {
            if (Trop(MvcApplication.Lecture)) return new EmptyResult();
            return MvcApplication.Portail().LienDesinscriptionValide(jeton) ? Html(Pages.Desinscription(Langue(), jeton, Theme())) : Html(Pages.Etat(EtatLien.Introuvable, Langue(), Theme()), 404);
        }

        [HttpPost, ActionName("Desinscription"), ValidateInput(true)]
        public ActionResult Desinscrire(string jeton)
        {
            if (Trop(MvcApplication.Ecriture)) return new EmptyResult();
            var l = Request.Form["lang"];
            var lang = l == "fr" || l == "ar" || l == "en" ? l : Langue();
            return MvcApplication.Portail().Desinscrire(jeton) ? Html(Pages.Desinscrit(lang, Theme())) : Html(Pages.Etat(EtatLien.Introuvable, lang, Theme()), 404);
        }

        [HttpGet]
        public ActionResult Permanent(string code)
        {
            if (Trop(MvcApplication.Lecture)) return new EmptyResult();
            var a = MvcApplication.Portail().OuvrirPermanent(code, Request.QueryString["lang"], Navigateur());
            return a.Etat == EtatLien.Valide ? Html(Pages.Enquete(a)) : Html(Pages.Etat(EtatLien.Introuvable, a.Langue, Theme()), 404);
        }

        [HttpPost, ActionName("Permanent")]
        public ActionResult RepondrePermanent(string code)
        {
            if (Trop(MvcApplication.Ecriture)) return new EmptyResult();
            return Reponse(MvcApplication.Portail().RepondrePermanent(code, Corps()));
        }
    }
}
