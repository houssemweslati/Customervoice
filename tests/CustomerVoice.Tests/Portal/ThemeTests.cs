using CustomerVoice.Crm;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

/// <summary>Logo stocké dans le CRM (note « inet_logo ») et thème de l'organisation, lus par le portail.</summary>
public class ThemeTests
{
    static readonly DateTime T0 = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
    static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 };
    static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16 };

    sealed class Ctx { public MemoryStore S = new(); public Guid E = Guid.NewGuid(), V = Guid.NewGuid(); public PortailService P = null!; public string Jeton = ""; }

    static Ctx Nouveau(string couleurEnquete = null, string logoUrl = null, string couleurOrg = null)
    {
        var c = new Ctx();
        c.S.Config = new ConfigurationInfo(Guid.NewGuid(), "https://enq.exemple.tn", 9, 19, 24, true, couleurOrg);
        c.S.Enquetes[c.E] = new EnqueteInfo(c.E, "Satisfaction", "fr", 2, c.V, "SAT" + c.E.ToString("N").Substring(0, 6), logoUrl, couleurEnquete);
        c.S.Versions[c.V] = new VersionInfo(c.V, c.E, "{\"pages\":[]}");
        c.Jeton = TokenService.NewToken();
        c.S.ParHash[TokenService.Hash(c.Jeton)] = new InvitationInfo(Guid.NewGuid(), c.E, c.V, null, 2, 1, T0.AddDays(5), "{}", null, null, null, T0, 0, null, null);
        c.P = new PortailService(c.S, new FileAttente(Path.Combine(Path.GetTempPath(), "enq-theme-" + Guid.NewGuid().ToString("N"))), () => T0);
        return c;
    }

    [Fact] public void Logo_de_l_enquete_lu_dans_la_note_du_CRM()
    {
        var c = Nouveau();
        c.S.Logos[c.E] = new LogoInfo(Png, T0);
        var l = c.P.Logo(c.E.ToString("N"));
        Assert.NotNull(l);
        Assert.Equal("image/png", l!.Mime);
        Assert.Equal(Png.Length, l.Contenu.Length);
    }

    [Fact] public void Sans_logo_d_enquete_le_logo_de_l_organisation_est_servi()
    {
        var c = Nouveau();
        c.S.Logos[c.S.Config.Id!.Value] = new LogoInfo(Jpeg, T0);
        Assert.Equal("image/jpeg", c.P.Logo(c.E.ToString("N"))!.Mime);
        Assert.Equal("image/jpeg", c.P.Logo("organisation")!.Mime);
    }

    [Fact] public void Contenu_qui_n_est_pas_une_image_PNG_JPEG_GIF_refuse()
    {
        var c = Nouveau();
        c.S.Logos[c.E] = new LogoInfo(System.Text.Encoding.UTF8.GetBytes("<svg onload=alert(1)>"), T0);
        Assert.Null(c.P.Logo(c.E.ToString("N")));
        Assert.Null(c.P.Logo("pas-un-guid"));
        Assert.Null(c.P.Logo(Guid.NewGuid().ToString("N")));
    }

    [Fact] public void Logo_trop_lourd_refuse()
    {
        var c = Nouveau();
        var gros = new byte[PortailService.TailleMaxLogo + 1]; Array.Copy(Png, gros, Png.Length);
        c.S.Logos[c.E] = new LogoInfo(gros, T0);
        Assert.Null(c.P.Logo(c.E.ToString("N")));
    }

    [Fact] public void Logo_garde_en_cache_quelques_minutes()
    {
        var c = Nouveau();
        c.S.Logos[c.E] = new LogoInfo(Png, T0);
        c.P.Logo(c.E.ToString("N")); c.P.Logo(c.E.ToString("N"));
        Assert.Equal(1, c.S.LecturesLogo.Count(x => x == c.E));
    }

    [Fact] public void Ouverture_adresse_du_logo_CRM_et_couleur_de_l_organisation()
    {
        var c = Nouveau(couleurOrg: "#146c2e");
        c.S.Logos[c.S.Config.Id!.Value] = new LogoInfo(Png, T0);
        var a = c.P.Ouvrir(c.Jeton, null, Array.Empty<string>());
        Assert.StartsWith("/survey/logo/" + c.E.ToString("N") + "?v=", a.Logo);
        Assert.Equal("#146c2e", a.Couleur);
    }

    [Fact] public void Couleur_de_l_enquete_prioritaire_sur_celle_de_l_organisation()
    {
        var c = Nouveau(couleurEnquete: "#6750a4", couleurOrg: "#146c2e");
        Assert.Equal("#6750a4", c.P.Ouvrir(c.Jeton, null, Array.Empty<string>()).Couleur);
        Assert.Equal("#6750a4", c.P.OuvrirPermanent(c.S.Enquetes[c.E].Code, null, Array.Empty<string>()).Couleur);
    }

    [Fact] public void Ancienne_adresse_https_gardee_tant_qu_aucune_note()
    {
        var c = Nouveau(logoUrl: "https://cdn.exemple.tn/logo.png");
        Assert.Equal("https://cdn.exemple.tn/logo.png", c.P.Ouvrir(c.Jeton, null, Array.Empty<string>()).Logo);
        var d = Nouveau();
        Assert.Null(d.P.Ouvrir(d.Jeton, null, Array.Empty<string>()).Logo);
    }

    [Fact] public void Theme_de_l_organisation_pour_les_pages_sans_enquete()
    {
        var c = Nouveau(couleurOrg: "#8c4a00");
        c.S.Logos[c.S.Config.Id!.Value] = new LogoInfo(Png, T0);
        var t = c.P.ThemeOrganisation();
        Assert.Equal("#8c4a00", t.Couleur);
        Assert.StartsWith("/survey/logo/organisation?v=", t.Logo);
        var html = Pages.Accueil("fr", t);
        Assert.Contains("--c:#8c4a00", html);
        Assert.Contains("<img src=\"/survey/logo/organisation?v=", html);
    }

    [Fact] public void Page_accepte_le_logo_du_portail_et_refuse_les_autres_schemas()
    {
        var a = new EnqueteAAfficher { Definition = "{\"pages\":[]}", Langue = "fr", Langues = new[] { "fr" }, Titre = "T", Logo = "/survey/logo/abc?v=1" };
        Assert.Contains("<img src=\"/survey/logo/abc?v=1\"", Pages.Enquete(a));
        a.Logo = "javascript:alert(1)";
        Assert.DoesNotContain("<img", Pages.Enquete(a));
        a.Logo = "//pirate.exemple/x.png";
        Assert.DoesNotContain("<img", Pages.Enquete(a));
    }

    [Fact] public void Email_marqueur_logo_remplace_par_l_image_du_portail()
    {
        var id = Guid.NewGuid();
        var corps = EmailLink.Insert("{{logo}}<p>Bonjour {{lien}}</p>", "https://enq.exemple.tn/survey/abc", id);
        Assert.StartsWith("<img src=\"https://enq.exemple.tn/survey/logo/" + id.ToString("N") + "\"", corps);
        Assert.DoesNotContain("{{logo}}", corps);
        Assert.DoesNotContain("{{logo}}", EmailLink.Insert("{{logo}}x {{lien}}", "pas-un-lien", id));
    }

    [Fact] public void Image_e_mail_sans_logo_est_un_pixel_transparent()
    {
        var c = Nouveau();
        Assert.Null(c.P.Logo(c.E.ToString("N")));
        Assert.Equal("image/gif", Pages.TypeImage(Pages.Pixel));
    }
}
