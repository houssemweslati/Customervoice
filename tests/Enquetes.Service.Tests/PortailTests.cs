using System.Text.Json.Nodes;
using Enquetes.Domain.Invitations;
using Enquetes.Service.Crm;
using Enquetes.Service.Portail;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Enquetes.Service.Tests;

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
        return new Ctx { S = s, F = f, P = new PortailService(s, f, () => T0, NullLogger<PortailService>.Instance), Jeton = jeton };
    }

    static string Corps(string data, string site = "") => new JsonObject { ["data"] = JsonNode.Parse(data), ["site"] = site }.ToJsonString();

    [Fact] public async Task Ouverture_valide_enregistre_le_clic_et_applique_les_variables()
    {
        var c = Nouveau();
        var a = await c.P.Ouvrir(c.Jeton, null, new[] { "ar-TN" }, default);
        Assert.Equal(EtatLien.Valide, a.Etat);
        Assert.Equal("ar", a.Langue);
        Assert.Equal((I, true), c.S.Vues.Single());
        var d = JsonNode.Parse(a.Definition)!;
        Assert.Equal("<p>Merci &lt;b&gt;Amira&lt;/b&gt;</p>", d["completedHtml"]!["default"]!.GetValue<string>());
        Assert.Equal("Bonjour <b>Amira</b>", d["pages"]![0]!["elements"]![0]!["title"]!.GetValue<string>());
        Assert.Equal("{nps} > 1", d["pages"]![0]!["elements"]![0]!["visibleIf"]!.GetValue<string>());
    }

    [Fact] public async Task Liens_expire_repondu_inconnu()
    {
        var exp = Nouveau(expiration: T0.AddMinutes(-1));
        Assert.Equal(EtatLien.Expire, (await exp.P.Ouvrir(exp.Jeton, null, Array.Empty<string>(), default)).Etat);
        var rep = Nouveau(statut: 4);
        Assert.Equal(EtatLien.DejaRepondu, (await rep.P.Ouvrir(rep.Jeton, null, Array.Empty<string>(), default)).Etat);
        var ign = Nouveau(statut: 6);
        Assert.Equal(EtatLien.Introuvable, (await ign.P.Ouvrir(ign.Jeton, null, Array.Empty<string>(), default)).Etat);
        Assert.Equal(EtatLien.Introuvable, (await ign.P.Ouvrir("../../etc/passwd", null, Array.Empty<string>(), default)).Etat);
        Assert.Empty(exp.S.Vues);
    }

    [Fact] public async Task Reponse_avec_fichier_joint_en_note()
    {
        var c = Nouveau();
        var r = await c.P.Repondre(c.Jeton, Corps("{\"sat\":2,\"photo\":[{\"name\":\"fuite.png\",\"type\":\"image/png\",\"content\":\"" + Png + "\"}]}"), default);
        Assert.Equal(ResultatEnvoi.Enregistree, r.Resultat);
        var (id, rep) = c.S.Reponses.Single();
        Assert.Equal(I, rep.InvitationId);
        Assert.Equal(C, rep.ContactId);
        Assert.DoesNotContain("base64", rep.Donnees);
        Assert.Contains("fuite.png", rep.Donnees);
        Assert.Equal("image/png", c.S.Fichiers.Single().f.Mime);
        Assert.Equal(id, c.S.Fichiers.Single().reponse);
    }

    [Fact] public async Task Fichiers_refuses_type_signature_taille()
    {
        var c = Nouveau();
        var exe = "data:application/x-msdownload;base64," + Convert.ToBase64String(new byte[] { 0x4D, 0x5A });
        Assert.Equal(ResultatEnvoi.Invalide, (await c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.exe\",\"content\":\"" + exe + "\"}]}"), default)).Resultat);
        var fauxPng = "data:image/png;base64," + Convert.ToBase64String(new byte[] { 0x4D, 0x5A, 0, 0, 0, 0, 0, 0, 0 });
        Assert.Equal(ResultatEnvoi.Invalide, (await c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.png\",\"content\":\"" + fauxPng + "\"}]}"), default)).Resultat);
        var gros = new byte[PortailService.TailleMaxFichier + 1]; gros[0] = 0x25; gros[1] = 0x50; gros[2] = 0x44; gros[3] = 0x46;
        var r = await c.P.Repondre(c.Jeton, Corps("{\"f\":[{\"name\":\"a.pdf\",\"content\":\"data:application/pdf;base64," + Convert.ToBase64String(gros) + "\"}]}"), default);
        Assert.Equal(ResultatEnvoi.Invalide, r.Resultat);
        Assert.Contains("5 Mo", r.Message);
        Assert.Empty(c.S.Reponses);
    }

    [Fact] public async Task Robot_et_doublon_ignores()
    {
        var c = Nouveau();
        Assert.Equal(ResultatEnvoi.Robot, (await c.P.Repondre(c.Jeton, Corps("{\"sat\":5}", site: "http://spam"), default)).Resultat);
        Assert.Empty(c.S.Reponses);
        await c.P.Repondre(c.Jeton, Corps("{\"sat\":5}"), default);
        c.S.ParHash[TokenService.Hash(c.Jeton)] = c.S.ParHash[TokenService.Hash(c.Jeton)] with { Statut = 4 };
        Assert.Equal(ResultatEnvoi.DejaRepondu, (await c.P.Repondre(c.Jeton, Corps("{\"sat\":1}"), default)).Resultat);
        Assert.Single(c.S.Reponses);
    }

    [Fact] public async Task Panne_crm_mise_en_file_puis_rejeu_sans_doublon()
    {
        var c = Nouveau();
        c.S.Panne = true;
        Assert.Equal(ResultatEnvoi.MiseEnFile, (await c.P.Repondre(c.Jeton, Corps("{\"sat\":1,\"photo\":[{\"name\":\"p.png\",\"content\":\"" + Png + "\"}]}"), default)).Resultat);
        Assert.Equal(1, c.F.Nombre);
        Assert.Equal(1, await c.P.Rejouer(default)); // toujours en panne : rien ne bouge
        c.S.Panne = false;
        Assert.Equal(0, await c.P.Rejouer(default));
        Assert.Single(c.S.Reponses);
        Assert.Single(c.S.Fichiers);
        Assert.Equal(0, await c.P.Rejouer(default));
        Assert.Single(c.S.Reponses);
    }

    [Fact] public async Task Rejeu_ne_cree_pas_de_doublon_si_la_reponse_existe_deja()
    {
        var c = Nouveau();
        c.S.Panne = true;
        await c.P.Repondre(c.Jeton, Corps("{\"sat\":1}"), default);
        c.S.Panne = false;
        await c.S.CreerReponse(new ReponseACreer(I, V, C, 1, "{}", "x"), default);
        await c.P.Rejouer(default);
        Assert.Single(c.S.Reponses);
        Assert.Equal(0, c.F.Nombre);
    }

    [Fact] public async Task Pixel_ne_leve_jamais_et_marque_l_ouverture()
    {
        var c = Nouveau();
        await c.P.Pixel(c.Jeton, default);
        Assert.Equal((I, false), c.S.Vues.Single());
        c.S.Panne = true;
        await c.P.Pixel(c.Jeton, default);
    }

    [Fact] public async Task Desinscription()
    {
        var c = Nouveau();
        Assert.True(await c.P.LienDesinscriptionValide(c.Jeton, default));
        Assert.True(await c.P.Desinscrire(c.Jeton, default));
        Assert.Equal(C, c.S.Desinscrits.Single());
        Assert.False(await c.P.Desinscrire("jeton-inconnu-jeton-inconnu-123", default));
    }

    [Fact] public async Task Lien_permanent_reponse_anonyme()
    {
        var c = Nouveau();
        var a = await c.P.OuvrirPermanent("SAT", "en", Array.Empty<string>(), default);
        Assert.Equal(EtatLien.Valide, a.Etat);
        Assert.Equal("en", a.Langue);
        Assert.Equal(ResultatEnvoi.Enregistree, (await c.P.RepondrePermanent("SAT", Corps("{\"sat\":4}"), default)).Resultat);
        var r = c.S.Reponses.Single().r;
        Assert.Null(r.ContactId);
        Assert.Null(r.InvitationId);
        Assert.Equal(V, r.VersionId);
        Assert.Equal(EtatLien.Introuvable, (await c.P.OuvrirPermanent("<script>", null, Array.Empty<string>(), default)).Etat);
    }

    [Fact] public void Choix_de_la_langue()
    {
        Assert.Equal("ar", PortailService.Choisir(new[] { "fr", "ar" }, null, "ar", new[] { "en" }));
        Assert.Equal("fr", PortailService.Choisir(new[] { "fr" }, "ar", null, new[] { "ar-TN" }));
        Assert.Equal("en", PortailService.Choisir(new[] { "fr", "en" }, "en", "fr", Array.Empty<string>()));
    }

    [Fact] public void Page_html_sans_injection()
    {
        var a = new EnqueteAAfficher(EtatLien.Valide, "{\"title\":\"</script><script>alert(1)</script>\"}", "fr", new[] { "fr" }, "<img onerror=x>", "javascript:alert(1)", "red;}");
        var html = Pages.Enquete(a);
        Assert.DoesNotContain("</script><script>alert", html);
        Assert.DoesNotContain("<img onerror", html);
        Assert.DoesNotContain("javascript:alert", html);
        Assert.Contains("#0f6cbd", html);
    }
}
