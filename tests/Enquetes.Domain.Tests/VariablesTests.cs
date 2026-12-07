using System.Text.Json;
using Enquetes.Domain.Variables;
using Xunit;

namespace Enquetes.Domain.Tests
{
    public class VariablesTests
    {
        static readonly Dictionary<string,string> V = new Dictionary<string,string>{ ["contact.prenom"] = "Amira", ["incident.titre"] = "Fuite \"urgente\"\nsalle\\bain" };
        [Fact] public void Remplace_les_variables_connues_seulement() { var j = VariableTemplate.ApplyToSurveyJson("{\"title\":\"Bonjour {contact.prenom}, {sat} {inconnu.x}\"}", V); Assert.Equal("Bonjour Amira, {sat} {inconnu.x}", JsonDocument.Parse(j).RootElement.GetProperty("title").GetString()); }
        [Fact] public void Valeur_echappee_json_valide() { var j = VariableTemplate.ApplyToSurveyJson("{\"t\":\"{incident.titre}\"}", V); Assert.Equal("Fuite \"urgente\"\nsalle\\bain", JsonDocument.Parse(j).RootElement.GetProperty("t").GetString()); }   // Review Focus 1
        [Fact] public void Variable_connue_absente_vide() => Assert.Equal("N° ", VariableTemplate.ApplyToText("N° {incident.numero}", V));
        [Fact] public void Arabe_conserve() { var j = VariableTemplate.ApplyToSurveyJson("{\"t\":\"{contact.prenom}\"}", new Dictionary<string,string>{ ["contact.prenom"] = "أميرة" }); Assert.Equal("أميرة", JsonDocument.Parse(j).RootElement.GetProperty("t").GetString()); }   // Review Focus 1
        [Fact] public void Variables_json_aller_retour() { Assert.Equal("Fuite \"urgente\"\nsalle\\bain", InvitationVariables.FromJson(InvitationVariables.ToJson(V))["incident.titre"]); Assert.Empty(InvitationVariables.FromJson(null)); }
    }
}
