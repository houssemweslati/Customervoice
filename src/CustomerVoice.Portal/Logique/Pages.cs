using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace CustomerVoice.Portal.Logique
{

/// <summary>Pages HTML du portail, en fr / ar / en. Toute donnée insérée est encodée.</summary>
public static class Pages
{
    static string E(string s) => WebUtility.HtmlEncode(s ?? "");

    static string T(string langue, string fr, string ar, string en) => langue == "ar" ? ar : langue == "en" ? en : fr;

    static string Couleur(string c) { return CouleurValide(c) ? c : "#0b57d0"; }

    /// <summary>Chemin virtuel de l'application IIS : "" à la racine du site, "/portail" dans un sous-dossier.
    /// Fixé au démarrage (HttpRuntime.AppDomainAppVirtualPath) ; toutes les adresses des pages en partent.</summary>
    public static string Racine { get; set; } = "";

    public static string NormaliserRacine(string chemin)
    {
        var c = (chemin ?? "").Trim().Trim('/');
        return c.Length == 0 ? "" : "/" + c;
    }

    /// <summary>Adresse interne au portail (« /survey/… », « /Content/… ») préfixée par la racine de l'application.</summary>
    static string Url(string chemin) { return chemin != null && chemin.StartsWith("/", StringComparison.Ordinal) && !chemin.StartsWith("//", StringComparison.Ordinal) ? Racine + chemin : chemin; }

    public static bool CouleurValide(string c) { return c != null && Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$"); }

    /// <summary>Logo affichable : adresse https, ou image servie par le portail lui-même (/survey/logo/…).</summary>
    static bool LogoAffichable(string logo) =>
        !string.IsNullOrEmpty(logo) && (logo.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || logo.StartsWith("/survey/logo/", StringComparison.Ordinal));

    /// <summary>Type réel d'une image d'après ses premiers octets (PNG, JPEG, GIF) ; null pour tout le reste, SVG compris.</summary>
    public static string TypeImage(byte[] b)
    {
        if (b == null || b.Length < 4) return null;
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38) return "image/gif";
        return null;
    }

    static string Cadre(string langue, string titre, string corps, string logo = null, string couleur = null, string tete = null, string langues = null) =>
        "<!DOCTYPE html><html lang=\"" + langue + "\" dir=\"" + (langue == "ar" ? "rtl" : "ltr") + "\"><head><meta charset=\"utf-8\">"
        + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\"><title>" + E(titre) + "</title>"
        + (tete ?? "")
        + "<style>:root{--c:" + Couleur(couleur) + "}*{box-sizing:border-box}"
        + "body{margin:0;font:16px/1.5 'Segoe UI',-apple-system,system-ui,Roboto,Tahoma,Arial,sans-serif;background:#f4f6f9;color:#1b1f24;-webkit-font-smoothing:antialiased}"
        + "[lang=ar] body,body:lang(ar){font-family:'Noto Sans Arabic','Segoe UI',Tahoma,Arial,sans-serif}"
        + "header{background:#fff;border-bottom:1px solid #e3e6eb;border-top:3px solid var(--c);padding:12px 20px;display:flex;align-items:center;gap:12px;flex-wrap:wrap}"
        + "header img{max-height:40px}header strong{font-weight:600;font-size:18px;flex:1;min-width:0}"
        + "main{max-width:760px;margin:24px auto;padding:0 16px}.carte{background:#fff;border:1px solid #e3e6eb;border-radius:12px;padding:24px;box-shadow:0 1px 2px rgba(16,24,40,.05),0 1px 3px rgba(16,24,40,.06)}"
        + "h1{font-size:24px;line-height:32px;font-weight:600;margin:0 0 12px;letter-spacing:-.2px}"
        + "button{font:inherit;font-weight:500;min-height:48px;padding:0 24px;border-radius:8px;border:0;font-weight:600;background:var(--c);color:#fff;cursor:pointer}"
        + "button:focus-visible,a:focus-visible{outline:2px solid var(--c);outline-offset:2px}"
        + "#msg.err{color:#b3261e;margin:12px 0}#msg.info{color:#444746;margin:12px 0}.piege{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);clip-path:inset(50%);white-space:nowrap}"
        + "nav.langues{display:flex;border:1px solid #747775;border-radius:16px;overflow:hidden;height:32px}"
        + "nav.langues a{display:flex;align-items:center;padding:0 12px;color:#1f1f1f;text-decoration:none;font-size:14px;font-weight:500}"
        + "nav.langues a+a{border-inline-start:1px solid #747775}nav.langues a[aria-current]{background:#c2e7ff;color:#001d35}"
        + ".sd-btn{border-radius:24px!important;box-shadow:none!important}.sd-btn--action,.sd-navigation__next-btn,.sd-navigation__complete-btn,.sd-navigation__prev-btn{background:var(--c)!important;color:#fff!important;font-weight:500!important}"
        + ".sd-navigation__prev-btn{background:transparent!important;color:var(--c)!important;border:1px solid #747775!important}.sd-btn:hover,.sd-action:hover{filter:brightness(.92)}"
        + ".sd-navigation__next-btn,.sd-navigation__complete-btn,.sd-navigation__prev-btn{border-radius:24px!important;box-shadow:none!important}"
        + ".sd-navigation__next-btn .sd-action__title,.sd-navigation__complete-btn .sd-action__title{color:#fff!important}.sd-navigation__prev-btn .sd-action__title{color:var(--c)!important}"
        + ".sd-btn,.sd-action--large{border-radius:8px!important}.sd-rating__item{min-width:40px}.sd-rating fieldset{flex-wrap:wrap;gap:6px}"
        // Ordinateur (souris, écran large) : tailles compactes ; téléphone : cibles tactiles de 48 px.
        + "@media (pointer:fine) and (min-width:600px){body{font-size:14px}header{padding:8px 20px}header img{max-height:28px}header strong{font-size:15px}"
        + "main{max-width:680px;margin:16px auto}h1{font-size:20px;line-height:26px}button{min-height:36px;padding:0 18px;border-radius:6px}.carte{padding:16px}.sd-rating__item{min-width:32px}"
        + ".sd-navigation__complete-btn,.sd-navigation__next-btn,.sd-navigation__prev-btn,.sd-btn{box-sizing:border-box;height:36px;min-height:36px;padding:0 20px;font-size:14px;border-radius:6px}}"
        // Dans un formulaire CRM (cadre) : pas de fond, marges réduites, en-tête discret.
        + ".integre body{background:#fff}.integre header{padding:6px 12px;border-bottom:0}.integre header img{max-height:24px}.integre header strong{font-size:15px}"
        + ".integre main{max-width:none;margin:4px auto;padding:0 8px}.integre h1{font-size:18px;line-height:24px}.integre .carte{border:0;padding:8px}</style></head><body><header>"
        + (LogoAffichable(logo) ? "<img src=\"" + E(Url(logo)) + "\" alt=\"\">" : "")
        + "<strong>" + E(titre) + "</strong>" + (langues ?? "") + "</header><main>" + corps + "</main></body></html>";

    static string Langues(IList<string> langues, string actuelle) =>
        langues == null || langues.Count < 2 ? "" : "<nav class=\"langues\" aria-label=\"Langue\">" + string.Join("", langues.Select(l =>
            "<a lang=\"" + l + "\"" + (l == actuelle ? " aria-current=\"true\"" : "") + " href=\"?lang=" + l + "\">" + (l == "ar" ? "ع" : l == "en" ? "EN" : "FR") + "</a>")) + "</nav>";

    public static string Enquete(EnqueteAAfficher a)
    {
        var cfg = Json.Ecrire(new Dictionary<string, object> { { "langue", a.Langue }, { "couleur", Couleur(a.Couleur) }, { "definition", Json.Lire(a.Definition) } })
            .Replace("</", "<\\/"); // pas de fermeture de balise dans le JSON
        var i18n = a.Langue == "ar" ? "arabic" : a.Langue == "en" ? "english" : "french";
        var tete = "<link rel=\"stylesheet\" href=\"" + Racine + "/Content/survey/survey-core.min.css\">";
        var corps = "<div id=\"enquete\"></div><div id=\"msg\" role=\"status\"></div>"
            + "<div class=\"piege\" aria-hidden=\"true\"><label>Site web <input id=\"site\" tabindex=\"-1\" autocomplete=\"off\"></label></div>"
            + "<script id=\"cfg\" type=\"application/json\">" + cfg + "</script>"
            + "<script src=\"" + Racine + "/Content/survey/survey.core.min.js\"></script><script src=\"" + Racine + "/Content/survey/survey-i18n-" + i18n + ".min.js\"></script>"
            + "<script src=\"" + Racine + "/Content/survey/survey-js-ui.min.js\"></script><script src=\"" + Racine + "/Content/survey/portail.js\"></script>";
        return Cadre(a.Langue, a.Titre ?? "", corps, a.Logo, a.Couleur, tete, Langues(a.Langues, a.Langue));
    }

    public static string Message(string langue, string titreFr, string titreAr, string titreEn, string fr, string ar, string en, ThemePortail theme = null) =>
        Cadre(langue, T(langue, titreFr, titreAr, titreEn), "<div class=\"carte\"><h1>" + E(T(langue, titreFr, titreAr, titreEn)) + "</h1><p>" + E(T(langue, fr, ar, en)) + "</p></div>",
            theme == null ? null : theme.Logo, theme == null ? null : theme.Couleur);

    /// <summary>Page d'accueil (/ et /survey sans jeton) : le portail ne sert que des liens d'enquête complets.</summary>
    public static string Accueil(string langue, ThemePortail theme = null) => Message(langue, "Portail des enquêtes", "بوابة الاستبيانات", "Survey portal",
        "Ce portail affiche les enquêtes envoyées par e-mail ou par QR code. Ouvrez le lien complet reçu dans votre message.",
        "تعرض هذه البوابة الاستبيانات المرسلة عبر البريد الإلكتروني أو رمز QR. افتح الرابط الكامل الوارد في رسالتك.",
        "This portal shows surveys sent by e-mail or QR code. Open the full link from your message.", theme);

    public static string Etat(EtatLien etat, string langue, ThemePortail theme = null)
    {
        if (etat == EtatLien.Expire) return Message(langue, "Lien expiré", "انتهت صلاحية الرابط", "Link expired",
            "Ce lien d'enquête a expiré. Merci de l'intérêt que vous nous portez.", "انتهت صلاحية رابط الاستبيان. شكرا لاهتمامكم.", "This survey link has expired. Thank you for your interest.", theme);
        if (etat == EtatLien.DejaRepondu) return Message(langue, "Déjà répondu", "تمت الإجابة", "Already answered",
            "Vous avez déjà répondu à cette enquête. Merci !", "لقد أجبت على هذا الاستبيان. شكرا!", "You have already answered this survey. Thank you!", theme);
        return Message(langue, "Lien invalide", "رابط غير صالح", "Invalid link",
            "Ce lien d'enquête n'est pas valide. Vérifiez qu'il est complet.", "رابط الاستبيان غير صالح. تحقق من اكتماله.", "This survey link is not valid. Check that it is complete.", theme);
    }

    public static string Desinscription(string langue, string jeton, ThemePortail theme = null) => Cadre(langue, T(langue, "Désinscription", "إلغاء الاشتراك", "Unsubscribe"),
        "<div class=\"carte\"><h1>" + E(T(langue, "Ne plus recevoir nos enquêtes", "عدم تلقي استبياناتنا", "Stop receiving our surveys")) + "</h1><p>"
        + E(T(langue, "Confirmez-vous que vous ne souhaitez plus recevoir nos enquêtes de satisfaction par e-mail ?", "هل تؤكد أنك لا ترغب في تلقي استبياناتنا عبر البريد؟", "Do you confirm you no longer wish to receive our satisfaction surveys by e-mail?"))
        + "</p><form method=\"post\" action=\"" + Racine + "/survey/desinscription/" + E(jeton) + "\"><input type=\"hidden\" name=\"lang\" value=\"" + langue + "\"><button type=\"submit\">"
        + E(T(langue, "Confirmer la désinscription", "تأكيد إلغاء الاشتراك", "Confirm")) + "</button></form></div>", theme == null ? null : theme.Logo, theme == null ? null : theme.Couleur);

    public static string Desinscrit(string langue, ThemePortail theme = null) => Message(langue, "Désinscription confirmée", "تم إلغاء الاشتراك", "Unsubscribed",
        "Vous ne recevrez plus nos enquêtes par e-mail.", "لن تتلقى استبياناتنا عبر البريد بعد الآن.", "You will no longer receive our surveys by e-mail.", theme);

    public static string Erreur(string langue) => Message(langue, "Service momentanément indisponible", "الخدمة غير متاحة مؤقتا", "Service temporarily unavailable",
        "Merci de réessayer dans quelques minutes.", "يرجى إعادة المحاولة بعد بضع دقائق.", "Please try again in a few minutes.");

    public static readonly byte[] Pixel = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
}
}
