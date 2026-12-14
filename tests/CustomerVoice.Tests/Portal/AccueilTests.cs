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
    
        static EnqueteAAfficher Enq(string langue) => new EnqueteAAfficher { Definition = "{\"pages\":[]}", Langue = langue, Langues = new[] { "fr", "ar", "en" }, Titre = "Votre avis", Couleur = "#c4314b" };

        [Fact]
        public void Enquete_propose_toutes_les_langues_et_marque_la_langue_courante()
        {
            var html = Pages.Enquete(Enq("ar"));
            Assert.Contains("href=\"?lang=fr\"", html);
            Assert.Contains("href=\"?lang=en\"", html);
            Assert.Contains("aria-current=\"true\" href=\"?lang=ar\"", html);
        }

        [Fact]
        public void Enquete_transmet_la_couleur_du_theme_au_script()
        {
            var html = Pages.Enquete(Enq("fr"));
            Assert.Contains("\"couleur\":\"#c4314b\"", html);
        }
    }
}
