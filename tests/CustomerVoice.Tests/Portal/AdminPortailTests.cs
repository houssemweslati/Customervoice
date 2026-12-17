using System.Data.Common;
using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

/// <summary>Supervision du portail réservée aux administrateurs : identifiants CRM, sessions, anti-essais répétés, journal.</summary>
public class AdminPortailTests
{
    static DbConnectionStringBuilder L(string s) => new DbConnectionStringBuilder { ConnectionString = s };

    [Fact] public void Chaine_utilisateur_reprend_le_crm_et_la_forme_du_portail_en_ad_windows()
    {
        var portail = "AuthType=AD;Url=http://srv-crm:5555/ORG;Domain=CONTOSO;Username=svc-enquetes;Password=x;RequireNewInstance=true";
        var b = L(AdminAcces.ChaineUtilisateur(portail, "CONTOSO\\jdupont", "p;w=d")!);
        Assert.Equal("AD", b["AuthType"]); Assert.Equal("http://srv-crm:5555/ORG", b["Url"]);
        Assert.Equal("CONTOSO", b["Domain"]); Assert.Equal("jdupont", b["Username"]); Assert.Equal("p;w=d", b["Password"]);
        Assert.Equal("True", b["RequireNewInstance"]);
        var sansDomaine = L(AdminAcces.ChaineUtilisateur(portail, "jdupont", "x")!);
        Assert.Equal("CONTOSO", sansDomaine["Domain"]); Assert.Equal("jdupont", sansDomaine["Username"]);
    }

    [Fact] public void Chaine_utilisateur_forme_adfs_et_upn()
    {
        var adfs = "AuthType=AD;Url=https://crm.contoso.local;Domain=CONTOSO;Username=CONTOSO\\svc;Password=x";
        Assert.Equal("CONTOSO\\jdupont", L(AdminAcces.ChaineUtilisateur(adfs, "jdupont", "x")!)["Username"]);
        var upn = L(AdminAcces.ChaineUtilisateur(adfs, "jdupont@contoso.local", "x")!);
        Assert.Equal("jdupont@contoso.local", upn["Username"]); Assert.False(upn.ContainsKey("Domain"));
    }

    [Fact] public void Chaine_utilisateur_online_et_types_sans_utilisateur()
    {
        var oauth = L(AdminAcces.ChaineUtilisateur("AuthType=OAuth;Url=https://org.crm4.dynamics.com;Username=svc@x.com;Password=x;AppId=a;RedirectUri=r;LoginPrompt=Never", "admin@x.com", "y")!);
        Assert.Equal("admin@x.com", oauth["Username"]); Assert.Equal("y", oauth["Password"]); Assert.Equal("a", oauth["AppId"]);
        Assert.Null(AdminAcces.ChaineUtilisateur("AuthType=ClientSecret;Url=https://o.crm4.dynamics.com;ClientId=c;ClientSecret=s", "a@x.com", "y"));
        Assert.Null(AdminAcces.ChaineUtilisateur("AuthType=AD;Url=https://crm/Org", "", "y"));
        Assert.Null(AdminAcces.ChaineUtilisateur("AuthType=AD;Url=https://crm/Org", "a", ""));
    }

    [Fact] public void Session_creee_valide_glissante_puis_expiree()
    {
        var t = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);
        var s = new SessionsAdmin(() => t);
        var ouverte = s.Ouvrir(Guid.NewGuid(), "Jean Dupont");
        Assert.True(ouverte.Cle.Length >= 40); Assert.True(ouverte.Csrf.Length >= 40); Assert.NotEqual(ouverte.Cle, ouverte.Csrf);
        t = t.AddMinutes(20); Assert.NotNull(s.Valider(ouverte.Cle));
        t = t.AddMinutes(25); Assert.NotNull(s.Valider(ouverte.Cle));   // glissante : 25 min après la dernière activité
        t = t.AddMinutes(31); Assert.Null(s.Valider(ouverte.Cle));
        Assert.Null(s.Valider("inconnue")); Assert.Null(s.Valider(null));
    }

    [Fact] public void Session_fermee_et_jeton_anti_falsification()
    {
        var s = new SessionsAdmin(() => DateTime.UtcNow);
        var o = s.Ouvrir(Guid.NewGuid(), "A");
        Assert.True(s.CsrfValide(o.Cle, o.Csrf));
        Assert.False(s.CsrfValide(o.Cle, "faux"));
        Assert.False(s.CsrfValide(o.Cle, null));
        s.Fermer(o.Cle);
        Assert.Null(s.Valider(o.Cle));
        Assert.False(s.CsrfValide(o.Cle, o.Csrf));
    }

    [Fact] public void Cinq_echecs_en_15_minutes_bloquent_l_adresse_et_le_compte()
    {
        var t = new DateTime(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);
        var l = new LimiteConnexions(() => t);
        for (var i = 0; i < 5; i++) { Assert.False(l.Bloque("10.0.0.1", "jdupont")); l.Echec("10.0.0.1", "jdupont"); }
        Assert.True(l.Bloque("10.0.0.1", "autre"));        // même adresse
        Assert.True(l.Bloque("10.0.0.9", "JDUPONT"));      // même compte, casse ignorée
        Assert.False(l.Bloque("10.0.0.9", "autre"));
        t = t.AddMinutes(16);
        Assert.False(l.Bloque("10.0.0.1", "jdupont"));
    }

    [Fact] public void Reussite_efface_les_echecs_du_compte_et_de_l_adresse()
    {
        var l = new LimiteConnexions(() => DateTime.UtcNow);
        for (var i = 0; i < 4; i++) l.Echec("10.0.0.1", "jdupont");
        l.Reussite("10.0.0.1", "jdupont");
        l.Echec("10.0.0.1", "jdupont");
        Assert.False(l.Bloque("10.0.0.1", "jdupont"));
    }

    [Fact] public void Journal_lu_par_jour_et_par_niveau()
    {
        var d = Path.Combine(Path.GetTempPath(), "journal-" + Guid.NewGuid().ToString("N"));
        var t = new DateTime(2026, 12, 15, 9, 0, 0);
        var j = new JournalPortail(d, () => t);
        j.Ecrire("INFO", "a"); j.Ecrire("ERREUR", "b");
        t = t.AddDays(1);
        j.Ecrire("ATTENTION", "c"); j.Ecrire("ERREUR", "d");
        Assert.Equal("20261216|20261215", string.Join("|", j.Jours().Select(x => x.ToString("yyyyMMdd"))));
        Assert.Equal(2, j.Lire(new DateTime(2026, 12, 15), null, 100).Count);
        Assert.Equal("d", j.Lire(new DateTime(2026, 12, 16), "ERREUR", 100).Single().Split(' ').Last());
    }

    [Fact] public void Page_de_supervision_echappe_le_journal_et_les_noms()
    {
        var m = new TableauAdmin
        {
            Utilisateur = "<b>Jean</b>", Version = "portail 2.0.0", CrmConnecte = true, Organisation = "Contoso",
            Journal = new[] { "10:00:00 ERREUR <script>alert(1)</script>" }, Jours = new[] { new DateTime(2026, 12, 16) },
            Csrf = "jeton-csrf", Campagnes = new[] { new CampagneActive("Satisfaction <x>", 10, 4, 1) },
        };
        var html = PagesAdmin.Tableau(m);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("&lt;b&gt;Jean&lt;/b&gt;", html);
        Assert.Contains("Satisfaction &lt;x&gt;", html);
        Assert.Contains("name=\"csrf\" value=\"jeton-csrf\"", html);
        Assert.Contains("method=\"post\"", html);
    }

    [Fact] public void Page_de_connexion_sans_identifiant_prerempli_et_message_echappe()
    {
        var html = PagesAdmin.Connexion("<i>refusé</i>", httpsRequis: false);
        Assert.Contains("&lt;i&gt;", html); Assert.DoesNotContain("<i>", html);
        Assert.Contains("type=\"password\"", html);
        Assert.Contains("autocomplete=\"current-password\"", html);
        Assert.Contains("HTTPS", PagesAdmin.Connexion(null, httpsRequis: true));
    }
}

public class AdminChaineAdfsTests
{
    [Fact]
    public void Ifd_garde_le_type_le_domaine_et_le_royaume()
    {
        var c = CustomerVoice.Portal.Logique.AdminAcces.ChaineUtilisateur(
            "AuthType=IFD;Url=https://crmhw.contoso.local/;Domain=CONTOSO;Username=svc;Password=x;HomeRealmUri=https://adfs.contoso.local/adfs/services/trust",
            "jdupont", "pw");
        Assert.NotNull(c);
        Assert.Contains("AuthType=IFD", c);
        Assert.Contains("Url=https://crmhw.contoso.local/", c);
        Assert.Contains("Domain=CONTOSO", c);
        Assert.Contains("Username=jdupont", c);
        Assert.Contains("HomeRealmUri=https://adfs.contoso.local/adfs/services/trust", c);
        Assert.DoesNotContain("Password=x", c);
    }

    [Fact]
    public void Claims_est_accepte()
    {
        var c = CustomerVoice.Portal.Logique.AdminAcces.ChaineUtilisateur(
            "AuthType=Claims;Url=https://srv-devhw.contoso.local/CRMHW;Domain=CONTOSO;Username=svc;Password=x", "CONTOSO\\jdupont", "pw");
        Assert.NotNull(c);
        Assert.Contains("AuthType=Claims", c);
        Assert.Contains("Domain=CONTOSO", c);
        Assert.Contains("Username=jdupont", c);
    }
}
