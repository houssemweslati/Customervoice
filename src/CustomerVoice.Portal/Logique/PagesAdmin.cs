using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using CustomerVoice.Crm;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>Ce qu'affiche la supervision.</summary>
    public sealed class TableauAdmin
    {
        public string Utilisateur, Version, Organisation, ErreurCrm, UrlPortail, ErreurTic, Message, Csrf, NiveauChoisi;
        public bool CrmConnecte;
        public DateTime? DernierTicUtc; public long DureeTicMs; public int FileAttente; public int ConnexionsMax, ConnexionsLibres; public int CacheEntrees;
        public ActivitePeriode Aujourdhui, SeptJours;
        public IReadOnlyList<CampagneActive> Campagnes = new CampagneActive[0];
        public IReadOnlyList<string> Journal = new string[0];
        public IReadOnlyList<DateTime> Jours = new DateTime[0];
        public DateTime JourChoisi = DateTime.Today;
    }

    /// <summary>Pages de la supervision, rendues par le serveur, sans script (fonctionnent sous une politique de sécurité stricte).</summary>
    public static class PagesAdmin
    {
        static string E(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string U(string chemin) { return Pages.Racine + chemin; }

        const string Css =
            "*{box-sizing:border-box}body{margin:0;font:15px/1.5 Roboto,'Segoe UI',system-ui,Arial,sans-serif;background:#f8fafd;color:#1f1f1f}"
            + "header{background:#fff;border-bottom:1px solid #e1e3e1;padding:12px 24px;display:flex;align-items:center;gap:16px;flex-wrap:wrap}"
            + "header strong{font-size:18px;font-weight:500;flex:1}main{max-width:1200px;margin:24px auto;padding:0 16px;display:grid;gap:16px;grid-template-columns:repeat(auto-fit,minmax(340px,1fr))}"
            + ".carte{background:#fff;border:1px solid #e1e3e1;border-radius:16px;padding:20px}.large{grid-column:1/-1}h2{font-size:16px;font-weight:500;margin:0 0 12px}"
            + "dl{display:grid;grid-template-columns:auto 1fr;gap:6px 16px;margin:0}dt{color:#444746}dd{margin:0;font-weight:500}"
            + ".ok{color:#146c2e}.ko{color:#b3261e}.chiffres{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;text-align:center}.chiffres b{display:block;font-size:28px;font-weight:400}"
            + "table{width:100%;border-collapse:collapse}th,td{text-align:start;padding:8px;border-bottom:1px solid #e1e3e1}th{color:#444746;font-weight:500}"
            + "pre{background:#1f1f1f;color:#e4e4e7;border-radius:12px;padding:12px;font-size:12.5px;white-space:pre-wrap;word-break:break-word;max-height:420px;overflow:auto;margin:0}"
            + "button,select,input{font:inherit}button{min-height:40px;padding:0 20px;border-radius:20px;border:1px solid #747775;background:#fff;color:#0b57d0;font-weight:500;cursor:pointer}"
            + "button.p{background:#0b57d0;color:#fff;border-color:#0b57d0}form.ligne{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:0 0 12px}"
            + "select,input{min-height:40px;border:1px solid #747775;border-radius:4px;padding:0 10px;background:#fff}label{display:grid;gap:4px;font-size:13px;color:#444746}"
            + ".message{grid-column:1/-1;background:#c4eed0;color:#0a3818;border-radius:12px;padding:12px 16px}.erreur{background:#f9dedc;color:#8c1d18}"
            + ".connexion{max-width:420px;margin:64px auto;display:grid;gap:16px}";

        static string Cadre(string titre, string entete, string corps)
        {
            return "<!DOCTYPE html><html lang=\"fr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">"
                + "<meta name=\"robots\" content=\"noindex,nofollow\"><title>" + E(titre) + "</title><style>" + Css + "</style></head><body>"
                + "<header><strong>" + E(titre) + "</strong>" + entete + "</header>" + corps + "</body></html>";
        }

        public static string Connexion(string message, bool httpsRequis)
        {
            var corps = "<div class=\"connexion\"><div class=\"carte\"><h2>Connexion administrateur</h2>"
                + "<p style=\"margin:0 0 16px;color:#444746\">Compte CRM avec le rôle Administrateur système ou Enquêtes – Responsable. Le mot de passe sert uniquement à vérifier le compte : il n'est ni enregistré ni journalisé.</p>"
                + (string.IsNullOrEmpty(message) ? "" : "<p class=\"message erreur\" role=\"alert\">" + E(message) + "</p>")
                + (httpsRequis
                    ? "<p class=\"message erreur\">La connexion exige HTTPS : ouvrez cette page en https://, ou depuis le serveur du portail.</p>"
                    : "<form method=\"post\" action=\"" + U("/admin/connexion") + "\" style=\"display:grid;gap:12px\">"
                      + "<label>Compte (DOMAINE\\compte ou adresse)<input name=\"login\" autocomplete=\"username\" required></label>"
                      + "<label>Mot de passe<input name=\"motdepasse\" type=\"password\" autocomplete=\"current-password\" required></label>"
                      + "<button class=\"p\" type=\"submit\">Se connecter</button></form>")
                + "</div></div>";
            return Cadre("Supervision du portail", "", corps);
        }

        static string Heure(DateTime? utc) { return utc.HasValue ? utc.Value.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) : "jamais depuis le démarrage"; }

        static string Action(string nom, string libelle, string csrf)
        {
            return "<form method=\"post\" action=\"" + U("/admin/action/" + nom) + "\" style=\"display:inline\"><input type=\"hidden\" name=\"csrf\" value=\"" + E(csrf) + "\">"
                + "<button type=\"submit\">" + E(libelle) + "</button></form>";
        }

        public static string Tableau(TableauAdmin m)
        {
            var entete = "<span>" + E(m.Utilisateur) + "</span><form method=\"post\" action=\"" + U("/admin/deconnexion") + "\" style=\"margin:0\">"
                + "<input type=\"hidden\" name=\"csrf\" value=\"" + E(m.Csrf) + "\"><button type=\"submit\">Se déconnecter</button></form>";
            var c = new StringBuilder("<main>");
            if (!string.IsNullOrEmpty(m.Message)) c.Append("<p class=\"message\" role=\"status\">" + E(m.Message) + "</p>");

            c.Append("<section class=\"carte\"><h2>État technique</h2><dl>")
             .Append("<dt>Version</dt><dd>" + E(m.Version) + "</dd>")
             .Append("<dt>CRM</dt><dd class=\"" + (m.CrmConnecte ? "ok\">Connecté" + (string.IsNullOrEmpty(m.Organisation) ? "" : " — " + E(m.Organisation)) : "ko\">Erreur : " + E(m.ErreurCrm)) + "</dd>")
             .Append("<dt>URL du portail</dt><dd>" + E(string.IsNullOrEmpty(m.UrlPortail) ? "(non configurée)" : m.UrlPortail) + "</dd>")
             .Append("<dt>Planificateur</dt><dd class=\"" + (string.IsNullOrEmpty(m.ErreurTic) ? "ok" : "ko") + "\">" + E(Heure(m.DernierTicUtc)) + (m.DernierTicUtc.HasValue ? " (" + m.DureeTicMs + " ms)" : "") + "</dd>")
             .Append(string.IsNullOrEmpty(m.ErreurTic) ? "" : "<dt>Dernière erreur</dt><dd class=\"ko\">" + E(m.ErreurTic) + "</dd>")
             .Append("<dt>File d'attente</dt><dd class=\"" + (m.FileAttente == 0 ? "ok" : "ko") + "\">" + m.FileAttente + " réponse(s) en attente du CRM</dd>")
             .Append("<dt>Connexions CRM</dt><dd>" + (m.ConnexionsMax - m.ConnexionsLibres) + " occupée(s) sur " + m.ConnexionsMax + "</dd>")
             .Append("<dt>Cache du thème</dt><dd>" + m.CacheEntrees + " entrée(s)</dd></dl></section>");

            c.Append("<section class=\"carte\"><h2>Actions</h2><div style=\"display:flex;gap:8px;flex-wrap:wrap\">")
             .Append(Action("planificateur", "Lancer le planificateur", m.Csrf))
             .Append(Action("file", "Rejouer la file", m.Csrf))
             .Append(Action("cache", "Vider le cache du thème", m.Csrf))
             .Append("</div><p style=\"color:#444746;font-size:13px;margin:12px 0 0\">Le planificateur passe aussi tout seul chaque minute : campagnes, relances, expirations, escalades, anonymisation.</p></section>");

            Func<string, ActivitePeriode, string> periode = (titre, a) => a == null ? "" :
                "<div><h3 style=\"font-size:14px;font-weight:500;margin:0 0 8px\">" + E(titre) + "</h3><div class=\"chiffres\">"
                + "<div><b>" + a.Invitations + "</b>invitations</div><div><b>" + a.Ouvertures + "</b>ouvertures</div><div><b>" + a.Reponses + "</b>réponses</div></div></div>";
            c.Append("<section class=\"carte\"><h2>Activité</h2><div style=\"display:grid;gap:16px\">" + periode("Aujourd'hui", m.Aujourdhui) + periode("7 derniers jours", m.SeptJours) + "</div></section>");

            c.Append("<section class=\"carte\"><h2>Campagnes en cours</h2>");
            if (m.Campagnes.Count == 0) c.Append("<p style=\"margin:0;color:#444746\">Aucune campagne en cours.</p>");
            else
            {
                c.Append("<table><thead><tr><th>Campagne</th><th>Ciblés</th><th>Envoyés</th><th>Terminés</th></tr></thead><tbody>");
                foreach (var x in m.Campagnes) c.Append("<tr><td>" + E(x.Nom) + "</td><td>" + x.Cibles + "</td><td>" + x.Envoyes + "</td><td>" + x.Termines + "</td></tr>");
                c.Append("</tbody></table>");
            }
            c.Append("</section>");

            c.Append("<section class=\"carte large\"><h2>Journal du portail</h2><form class=\"ligne\" method=\"get\" action=\"" + U("/admin") + "\">")
             .Append("<label>Jour<select name=\"jour\">");
            foreach (var j in m.Jours.DefaultIfEmpty(m.JourChoisi).Distinct())
            {
                var v = j.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                c.Append("<option value=\"" + v + "\"" + (j.Date == m.JourChoisi.Date ? " selected" : "") + ">" + j.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "</option>");
            }
            c.Append("</select></label><label>Niveau<select name=\"niveau\">");
            foreach (var n in new[] { "", "ERREUR", "ATTENTION", "INFO" })
                c.Append("<option value=\"" + n + "\"" + (string.Equals(n, m.NiveauChoisi ?? "", StringComparison.Ordinal) ? " selected" : "") + ">" + (n.Length == 0 ? "Tous" : n) + "</option>");
            c.Append("</select></label><button type=\"submit\" style=\"align-self:end\">Afficher</button></form>")
             .Append("<pre>" + (m.Journal.Count == 0 ? "Aucune ligne." : E(string.Join("\n", m.Journal))) + "</pre></section>");

            c.Append("</main>");
            return Cadre("Supervision du portail", entete, c.ToString());
        }
    }
}
