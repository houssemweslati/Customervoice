using System.Net;

namespace CustomerVoice.Domain.Invitations
{
    public static class EmailLink
    {
        public const string Marqueur = "{{lien}}";

        public static string Build(string urlPortail, string token)
        {
            return (urlPortail ?? "").TrimEnd('/') + "/r/" + token;
        }

        /// <summary>Remplace chaque <c>{{lien}}</c> du corps HTML par un lien cliquable ; à défaut, ajoute le lien à la fin.</summary>
        public static string Insert(string corpsHtml, string lien)
        {
            var enc = WebUtility.HtmlEncode(lien);
            var a = "<a href=\"" + enc + "\">" + enc + "</a>";
            var corps = corpsHtml ?? "";
            return corps.Contains(Marqueur) ? corps.Replace(Marqueur, a) : corps + "<p>" + a + "</p>";
        }
    }
}
