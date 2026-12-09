using System.Text.Json;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Publishing;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    public class SurveyJsCompilerTests
    {
        [Fact] public void Types_et_pages()
        {
            using var doc = JsonDocument.Parse(SurveyJsCompiler.Compile(DraftExemple()));
            var p1 = doc.RootElement.GetProperty("pages")[0].GetProperty("elements");
            Assert.Equal("rating", p1[0].GetProperty("type").GetString());
            Assert.Equal("stars",  p1[0].GetProperty("rateType").GetString());
            Assert.Equal(10, p1[1].GetProperty("rateMax").GetInt32());
            Assert.Equal("{sat} <= 2", doc.RootElement.GetProperty("pages")[1].GetProperty("elements")[0].GetProperty("visibleIf").GetString());
        }

        [Fact] public void Libelles_multilingues()
        {
            var t = Parse(DraftExemple()).GetProperty("pages")[0].GetProperty("elements")[0].GetProperty("title");
            Assert.Equal("Êtes-vous satisfait ?", t.GetProperty("default").GetString());
            Assert.Equal("هل أنت راضٍ؟", t.GetProperty("ar").GetString());
            Assert.Equal("Are you satisfied?", t.GetProperty("en").GetString());
        }

        [Fact] public void Echappement_caracteres_speciaux()   // Review Focus 3
        {
            var texte = "Il a dit \"non\"\nC:\\chemin\t\u0001 — رأيك";
            var t = Parse(DraftAvecLibelleFr(texte)).GetProperty("pages")[0].GetProperty("elements")[0].GetProperty("title");
            Assert.Equal(texte, t.GetProperty("default").GetString());
        }
    }

    public class PublicationValidatorTests
    {
        [Fact] public void Validation_libelle_arabe_manquant()  // Review Focus 4
            => Assert.Contains("Question « sat » : libellé arabe manquant.", PublicationValidator.Validate(DraftSansArabe("sat")));
        [Fact] public void Validation_choix_sans_options()
            => Assert.Contains(PublicationValidator.Validate(DraftChoixAvecUneOption("motif")), m => m.StartsWith("Question « motif »"));
        [Fact] public void Validation_cle_en_double()
            => Assert.Contains(PublicationValidator.Validate(DraftCleDoublee("sat")), m => m.Contains("« sat »") && m.Contains("double"));
        [Fact] public void Validation_ok() => Assert.Empty(PublicationValidator.Validate(DraftExemple()));
    }

    public class SnapshotJsonTests
    {
        [Fact] public void Snapshot_aller_retour()
        {
            var q = DraftExemple().Questions;
            var r = SnapshotJson.Parse(SnapshotJson.Serialize(q));
            Assert.Equal(q.Count, r.Count); Assert.Equal(q[0].Libelle.Ar, r[0].Libelle.Ar);
            Assert.Equal(q[2].ConditionAffichage.Champ, r[2].ConditionAffichage.Champ);
        }
    }
}
