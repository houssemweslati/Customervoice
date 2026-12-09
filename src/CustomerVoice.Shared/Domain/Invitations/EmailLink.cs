using System.Net;

namespace CustomerVoice.Domain.Invitations
{
    public static class EmailLink
    {
        public const string Marqueur = "{{lien}}";

        public static string Build(string urlPortail, string token)
        {
            return (urlPortail ?? "").TrimEnd('/') + Chemin + token;
        }

        /// <summary>Adresse de l'enquête sur le portail : https://portail/survey/{jeton}.</summary>
        public const string Chemin = "/survey/";

        /// <summary>Remplace chaque <c>{{lien}}</c> du corps HTML par un lien cliquable ; à défaut, ajoute le lien à la fin.</summary>
        public static string Insert(string corpsHtml, string lien)
        {
            var enc = WebUtility.HtmlEncode(lien);
            var a = "<a href=\"" + enc + "\">" + enc + "</a>";
            var corps = corpsHtml ?? "";
            corps = corps.Contains(Marqueur) ? corps.Replace(Marqueur, a) : corps + "<p>" + a + "</p>";
            return corps + Pied(lien);
        }

        /// <summary>Pied obligatoire : lien de désinscription et pixel d'ouverture (même jeton que le lien de l'enquête).</summary>
        static string Pied(string lien)
        {
            var i = lien.LastIndexOf(Chemin, System.StringComparison.Ordinal);
            if (i < 0) return "";
            var baseUrl = lien.Substring(0, i + Chemin.Length);
            var jeton = lien.Substring(i + Chemin.Length);
            var desinscription = WebUtility.HtmlEncode(baseUrl + "desinscription/" + jeton);
            var pixel = WebUtility.HtmlEncode(baseUrl + "o/" + jeton + ".gif");
            return "<p style=\"font-size:12px;color:#5f6b7a\">Vous ne souhaitez plus recevoir nos enquêtes ? <a href=\"" + desinscription + "\">Se désinscrire</a>"
                + " · لإلغاء الاشتراك <a href=\"" + desinscription + "\">اضغط هنا</a></p>"
                + "<img src=\"" + pixel + "\" width=\"1\" height=\"1\" alt=\"\" style=\"display:block;border:0\">";
        }
    }
}
