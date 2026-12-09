using CustomerVoice.Domain.Invitations;
using Xunit;

namespace CustomerVoice.Tests
{
    public class InvitationPrimitivesTests
    {
        [Fact] public void Jeton_43_caracteres_base64url()
        {
            var t = TokenService.NewToken();
            Assert.Matches("^[A-Za-z0-9_-]{43}$", t); Assert.NotEqual(t, TokenService.NewToken());
        }

        [Fact] public void Hash_sha256_hex() =>
            Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", TokenService.Hash("hello"));

        [Fact] public void Delai_respecte()
        {
            var now = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
            Assert.False(SolicitationPolicy.PeutSolliciter(now.AddDays(-29), 30, now));
            Assert.True (SolicitationPolicy.PeutSolliciter(now.AddDays(-30), 30, now));
            Assert.True (SolicitationPolicy.PeutSolliciter(null, 30, now));
            Assert.True (SolicitationPolicy.PeutSolliciter(now, 0, now));
        }

        [Fact] public void Lien_construit() => Assert.Equal("https://enq.exemple.tn/survey/abc", EmailLink.Build("https://enq.exemple.tn/", "abc"));
        [Fact] public void Pied_desinscription_et_pixel()
        {
            var c = EmailLink.Insert("<p>Bonjour {{lien}}</p>", "https://enq.exemple.tn/survey/abc");
            Assert.Contains("href=\"https://enq.exemple.tn/survey/desinscription/abc\"", c);
            Assert.Contains("src=\"https://enq.exemple.tn/survey/o/abc.gif\"", c);
            Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(c, "o/abc.gif").Count);
        }

        [Fact] public void Lien_insere_ou_ajoute()
        {
            Assert.Equal("<p>Merci <a href=\"u\">u</a></p>", EmailLink.Insert("<p>Merci {{lien}}</p>", "u"));
            Assert.Equal("<p>Merci</p><p><a href=\"u\">u</a></p>", EmailLink.Insert("<p>Merci</p>", "u"));
        }
    }
}
