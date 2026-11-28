using System.Collections.Generic;

namespace Enquetes.Domain.Model
{
    /// <summary>Valeur saisie pour une question.</summary>
    public sealed class AnswerValue
    {
        public AnswerValue(decimal? nombre, string texte, IReadOnlyList<string> choix, bool? booleen)
        { Nombre = nombre; Texte = texte; Choix = choix; Booleen = booleen; }

        public decimal? Nombre { get; }
        public string Texte { get; }
        public IReadOnlyList<string> Choix { get; }
        public bool? Booleen { get; }

        public static AnswerValue FromNombre(decimal n) { return new AnswerValue(n, null, null, null); }
        public static AnswerValue FromTexte(string t) { return new AnswerValue(null, t, null, null); }
        public static AnswerValue FromChoix(IReadOnlyList<string> c) { return new AnswerValue(null, null, c, null); }
        public static AnswerValue FromBooleen(bool b) { return new AnswerValue(null, null, null, b); }
    }

    /// <summary>Réponses d'un client : canal + valeur par clé de question.</summary>
    public sealed class ResponseData
    {
        public ResponseData(Canal canal, IReadOnlyDictionary<string, AnswerValue> reponses)
        { Canal = canal; Reponses = reponses ?? new Dictionary<string, AnswerValue>(); }

        public Canal Canal { get; }
        public IReadOnlyDictionary<string, AnswerValue> Reponses { get; }
    }
}
