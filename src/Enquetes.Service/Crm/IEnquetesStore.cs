namespace Enquetes.Service.Crm;

// Tout ce que le service lit et écrit dans le CRM. CrmStore l'implémente par la Web API OData v9 ;
// les tests utilisent MemoryStore. Les statuts sont les valeurs CRM (docs/schema.md).

public sealed record InvitationInfo(Guid Id, Guid EnqueteId, Guid? VersionId, Guid? ContactId, int Statut, int Canal,
    DateTime? ExpirationUtc, string? Variables, DateTime? OuvertLe, DateTime? CliqueLe, Guid? CampagneId,
    DateTime CreeLe, int NbRelances, DateTime? DerniereRelance, int? MotifIgnore);

public sealed record EnqueteInfo(Guid Id, string Nom, string Langues, int Statut, Guid? VersionPubliee, string? Code, string? Logo, string? Couleur);

public sealed record VersionInfo(Guid Id, Guid EnqueteId, string Definition);

public sealed record ReponseACreer(Guid? InvitationId, Guid VersionId, Guid? ContactId, int Canal, string Donnees, string Nom);

public sealed record FichierJoint(string Nom, string Mime, byte[] Contenu);

public sealed record ConfigurationInfo(Guid? Id, string? UrlPortail, int HeureDebut, int HeureFin, int ConservationMois, bool AnonymisationAuto);

public sealed record CampagneInfo(Guid Id, string Nom, Guid EnqueteId, int Statut, DateTime? EnvoiLe, string Canaux, int HeureDebut, int HeureFin,
    int Relance1Jours, int Relance2Jours, string? FetchXml, int NbCibles);

public sealed record ContactCible(Guid Id, string? Email, string? Telephone);

public sealed record RetourInfo(Guid Id, string Nom, int Statut, DateTime EcheanceUtc, bool Escalade, Guid? ReponseId);

public sealed record EscaladeRegle(int? Heures, Guid? UtilisateurId);

public static class Statuts
{
    public const int InvCreee = 1, InvEnvoyee = 2, InvOuverte = 3, InvRepondue = 4, InvExpiree = 5, InvIgnoree = 6, InvInjoignable = 7, InvRefus = 8, InvRebond = 9;
    public const int CampBrouillon = 1, CampPlanifiee = 2, CampEnCours = 3, CampTerminee = 4, CampAnnulee = 5;
    public const int EnqPubliee = 2;
    public const int CanalEmail = 1, CanalTelephone = 2;
    public const int RepPartielle = 1, RepTerminee = 2;
}

public interface IEnquetesStore
{
    // Portail
    Task<InvitationInfo?> InvitationParHash(string jetonHash, CancellationToken ct);
    Task<EnqueteInfo?> Enquete(Guid id, CancellationToken ct);
    Task<EnqueteInfo?> EnqueteParCode(string code, CancellationToken ct);
    Task<VersionInfo?> Version(Guid id, CancellationToken ct);
    Task<string?> LangueContact(Guid contactId, CancellationToken ct);
    /// <summary>Ouverture (pixel) ou clic : renseigne la date si vide et passe Envoyée → Ouverte.</summary>
    Task MarquerVue(Guid invitationId, bool clic, DateTime maintenant, CancellationToken ct);
    Task<bool> ReponseExiste(Guid invitationId, CancellationToken ct);
    Task<Guid> CreerReponse(ReponseACreer r, CancellationToken ct);
    Task AjouterFichier(Guid reponseId, FichierJoint f, CancellationToken ct);
    Task Desinscrire(Guid contactId, DateTime maintenant, CancellationToken ct);

    // Configuration et supervision
    Task<ConfigurationInfo> Configuration(CancellationToken ct);
    Task Supervision(Guid configurationId, DateTime vu, string version, int fileAttente, string? derniereErreur, CancellationToken ct);

    // Campagnes
    Task<IReadOnlyList<CampagneInfo>> CampagnesActives(CancellationToken ct);
    Task MajCampagne(Guid id, IDictionary<string, object?> colonnes, CancellationToken ct);
    Task<IReadOnlyList<ContactCible>> Cibles(string fetchXml, CancellationToken ct);
    Task<IReadOnlyList<InvitationInfo>> InvitationsDeCampagne(Guid campagneId, CancellationToken ct);
    Task CreerInvitation(Guid enqueteId, Guid contactId, int canal, Guid campagneId, CancellationToken ct);
    Task DemanderRelance(Guid invitationId, CancellationToken ct);
    Task<int> ReponsesPartielles(Guid campagneId, CancellationToken ct);
    Task<int> DesinscritsDepuis(Guid campagneId, DateTime depuis, CancellationToken ct);

    // Rebonds et expiration
    Task<IReadOnlyList<Guid>> InvitationsAvecEmailEchoue(DateTime depuis, CancellationToken ct);
    Task<IReadOnlyList<Guid>> InvitationsExpirees(DateTime maintenant, CancellationToken ct);
    Task ChangerStatutInvitation(Guid id, int statut, CancellationToken ct);

    // Retours à traiter
    Task<IReadOnlyList<RetourInfo>> RetoursOuvertsNonEscalades(CancellationToken ct);
    Task<EscaladeRegle?> RegleEscalade(Guid reponseId, CancellationToken ct);
    Task Escalader(Guid retourId, Guid? utilisateurId, CancellationToken ct);
    Task Notifier(Guid utilisateurId, Guid retourId, string sujet, string texte, CancellationToken ct);

    // Conservation
    Task<IReadOnlyList<Guid>> ReponsesAAnonymiser(DateTime avant, int max, CancellationToken ct);
    Task Anonymiser(Guid reponseId, CancellationToken ct);
}
