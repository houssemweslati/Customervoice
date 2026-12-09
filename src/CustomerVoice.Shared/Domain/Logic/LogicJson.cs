using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Logic
{
    /// <summary>Lecture et écriture de <c>inet_logique</c> (format de la conception V2 lot 1, §5.1).</summary>
    public static class LogicJson
    {
        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class TexteDto
        {
            [DataMember(Name = "fr", Order = 1)] public string Fr { get; set; }
            [DataMember(Name = "ar", Order = 2)] public string Ar { get; set; }
            [DataMember(Name = "en", Order = 3)] public string En { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class ConditionDto
        {
            [DataMember(Name = "champ", Order = 1)] public string Champ { get; set; }
            [DataMember(Name = "op", Order = 2)] public string Op { get; set; }
            [DataMember(Name = "valeur", Order = 3)] public string Valeur { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class PageDto
        {
            [DataMember(Name = "numero", Order = 1)] public int Numero { get; set; }
            [DataMember(Name = "titre", Order = 2, EmitDefaultValue = false)] public TexteDto Titre { get; set; }
            [DataMember(Name = "condition", Order = 3, EmitDefaultValue = false)] public ConditionDto Condition { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class MessageDto
        {
            [DataMember(Name = "condition", Order = 1)] public ConditionDto Condition { get; set; }
            [DataMember(Name = "message", Order = 2)] public TexteDto Message { get; set; }
        }

        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class LogicDto
        {
            [DataMember(Name = "pages", Order = 1)] public List<PageDto> Pages { get; set; }
            [DataMember(Name = "disqualifications", Order = 2)] public List<MessageDto> Disqualifications { get; set; }
            [DataMember(Name = "fins", Order = 3)] public List<MessageDto> Fins { get; set; }
        }

        public static SurveyLogic Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return SurveyLogic.Vide;
            LogicDto d;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                d = (LogicDto)new DataContractJsonSerializer(typeof(LogicDto)).ReadObject(ms);
            return new SurveyLogic(
                (d.Pages ?? new List<PageDto>()).Select(p => new PageLogic(p.Numero, L(p.Titre), C(p.Condition))).ToList(),
                (d.Disqualifications ?? new List<MessageDto>()).Select(m => new Disqualification(C(m.Condition), L(m.Message))).ToList(),
                (d.Fins ?? new List<MessageDto>()).Select(m => new FinConditionnelle(C(m.Condition), L(m.Message))).ToList());
        }

        public static string Serialize(SurveyLogic l)
        {
            var d = new LogicDto
            {
                Pages = l.Pages.Select(p => new PageDto { Numero = p.Numero, Titre = T(p.Titre), Condition = C(p.Condition) }).ToList(),
                Disqualifications = l.Disqualifications.Select(m => new MessageDto { Condition = C(m.Condition), Message = T(m.Message) }).ToList(),
                Fins = l.Fins.Select(m => new MessageDto { Condition = C(m.Condition), Message = T(m.Message) }).ToList(),
            };
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(LogicDto)).WriteObject(ms, d);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        static Libelle L(TexteDto t) { return t == null ? null : new Libelle(t.Fr, t.Ar, t.En); }
        static TexteDto T(Libelle l) { return l == null ? null : new TexteDto { Fr = l.Fr, Ar = l.Ar, En = l.En }; }
        static Condition C(ConditionDto c) { return c == null ? null : new Condition(c.Champ, RuleJson.OperateurDepuisNom(c.Op), c.Valeur); }
        static ConditionDto C(Condition c) { return c == null ? null : new ConditionDto { Champ = c.Champ, Op = RuleJson.NomOperateur(c.Op), Valeur = c.Valeur }; }
    }
}
