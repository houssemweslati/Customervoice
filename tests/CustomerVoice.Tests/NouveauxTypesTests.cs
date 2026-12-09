using System.Text.Json;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Domain.Responses;
using CustomerVoice.Domain.Rules;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    public class NouveauxTypesTests
    {
        static readonly Dictionary<string, string> Fr = new Dictionary<string, string> { ["delai"] = "Délai", ["accueil"] = "Accueil", ["a"] = "A", ["b"] = "B" };
        static Libelle L(string v) { var fr = Fr.TryGetValue(v, out var x) ? x : v; return new Libelle(fr, fr + " ar", fr + " en"); }

        static QuestionDefinition Matrice(string cle, string[] lignes, string[] colonnes) =>
            new QuestionDefinition(cle, 1, 1, new Libelle("Critères", "المعايير", "Criteria"), QuestionType.Matrice, false, null, Indicateur.Aucun,
                colonnes.Select((c, i) => new OptionDefinition(c, new Libelle("Col " + c, "ع " + c, "Col " + c), i)).ToList(),
                lignes.Select((l, i) => new OptionDefinition(l, L(l), i)).ToList());

        static QuestionDefinition Simple(QuestionType t, string cle = "q") =>
            new QuestionDefinition(cle, 1, 1, new Libelle("Question", "سؤال", "Question"), t, false, null, Indicateur.Aucun,
                (t == QuestionType.Classement || t == QuestionType.Liste) ? new[] { new OptionDefinition("a", L("a"), 1), new OptionDefinition("b", L("b"), 2) } : null);

        static SurveyDraft Draft(params QuestionDefinition[] q) => new SurveyDraft(EnqueteId, "T", Langues, new Libelle("m", "m", "m"), q);
        static string Compile(QuestionDefinition q) => SurveyJsCompiler.Compile(Draft(q));
        static JsonElement Element(string json) { using var d = JsonDocument.Parse(json); return d.RootElement.GetProperty("pages")[0].GetProperty("elements")[0].Clone(); }
        static string Type(QuestionType t) => Element(Compile(Simple(t))).GetProperty("type").GetString();

        [Fact] public void Matrice_compilee_lignes_et_colonnes()
        {
            var e = Element(Compile(Matrice("crit", lignes: new[]{"delai","accueil"}, colonnes: new[]{"1","2","3"})));
            Assert.Equal("matrix", e.GetProperty("type").GetString());
            Assert.Equal(2, e.GetProperty("rows").GetArrayLength()); Assert.Equal(3, e.GetProperty("columns").GetArrayLength());
        }
        [Fact] public void Types_simples_compiles()
        {
            Assert.Equal("ranking", Type(QuestionType.Classement)); Assert.Equal("dropdown", Type(QuestionType.Liste));
            Assert.Equal("smileys", Element(Compile(Simple(QuestionType.Emoticones))).GetProperty("rateType").GetString());
            Assert.Equal(5242880, Element(Compile(Simple(QuestionType.Fichier))).GetProperty("maxSize").GetInt32());
        }
        [Fact] public void Matrice_sans_ligne_refusee() => Assert.Contains("Question « crit » : la matrice doit avoir au moins une ligne.", PublicationValidator.Validate(Draft(Matrice("crit", lignes: new string[0], colonnes: new[]{"1","2"}))));
        [Fact] public void Reponse_matrice_et_classement_lues()   // Review Focus 3
        {
            var r = ResponseJson.Parse("{\"crit\":{\"delai\":\"1\",\"accueil\":3},\"ordre\":[\"prix\",\"delai\"],\"piece\":[{\"name\":\"photo.jpg\",\"type\":\"image/jpeg\"}]}");
            Assert.Equal("1", r["crit"].Lignes["delai"]); Assert.Equal("3", r["crit"].Lignes["accueil"]);
            Assert.Equal(new[]{"prix","delai"}, r["ordre"].Choix.ToArray()); Assert.Equal("photo.jpg", r["piece"].Texte);
        }
        [Fact] public void Regle_sur_ligne_de_matrice()   // Review Focus 3
        {
            var d = new ResponseData(Canal.Email, new Dictionary<string, AnswerValue> { ["crit"] = AnswerValue.FromLignes(new Dictionary<string,string>{ ["delai"] = "1" }) });
            Assert.True(RuleEvaluator.Evaluate(new RegleConditions(Logique.Et, new[]{ new Condition("q:crit.delai", Operateur.InferieurOuEgal, "2") }), d, null));
        }
        [Fact] public void Resume_matrice_et_classement()
        {
            var s = ResponseSummary.Format(new[]{ Matrice("crit", new[]{"delai"}, new[]{"1","2"}), Simple(QuestionType.Classement, "ordre") },
                new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>{ ["crit"] = AnswerValue.FromLignes(new Dictionary<string,string>{["delai"]="1"}), ["ordre"] = AnswerValue.FromChoix(new[]{"b","a"}) }));
            Assert.Contains("Délai = Col 1", s); Assert.Contains("1. B, 2. A", s);
        }
        [Fact] public void Snapshot_conserve_les_lignes() { var q = Matrice("crit", new[]{"delai"}, new[]{"1","2"}); Assert.Equal("delai", SnapshotJson.Parse(SnapshotJson.Serialize(new[]{q}))[0].Lignes[0].Valeur); }
    }
}

namespace CustomerVoice.Tests
{
    public class LignesJsonTests
    {
        [Fact] public void Lignes_json_du_crm_lues()
        {
            var l = CustomerVoice.Domain.Json.LignesJson.Parse("[{\"valeur\":\"delai\",\"fr\":\"Délai\",\"ar\":\"المدة\",\"en\":\"Delay\"}]");
            Assert.Equal("delai", l[0].Valeur); Assert.Equal("المدة", l[0].Libelle.Ar); Assert.Empty(CustomerVoice.Domain.Json.LignesJson.Parse(null));
        }
    }
}
