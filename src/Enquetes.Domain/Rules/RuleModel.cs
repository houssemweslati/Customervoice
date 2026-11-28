namespace Enquetes.Domain.Rules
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
