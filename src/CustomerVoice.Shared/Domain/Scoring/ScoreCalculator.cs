using System.Collections.Generic;
using System.Linq;
using CustomerVoice.Domain.Model;

namespace CustomerVoice.Domain.Scoring
{
    public static class ScoreCalculator
    {
        public static Scores Compute(IReadOnlyList<QuestionDefinition> questions, ResponseData data)
        {
            var ordered = questions.OrderBy(q => q.Page).ThenBy(q => q.Ordre).ToList();

            decimal? nps = NoteFor(ordered, data, Indicateur.Nps);
            decimal? csat = NoteFor(ordered, data, Indicateur.Csat);
            decimal? ces = NoteFor(ordered, data, Indicateur.Ces);

            int? npsBrut = nps.HasValue ? (int?)decimal.ToInt32(nps.Value) : null;
            int? npsContribution = null;
            if (npsBrut.HasValue) npsContribution = npsBrut.Value >= 9 ? 100 : npsBrut.Value >= 7 ? 0 : -100;

            int? csatContribution = csat.HasValue ? (int?)(csat.Value >= 4 ? 100 : 0) : null;

            return new Scores(npsBrut, npsContribution, csat, csatContribution, ces);
        }

        /// <summary>Note de la première question (par page puis ordre) portant l'indicateur, si elle a une réponse numérique.</summary>
        static decimal? NoteFor(List<QuestionDefinition> ordered, ResponseData data, Indicateur indicateur)
        {
            var q = ordered.FirstOrDefault(x => x.Indicateur == indicateur);
            if (q == null) return null;
            AnswerValue v;
            return data.Reponses.TryGetValue(q.Cle, out v) && v != null ? v.Nombre : null;
        }
    }
}
