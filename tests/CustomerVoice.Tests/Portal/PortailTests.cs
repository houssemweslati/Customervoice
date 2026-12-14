using System.Text.Json.Nodes;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using CustomerVoice.Taches;
using Xunit;

namespace CustomerVoice.Tests.Portal;

public class PortailTests
{
    static readonly DateTime T0 = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    static readonly Guid E = Guid.NewGuid(), V = Guid.NewGuid(), C = Guid.NewGuid(), I = Guid.NewGuid();
    const string Def = "{\"title\":\"S\",\"completedHtml\":{\"default\":\"<p>Merci {contact.prenom}</p>\"},\"pages\":[{\"elements\":[{\"type\":\"rating\",\"name\":\"sat\",\"title\":\"Bonjour {contact.prenom}\",\"visibleIf\":\"{nps} > 1\"}]}]}";
    static readonly string Png = "data:image/png;base64," + Convert.ToBase64String(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2 });

    sealed class Ctx { public MemoryStore S; public FileAttente F; public PortailService P; public string Jeton; }

    static Ctx Nouveau(int statut = 2, DateTime? expiration = null, string variables = "{\"contact.prenom\":\"<b>Amira</b>\"}")
    {
        var s = new MemoryStore();
        var jeton = TokenService.NewToken();
        s.ParHash[TokenService.Hash(jeton)] = new InvitationInfo(I, E, V, C, statut, 1, expiration ?? T0.AddDays(10), variables, null, null, null, T0.AddDays(-1), 0, null, null);
        s.Enquetes[E] = new EnqueteInfo(E, "Satisfaction", "fr,ar,en", 2, V, "SAT", null, "#0f6cbd");
        s.Versions[V] = new VersionInfo(V, E, Def);
        var f = new FileAttente(Path.Combine(Path.GetTempPath(), "enq-test-" + Guid.NewGuid().ToString("N")));
        return new Ctx { S = s, F = f, P = new PortailService(s, f, () => T0), Jeton = jeton };
    }

    static string Corps(string data, string site = "") => new JsonObject { ["data"] = JsonNode.Parse(data), ["site"] = site }.ToJsonString();

    [Fact] public void Ouverture_valide_enregistre_le_clic_et_applique_les_variables()
    {
        var c = Nouveau();
        var a = c.P.Ouvrir(c.Jeton, null, new[] { "ar-TN" });
        Assert.Equal(EtatLien.Valide, a.Etat);
        Assert.Equal("ar", a.Langue);
        Assert.Equal((I, true), c.S.Vues.Single());
        var d = JsonNode.Parse(a.Definition)!;
        Assert.Equal("<p>Merci &lt;b&gt;Amira&lt;/b&gt;</p>", d["completedHtml"]!["default"]!.GetValue<string>());
        Assert.Equal("Bonjour <b>Amira</b>", d["pages"]![0]!["elements"]![0]!["title"]!.GetValue<string>());
        Assert.Equal("{nps} > 1", d["pages"]![0]!["elements"]![0]!["visibleIf"]!.GetValue<string>());
    }

    [Fact] public void Liens_expire_repondu_inconnu()
    {
        var exp = Nouveau(expiration: T0.AddMinutes(-1));
        Assert.Equal(EtatLien.Expire, (exp.P.Ouvrir(exp.Jeton, null, Array.Empty<string>())).Etat);
        var rep = Nouveau(statut: 4);
        Assert.Equal(EtatLien.DejaRepondu, (rep.P.Ouvrir(rep.Jeton, null, Array.Empty<string>())).Etat);
        var ign = Nouveau(statut: 6);
        Assert.Equal(EtatLien.Introuvable, (ign.P.Ouvrir(ign.Jeton, null, Array.Empty<string>())).Etat);
        Assert.Equal(EtatLien.Introuvable, (ign.P.Ouvrir("../../etc/passwd", null, Array.Empty<string>())).Etat);
        Assert.Empty(exp.S.Vues);
    }

    [Fact] public void Reponse_avec_fichier_joint_en_note()
    {
        var c = Nouveau();
        var r = c.P.Repondre(c.Jeton, Corps("{\"sat\":2,\"photo\":[{\"name\":\"fuite.png\",\"type\":\"image/png\",\"content\":\"" + Png + "\"}]}"));
        Assert.Equal(ResultatEnvoi.Enregistree, r.Resultat);
        var (id, rep) = c.S.Reponses.Single();
        Assert.Equal(I, rep.InvitationId);
        Assert.Equal(C, rep.ContactId);
        Assert.DoesNotContain("base64", rep.Donnees);
        Assert.Contains("fuite.png", rep.Donnees);
        Assert.Equal("image/png", c.S.Fichiers.Single().f.Mime);
        Assert.Equal(id, c.S.Fichiers.Single().reponse);
    }

    [Fact] public void Fichiers_refuses_type_signature_taille()
    {
        var c = Nouveau();
        var exe = "data:application/x-msdownload;base64," + Convert.ToBase64String(new byte[] { 0x4D, 0x5A });
        Assert.Equal(ResultatEnvoi.Invalide, (c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.exe\",\"content\":\"" + exe + "\"}]}"))).Resultat);
        var fauxPng = "data:image/png;base64," + Convert.ToBase64String(new byte[] { 0x4D, 0x5A, 0, 0, 0, 0, 0, 0, 0 });
        Assert.Equal(ResultatEnvoi.Invalide, (c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.png\",\"content\":\"" + fauxPng + "\"}]}"))).Resultat);
        var gros = new byte[PortailService.TailleMaxFichier + 1]; gros[0] = 0x25; gros[1] = 0x50; gros[2] = 0x44; gros[3] = 0x46;
        var r = c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.pdf\",\"content\":\"data:application/pdf;base64," + Convert.ToBase64String(gros) + "\"}]}"));
        Assert.Equal(ResultatEnvoi.Invalide, r.Resultat);
        Assert.Contains("5 Mo", r.Message);
        Assert.Empty(c.S.Reponses);
    }

    [Fact] public void Robot_et_doublon_ignores()
    {
        var c = Nouveau();
        Assert.Equal(ResultatEnvoi.Robot, (c.P.Repondre(c.Jeton, Corps("{\"sat\":5}", site: "http://spam"))).Resultat);
        Assert.Empty(c.S.Reponses);
        c.P.Repondre(c.Jeton, Corps("{\"sat\":5}"));
        c.S.ParHash[TokenService.Hash(c.Jeton)] = c.S.ParHash[TokenService.Hash(c.Jeton)].AvecStatut(4);
        Assert.Equal(ResultatEnvoi.DejaRepondu, (c.P.Repondre(c.Jeton, Corps("{\"sat\":1}"))).Resultat);
        Assert.Single(c.S.Reponses);
    }

    [Fact] public void Panne_crm_mise_en_file_puis_rejeu_sans_doublon()
    {
        var c = Nouveau();
        c.S.Panne = true;
        Assert.Equal(ResultatEnvoi.MiseEnFile, (c.P.Repondre(c.Jeton, Corps("{\"sat\":1,\"photo\":[{\"name\":\"p.png\",\"content\":\"" + Png + "\"}]}"))).Resultat);
        Assert.Equal(1, c.F.Nombre);
        Assert.Equal(1, c.P.Rejouer()); // toujours en panne : rien ne bouge
        c.S.Panne = false;
        Assert.Equal(0, c.P.Rejouer());
        Assert.Single(c.S.Reponses);
        Assert.Single(c.S.Fichiers);
        Assert.Equal(0, c.P.Rejouer());
        Assert.Single(c.S.Reponses);
    }

    [Fact] public void Rejeu_ne_cree_pas_de_doublon_si_la_reponse_existe_deja()
    {
        var c = Nouveau();
        c.S.Panne = true;
        c.P.Repondre(c.Jeton, Corps("{\"sat\":1}"));
        c.S.Panne = false;
        c.S.CreerReponse(new ReponseACreer(I, V, C, 1, "{}", "x"));
        c.P.Rejouer();
        Assert.Single(c.S.Reponses);
        Assert.Equal(0, c.F.Nombre);
    }

    [Fact] public void Pixel_ne_leve_jamais_et_marque_l_ouverture()
    {
        var c = Nouveau();
        c.P.Pixel(c.Jeton);
        Assert.Equal((I, false), c.S.Vues.Single());
        c.S.Panne = true;
        c.P.Pixel(c.Jeton);
    }

    [Fact] public void Desinscription()
    {
        var c = Nouveau();
        Assert.True(c.P.LienDesinscriptionValide(c.Jeton));
        Assert.True(c.P.Desinscrire(c.Jeton));
        Assert.Equal(C, c.S.Desinscrits.Single());
        Assert.False(c.P.Desinscrire("jeton-inconnu-jeton-inconnu-123"));
    }

    [Fact] public void Lien_permanent_reponse_anonyme()
    {
        var c = Nouveau();
        var a = c.P.OuvrirPermanent("SAT", "en", Array.Empty<string>());
        Assert.Equal(EtatLien.Valide, a.Etat);
        Assert.Equal("en", a.Langue);
        Assert.Equal(ResultatEnvoi.Enregistree, (c.P.RepondrePermanent("SAT", Corps("{\"sat\":4}"))).Resultat);
        var r = c.S.Reponses.Single().r;
        Assert.Null(r.ContactId);
        Assert.Null(r.InvitationId);
        Assert.Equal(V, r.VersionId);
        Assert.Equal(EtatLien.Introuvable, (c.P.OuvrirPermanent("<script>", null, Array.Empty<string>())).Etat);
    }

    [Fact] public void Choix_de_la_langue()
    {
        Assert.Equal("ar", PortailService.Choisir(new[] { "fr", "ar" }, null, "ar", new[] { "en" }));
        Assert.Equal("fr", PortailService.Choisir(new[] { "fr" }, "ar", null, new[] { "ar-TN" }));
        Assert.Equal("en", PortailService.Choisir(new[] { "fr", "en" }, "en", "fr", Array.Empty<string>()));
    }

    [Fact] public void Page_html_sans_injection()
    {
        var a = new EnqueteAAfficher { Etat = EtatLien.Valide, Definition = "{\"title\":\"</script><script>alert(1)</script>\"}", Langue = "fr", Langues = new[] { "fr" }, Titre = "<img onerror=x>", Logo = "javascript:alert(1)", Couleur = "red;}" };
        var html = Pages.Enquete(a);
        Assert.DoesNotContain("</script><script>alert", html);
        Assert.DoesNotContain("<img onerror", html);
        Assert.DoesNotContain("javascript:alert", html);
        Assert.Contains("--c:#0b57d0", html); // couleur invalide → couleur par défaut du thème
    }

    [Fact] public void Crm_injoignable_des_le_debut_reponse_mise_en_file_puis_rejouee()
    {
        var c = Nouveau();
        var p = new PortailService(new StoreIndisponible(), c.F, () => T0);
        Assert.Equal(ResultatEnvoi.MiseEnFile, p.Repondre(c.Jeton, Corps("{\"sat\":2}")).Resultat);
        Assert.Equal(1, c.F.Nombre);
        Assert.Equal(0, c.P.Rejouer());
        Assert.Equal(I, c.S.Reponses.Single().r.InvitationId);
    }

}
