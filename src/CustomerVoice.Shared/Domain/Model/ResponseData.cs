using System.Collections.Generic;

namespace CustomerVoice.Domain.Model
{
    /// <summary>Valeur saisie pour une question.</summary>
    public sealed class AnswerValue
    {
        public AnswerValue(decimal? nombre, string texte, IReadOnlyList<string> choix, bool? booleen)
            : this(nombre, texte, choix, booleen, null) { }

        public AnswerValue(decimal? nombre, string texte, IReadOnlyList<string> choix, bool? booleen, IReadOnlyDictionary<string, string> lignes)
        { Nombre = nombre; Texte = texte; Choix = choix; Booleen = booleen; Lignes = lignes; }

        public decimal? Nombre { get; }
        public string Texte { get; }
        public IReadOnlyList<string> Choix { get; }
        public bool? Booleen { get; }
        /// <summary>Réponse d'une matrice : valeur de colonne par ligne.</summary>
        public IReadOnlyDictionary<string, string> Lignes { get; }

        public static AnswerValue FromNombre(decimal n) { return new AnswerValue(n, null, null, null); }
        public static AnswerValue FromTexte(string t) { return new AnswerValue(null, t, null, null); }
        public static AnswerValue FromChoix(IReadOnlyList<string> c) { return new AnswerValue(null, null, c, null); }
        public static AnswerValue FromBooleen(bool b) { return new AnswerValue(null, null, null, b); }
        public static AnswerValue FromLignes(IReadOnlyDictionary<string, string> l) { return new AnswerValue(null, null, null, null, l); }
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
