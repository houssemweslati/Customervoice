using System;
using System.Net;
using System.Net.Security;
using CustomerVoice.Installer.Logique;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class ConnexionAdTests
    {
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
            var ex = new InvalidOperationException("Connexion impossible",
                new WebException("Could not establish trust relationship for the SSL/TLS secure channel.", WebExceptionStatus.TrustFailure));
            var m = Diagnostic.Message(ex);
            Assert.Contains("Could not establish trust", m);
            Assert.Contains("certificat", m);
            Assert.Contains("domaine", Diagnostic.Message(new Exception("The HTTP request is unauthorized with client authentication scheme 'Negotiate'. 401")));
            Assert.DoesNotContain("S3cret", Diagnostic.Message(new Exception("Unable to Login to Dynamics CRM, Password=S3cret;Url=x")));
        }
    }
}
