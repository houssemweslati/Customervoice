using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

/// <summary>Portail dans un formulaire CRM : seules les adresses de CRM déclarées peuvent l'afficher dans un cadre.</summary>
public class SecuriteCadreTests
{
    [Fact] public void Origines_valides_normalisees_le_reste_ignore()
    {
        Assert.Equal("https://crm.contoso.local http://srv-crm:5555",
            Securite.OriginesCadre(" https://crm.contoso.local/ ; http://srv-crm:5555/ORG , javascript:alert(1) *  https:// ftp://x.local 'self' https://crm.contoso.local"));
        Assert.Equal("", Securite.OriginesCadre(null));
        Assert.Equal("", Securite.OriginesCadre("   "));
    }

    [Fact] public void Sans_crm_declare_aucun_cadre()
    {
        Assert.Contains("frame-ancestors 'none'", Securite.Csp(""));
        Assert.Equal("DENY", Securite.XFrame(""));
    }

    [Fact] public void Avec_crm_declare_cadre_autorise_pour_lui_seul()
    {
        var csp = Securite.Csp("https://crm.contoso.local http://srv-crm:5555");
        Assert.Contains("frame-ancestors 'self' https://crm.contoso.local http://srv-crm:5555;", csp);
        Assert.Contains("script-src 'self';", csp);
        Assert.Contains("base-uri 'none'", csp);
        Assert.Null(Securite.XFrame("https://crm.contoso.local"));
    }

    [Fact] public void Styles_compacts_sur_grand_ecran_et_dans_un_cadre()
    {
        var html = Pages.Accueil("fr");
        Assert.Contains("@media (pointer:fine) and (min-width:600px)", html);
        Assert.Contains(".integre ", html);
        Assert.Contains("button{font:inherit;font-weight:500;min-height:48px", html);   // téléphone : cibles tactiles de 48 px
    }
}
