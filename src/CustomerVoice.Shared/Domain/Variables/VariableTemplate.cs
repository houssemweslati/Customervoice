using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using CustomerVoice.Domain.Json;

namespace CustomerVoice.Domain.Variables
{
    /// <summary>
    /// Remplace les variables CRM autorisées (<c>{contact.prenom}</c>…) dans une définition SurveyJS ou un texte.
    /// Toute autre accolade est laissée intacte : SurveyJS s'en sert pour reprendre les réponses (<c>{sat}</c>).
    /// </summary>
    public static class VariableTemplate
    {
        public static readonly IReadOnlyList<string> Noms = new[]
        {
            "contact.prenom", "contact.nom", "compte.nom", "incident.numero", "incident.titre", "agence", "date.intervention", "enquete.nom",
        };

        static readonly HashSet<string> Connus = new HashSet<string>(Noms);
        static readonly Regex Marqueur = new Regex(@"\{([a-z]+(?:\.[a-z]+)?)\}");

        /// <summary>Remplace les variables à l'intérieur des chaînes JSON, valeurs échappées : le JSON reste valide.</summary>
        public static string ApplyToSurveyJson(string surveyJson, IReadOnlyDictionary<string, string> valeurs)
        {
            if (string.IsNullOrEmpty(surveyJson)) return surveyJson;
            var sb = new StringBuilder(surveyJson.Length);
            bool dansChaine = false;
            for (int i = 0; i < surveyJson.Length; i++)
            {
                var c = surveyJson[i];
                if (!dansChaine) { if (c == '"') dansChaine = true; sb.Append(c); continue; }
                if (c == '\\' && i + 1 < surveyJson.Length) { sb.Append(c).Append(surveyJson[++i]); continue; }
                if (c == '"') { dansChaine = false; sb.Append(c); continue; }
                if (c == '{')
                {
                    var fin = surveyJson.IndexOf('}', i + 1);
                    if (fin > i)
                    {
                        var nom = surveyJson.Substring(i + 1, fin - i - 1);
                        if (Connus.Contains(nom))
                        {
                            sb.Append(JsonWriter.Escape(Valeur(valeurs, nom)));
                            i = fin;
                            continue;
                        }
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Même remplacement sur un texte simple (objet ou corps d'e-mail).</summary>
        public static string ApplyToText(string texte, IReadOnlyDictionary<string, string> valeurs)
        {
            if (string.IsNullOrEmpty(texte)) return texte;
            return Marqueur.Replace(texte, m => Connus.Contains(m.Groups[1].Value) ? Valeur(valeurs, m.Groups[1].Value) : m.Value);
        }

        /// <summary>Même remplacement dans du HTML (corps d'e-mail) : chaque valeur est encodée en HTML.</summary>
        public static string ApplyToHtml(string html, IReadOnlyDictionary<string, string> valeurs)
        {
            if (string.IsNullOrEmpty(html)) return html;
            return Marqueur.Replace(html, m => Connus.Contains(m.Groups[1].Value)
                ? System.Net.WebUtility.HtmlEncode(Valeur(valeurs, m.Groups[1].Value)) : m.Value);
        }

        /// <summary>Objet d'e-mail : préfixe + modèle avec variables, tronqué à <paramref name="max"/> caractères.</summary>
        public static string Sujet(string prefixe, string modele, IReadOnlyDictionary<string, string> valeurs, int max)
        {
            return Responses.Texte.Tronquer((prefixe ?? "") + ApplyToText(modele, valeurs), max);
        }

        static string Valeur(IReadOnlyDictionary<string, string> valeurs, string nom)
        {
            string v;
            return valeurs != null && valeurs.TryGetValue(nom, out v) && v != null ? v : "";
        }
    }
}
