using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Scoring;
using Xunit;

namespace CustomerVoice.Tests
{
    public class ScoreCalculatorTests
    {
        static QuestionDefinition Q(string cle, QuestionType type, Indicateur ind, int page = 1, int ordre = 1) =>
            new QuestionDefinition(cle, page, ordre, new Libelle(cle, cle, cle), type, false, null, ind,
                new List<OptionDefinition>());

        static ResponseData Data(params (string cle, decimal note)[] notes) =>
            new ResponseData(Canal.Email, notes.ToDictionary(n => n.cle, n => AnswerValue.FromNombre(n.note)));

        static Scores Calc(QuestionDefinition q, string cle, decimal note) =>
            ScoreCalculator.Compute(new[] { q }, Data((cle, note)));

        [Fact] public void Nps_promoteur_passif_detracteur()
        {
            Assert.Equal(100, Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 9).NpsContribution);
            Assert.Equal(0,   Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 8).NpsContribution);
            Assert.Equal(-100,Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 6).NpsContribution);
            Assert.Equal(9,   Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 9).NpsBrut);
        }

        [Fact] public void Csat_satisfait_a_partir_de_4()
        {
            var s = Calc(Q("sat", QuestionType.Etoiles, Indicateur.Csat), "sat", 4);
            Assert.Equal(4m, s.CsatNote); Assert.Equal(100, s.CsatContribution);
            Assert.Equal(0, Calc(Q("sat", QuestionType.Etoiles, Indicateur.Csat), "sat", 3).CsatContribution);
        }

        [Fact] public void Ces_note_brute() =>
            Assert.Equal(2m, Calc(Q("effort", QuestionType.Etoiles, Indicateur.Ces), "effort", 2).Ces);

        [Fact] public void Question_vide_donne_scores_null()   // Review Focus 1
        {
            var s = ScoreCalculator.Compute(new[] { Q("nps", QuestionType.Nps, Indicateur.Nps) },
                new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>()));
            Assert.Null(s.NpsBrut); Assert.Null(s.NpsContribution);
        }

        [Fact] public void Premiere_question_par_page_puis_ordre_gagne()
        {
            var q1 = Q("a", QuestionType.Nps, Indicateur.Nps, page: 2, ordre: 1);
            var q2 = Q("b", QuestionType.Nps, Indicateur.Nps, page: 1, ordre: 5);
            var s = ScoreCalculator.Compute(new[] { q1, q2 }, Data(("a", 10), ("b", 3)));
            Assert.Equal(3, s.NpsBrut);
        }
    }
}
