using Enquetes.Domain.Retours;
using Enquetes.Service.Crm;
using Enquetes.Service.Portail;

namespace Enquetes.Service.Taches;

/// <summary>Rebonds (e-mail d'invitation en échec → Rebond) et expiration des liens (→ Expirée).</summary>
public sealed class SuiviInvitations(IEnquetesStore store, Func<DateTime> maintenant)
{
    public async Task Executer(CancellationToken ct)
    {
        var now = maintenant();
        foreach (var id in await store.InvitationsAvecEmailEchoue(now.AddDays(-2), ct)) await store.ChangerStatutInvitation(id, Statuts.InvRebond, ct);
        foreach (var id in await store.InvitationsExpirees(now, ct)) await store.ChangerStatutInvitation(id, Statuts.InvExpiree, ct);
    }
}

/// <summary>
/// Escalade des retours (toutes les 5 minutes) : non clôturé, pas encore escaladé, échéance + délai d'escalade de la règle dépassés.
/// Marqué escaladé, réattribué à l'utilisateur d'escalade, notifié. Un retour n'est escaladé qu'une fois.
/// </summary>
public sealed class EscaladeRunner(IEnquetesStore store, Func<DateTime> maintenant, ILogger<EscaladeRunner> log)
{
    public async Task<int> Executer(CancellationToken ct)
    {
        var n = 0;
        var now = maintenant();
        foreach (var r in await store.RetoursOuvertsNonEscalades(ct))
        {
            if (now < r.EcheanceUtc) continue; // pas de lecture de la règle avant l'échéance
            var regle = r.ReponseId.HasValue ? await store.RegleEscalade(r.ReponseId.Value, ct) : null;
            if (regle?.Heures == null) continue; // la règle ne prévoit pas d'escalade
            if (!RetourPolicy.DoitEscalader((StatutRetour)r.Statut, r.EcheanceUtc, regle.Heures, r.Escalade, now)) continue;
            await store.Escalader(r.Id, regle.UtilisateurId, ct);
            n++;
            if (regle.UtilisateurId.HasValue)
            {
                try { await store.Notifier(regle.UtilisateurId.Value, r.Id, "Retour escaladé : " + r.Nom, "Le retour « " + r.Nom + " » a dépassé son délai de traitement et vous a été attribué.", ct); }
                catch (Exception e) { log.LogWarning(e, "Notification d'escalade non envoyée pour {Retour}", r.Id); }
            }
        }
        return n;
    }
}

/// <summary>Anonymisation quotidienne des réponses plus anciennes que la durée de conservation (si activée).</summary>
public sealed class AnonymisationRunner(IEnquetesStore store, Func<DateTime> maintenant)
{
    public async Task<int> Executer(ConfigurationInfo cfg, CancellationToken ct)
    {
        if (!cfg.AnonymisationAuto || cfg.ConservationMois <= 0) return 0;
        var ids = await store.ReponsesAAnonymiser(maintenant().AddMonths(-cfg.ConservationMois), 500, ct);
        foreach (var id in ids) await store.Anonymiser(id, ct);
        return ids.Count;
    }
}

/// <summary>
/// Boucle des tâches planifiées. Chaque minute : file locale, campagnes, rebonds et expirations, supervision ;
/// toutes les 5 minutes : escalades ; une fois par jour : anonymisation. Une tâche en échec n'arrête pas les autres.
/// </summary>
public sealed class Planificateur(IServiceProvider sp, Func<DateTime> maintenant, ILogger<Planificateur> log) : BackgroundService
{
    public static readonly string Version = typeof(Planificateur).Assembly.GetName().Version?.ToString(3) ?? "2.0.0";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        DateTime derniereEscalade = DateTime.MinValue, derniereAnonymisation = DateTime.MinValue;
        using var minuteur = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            string? erreur = null;
            var now = maintenant();
            using var scope = sp.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IEnquetesStore>();
            async Task Etape(string nom, Func<Task> f)
            {
                try { await f(); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception e) { log.LogError(e, "Tâche {Nom}", nom); erreur = nom + " : " + e.Message; }
            }
            var portail = scope.ServiceProvider.GetRequiredService<PortailService>();
            var restants = 0;
            await Etape("file locale", async () => restants = await portail.Rejouer(ct));
            await Etape("campagnes", async () => { var e = await scope.ServiceProvider.GetRequiredService<CampagneRunner>().Executer(ct); if (e != null) erreur = e; });
            await Etape("rebonds et expirations", () => scope.ServiceProvider.GetRequiredService<SuiviInvitations>().Executer(ct));
            if (now - derniereEscalade >= TimeSpan.FromMinutes(5))
            {
                await Etape("escalades", async () => { await scope.ServiceProvider.GetRequiredService<EscaladeRunner>().Executer(ct); });
                derniereEscalade = now;
            }
            ConfigurationInfo? cfg = null;
            await Etape("configuration", async () => cfg = await store.Configuration(ct));
            if (cfg != null && now - derniereAnonymisation >= TimeSpan.FromHours(24))
            {
                await Etape("anonymisation", async () => { var n = await scope.ServiceProvider.GetRequiredService<AnonymisationRunner>().Executer(cfg, ct); if (n > 0) log.LogInformation("{N} réponses anonymisées", n); });
                derniereAnonymisation = now;
            }
            if (cfg?.Id != null)
            {
                try { await store.Supervision(cfg.Id.Value, now, Version, restants, erreur, ct); }
                catch (Exception e) { log.LogError(e, "Supervision non écrite"); }
            }
        } while (await minuteur.WaitForNextTickAsync(ct));
    }
}
