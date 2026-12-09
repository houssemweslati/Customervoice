namespace CustomerVoice.Domain.Rules
{
    public enum Operateur { Egal, Different, Inferieur, InferieurOuEgal, Superieur, SuperieurOuEgal, Contient }

    /// <summary>
    /// Condition élémentaire. <see cref="Champ"/> vaut <c>q:&lt;cle&gt;</c>, <c>canal</c>,
    /// <c>score:nps</c>, <c>score:csat</c> ou <c>score:ces</c>.
    /// </summary>
    public sealed class Condition
    {
        public Condition(string champ, Operateur op, string valeur) { Champ = champ; Op = op; Valeur = valeur; }

        public string Champ { get; }
        public Operateur Op { get; }
        public string Valeur { get; }
    }
}

namespace CustomerVoice.Domain.Rules
{
    using System.Collections.Generic;

    public enum Logique { Et, Ou }

    /// <summary>Conditions d'une règle, combinées par une seule logique (ET ou OU).</summary>
    public sealed class RegleConditions
    {
        public RegleConditions(Logique logique, IReadOnlyList<Condition> conditions)
        { Logique = logique; Conditions = conditions ?? new List<Condition>(); }

        public Logique Logique { get; }
        public IReadOnlyList<Condition> Conditions { get; }
    }
}
