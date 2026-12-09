using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;
using Xunit;

namespace CustomerVoice.Tests
{
    public class RuleEvaluatorTests
    {
        // Réponse fixe : sat = 2, motifs = [delai, prix], canal e-mail, NpsBrut = 5.
        static bool Eval(string logique, params (string champ, string op, string valeur)[] conds)
        {
            var json = "{\"logique\":\"" + logique + "\",\"conditions\":[" +
                string.Join(",", conds.Select(c => $"{{\"champ\":\"{c.champ}\",\"op\":\"{c.op}\",\"valeur\":\"{c.valeur}\"}}")) + "]}";
            var data = new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>
            {
                ["sat"] = AnswerValue.FromNombre(2),
                ["motifs"] = AnswerValue.FromChoix(new[] { "delai", "prix" }),
            });
            var scores = new Scores(5, -100, 2, 0, null);
            return RuleEvaluator.Evaluate(RuleJson.Parse(json), data, scores);
        }

        [Fact] public void Et_toutes_vraies() => Assert.True(Eval("et", ("q:sat","inferieurOuEgal","2"), ("canal","egal","email")));
        [Fact] public void Ou_une_vraie() => Assert.True(Eval("ou", ("q:sat","superieur","4"), ("canal","egal","email")));
        [Fact] public void Contient_choix_multiple() => Assert.True(Eval("et", ("q:motifs","contient","delai")));
        [Fact] public void Score_nps() => Assert.True(Eval("et", ("score:nps","inferieurOuEgal","6")));
        [Fact] public void Reponse_absente_faux() => Assert.False(Eval("et", ("q:inconnue","egal","1")));      // Review Focus 1
        [Fact] public void Valeur_non_numerique_faux() => Assert.False(Eval("et", ("q:sat","inferieur","abc"))); // Review Focus 5
        [Fact] public void Liste_vide_faux() => Assert.False(Eval("et"));
    }

    public class RuleJsonTests
    {
        [Fact] public void Json_aller_retour()
        {
            var c = RuleJson.Parse("{\"logique\":\"ou\",\"conditions\":[{\"champ\":\"q:sat\",\"op\":\"inferieurOuEgal\",\"valeur\":\"2\"}]}");
            Assert.Equal(Logique.Ou, c.Logique); Assert.Equal(Operateur.InferieurOuEgal, c.Conditions[0].Op);
            Assert.Equal(RuleJson.Serialize(c), RuleJson.Serialize(RuleJson.Parse(RuleJson.Serialize(c))));
        }
    }
}
