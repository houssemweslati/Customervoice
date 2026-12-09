using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CustomerVoice.Domain.Model;

namespace CustomerVoice.Domain.Responses
{
    /// <summary>Résumé lisible des réponses (description des incidents, tâches et notifications).</summary>
    public static class ResponseSummary
    {
        public static string Format(IReadOnlyList<QuestionDefinition> questions, ResponseData data)
        {
            var sb = new StringBuilder();
            foreach (var q in questions.OrderBy(x => x.Page).ThenBy(x => x.Ordre))
            {
                AnswerValue v;
                if (!data.Reponses.TryGetValue(q.Cle, out v) || v == null) continue;
                var texte = Valeur(q, v);
                if (string.IsNullOrEmpty(texte)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(q.Libelle == null ? q.Cle : q.Libelle.Fr).Append(" : ").Append(texte);
            }
            return sb.ToString();
        }

        static string Valeur(QuestionDefinition q, AnswerValue v)
        {
            if (v.Nombre.HasValue) return v.Nombre.Value.ToString("0.##", CultureInfo.InvariantCulture);
            if (v.Booleen.HasValue) return v.Booleen.Value ? "Oui" : "Non";
            if (v.Lignes != null)
                return string.Join("; ", q.Lignes.OrderBy(l => l.Ordre).Where(l => v.Lignes.ContainsKey(l.Valeur))
                    .Select(l => Libelle(l) + " = " + Option(q, v.Lignes[l.Valeur])));
            if (v.Choix != null && q.Type == QuestionType.Classement)
                return string.Join(", ", v.Choix.Select((c, i) => (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + Option(q, c)));
            if (v.Choix != null) return string.Join(", ", v.Choix.Select(c => Option(q, c)));
            return q.Type == QuestionType.ChoixUnique || q.Type == QuestionType.Liste ? Option(q, v.Texte) : v.Texte;
        }

        static string Libelle(OptionDefinition o) { return o.Libelle == null || string.IsNullOrEmpty(o.Libelle.Fr) ? o.Valeur : o.Libelle.Fr; }

        static string Option(QuestionDefinition q, string valeur)
        {
            var o = q.Options.FirstOrDefault(x => x.Valeur == valeur);
            return o == null || o.Libelle == null || string.IsNullOrEmpty(o.Libelle.Fr) ? valeur : o.Libelle.Fr;
        }
    }
}
