using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace CustomerVoice.Domain.Rules
{
    /// <summary>
    /// Format stocké dans <c>inet_regle.inet_conditions</c> :
    /// <c>{"logique":"et","conditions":[{"champ":"q:sat","op":"inferieurOuEgal","valeur":"2"}]}</c>
    /// </summary>
    public static class RuleJson
    {
        static readonly Dictionary<string, Operateur> Ops = new Dictionary<string, Operateur>(StringComparer.OrdinalIgnoreCase)
        {
            { "egal", Operateur.Egal }, { "different", Operateur.Different },
            { "inferieur", Operateur.Inferieur }, { "inferieurOuEgal", Operateur.InferieurOuEgal },
            { "superieur", Operateur.Superieur }, { "superieurOuEgal", Operateur.SuperieurOuEgal },
            { "contient", Operateur.Contient },
        };

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class ConditionsDto
        {
            [DataMember(Name = "logique", Order = 1)] public string Logique { get; set; }
            [DataMember(Name = "conditions", Order = 2)] public List<ConditionDto> Conditions { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class ConditionDto
        {
            [DataMember(Name = "champ", Order = 1)] public string Champ { get; set; }
            [DataMember(Name = "op", Order = 2)] public string Op { get; set; }
            [DataMember(Name = "valeur", Order = 3)] public string Valeur { get; set; }
        }

        public static RegleConditions Parse(string json)
        {
            var dto = Read<ConditionsDto>(json);
            var logique = string.Equals(dto.Logique, "ou", StringComparison.OrdinalIgnoreCase) ? Logique.Ou : Logique.Et;
            var conditions = (dto.Conditions ?? new List<ConditionDto>()).Select(ToCondition).ToList();
            return new RegleConditions(logique, conditions);
        }

        public static string Serialize(RegleConditions c)
        {
            var dto = new ConditionsDto
            {
                Logique = c.Logique == Logique.Ou ? "ou" : "et",
                Conditions = c.Conditions.Select(FromCondition).ToList(),
            };
            return Write(dto);
        }

        /// <summary>Lit une condition seule (format d'un élément de <c>conditions</c>), ou <c>null</c> si vide.</summary>
        public static Condition ParseCondition(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            return ToCondition(Read<ConditionDto>(json));
        }

        public static string SerializeCondition(Condition c) { return c == null ? null : Write(FromCondition(c)); }

        /// <summary>Opérateur à partir de son nom JSON (<c>inferieurOuEgal</c>…) ; <see cref="FormatException"/> s'il est inconnu.</summary>
        public static Operateur OperateurDepuisNom(string nom)
        {
            Operateur op;
            if (nom == null || !Ops.TryGetValue(nom, out op))
                throw new FormatException("Opérateur de règle inconnu : « " + nom + " ».");
            return op;
        }

        /// <summary>Nom JSON d'un opérateur.</summary>
        public static string NomOperateur(Operateur op) { return Ops.First(kv => kv.Value == op).Key; }

        static Condition ToCondition(ConditionDto d)
        {
            return new Condition(d.Champ, OperateurDepuisNom(d.Op), d.Valeur);
        }

        static ConditionDto FromCondition(Condition c)
        {
            return new ConditionDto { Champ = c.Champ, Op = Ops.First(kv => kv.Value == c.Op).Key, Valeur = c.Valeur };
        }

        static T Read<T>(string json)
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(ms);
        }

        static string Write<T>(T value)
        {
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ms, value);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
