using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CustomerVoice.Domain.Model;

namespace CustomerVoice.Domain.Responses
{
    public sealed class LigneReponse
    {
        public LigneReponse(string cle, string texte, decimal? nombre) { Cle = cle; Texte = texte; Nombre = nombre; }
        public string Cle { get; }
        public string Texte { get; }
        public decimal? Nombre { get; }
    }

    /// <summary>Lignes inet_reponsequestion : une par question du questionnaire ayant une réponse, texte borné.</summary>
    public static class AnswerLines
    {
        public static IReadOnlyList<LigneReponse> Build(IReadOnlyList<QuestionDefinition> questions, ResponseData data, int maxTexte)
        {
            var lignes = new List<LigneReponse>();
            foreach (var q in questions.OrderBy(x => x.Page).ThenBy(x => x.Ordre))
            {
                AnswerValue v;
                if (!data.Reponses.TryGetValue(q.Cle, out v) || v == null) continue;
                var texte = v.Nombre.HasValue ? v.Nombre.Value.ToString(CultureInfo.InvariantCulture)
                    : v.Booleen.HasValue ? (v.Booleen.Value ? "oui" : "non")
                    : v.Lignes != null ? string.Join("; ", v.Lignes.Select(kv => kv.Key + "=" + kv.Value))
                    : v.Choix != null ? string.Join(", ", v.Choix) : v.Texte;
                lignes.Add(new LigneReponse(q.Cle, Texte.Tronquer(texte, maxTexte), v.Nombre));
            }
            return lignes;
        }
    }
}
