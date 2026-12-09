using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Json
{
    /// <summary>Instantané interne des questions, stocké sur la version publiée (<c>inet_instantane</c>).</summary>
    public static class SnapshotJson
    {
        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class LibelleDto
        {
            [DataMember(Name = "fr", Order = 1)] public string Fr { get; set; }
            [DataMember(Name = "ar", Order = 2)] public string Ar { get; set; }
            [DataMember(Name = "en", Order = 3)] public string En { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class OptionDto
        {
            [DataMember(Name = "valeur", Order = 1)] public string Valeur { get; set; }
            [DataMember(Name = "libelle", Order = 2)] public LibelleDto Libelle { get; set; }
            [DataMember(Name = "ordre", Order = 3)] public int Ordre { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class ConditionDto
        {
            [DataMember(Name = "champ", Order = 1)] public string Champ { get; set; }
            [DataMember(Name = "op", Order = 2)] public int Op { get; set; }
            [DataMember(Name = "valeur", Order = 3)] public string Valeur { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class QuestionDto
        {
            [DataMember(Name = "cle", Order = 1)] public string Cle { get; set; }
            [DataMember(Name = "page", Order = 2)] public int Page { get; set; }
            [DataMember(Name = "ordre", Order = 3)] public int Ordre { get; set; }
            [DataMember(Name = "libelle", Order = 4)] public LibelleDto Libelle { get; set; }
            [DataMember(Name = "type", Order = 5)] public int Type { get; set; }
            [DataMember(Name = "obligatoire", Order = 6)] public bool Obligatoire { get; set; }
            [DataMember(Name = "condition", Order = 7, EmitDefaultValue = false)] public ConditionDto Condition { get; set; }
            [DataMember(Name = "indicateur", Order = 8)] public int Indicateur { get; set; }
            [DataMember(Name = "options", Order = 9)] public List<OptionDto> Options { get; set; }
            [DataMember(Name = "lignes", Order = 10, EmitDefaultValue = false)] public List<OptionDto> Lignes { get; set; }
        }

        public static string Serialize(IReadOnlyList<QuestionDefinition> questions)
        {
            var dtos = questions.Select(q => new QuestionDto
            {
                Cle = q.Cle, Page = q.Page, Ordre = q.Ordre, Libelle = L(q.Libelle), Type = (int)q.Type, Obligatoire = q.Obligatoire,
                Condition = q.ConditionAffichage == null ? null
                    : new ConditionDto { Champ = q.ConditionAffichage.Champ, Op = (int)q.ConditionAffichage.Op, Valeur = q.ConditionAffichage.Valeur },
                Indicateur = (int)q.Indicateur,
                Options = q.Options.Select(o => new OptionDto { Valeur = o.Valeur, Libelle = L(o.Libelle), Ordre = o.Ordre }).ToList(),
                Lignes = q.Lignes.Count == 0 ? null : q.Lignes.Select(o => new OptionDto { Valeur = o.Valeur, Libelle = L(o.Libelle), Ordre = o.Ordre }).ToList(),
            }).ToList();
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(List<QuestionDto>)).WriteObject(ms, dtos);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public static IReadOnlyList<QuestionDefinition> Parse(string json)
        {
            List<QuestionDto> dtos;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                dtos = (List<QuestionDto>)new DataContractJsonSerializer(typeof(List<QuestionDto>)).ReadObject(ms);
            return dtos.Select(d => new QuestionDefinition(d.Cle, d.Page, d.Ordre, L(d.Libelle), (QuestionType)d.Type, d.Obligatoire,
                d.Condition == null ? null : new Condition(d.Condition.Champ, (Operateur)d.Condition.Op, d.Condition.Valeur),
                (Indicateur)d.Indicateur,
                (d.Options ?? new List<OptionDto>()).Select(o => new OptionDefinition(o.Valeur, L(o.Libelle), o.Ordre)).ToList(),
                (d.Lignes ?? new List<OptionDto>()).Select(o => new OptionDefinition(o.Valeur, L(o.Libelle), o.Ordre)).ToList())).ToList();
        }

        static LibelleDto L(Libelle l) { return l == null ? null : new LibelleDto { Fr = l.Fr, Ar = l.Ar, En = l.En }; }
        static Libelle L(LibelleDto d) { return d == null ? new Libelle("", "", "") : new Libelle(d.Fr, d.Ar, d.En); }
    }
}
