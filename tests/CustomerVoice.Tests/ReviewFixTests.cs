using System.Reflection;
using System.Runtime.Serialization;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Domain.Responses;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    /// <summary>Tests ajoutés après la relecture finale (chaque test reproduit un constat).</summary>
    public class ReviewFixTests
    {
        // Constat 1 : en confiance partielle (bac à sable), DataContractJsonSerializer refuse les types non publics.
        [Fact] public void Tous_les_DataContract_sont_publics()
        {
            var nonPublics = typeof(RuleJson).Assembly.GetTypes()
                .Where(t => t.GetCustomAttribute<DataContractAttribute>() != null && !(t.IsPublic || t.IsNestedPublic))
                .Select(t => t.FullName).ToList();
            Assert.Empty(nonPublics);
        }

        // Constat 5 : « 2,5 » ne doit pas être lu comme 25.
        static ResponseData Sat(decimal v) =>
            new ResponseData(Canal.Email, new Dictionary<string, AnswerValue> { ["sat"] = AnswerValue.FromNombre(v) });
        static RegleConditions SatInfOuEgal(string valeur) =>
            new RegleConditions(Logique.Et, new[] { new Condition("q:sat", Operateur.InferieurOuEgal, valeur) });

        [Fact] public void Virgule_decimale_dans_une_regle()
        {
            Assert.False(RuleEvaluator.Evaluate(SatInfOuEgal("2,5"), Sat(5), null));
            Assert.True(RuleEvaluator.Evaluate(SatInfOuEgal("2,5"), Sat(2), null));
            Assert.True(RuleEvaluator.Evaluate(SatInfOuEgal(" 2.5 "), Sat(2.5m), null));
        }

        [Fact] public void Virgule_decimale_dans_une_condition_d_affichage() =>
            Assert.Equal("{sat} <= 2.5", SurveyJsCompiler.VisibleIf(new Condition("q:sat", Operateur.InferieurOuEgal, "2,5"), DraftExemple().Questions));

        // Constat 6 : une valeur de groupe d'options inconnue ne doit pas être publiée.
        [Fact] public void Type_ou_indicateur_inconnu_refuse()
        {
            var q = new QuestionDefinition("sat", 1, 1, new Libelle("a", "b", "c"), (QuestionType)99999999, true, null, (Indicateur)99999999, null);
            var erreurs = PublicationValidator.Validate(new SurveyDraft(EnqueteId, "x", Langues, null, new[] { q }));
            Assert.Contains("Question « sat » : type de question inconnu.", erreurs);
            Assert.Contains("Question « sat » : indicateur inconnu.", erreurs);
        }

        // Constat 3 : seules les clés de questions donnent des lignes, et le texte est borné.
        [Fact] public void Lignes_de_reponse_limitees_aux_questions_et_tronquees()
        {
            var data = new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>
            {
                ["sat"] = AnswerValue.FromNombre(2),
                ["commentaire"] = AnswerValue.FromTexte(new string('x', 3000)),
                ["commentaire-Comment"] = AnswerValue.FromTexte("hors questionnaire"),
            });
            var lignes = AnswerLines.Build(DraftExemple().Questions, data, 1000);
            Assert.Equal(new[] { "sat", "commentaire" }, lignes.Select(l => l.Cle).ToArray());
            Assert.Equal(2m, lignes[0].Nombre); Assert.Equal("2", lignes[0].Texte);
            Assert.Equal(1000, lignes[1].Texte.Length); Assert.EndsWith("…", lignes[1].Texte);
        }

        [Fact] public void Tronquer()
        {
            Assert.Null(Texte.Tronquer(null, 10));
            Assert.Equal("abc", Texte.Tronquer("abc", 3));
            Assert.Equal("ab…", Texte.Tronquer("abcd", 3));
        }
    }
}
