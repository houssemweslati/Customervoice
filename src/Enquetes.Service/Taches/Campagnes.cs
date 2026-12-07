using Enquetes.Service.Crm;

namespace Enquetes.Service.Taches;

/// <summary>Règles des campagnes, sans accès au CRM (testées seules).</summary>
public static class RegleCampagne
{
    public static bool DansPlage(DateTime heureLocale, int debut, int fin) => heureLocale.Hour >= debut && heureLocale.Hour < fin;

    /// <summary>Canal d'une cible : e-mail si demandé et adresse connue, sinon appel si demandé ; null = exclue.</summary>
    public static int? Canal(ContactCible c, string canaux)
    {
        var l = (canaux ?? "").Split(',', StringSplitOptions.TrimEntries);
        if (l.Contains("email") && !string.IsNullOrWhiteSpace(c.Email)) return Statuts.CanalEmail;
        if (l.Contains("telephone")) return Statuts.CanalTelephone;
        return null;
    }

    /// <summary>1re relance à J+r1, 2e à J+r2 (depuis l'invitation), sur une invitation e-mail Envoyée ou Ouverte et encore valide.</summary>
    public static bool RelanceDue(InvitationInfo i, CampagneInfo c, DateTime maintenant)
    {
        if (i.Canal != Statuts.CanalEmail || i.Statut is not (Statuts.InvEnvoyee or Statuts.InvOuverte)) return false;
        if (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= maintenant) return false;
        if (i.NbRelances == 0 && c.Relance1Jours > 0) return maintenant >= i.CreeLe.AddDays(c.Relance1Jours);
        if (i.NbRelances == 1 && c.Relance2Jours > c.Relance1Jours && c.Relance1Jours > 0) return maintenant >= i.CreeLe.AddDays(c.Relance2Jours);
        return false;
    }

    static readonly int[] Finals = [Statuts.InvRepondue, Statuts.InvExpiree, Statuts.InvRebond, Statuts.InvIgnoree, Statuts.InvRefus, Statuts.InvInjoignable];

    /// <summary>Terminée quand toutes les cibles ont leur invitation et que chacune est finie (répondue, expirée, en rebond…) ou que son lien a expiré.</summary>
    public static bool Terminee(IReadOnlyList<InvitationInfo> invitations, bool toutesCreees, DateTime maintenant) =>
        toutesCreees && invitations.All(i => Finals.Contains(i.Statut) || (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= maintenant)
            || (i.Canal == Statuts.CanalTelephone && i.Statut != Statuts.InvCreee));

    public static Dictionary<string, object?> Compteurs(int cibles, int sansCanal, IReadOnlyList<InvitationInfo> inv, int partielles, int desinscrits)
    {
        int n(Func<InvitationInfo, bool> f) => inv.Count(f);
        return new()
        {
            ["inet_nbcibles"] = cibles,
            ["inet_nbexclus"] = sansCanal + n(i => i.Statut == Statuts.InvIgnoree),
            ["inet_nbenvoyes"] = n(i => i.Statut is Statuts.InvEnvoyee or Statuts.InvOuverte or Statuts.InvRepondue or Statuts.InvExpiree or Statuts.InvRebond
                || (i.Canal == Statuts.CanalTelephone && i.Statut != Statuts.InvIgnoree)),
            ["inet_nbouverts"] = n(i => i.OuvertLe != null || i.CliqueLe != null || i.Statut is Statuts.InvOuverte or Statuts.InvRepondue),
            ["inet_nbcommences"] = partielles + n(i => i.Statut == Statuts.InvRepondue),
            ["inet_nbtermines"] = n(i => i.Statut == Statuts.InvRepondue),
            ["inet_nbrebonds"] = n(i => i.Statut == Statuts.InvRebond),
            ["inet_nbdesinscrits"] = desinscrits,
        };
    }
}

/// <summary>Tâche « toutes les minutes » : lance, envoie par lots dans la plage horaire, relance, compte et termine les campagnes.</summary>
public sealed class CampagneRunner(IEnquetesStore store, Func<DateTime> maintenant, TimeZoneInfo fuseau, ILogger<CampagneRunner> log, int lot = 200)
{
    public async Task<string?> Executer(CancellationToken ct)
    {
        string? derniere = null;
        foreach (var c in await store.CampagnesActives(ct))
        {
            try { await Traiter(c, ct); }
            catch (Exception e) { log.LogError(e, "Campagne {Nom}", c.Nom); derniere = "Campagne « " + c.Nom + " » : " + e.Message; }
        }
        return derniere;
    }

    async Task Traiter(CampagneInfo c, CancellationToken ct)
    {
        var now = maintenant();
        var local = TimeZoneInfo.ConvertTimeFromUtc(now, fuseau);
        if (c.Statut == Statuts.CampPlanifiee)
        {
            if (c.EnvoiLe == null || c.EnvoiLe > now) return;
            if (string.IsNullOrWhiteSpace(c.FetchXml)) throw new InvalidOperationException("la requête de la cible est vide (replanifier la campagne).");
            await store.MajCampagne(c.Id, new Dictionary<string, object?> { ["inet_statut"] = Statuts.CampEnCours }, ct);
        }
        var cibles = await store.Cibles(c.FetchXml!, ct);
        var invitations = await store.InvitationsDeCampagne(c.Id, ct);
        var dejaInvites = invitations.Where(i => i.ContactId.HasValue).Select(i => i.ContactId!.Value).ToHashSet();
        var restantes = cibles.Where(x => !dejaInvites.Contains(x.Id)).ToList();
        var sansCanal = restantes.Count(x => RegleCampagne.Canal(x, c.Canaux) == null);
        var aCreer = restantes.Where(x => RegleCampagne.Canal(x, c.Canaux) != null).ToList();
        var dansPlage = RegleCampagne.DansPlage(local, c.HeureDebut, c.HeureFin);

        if (dansPlage)
        {
            foreach (var x in aCreer.Take(lot))
                await store.CreerInvitation(c.EnqueteId, x.Id, RegleCampagne.Canal(x, c.Canaux)!.Value, c.Id, ct);
            foreach (var i in invitations.Where(i => RegleCampagne.RelanceDue(i, c, now)).Take(lot))
                await store.DemanderRelance(i.Id, ct);
            if (aCreer.Count > 0) invitations = await store.InvitationsDeCampagne(c.Id, ct);
        }

        var toutesCreees = aCreer.Count <= (dansPlage ? lot : 0);
        var colonnes = RegleCampagne.Compteurs(cibles.Count, sansCanal, invitations,
            await store.ReponsesPartielles(c.Id, ct), await store.DesinscritsDepuis(c.Id, c.EnvoiLe ?? now, ct));
        if (RegleCampagne.Terminee(invitations, toutesCreees, now) && (invitations.Count > 0 || cibles.Count == sansCanal)) colonnes["inet_statut"] = Statuts.CampTerminee;
        await store.MajCampagne(c.Id, colonnes, ct);
    }
}
