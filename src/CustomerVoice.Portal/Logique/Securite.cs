using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>
    /// En-têtes de sécurité des pages du portail. Par défaut, aucun site ne peut afficher le portail dans un cadre (contre le
    /// détournement de clics). Les adresses de CRM listées dans CustomerVoice:IntegrationCrm peuvent l'afficher dans un
    /// formulaire (iframe), et elles seules.
    /// </summary>
    public static class Securite
    {
        static readonly Regex Origine = new Regex(@"^https?://[a-z0-9.\-]+(:[0-9]{1,5})?$", RegexOptions.IgnoreCase);

        /// <summary>Origines valides (http(s)://hôte[:port], sans chemin), séparées par des espaces ; le reste est ignoré.</summary>
        public static string OriginesCadre(string config)
        {
            var vues = new List<string>();
            foreach (var brut in (config ?? "").Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Uri u;
                if (!Uri.TryCreate(brut, UriKind.Absolute, out u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)) continue;
                var o = u.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
                if (Origine.IsMatch(o) && !vues.Contains(o)) vues.Add(o);
            }
            return string.Join(" ", vues);
        }

        public static string Csp(string origines)
        {
            var cadre = string.IsNullOrEmpty(origines) ? "'none'" : "'self' " + origines;
            return "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' https: data:; connect-src 'self'; "
                + "frame-ancestors " + cadre + "; form-action 'self'; base-uri 'none'";
        }

        /// <summary>X-Frame-Options (anciens navigateurs) : DENY sans CRM déclaré ; absent sinon (la CSP fait foi).</summary>
        public static string XFrame(string origines) { return string.IsNullOrEmpty(origines) ? "DENY" : null; }
    }
}
