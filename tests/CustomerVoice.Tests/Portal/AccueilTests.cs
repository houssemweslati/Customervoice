using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal
{
    public class AccueilTests
    {
        [Fact]
        public void Accueil_explique_qu_il_faut_le_lien_complet()
        {
            var html = System.Net.WebUtility.HtmlDecode(Pages.Accueil("fr"));
            Assert.Contains("Portail des enquêtes", html);
            Assert.Contains("lien complet", html);
        }

        [Fact]
        public void Accueil_en_arabe_est_de_droite_a_gauche()
        {
            var html = System.Net.WebUtility.HtmlDecode(Pages.Accueil("ar"));
            Assert.Contains("dir=\"rtl\"", html);
            Assert.Contains("بوابة الاستبيانات", html);
        }
    }
}
