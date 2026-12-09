using System.Collections.Generic;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Logic
{
    /// <summary>Titre et condition d'affichage d'une page. Masquer une page = la « sauter ».</summary>
    public sealed class PageLogic
    {
        public PageLogic(int numero, Libelle titre, Condition condition) { Numero = numero; Titre = titre; Condition = condition; }
        public int Numero { get; }
        public Libelle Titre { get; }
        /// <summary><c>null</c> : page toujours affichée.</summary>
        public Condition Condition { get; }
    }

    /// <summary>Fin immédiate de l'enquête, avec un message, quand la condition est vraie.</summary>
    public sealed class Disqualification
    {
        public Disqualification(Condition condition, Libelle message) { Condition = condition; Message = message; }
        public Condition Condition { get; }
        public Libelle Message { get; }
    }

    /// <summary>Message de fin affiché quand la condition est vraie (le premier qui s'applique).</summary>
    public sealed class FinConditionnelle
    {
        public FinConditionnelle(Condition condition, Libelle message) { Condition = condition; Message = message; }
        public Condition Condition { get; }
        public Libelle Message { get; }
    }

    /// <summary>Logique d'une enquête (colonne <c>inet_enquete.inet_logique</c>).</summary>
    public sealed class SurveyLogic
    {
        public static readonly SurveyLogic Vide = new SurveyLogic(null, null, null);

        public SurveyLogic(IReadOnlyList<PageLogic> pages, IReadOnlyList<Disqualification> disqualifications, IReadOnlyList<FinConditionnelle> fins)
        {
            Pages = pages ?? new List<PageLogic>();
            Disqualifications = disqualifications ?? new List<Disqualification>();
            Fins = fins ?? new List<FinConditionnelle>();
        }

        public IReadOnlyList<PageLogic> Pages { get; }
        public IReadOnlyList<Disqualification> Disqualifications { get; }
        public IReadOnlyList<FinConditionnelle> Fins { get; }
    }
}
