using CustomerVoice.Domain.Json;
using Xunit;

namespace CustomerVoice.Tests
{
    public class ResponseJsonTests
    {
        [Fact] public void Types_de_valeurs()
        {
            var r = ResponseJson.Parse("{\"sat\":2,\"note\":-1.5e1,\"motifs\":[\"delai\",\"prix\"],\"ok\":true,\"c\":\"Il a dit \\\"non\\\" \\u00e9\\n\",\"vide\":null}");
            Assert.Equal(2m, r["sat"].Nombre);
            Assert.Equal(-15m, r["note"].Nombre);
            Assert.Equal(new[] { "delai", "prix" }, r["motifs"].Choix.ToArray());
            Assert.Equal(true, r["ok"].Booleen);
            Assert.Equal("Il a dit \"non\" é\n", r["c"].Texte);
            Assert.False(r.ContainsKey("vide"));
        }

        [Fact] public void Objets_imbriques_ignores_et_arabe_conserve()
        {
            var r = ResponseJson.Parse(" { \"matrice\" : {\"a\":[1,{\"b\":2}]}, \"avis\" : \"خدمة ممتازة\" } ");
            Assert.False(r.ContainsKey("matrice"));
            Assert.Equal("خدمة ممتازة", r["avis"].Texte);
        }

        [Fact] public void Json_vide_ou_absent() { Assert.Empty(ResponseJson.Parse("")); Assert.Empty(ResponseJson.Parse(null)); }

        [Fact] public void Json_invalide_leve_FormatException() =>
            Assert.Throws<FormatException>(() => ResponseJson.Parse("{\"sat\":2"));
    }
}
