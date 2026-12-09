using System.Text.Json;
using CustomerVoice.Domain.Variables;
using Xunit;

namespace CustomerVoice.Tests
{
    public class VariablesTests
    {
        static readonly Dictionary<string,string> V = new Dictionary<string,string>{ ["contact.prenom"] = "Amira", ["incident.titre"] = "Fuite \"urgente\"\nsalle\\bain" };
        [Fact] public void Remplace_les_variables_connues_seulement() { var j = VariableTemplate.ApplyToSurveyJson("{\"title\":\"Bonjour {contact.prenom}, {sat} {inconnu.x}\"}", V); Assert.Equal("Bonjour Amira, {sat} {inconnu.x}", JsonDocument.Parse(j).RootElement.GetProperty("title").GetString()); }
        [Fact] public void Valeur_echappee_json_valide() { var j = VariableTemplate.ApplyToSurveyJson("{\"t\":\"{incident.titre}\"}", V); Assert.Equal("Fuite \"urgente\"\nsalle\\bain", JsonDocument.Parse(j).RootElement.GetProperty("t").GetString()); }   // Review Focus 1
        [Fact] public void Variable_connue_absente_vide() => Assert.Equal("N° ", VariableTemplate.ApplyToText("N° {incident.numero}", V));
        [Fact] public void Arabe_conserve() { var j = VariableTemplate.ApplyToSurveyJson("{\"t\":\"{contact.prenom}\"}", new Dictionary<string,string>{ ["contact.prenom"] = "أميرة" }); Assert.Equal("أميرة", JsonDocument.Parse(j).RootElement.GetProperty("t").GetString()); }   // Review Focus 1
        [Fact] public void Variables_json_aller_retour() { Assert.Equal("Fuite \"urgente\"\nsalle\\bain", InvitationVariables.FromJson(InvitationVariables.ToJson(V))["incident.titre"]); Assert.Empty(InvitationVariables.FromJson(null)); }
        [Fact] public void Html_valeurs_encodees() => Assert.Equal("<p>Titre : &lt;a href=&quot;x&quot;&gt;Clic&lt;/a&gt; &amp; co</p>", VariableTemplate.ApplyToHtml("<p>Titre : {incident.titre}</p>", new Dictionary<string,string>{ ["incident.titre"] = "<a href=\"x\">Clic</a> & co" }));   // revue I4
        [Fact] public void Sujet_prefixe_et_tronque()   // revue I5
        {
            var s = VariableTemplate.Sujet("Rappel : ", "Votre avis sur {incident.titre}", new Dictionary<string,string>{ ["incident.titre"] = new string('x', 250) }, 200);
            Assert.Equal(200, s.Length); Assert.StartsWith("Rappel : Votre avis sur xxx", s); Assert.EndsWith("…", s);
        }
    }
}
