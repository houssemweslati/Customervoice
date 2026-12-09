using System;
using System.Collections.Generic;
using CustomerVoice.Domain.Logic;

namespace CustomerVoice.Domain.Model
{
    /// <summary>Brouillon d'enquête tel qu'édité par le responsable métier.</summary>
    public sealed class SurveyDraft
    {
        public SurveyDraft(Guid id, string nom, IReadOnlyList<string> langues, Libelle messageFin, IReadOnlyList<QuestionDefinition> questions,
            SurveyLogic logic = null)
        {
            Id = id; Nom = nom; Langues = langues ?? new List<string> { "fr" }; MessageFin = messageFin;
            Questions = questions ?? new List<QuestionDefinition>();
            Logic = logic ?? SurveyLogic.Vide;
        }

        /// <summary>Pages conditionnelles, disqualifications et fins conditionnelles.</summary>
        public SurveyLogic Logic { get; }

        public Guid Id { get; }
        public string Nom { get; }
        /// <summary>Langues de l'enquête parmi <c>fr</c>, <c>ar</c>, <c>en</c>.</summary>
        public IReadOnlyList<string> Langues { get; }
        public Libelle MessageFin { get; }
        public IReadOnlyList<QuestionDefinition> Questions { get; }
    }
}
