using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Enquetes.Domain.Model;

namespace Enquetes.Domain.Responses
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
            if (v.Choix != null) return string.Join(", ", v.Choix.Select(c => Option(q, c)));
            return q.Type == QuestionType.ChoixUnique ? Option(q, v.Texte) : v.Texte;
        }

        static string Option(QuestionDefinition q, string valeur)
        {
            var o = q.Options.FirstOrDefault(x => x.Valeur == valeur);
            return o == null || o.Libelle == null || string.IsNullOrEmpty(o.Libelle.Fr) ? valeur : o.Libelle.Fr;
        }
    }
}
