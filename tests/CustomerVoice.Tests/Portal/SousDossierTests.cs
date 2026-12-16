using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

/// <summary>Portail installé dans un sous-dossier IIS (ex. http://serveur:89/portail) : toutes les adresses partent de sa racine.</summary>
public class SousDossierTests
{
    static T SousPortail<T>(Func<T> f)
    {
        var avant = Pages.Racine;
        Pages.Racine = "/portail";
        try { return f(); } finally { Pages.Racine = avant; }
    }

    [Fact] public void Scripts_styles_et_logo_sous_la_racine_de_l_application()
    {
        var a = new EnqueteAAfficher { Definition = "{\"pages\":[]}", Langue = "fr", Langues = new[] { "fr" }, Titre = "T", Logo = "/survey/logo/abc?v=1" };
        var html = SousPortail(() => Pages.Enquete(a));
        Assert.Contains("src=\"/portail/Content/survey/survey.core.min.js\"", html);
        Assert.Contains("src=\"/portail/Content/survey/portail.js\"", html);
        Assert.Contains("href=\"/portail/Content/survey/survey-core.min.css\"", html);
        Assert.Contains("<img src=\"/portail/survey/logo/abc?v=1\"", html);
        Assert.DoesNotContain("\"/Content/", html);
    }

    [Fact] public void Formulaire_de_desinscription_sous_la_racine()
    {
        var html = SousPortail(() => Pages.Desinscription("fr", "jeton123"));
        Assert.Contains("action=\"/portail/survey/desinscription/jeton123\"", html);
    }

    [Fact] public void A_la_racine_du_site_adresses_inchangees()
    {
        var a = new EnqueteAAfficher { Definition = "{\"pages\":[]}", Langue = "fr", Langues = new[] { "fr" }, Titre = "T", Logo = "https://cdn.exemple.tn/l.png" };
        var html = Pages.Enquete(a);
        Assert.Contains("src=\"/Content/survey/survey.core.min.js\"", html);
        Assert.Contains("<img src=\"https://cdn.exemple.tn/l.png\"", html);
    }

    [Fact] public void Racine_normalisee()
    {
        Assert.Equal("", Pages.NormaliserRacine("/"));
        Assert.Equal("", Pages.NormaliserRacine(null));
        Assert.Equal("/portail", Pages.NormaliserRacine("/portail/"));
        Assert.Equal("/a/b", Pages.NormaliserRacine("a/b"));
    }
}
