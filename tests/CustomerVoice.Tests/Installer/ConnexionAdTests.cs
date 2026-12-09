using System;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using CustomerVoice.Installer.Logique;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class ConnexionAdTests
    {
        [Fact] public void Login_avec_domaine_en_prefixe_et_domaine_saisi()
        {
            var c = Identifiants.Construire("Meditel", "MEDITEL\\crmadminREC", "p");
            Assert.Equal("crmadminREC", c.UserName);
            Assert.Equal("MEDITEL", c.Domain);
        }

        [Fact] public void Login_simple_prend_le_domaine_saisi()
        {
            var c = Identifiants.Construire("Meditel", "crmadminREC", "p");
            Assert.Equal("crmadminREC", c.UserName);
            Assert.Equal("Meditel", c.Domain);
        }

        [Fact] public void Login_upn_sans_domaine()
        {
            var c = Identifiants.Construire("", "crmadmin@meditel.int", "p");
            Assert.Equal("crmadmin@meditel.int", c.UserName);
            Assert.Equal("", c.Domain);
        }

        [Fact] public void Certificat_valide_toujours_accepte()
        {
            Assert.True(CertificatServeur.Accepter(SslPolicyErrors.None, "AA", null));
        }

        [Fact] public void Certificat_non_reconnu_refuse_sauf_empreinte_approuvee()
        {
            Assert.False(CertificatServeur.Accepter(SslPolicyErrors.RemoteCertificateChainErrors, "AB12", null));
            Assert.False(CertificatServeur.Accepter(SslPolicyErrors.RemoteCertificateChainErrors, "AB12", "CD34"));
            Assert.True(CertificatServeur.Accepter(SslPolicyErrors.RemoteCertificateChainErrors, "AB12", "ab 12"));
            Assert.False(CertificatServeur.Accepter(SslPolicyErrors.RemoteCertificateNotAvailable, "AB12", "AB12"));
        }

        [Fact] public void Diagnostic_detaille_les_causes_et_conseille()
        {
            var ex = new HttpRequestException("An error occurred while sending the request.",
                new WebException("The underlying connection was closed: Could not establish trust relationship for the SSL/TLS secure channel.", WebExceptionStatus.TrustFailure));
            var m = Diagnostic.Message(ex);
            Assert.Contains("Could not establish trust", m);
            Assert.Contains("certificat", m);

            var m401 = Diagnostic.Message(new CrmException("401 Unauthorized", 401));
            Assert.Contains("domaine", m401);
        }

        [Fact] public void Profil_garde_l_empreinte_approuvee()
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "profils-" + Guid.NewGuid().ToString("N"));
            var m = new MagasinProfils(dir, new Clair());
            m.Enregistrer(new ProfilConnexion { Nom = "Prod", Mode = ModeConnexion.AdIdentifiants, Url = "https://crmprod365.meditel.int", CertificatApprouve = "AB12" });
            Assert.Equal("AB12", System.Linq.Enumerable.Single(m.Tous()).CertificatApprouve);
        }

        [Fact] public void Erreur_500_html_affiche_le_message_du_serveur()
        {
            var html = "<html><head><title>Erreur de serveur</title></head><body><h1>Une erreur s'est produite.</h1><p>L'organisation spécifiée est introuvable.</p></body></html>";
            var m = Diagnostic.Corps(500, "Internal Server Error", html);
            Assert.Contains("Erreur de serveur", m);
            Assert.Contains("organisation spécifiée est introuvable", m);
            Assert.DoesNotContain("<", m);
            Assert.Equal("Accès refusé", Diagnostic.Corps(403, "Forbidden", "{\"error\":{\"code\":\"0x80040220\",\"message\":\"Accès refusé\"}}"));
        }

        [Fact] public void Url_sans_organisation_detectee()
        {
            Assert.True(Decouverte.SansOrganisation("https://crmprod365.meditel.int"));
            Assert.True(Decouverte.SansOrganisation("https://crmprod365.meditel.int/"));
            Assert.False(Decouverte.SansOrganisation("https://crm.exemple.tn/Contoso"));
            Assert.False(Decouverte.SansOrganisation("https://org.crm4.dynamics.com"));
            Assert.Equal("https://crmprod365.meditel.int/api/discovery/v9.0/Instances", Decouverte.Adresse("https://crmprod365.meditel.int/"));
        }

        [Fact] public void Decouverte_lit_les_organisations()
        {
            var json = "{\"value\":[{\"UniqueName\":\"MeditelProd\",\"FriendlyName\":\"Meditel Prod\",\"Url\":\"https://crmprod365.meditel.int/MeditelProd\",\"Version\":\"9.1.0.1\"},{\"UniqueName\":\"Rec\",\"FriendlyName\":\"Recette\",\"Url\":\"https://crmprod365.meditel.int/Rec\"}]}";
            var l = Decouverte.Analyser(json);
            Assert.Equal(2, l.Count);
            Assert.Equal("MeditelProd", l[0].Nom);
            Assert.Equal("https://crmprod365.meditel.int/MeditelProd", l[0].Url);
        }

        [Fact] public void Erreur_401_indique_les_methodes_acceptees_par_le_serveur()
        {
            var m = Diagnostic.Corps(401, "Unauthorized", "<title>401</title>", new[] { "Negotiate", "NTLM" });
            Assert.Contains("Méthodes acceptées par le serveur : Negotiate, NTLM", m);
            var k = Diagnostic.Corps(401, "Unauthorized", "", new[] { "Negotiate" });
            Assert.Contains("Kerberos", k);
        }

        sealed class Clair : IProtecteur { public string Proteger(string c) => c; public string Deproteger(string p) => p; }
    }
}
