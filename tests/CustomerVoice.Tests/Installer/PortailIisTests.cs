using CustomerVoice.Installer.Logique;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class PortailIisTests
    {
        static OptionsPortail Ok() => new OptionsPortail { Hote = "enquetes.exemple.tn", Certificat = "AB CD 12 34 56 78 90 AB CD EF 12 34 56 78 90 AB CD EF 12 34", ChaineConnexion = "AuthType=AD;Url=https://crm/Org" };

        [Fact] public void Options_valides_et_invalides()
        {
            Assert.Empty(PortailIis.Erreurs(Ok()));
            var o = Ok(); o.Hote = "x\" & del"; o.Certificat = "123"; o.NomSite = "a b"; o.ChaineConnexion = "";
            Assert.Equal(4, PortailIis.Erreurs(o).Count);
        }

        [Fact] public void Commandes_pool_toujours_demarre_sni_et_chiffrement()
        {
            var c = PortailIis.Commandes(Ok()).Select(x => x.ToString()).ToList();
            Assert.Contains(c, x => x.Contains("/startMode:AlwaysRunning"));
            Assert.Contains(c, x => x.Contains("/bindings:https/*:443:enquetes.exemple.tn"));
            Assert.Contains(c, x => x.Contains("certhash=ABCD1234567890ABCDEF1234567890ABCDEF1234"));
            Assert.Contains(c, x => x.Contains("aspnet_regiis.exe -pef \"connectionStrings\""));
            Assert.True(c.FindIndex(x => x.Contains("add apppool")) < c.FindIndex(x => x.Contains("add site")));
        }

        [Fact] public void Web_config_chaine_remplacee_et_refus_si_deja_chiffree()
        {
            var w = "<?xml version=\"1.0\"?><configuration><connectionStrings><add name=\"CustomerVoice.Crm\" connectionString=\"ancienne\"/></connectionStrings></configuration>";
            var n = PortailIis.MettreAJourWebConfig(w, "AuthType=AD;Url=https://crm/Org;Password=a\"b<c");
            Assert.DoesNotContain("ancienne", n);
            Assert.Contains("Password=a&quot;b&lt;c", n);
            var chiffre = "<configuration><connectionStrings configProtectionProvider=\"RsaProtectedConfigurationProvider\"><EncryptedData/></connectionStrings></configuration>";
            Assert.Throws<InvalidOperationException>(() => PortailIis.MettreAJourWebConfig(chiffre, "x"));
        }

        [Fact] public void Copie_garde_le_web_config_et_app_data()
        {
            Assert.False(PortailIis.ACopier("Web.config", true));
            Assert.True(PortailIis.ACopier("Web.config", false));
            Assert.False(PortailIis.ACopier("App_Data/file-attente/x.json", false));
            Assert.True(PortailIis.ACopier("bin/CustomerVoice.Portal.dll", true));
        }

        [Fact] public void Modele_de_chaine_avec_le_login_crm_de_l_installateur_sans_compte_de_service()
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crmprod365.meditel.int/MeditelProd", Domaine = "Meditel", Utilisateur = "MEDITEL\\crmadminREC" };
            Assert.Equal("AuthType=AD;Url=https://crmprod365.meditel.int/MeditelProd;Domain=MEDITEL;Username=MEDITEL\\crmadminREC;Password=…;RequireNewInstance=true", PortailIis.ModeleChaine(p, null));
            var o = new ProfilConnexion { Mode = ModeConnexion.OAuth, Url = "https://org.crm4.dynamics.com", Utilisateur = "a@b.com" };
            var c = PortailIis.ModeleChaine(o, null);
            Assert.StartsWith("AuthType=OAuth;Url=https://org.crm4.dynamics.com;Username=a@b.com;Password=…", c);
        }

        [Fact] public void Modele_de_chaine_sans_secret()
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm.exemple.tn/Contoso", MotDePasse = "S3cret" };
            var c = PortailIis.ModeleChaine(p, "EXEMPLE\\svc-enquetes");
            Assert.Equal("AuthType=AD;Url=https://crm.exemple.tn/Contoso;Domain=EXEMPLE;Username=EXEMPLE\\svc-enquetes;Password=…;RequireNewInstance=true", c);
            Assert.DoesNotContain("S3cret", c);
        }
    }
}
