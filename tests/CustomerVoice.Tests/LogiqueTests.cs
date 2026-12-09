using System.Text.Json;
using CustomerVoice.Domain.Logic;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Domain.Rules;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    public class LogiqueTests
    {
        static Condition Cond(string champ, string op, string valeur) => RuleJson.ParseCondition("{\"champ\":\"" + champ + "\",\"op\":\"" + op + "\",\"valeur\":\"" + valeur + "\"}");
        static Libelle Tous(string t) => new Libelle(t, t + " ar", t + " en");

        static SurveyLogic Logique((int numero, Condition c)? page = null, Condition disq = null, Condition fin = null) =>
            new SurveyLogic(
                page.HasValue ? new[] { new PageLogic(page.Value.numero, Tous("Page " + page.Value.numero), page.Value.c) } : new PageLogic[0],
                disq != null ? new[] { new Disqualification(disq, Tous("Message")) } : new Disqualification[0],
                fin != null ? new[] { new FinConditionnelle(fin, Tous("Message")) } : new FinConditionnelle[0]);

        static SurveyDraft Draft(SurveyLogic l) { var d = DraftExemple(); return new SurveyDraft(d.Id, d.Nom, d.Langues, d.MessageFin, d.Questions, l); }
        static JsonElement Parse(SurveyDraft d) { using var doc = JsonDocument.Parse(SurveyJsCompiler.Compile(d)); return doc.RootElement.Clone(); }

        [Fact] public void Page_conditionnelle_compilee()
        {
            var j = Parse(Draft(Logique(page: (2, Cond("q:sat","inferieurOuEgal","2")))));
            Assert.Equal("{sat} <= 2", j.GetProperty("pages")[1].GetProperty("visibleIf").GetString());
            Assert.Equal("Page 2", j.GetProperty("pages")[1].GetProperty("title").GetProperty("default").GetString());
        }
        [Fact] public void Disqualification_avant_fins()
        {
            var j = Parse(Draft(Logique(disq: Cond("q:nps","egal","0"), fin: Cond("q:sat","inferieurOuEgal","2"))));
            Assert.Equal("complete", j.GetProperty("triggers")[0].GetProperty("type").GetString());
            var c = j.GetProperty("completedHtmlOnCondition"); Assert.Equal(2, c.GetArrayLength()); Assert.Equal("{nps} = 0", c[0].GetProperty("expression").GetString());
        }
        [Fact] public void Json_logique_aller_retour() { var l = Logique(page: (2, Cond("q:sat","inferieurOuEgal","2"))); Assert.Equal(LogicJson.Serialize(l), LogicJson.Serialize(LogicJson.Parse(LogicJson.Serialize(l)))); Assert.Same(SurveyLogic.Vide, LogicJson.Parse(null)); }
        [Fact] public void Condition_de_page_vers_l_avant_refusee() => Assert.Contains("Page 1 : la condition doit porter sur une question d'une page précédente.", PublicationValidator.Validate(Draft(Logique(page: (1, Cond("q:commentaire","egal","x"))))));   // Review Focus 5
        [Fact] public void Page_inexistante_refusee() => Assert.Contains("Page 4 : aucune question sur cette page.", PublicationValidator.Validate(Draft(Logique(page: (4, Cond("q:sat","egal","1"))))));   // Review Focus 5
        [Fact] public void Fin_sur_question_inconnue_refusee() => Assert.Contains("Fin conditionnelle n°1 : question « zz » inconnue.", PublicationValidator.Validate(Draft(Logique(fin: Cond("q:zz","egal","1")))));
    }
}
