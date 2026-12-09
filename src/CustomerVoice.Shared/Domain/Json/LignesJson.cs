using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using CustomerVoice.Domain.Model;

namespace CustomerVoice.Domain.Json
{
    /// <summary>Colonne CRM <c>inet_question.inet_lignes</c> : <c>[{"valeur":"delai","fr":"…","ar":"…","en":"…"}]</c>.</summary>
    public static class LignesJson
    {
        /// <summary>DTO de sérialisation (public : exigé par le bac à sable).</summary>
        [DataContract] public sealed class LigneDto
        {
            [DataMember(Name = "valeur", Order = 1)] public string Valeur { get; set; }
            [DataMember(Name = "fr", Order = 2)] public string Fr { get; set; }
            [DataMember(Name = "ar", Order = 3)] public string Ar { get; set; }
            [DataMember(Name = "en", Order = 4)] public string En { get; set; }
        }

        public static IReadOnlyList<OptionDefinition> Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<OptionDefinition>();
            List<LigneDto> dtos;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                dtos = (List<LigneDto>)new DataContractJsonSerializer(typeof(List<LigneDto>)).ReadObject(ms);
            return (dtos ?? new List<LigneDto>()).Select((d, i) => new OptionDefinition(d.Valeur, new Libelle(d.Fr, d.Ar, d.En), i)).ToList();
        }

        public static string Serialize(IReadOnlyList<OptionDefinition> lignes)
        {
            var dtos = lignes.Select(l => new LigneDto { Valeur = l.Valeur, Fr = l.Libelle.Fr, Ar = l.Libelle.Ar, En = l.Libelle.En }).ToList();
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(List<LigneDto>)).WriteObject(ms, dtos);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
