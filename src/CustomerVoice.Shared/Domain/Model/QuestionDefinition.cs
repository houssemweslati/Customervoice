using System.Collections.Generic;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Model
{
    public sealed class OptionDefinition
    {
        public OptionDefinition(string valeur, Libelle libelle, int ordre) { Valeur = valeur; Libelle = libelle; Ordre = ordre; }

        public string Valeur { get; }
        public Libelle Libelle { get; }
        public int Ordre { get; }
    }

    public sealed class QuestionDefinition
    {
        public QuestionDefinition(string cle, int page, int ordre, Libelle libelle, QuestionType type, bool obligatoire,
            Condition conditionAffichage, Indicateur indicateur, IReadOnlyList<OptionDefinition> options,
            IReadOnlyList<OptionDefinition> lignes = null)
        {
            Lignes = lignes ?? new List<OptionDefinition>();
            Cle = cle; Page = page; Ordre = ordre; Libelle = libelle; Type = type; Obligatoire = obligatoire;
            ConditionAffichage = conditionAffichage; Indicateur = indicateur;
            Options = options ?? new List<OptionDefinition>();
        }

        /// <summary>Clé stable de la question, conservée d'une version à l'autre (référencée par les règles).</summary>
        public string Cle { get; }
        public int Page { get; }
        public int Ordre { get; }
        public Libelle Libelle { get; }
        public QuestionType Type { get; }
        public bool Obligatoire { get; }
        /// <summary>Condition d'affichage, ou <c>null</c> si la question est toujours affichée.</summary>
        public Condition ConditionAffichage { get; }
        public Indicateur Indicateur { get; }
        /// <summary>Pour un choix : les choix ; pour une matrice : les colonnes.</summary>
        public IReadOnlyList<OptionDefinition> Options { get; }
        /// <summary>Lignes d'une matrice (vide pour les autres types).</summary>
        public IReadOnlyList<OptionDefinition> Lignes { get; }
    }
}
