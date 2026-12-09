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

    static string Couleur(string c) { return c != null && Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$") ? c : "#0f6cbd"; }

    static string Cadre(string langue, string titre, string corps, string logo = null, string couleur = null, string tete = null) =>
        "<!DOCTYPE html><html lang=\"" + langue + "\" dir=\"" + (langue == "ar" ? "rtl" : "ltr") + "\"><head><meta charset=\"utf-8\">"
        + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\"><title>" + E(titre) + "</title>"
        + (tete ?? "")
        + "<style>body{margin:0;font:16px/1.5 'Segoe UI',Tahoma,Arial,sans-serif;background:#f5f6f8;color:#1f2328}"
        + "header{background:#fff;border-bottom:4px solid " + Couleur(couleur) + ";padding:12px 16px;display:flex;align-items:center;gap:12px}"
        + "header img{max-height:48px}main{max-width:860px;margin:24px auto;padding:0 12px}.carte{background:#fff;border-radius:8px;padding:24px;box-shadow:0 1px 3px rgba(0,0,0,.08)}"
        + "button{font:inherit;padding:10px 18px;border-radius:6px;border:0;background:" + Couleur(couleur) + ";color:#fff;cursor:pointer}"
        + "#msg.err{color:#c4314b;margin:12px 0}#msg.info{color:#5f6b7a;margin:12px 0}.piege{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0);clip-path:inset(50%);white-space:nowrap}"
        + "nav a{margin-inline-start:8px;color:#5f6b7a}</style></head><body><header>"
        + (string.IsNullOrEmpty(logo) || !logo.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "" : "<img src=\"" + E(logo) + "\" alt=\"\">")
        + "<strong>" + E(titre) + "</strong></header><main>" + corps + "</main></body></html>";

    static string Langues(IList<string> langues, string actuelle) =>
        langues.Count < 2 ? "" : "<nav>" + string.Join("", langues.Where(l => l != actuelle).Select(l =>
            "<a href=\"?lang=" + l + "\">" + (l == "ar" ? "العربية" : l == "en" ? "English" : "Français") + "</a>")) + "</nav>";

    public static string Enquete(EnqueteAAfficher a)
    {
        var cfg = Json.Ecrire(new Dictionary<string, object> { { "langue", a.Langue }, { "definition", Json.Lire(a.Definition) } })
            .Replace("</", "<\\/"); // pas de fermeture de balise dans le JSON
        var i18n = a.Langue == "ar" ? "arabic" : a.Langue == "en" ? "english" : "french";
        var tete = "<link rel=\"stylesheet\" href=\"/Content/survey/survey-core.min.css\">";
        var corps = Langues(a.Langues, a.Langue)
            + "<div id=\"enquete\"></div><div id=\"msg\" role=\"status\"></div>"
            + "<div class=\"piege\" aria-hidden=\"true\"><label>Site web <input id=\"site\" tabindex=\"-1\" autocomplete=\"off\"></label></div>"
            + "<script id=\"cfg\" type=\"application/json\">" + cfg + "</script>"
            + "<script src=\"/Content/survey/survey.core.min.js\"></script><script src=\"/Content/survey/survey-i18n-" + i18n + ".min.js\"></script>"
            + "<script src=\"/Content/survey/survey-js-ui.min.js\"></script><script src=\"/Content/survey/portail.js\"></script>";
        return Cadre(a.Langue, a.Titre ?? "", corps, a.Logo, a.Couleur, tete);
    }

    public static string Message(string langue, string titreFr, string titreAr, string titreEn, string fr, string ar, string en) =>
        Cadre(langue, T(langue, titreFr, titreAr, titreEn), "<div class=\"carte\"><h1>" + E(T(langue, titreFr, titreAr, titreEn)) + "</h1><p>" + E(T(langue, fr, ar, en)) + "</p></div>");

    /// <summary>Page d'accueil (/ et /survey sans jeton) : le portail ne sert que des liens d'enquête complets.</summary>
    public static string Accueil(string langue) => Message(langue, "Portail des enquêtes", "بوابة الاستبيانات", "Survey portal",
        "Ce portail affiche les enquêtes envoyées par e-mail ou par QR code. Ouvrez le lien complet reçu dans votre message.",
        "تعرض هذه البوابة الاستبيانات المرسلة عبر البريد الإلكتروني أو رمز QR. افتح الرابط الكامل الوارد في رسالتك.",
        "This portal shows surveys sent by e-mail or QR code. Open the full link from your message.");

    public static string Etat(EtatLien etat, string langue)
    {
        if (etat == EtatLien.Expire) return Message(langue, "Lien expiré", "انتهت صلاحية الرابط", "Link expired",
            "Ce lien d'enquête a expiré. Merci de l'intérêt que vous nous portez.", "انتهت صلاحية رابط الاستبيان. شكرا لاهتمامكم.", "This survey link has expired. Thank you for your interest.");
        if (etat == EtatLien.DejaRepondu) return Message(langue, "Déjà répondu", "تمت الإجابة", "Already answered",
            "Vous avez déjà répondu à cette enquête. Merci !", "لقد أجبت على هذا الاستبيان. شكرا!", "You have already answered this survey. Thank you!");
        return Message(langue, "Lien invalide", "رابط غير صالح", "Invalid link",
            "Ce lien d'enquête n'est pas valide. Vérifiez qu'il est complet.", "رابط الاستبيان غير صالح. تحقق من اكتماله.", "This survey link is not valid. Check that it is complete.");
    }

    public static string Desinscription(string langue, string jeton) => Cadre(langue, T(langue, "Désinscription", "إلغاء الاشتراك", "Unsubscribe"),
        "<div class=\"carte\"><h1>" + E(T(langue, "Ne plus recevoir nos enquêtes", "عدم تلقي استبياناتنا", "Stop receiving our surveys")) + "</h1><p>"
        + E(T(langue, "Confirmez-vous que vous ne souhaitez plus recevoir nos enquêtes de satisfaction par e-mail ?", "هل تؤكد أنك لا ترغب في تلقي استبياناتنا عبر البريد؟", "Do you confirm you no longer wish to receive our satisfaction surveys by e-mail?"))
        + "</p><form method=\"post\" action=\"/survey/desinscription/" + E(jeton) + "\"><input type=\"hidden\" name=\"lang\" value=\"" + langue + "\"><button type=\"submit\">"
        + E(T(langue, "Confirmer la désinscription", "تأكيد إلغاء الاشتراك", "Confirm")) + "</button></form></div>");

    public static string Desinscrit(string langue) => Message(langue, "Désinscription confirmée", "تم إلغاء الاشتراك", "Unsubscribed",
        "Vous ne recevrez plus nos enquêtes par e-mail.", "لن تتلقى استبياناتنا عبر البريد بعد الآن.", "You will no longer receive our surveys by e-mail.");

    public static string Erreur(string langue) => Message(langue, "Service momentanément indisponible", "الخدمة غير متاحة مؤقتا", "Service temporarily unavailable",
        "Merci de réessayer dans quelques minutes.", "يرجى إعادة المحاولة بعد بضع دقائق.", "Please try again in a few minutes.");

    public static readonly byte[] Pixel = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");
}
}
