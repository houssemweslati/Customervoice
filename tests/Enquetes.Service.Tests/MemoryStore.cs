using Enquetes.Service.Crm;
using Enquetes.Service.Portail;

namespace Enquetes.Service.Tests;

/// <summary>CRM en mémoire pour les tests ; Panne = true simule un CRM injoignable.</summary>
public sealed class MemoryStore : IEnquetesStore
{
    public bool Panne;
    public Dictionary<string, InvitationInfo> ParHash = new();
    public Dictionary<Guid, EnqueteInfo> Enquetes = new();
    public Dictionary<Guid, VersionInfo> Versions = new();
    public Dictionary<Guid, string> LanguesContacts = new();
    public List<(Guid id, ReponseACreer r)> Reponses = new();
    public List<(Guid reponse, FichierJoint f)> Fichiers = new();
    public List<Guid> Desinscrits = new();
    public List<(Guid id, bool clic)> Vues = new();
    public ConfigurationInfo Config = new(Guid.NewGuid(), "https://enq.exemple.tn", 9, 19, 24, true);
    public List<CampagneInfo> Campagnes = new();
    public Dictionary<Guid, Dictionary<string, object>> MajCampagnes = new();
    public List<ContactCible> CiblesListe = new();
    public List<InvitationInfo> Invitations = new();
    public List<Guid> Relances = new();
    public List<RetourInfo> Retours = new();
    public Dictionary<Guid, EscaladeRegle> Regles = new();
    public List<(Guid retour, Guid? user)> Escalades = new();
    public List<(Guid user, Guid retour)> Notifications = new();
    public List<Guid> AAnonymiser = new();
    public List<Guid> Anonymisees = new();
    public List<Guid> Echoues = new();
    public List<(Guid id, int statut)> Statuts = new();
    public DateTime? Supervise;

    void P() { if (Panne) throw new CrmIndisponibleException("panne simulée"); }

    public Task<InvitationInfo> InvitationParHash(string h, CancellationToken ct) { P(); return Task.FromResult(ParHash.GetValueOrDefault(h)); }
    public Task<EnqueteInfo> Enquete(Guid id, CancellationToken ct) { P(); return Task.FromResult(Enquetes.GetValueOrDefault(id)); }
    public Task<EnqueteInfo> EnqueteParCode(string code, CancellationToken ct) { P(); return Task.FromResult(Enquetes.Values.FirstOrDefault(e => e.Code == code)); }
    public Task<VersionInfo> Version(Guid id, CancellationToken ct) { P(); return Task.FromResult(Versions.GetValueOrDefault(id)); }
    public Task<string> LangueContact(Guid c, CancellationToken ct) => Task.FromResult(LanguesContacts.GetValueOrDefault(c));
    public Task MarquerVue(Guid id, bool clic, DateTime m, CancellationToken ct) { P(); Vues.Add((id, clic)); return Task.CompletedTask; }
    public Task<bool> ReponseExiste(Guid inv, CancellationToken ct) { P(); return Task.FromResult(Reponses.Any(x => x.r.InvitationId == inv)); }
    public Task<Guid> CreerReponse(ReponseACreer r, CancellationToken ct) { P(); var id = Guid.NewGuid(); Reponses.Add((id, r)); return Task.FromResult(id); }
    public Task AjouterFichier(Guid rep, FichierJoint f, CancellationToken ct) { Fichiers.Add((rep, f)); return Task.CompletedTask; }
    public Task Desinscrire(Guid c, DateTime m, CancellationToken ct) { Desinscrits.Add(c); return Task.CompletedTask; }
    public Task<ConfigurationInfo> Configuration(CancellationToken ct) => Task.FromResult(Config);
    public Task Supervision(Guid id, DateTime vu, string v, int f, string e, CancellationToken ct) { Supervise = vu; return Task.CompletedTask; }
    public Task<IReadOnlyList<CampagneInfo>> CampagnesActives(CancellationToken ct) => Task.FromResult<IReadOnlyList<CampagneInfo>>(Campagnes.Where(c => c.Statut is 2 or 3).ToList());
    public Task MajCampagne(Guid id, IDictionary<string, object> c, CancellationToken ct)
    {
        if (!MajCampagnes.TryGetValue(id, out var d)) MajCampagnes[id] = d = new();
        foreach (var kv in c) d[kv.Key] = kv.Value;
        if (c.TryGetValue("inet_statut", out var s)) { var i = Campagnes.FindIndex(x => x.Id == id); Campagnes[i] = Campagnes[i] with { Statut = (int)s }; }
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<ContactCible>> Cibles(string f, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContactCible>>(CiblesListe);
    public Task<IReadOnlyList<InvitationInfo>> InvitationsDeCampagne(Guid c, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvitationInfo>>(Invitations.Where(i => i.CampagneId == c).ToList());
    public Task CreerInvitation(Guid e, Guid contact, int canal, Guid camp, CancellationToken ct)
    {
        Invitations.Add(new InvitationInfo(Guid.NewGuid(), e, Guid.NewGuid(), contact, canal == 1 ? 2 : 1, canal, null, null, null, null, camp, DateTime.UtcNow, 0, null, null));
        return Task.CompletedTask;
    }
    public Task DemanderRelance(Guid id, CancellationToken ct) { Relances.Add(id); return Task.CompletedTask; }
    public Task<int> ReponsesPartielles(Guid c, CancellationToken ct) => Task.FromResult(0);
    public Task<int> DesinscritsDepuis(Guid c, DateTime d, CancellationToken ct) => Task.FromResult(0);
    public Task<IReadOnlyList<Guid>> InvitationsAvecEmailEchoue(DateTime d, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(Echoues);
    public Task<IReadOnlyList<Guid>> InvitationsExpirees(DateTime m, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(new List<Guid>());
    public Task ChangerStatutInvitation(Guid id, int s, CancellationToken ct) { Statuts.Add((id, s)); return Task.CompletedTask; }
    public Task<IReadOnlyList<RetourInfo>> RetoursOuvertsNonEscalades(CancellationToken ct) => Task.FromResult<IReadOnlyList<RetourInfo>>(Retours.Where(r => r.Statut != 4 && !r.Escalade).ToList());
    public Task<EscaladeRegle> RegleEscalade(Guid rep, CancellationToken ct) => Task.FromResult(Regles.GetValueOrDefault(rep));
    public Task Escalader(Guid id, Guid? u, CancellationToken ct)
    {
        Escalades.Add((id, u)); var i = Retours.FindIndex(r => r.Id == id); Retours[i] = Retours[i] with { Escalade = true }; return Task.CompletedTask;
    }
    public Task Notifier(Guid u, Guid r, string s, string t, CancellationToken ct) { Notifications.Add((u, r)); return Task.CompletedTask; }
    public Task<IReadOnlyList<Guid>> ReponsesAAnonymiser(DateTime a, int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(AAnonymiser.Take(max).ToList());
    public Task Anonymiser(Guid id, CancellationToken ct) { Anonymisees.Add(id); return Task.CompletedTask; }
}
