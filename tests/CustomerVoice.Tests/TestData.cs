using System.Text.Json;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Tests
{
    /// <summary>Jeux de données partagés par les tests (enquête d'exemple et variantes invalides).</summary>
    public static class TestData
    {
        public static readonly Guid EnqueteId = new Guid("11111111-1111-1111-1111-111111111111");
        public static readonly string[] Langues = { "fr", "ar", "en" };

        public static QuestionDefinition Sat(Libelle libelle = null) =>
            new QuestionDefinition("sat", 1, 1, libelle ?? new Libelle("Êtes-vous satisfait ?", "هل أنت راضٍ؟", "Are you satisfied?"),
                QuestionType.Etoiles, true, null, Indicateur.Csat, null);

        public static QuestionDefinition Nps() =>
            new QuestionDefinition("nps", 1, 2, new Libelle("Recommanderiez-vous ?", "هل تنصح بنا؟", "Would you recommend us?"),
                QuestionType.Nps, true, null, Indicateur.Nps, null);

        public static QuestionDefinition Commentaire() =>
            new QuestionDefinition("commentaire", 2, 1, new Libelle("Pourquoi ?", "لماذا؟", "Why?"),
                QuestionType.TexteLong, false, new Condition("q:sat", Operateur.InferieurOuEgal, "2"), Indicateur.Aucun, null);

        static SurveyDraft Draft(params QuestionDefinition[] q) =>
            new SurveyDraft(EnqueteId, "Satisfaction après intervention", Langues,
                new Libelle("Merci !", "شكراً!", "Thank you!"), q);

        /// <summary>fr/ar/en ; page 1 : sat (Etoiles, Csat), nps (Nps, Nps) ; page 2 : commentaire (visible si sat ≤ 2).</summary>
        public static SurveyDraft DraftExemple() => Draft(Sat(), Nps(), Commentaire());

        public static SurveyDraft DraftAvecLibelleFr(string fr) =>
            Draft(Sat(new Libelle(fr, "هل أنت راضٍ؟", "Are you satisfied?")), Nps(), Commentaire());

        public static SurveyDraft DraftSansArabe(string cle) =>
            Draft(new QuestionDefinition(cle, 1, 1, new Libelle("Êtes-vous satisfait ?", "", "Are you satisfied?"),
                QuestionType.Etoiles, true, null, Indicateur.Csat, null), Nps());

        public static SurveyDraft DraftChoixAvecUneOption(string cle) =>
            Draft(Sat(), new QuestionDefinition(cle, 1, 3, new Libelle("Motif ?", "السبب؟", "Reason?"), QuestionType.ChoixUnique, true,
                null, Indicateur.Aucun, new[] { new OptionDefinition("delai", new Libelle("Délai", "المدة", "Delay"), 1) }));

        public static SurveyDraft DraftCleDoublee(string cle) =>
            Draft(Sat(), new QuestionDefinition(cle, 1, 2, new Libelle("Encore ?", "مرة أخرى؟", "Again?"),
                QuestionType.Etoiles, false, null, Indicateur.Aucun, null));

        public static JsonElement Parse(SurveyDraft d)
        {
            using var doc = JsonDocument.Parse(SurveyJsCompiler.Compile(d));
            return doc.RootElement.Clone();
        }
    }
}
