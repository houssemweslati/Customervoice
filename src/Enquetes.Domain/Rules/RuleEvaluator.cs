using System;
using System.Globalization;
using System.Linq;
using Enquetes.Domain.Model;
using Enquetes.Domain.Scoring;

namespace Enquetes.Domain.Rules
{
    /// <summary>
    /// Évalue une règle. Toute condition sur une valeur absente, ou dont la comparaison est impossible
    /// (valeur non numérique avec &lt;, ≤, &gt;, ≥), est fausse ; l'évaluation ne lève jamais d'exception.
    /// </summary>
    public static class RuleEvaluator
    {
        public static bool Evaluate(RegleConditions c, ResponseData data, Scores scores)
        {
            if (c == null || c.Conditions.Count == 0) return false;
            return c.Logique == Logique.Ou
                ? c.Conditions.Any(x => EvaluateOne(x, data, scores))
                : c.Conditions.All(x => EvaluateOne(x, data, scores));
        }

        public static bool EvaluateOne(Condition c, ResponseData data, Scores scores)
        {
            if (c == null || string.IsNullOrEmpty(c.Champ)) return false;
            var v = Resolve(c.Champ, data, scores);
            if (v == null) return false;

            decimal attendu;
            bool attenduNumerique = decimal.TryParse(c.Valeur, NumberStyles.Number, CultureInfo.InvariantCulture, out attendu);

            switch (c.Op)
            {
                case Operateur.Inferieur:
                case Operateur.InferieurOuEgal:
                case Operateur.Superieur:
                case Operateur.SuperieurOuEgal:
                    if (!v.Nombre.HasValue || !attenduNumerique) return false;
                    return Compare(c.Op, v.Nombre.Value, attendu);
                case Operateur.Egal:
                    return Egal(v, c.Valeur, attenduNumerique, attendu);
                case Operateur.Different:
                    return !Egal(v, c.Valeur, attenduNumerique, attendu);
                case Operateur.Contient:
                    if (c.Valeur == null) return false;
                    if (v.Choix != null) return v.Choix.Any(x => string.Equals(x, c.Valeur, StringComparison.OrdinalIgnoreCase));
                    return v.Texte != null && v.Texte.IndexOf(c.Valeur, StringComparison.OrdinalIgnoreCase) >= 0;
                default:
                    return false;
            }
        }

        static bool Compare(Operateur op, decimal a, decimal b)
        {
            switch (op)
            {
                case Operateur.Inferieur: return a < b;
                case Operateur.InferieurOuEgal: return a <= b;
                case Operateur.Superieur: return a > b;
                default: return a >= b;
            }
        }

        static bool Egal(AnswerValue v, string attenduTexte, bool attenduNumerique, decimal attendu)
        {
            if (v.Nombre.HasValue) return attenduNumerique && v.Nombre.Value == attendu;
            if (v.Booleen.HasValue) return string.Equals(v.Booleen.Value ? "oui" : "non", attenduTexte, StringComparison.OrdinalIgnoreCase);
            if (v.Choix != null) return v.Choix.Count == 1 && string.Equals(v.Choix[0], attenduTexte, StringComparison.OrdinalIgnoreCase);
            return string.Equals(v.Texte, attenduTexte, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Valeur du champ, ou <c>null</c> si elle est absente.</summary>
        static AnswerValue Resolve(string champ, ResponseData data, Scores scores)
        {
            if (champ == "canal") return AnswerValue.FromTexte(data.Canal == Canal.Email ? "email" : "telephone");
            if (champ == "score:nps") return Num(scores == null ? null : (decimal?)scores.NpsBrut);
            if (champ == "score:csat") return Num(scores == null ? null : scores.CsatNote);
            if (champ == "score:ces") return Num(scores == null ? null : scores.Ces);
            if (champ.StartsWith("q:", StringComparison.Ordinal))
            {
                AnswerValue v;
                return data.Reponses.TryGetValue(champ.Substring(2), out v) ? v : null;
            }
            return null;
        }

        static AnswerValue Num(decimal? n) { return n.HasValue ? AnswerValue.FromNombre(n.Value) : null; }
    }
}
