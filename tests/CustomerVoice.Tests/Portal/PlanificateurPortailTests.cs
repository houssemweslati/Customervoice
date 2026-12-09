using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using Xunit;

namespace CustomerVoice.Tests.Portal;

public class PlanificateurPortailTests
{
    static readonly DateTime T0 = new(2026, 12, 9, 16, 20, 0, DateTimeKind.Utc); // 17 h 20 à Tunis

    static CampagneInfo Camp(DateTime envoi, string fetch = "<fetch><entity name=\"contact\"/></fetch>") =>
        new(Guid.NewGuid(), "test", Guid.NewGuid(), 2, envoi, "email", 9, 19, 3, 7, fetch);

    [Fact] public void Une_campagne_planifiee_echue_part_au_passage_suivant_du_portail()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(T0.AddMinutes(-2)));
        s.CiblesListe.Add(new ContactCible(Guid.NewGuid(), "client@x.tn", null));
        var erreur = new PlanificateurPortail(s, () => T0, "W. Central Africa Standard Time").Executer();
        Assert.Null(erreur);
        Assert.Equal(3, s.Campagnes[0].Statut);
        Assert.Single(s.Invitations);
    }

    [Fact] public void Une_campagne_sans_cible_remonte_son_erreur_pour_la_supervision()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(T0.AddMinutes(-2), fetch: ""));
        var erreur = new PlanificateurPortail(s, () => T0, "W. Central Africa Standard Time").Executer();
        Assert.Contains("test", erreur);
        Assert.Contains("requête de la cible est vide", erreur);
    }

    [Fact] public void Un_fuseau_inconnu_retombe_sur_utc()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(T0.AddMinutes(-2)));
        s.CiblesListe.Add(new ContactCible(Guid.NewGuid(), "client@x.tn", null));
        Assert.Null(new PlanificateurPortail(s, () => T0, "Fuseau/Inexistant").Executer());
        Assert.Single(s.Invitations);
    }

    [Fact] public void Une_vue_sans_contact_ne_termine_pas_la_campagne_en_silence()
    {
        var s = new MemoryStore();
        s.Campagnes.Add(Camp(T0.AddMinutes(-2)));
        var erreur = new PlanificateurPortail(s, () => T0, "W. Central Africa Standard Time").Executer();
        Assert.Contains("aucun contact actif", erreur);
        Assert.NotEqual(4, s.Campagnes[0].Statut);
    }

    [Fact] public void Une_vue_sans_contact_dit_quel_compte_execute_la_requete_et_ce_qu_il_voit()
    {
        var s = new MemoryStore { Diagnostic = "compte MEDITEL\\portail : 0 contact actif visible" };
        s.Campagnes.Add(Camp(T0.AddMinutes(-2)));
        var erreur = new PlanificateurPortail(s, () => T0, "W. Central Africa Standard Time").Executer();
        Assert.Contains("compte MEDITEL\\portail : 0 contact actif visible", erreur);
    }
}
