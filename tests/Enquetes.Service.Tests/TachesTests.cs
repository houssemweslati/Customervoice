using Enquetes.Service.Crm;
using Enquetes.Service.Taches;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Enquetes.Service.Tests;

public class TachesTests
{
    static readonly DateTime T0 = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc); // 10 h UTC

    static CampagneInfo Camp(int statut = 2, DateTime? envoi = null, string canaux = "email,telephone", int r1 = 3, int r2 = 7) =>
        new(Guid.NewGuid(), "Déc", Guid.NewGuid(), statut, envoi ?? T0.AddMinutes(-5), canaux, 9, 19, r1, r2, "<fetch><entity name=\"contact\"/></fetch>", 0);

    static InvitationInfo Inv(int statut, int nb = 0, double ageJours = 4, DateTime? exp = null, int canal = 1) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), statut, canal, exp ?? T0.AddDays(20), null, null, null, null, T0.AddDays(-ageJours), nb, null, null);

    [Fact] public void Plage_horaire_et_canal()
    {
        Assert.True(RegleCampagne.DansPlage(new DateTime(2026, 12, 7, 9, 0, 0), 9, 19));
        Assert.False(RegleCampagne.DansPlage(new DateTime(2026, 12, 7, 19, 0, 0), 9, 19));
        Assert.Equal(1, RegleCampagne.Canal(new ContactCible(Guid.NewGuid(), "a@b.tn", null), "email,telephone"));
        Assert.Equal(2, RegleCampagne.Canal(new ContactCible(Guid.NewGuid(), null, "+216"), "email,telephone"));
        Assert.Null(RegleCampagne.Canal(new ContactCible(Guid.NewGuid(), null, "+216"), "email"));
    }

    [Fact] public void Relances_a_j3_puis_j7_sur_invitations_ouvertes_seulement()
    {
        var c = Camp();
        Assert.True(RegleCampagne.RelanceDue(Inv(2, 0, 3.1), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(2, 0, 2.9), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(2, 1, 5), c, T0));
        Assert.True(RegleCampagne.RelanceDue(Inv(3, 1, 7.5), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(3, 2, 30), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(4, 0, 5), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(2, 0, 5, exp: T0.AddMinutes(-1)), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(1, 0, 5, canal: 2), c, T0));
        Assert.False(RegleCampagne.RelanceDue(Inv(2, 0, 5), Camp(r1: 0, r2: 0), T0));
    }

    [Fact] public void Terminee_et_compteurs()
    {
        Assert.True(RegleCampagne.Terminee(new[] { Inv(4), Inv(9), Inv(2, exp: T0.AddDays(-1)) }, true, T0));
        Assert.False(RegleCampagne.Terminee(new[] { Inv(4), Inv(2) }, true, T0));
        Assert.False(RegleCampagne.Terminee(new[] { Inv(4) }, false, T0));
        var k = RegleCampagne.Compteurs(10, 1, new[] { Inv(4), Inv(6), Inv(9), Inv(3), Inv(1, canal: 2) }, 2, 1);
        Assert.Equal(2, k["inet_nbexclus"]);
        Assert.Equal(4, k["inet_nbenvoyes"]);
        Assert.Equal(1, k["inet_nbtermines"]);
        Assert.Equal(3, k["inet_nbcommences"]);
        Assert.Equal(1, k["inet_nbrebonds"]);
    }

    static CampagneRunner Runner(MemoryStore s, DateTime now, int lot = 200) =>
        new(s, () => now, TimeZoneInfo.Utc, NullLogger<CampagneRunner>.Instance, lot);

    [Fact] public async Task Campagne_lancee_envoyee_par_lots_dans_la_plage_sans_doublon()
    {
        var s = new MemoryStore();
        var c = Camp();
        s.Campagnes.Add(c);
        for (var i = 0; i < 5; i++) s.CiblesListe.Add(new ContactCible(Guid.NewGuid(), "c" + i + "@x.tn", null));
        s.CiblesListe.Add(new ContactCible(Guid.NewGuid(), null, null)); // sans e-mail : appel (canal téléphone demandé)
        await Runner(s, T0, lot: 4).Executer(default);
        Assert.Equal(3, s.Campagnes[0].Statut);
        Assert.Equal(4, s.Invitations.Count);
        await Runner(s, T0, lot: 4).Executer(default);
        Assert.Equal(6, s.Invitations.Count);
        Assert.Equal(6, s.Invitations.Select(i => i.ContactId).Distinct().Count());
        Assert.Equal(1, s.Invitations.Count(i => i.Canal == 2));
        Assert.Equal(6, s.MajCampagnes[c.Id]["inet_nbcibles"]);
    }

    [Fact] public async Task Hors_plage_rien_n_est_envoye()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(envoi: T0.Date.AddHours(20)) with { EnvoiLe = T0.Date.AddHours(-1) });
        s.CiblesListe.Add(new ContactCible(Guid.NewGuid(), "a@x.tn", null));
        await Runner(s, T0.Date.AddHours(21)).Executer(default);
        Assert.Empty(s.Invitations);
        Assert.Equal(3, s.Campagnes[0].Statut);
    }

    [Fact] public async Task Campagne_future_pas_lancee_et_terminee_quand_tout_est_fini()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(envoi: T0.AddHours(2)));
        await Runner(s, T0).Executer(default);
        Assert.Equal(2, s.Campagnes[0].Statut);

        var s2 = new MemoryStore();
        var c = Camp(statut: 3);
        s2.Campagnes.Add(c);
        var contact = Guid.NewGuid();
        s2.CiblesListe.Add(new ContactCible(contact, "a@x.tn", null));
        s2.Invitations.Add(Inv(4) with { ContactId = contact, CampagneId = c.Id });
        await Runner(s2, T0).Executer(default);
        Assert.Equal(4, s2.Campagnes[0].Statut);
    }

    [Fact] public async Task Escalade_une_seule_fois_apres_echeance_plus_delai()
    {
        var s = new MemoryStore();
        var rep = Guid.NewGuid(); var chef = Guid.NewGuid();
        s.Regles[rep] = new EscaladeRegle(2, chef);
        var r = new RetourInfo(Guid.NewGuid(), "Retour", 1, T0.AddHours(-3), false, rep);
        var jeune = new RetourInfo(Guid.NewGuid(), "Jeune", 2, T0.AddHours(-1), false, rep);
        var sansRegle = new RetourInfo(Guid.NewGuid(), "Sans", 1, T0.AddHours(-30), false, Guid.NewGuid());
        s.Retours.AddRange(new[] { r, jeune, sansRegle });
        var run = new EscaladeRunner(s, () => T0, NullLogger<EscaladeRunner>.Instance);
        Assert.Equal(1, await run.Executer(default));
        Assert.Equal((r.Id, (Guid?)chef), s.Escalades.Single());
        Assert.Equal((chef, r.Id), s.Notifications.Single());
        Assert.Equal(0, await run.Executer(default));
    }

    [Fact] public async Task Anonymisation_selon_la_configuration()
    {
        var s = new MemoryStore();
        s.AAnonymiser.AddRange(new[] { Guid.NewGuid(), Guid.NewGuid() });
        var run = new AnonymisationRunner(s, () => T0);
        Assert.Equal(0, await run.Executer(s.Config with { AnonymisationAuto = false }, default));
        Assert.Equal(2, await run.Executer(s.Config, default));
        Assert.Equal(2, s.Anonymisees.Count);
    }

    [Fact] public async Task Rebonds()
    {
        var s = new MemoryStore();
        var id = Guid.NewGuid();
        s.Echoues.Add(id);
        await new SuiviInvitations(s, () => T0).Executer(default);
        Assert.Equal((id, 9), s.Statuts.Single());
    }

    [Fact] public void Requete_de_cible_completee_et_paginee()
    {
        var x = CrmStore.PreparerFetch("<fetch version=\"1.0\"><entity name=\"contact\"><attribute name=\"fullname\"/><all-attributes/><filter><condition attribute=\"address1_city\" operator=\"eq\" value=\"Tunis\"/></filter></entity></fetch>", 3);
        Assert.Contains("page=\"3\"", x);
        Assert.Contains("count=\"5000\"", x);
        Assert.Contains("<attribute name=\"emailaddress1\" />".Replace(" />", "/>"), x.Replace(" />", "/>"));
        Assert.DoesNotContain("all-attributes", x);
        Assert.Contains("address1_city", x);
        Assert.Throws<InvalidOperationException>(() => CrmStore.PreparerFetch("<fetch><entity name=\"account\"/></fetch>", 1));
    }
}
