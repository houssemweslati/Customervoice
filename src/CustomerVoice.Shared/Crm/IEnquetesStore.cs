using System;
using System.Collections.Generic;

namespace CustomerVoice.Crm
{
    // Ce que le portail et les workflows lisent et écrivent dans le CRM. SdkStore l'implémente avec IOrganizationService ;
    // les tests utilisent un magasin en mémoire. Statuts : valeurs CRM de docs/schema.md.

    public sealed class InvitationInfo
    {
        public InvitationInfo(Guid id, Guid enqueteId, Guid? versionId, Guid? contactId, int statut, int canal, DateTime? expirationUtc, string variables,
            DateTime? ouvertLe, DateTime? cliqueLe, Guid? campagneId, DateTime creeLe, int nbRelances, DateTime? derniereRelance, int? motifIgnore)
        {
            Id = id; EnqueteId = enqueteId; VersionId = versionId; ContactId = contactId; Statut = statut; Canal = canal; ExpirationUtc = expirationUtc;
            Variables = variables; OuvertLe = ouvertLe; CliqueLe = cliqueLe; CampagneId = campagneId; CreeLe = creeLe; NbRelances = nbRelances;
            DerniereRelance = derniereRelance; MotifIgnore = motifIgnore;
        }
        public Guid Id { get; }
        public Guid EnqueteId { get; }
        public Guid? VersionId { get; }
        public Guid? ContactId { get; }
        public int Statut { get; }
        public int Canal { get; }
        public DateTime? ExpirationUtc { get; }
        public string Variables { get; }
        public DateTime? OuvertLe { get; }
        public DateTime? CliqueLe { get; }
        public Guid? CampagneId { get; }
        public DateTime CreeLe { get; }
        public int NbRelances { get; }
        public DateTime? DerniereRelance { get; }
        public int? MotifIgnore { get; }

        public InvitationInfo AvecStatut(int statut)
        {
            return new InvitationInfo(Id, EnqueteId, VersionId, ContactId, statut, Canal, ExpirationUtc, Variables, OuvertLe, CliqueLe, CampagneId, CreeLe, NbRelances, DerniereRelance, MotifIgnore);
        }
    }

    public sealed class EnqueteInfo
    {
        public EnqueteInfo(Guid id, string nom, string langues, int statut, Guid? versionPubliee, string code, string logo, string couleur)
        { Id = id; Nom = nom; Langues = langues; Statut = statut; VersionPubliee = versionPubliee; Code = code; Logo = logo; Couleur = couleur; }
        public Guid Id { get; }
        public string Nom { get; }
        public string Langues { get; }
        public int Statut { get; }
        public Guid? VersionPubliee { get; }
        public string Code { get; }
        public string Logo { get; }
        public string Couleur { get; }
    }

    public sealed class VersionInfo
    {
        public VersionInfo(Guid id, Guid enqueteId, string definition) { Id = id; EnqueteId = enqueteId; Definition = definition; }
        public Guid Id { get; }
        public Guid EnqueteId { get; }
        public string Definition { get; }
    }

    public sealed class ReponseACreer
    {
        public ReponseACreer(Guid? invitationId, Guid versionId, Guid? contactId, int canal, string donnees, string nom)
        { InvitationId = invitationId; VersionId = versionId; ContactId = contactId; Canal = canal; Donnees = donnees; Nom = nom; }
        public Guid? InvitationId { get; }
        public Guid VersionId { get; }
        public Guid? ContactId { get; }
        public int Canal { get; }
        public string Donnees { get; }
        public string Nom { get; }
    }

    public sealed class FichierJoint
    {
        public FichierJoint(string nom, string mime, byte[] contenu) { Nom = nom; Mime = mime; Contenu = contenu; }
        public string Nom { get; }
        public string Mime { get; }
        public byte[] Contenu { get; }
    }

    /// <summary>Campagne en cours, pour la supervision du portail.</summary>
    public sealed class CampagneActive
    {
        public CampagneActive(string nom, int cibles, int envoyes, int termines) { Nom = nom; Cibles = cibles; Envoyes = envoyes; Termines = termines; }
        public string Nom { get; }
        public int Cibles { get; }
        public int Envoyes { get; }
        public int Termines { get; }
    }

    /// <summary>Activité sur une période : invitations envoyées, ouvertures, réponses terminées.</summary>
    public sealed class ActivitePeriode { public int Invitations; public int Ouvertures; public int Reponses; }

    /// <summary>Logo stocké dans le CRM : note « inet_logo » (pièce jointe) d'une enquête ou de la configuration.</summary>
    public sealed class LogoInfo
    {
        public LogoInfo(byte[] contenu, DateTime modifieLeUtc) { Contenu = contenu; ModifieLeUtc = modifieLeUtc; }
        public byte[] Contenu { get; }
        public DateTime ModifieLeUtc { get; }
    }

    public sealed class ConfigurationInfo
    {
        public ConfigurationInfo(Guid? id, string urlPortail, int heureDebut, int heureFin, int conservationMois, bool anonymisationAuto, string couleur = null)
        { Id = id; UrlPortail = urlPortail; HeureDebut = heureDebut; HeureFin = heureFin; ConservationMois = conservationMois; AnonymisationAuto = anonymisationAuto; Couleur = couleur; }
        /// <summary>Couleur principale de l'organisation (#rrggbb), appliquée aux enquêtes qui n'en ont pas.</summary>
        public string Couleur { get; }
        public Guid? Id { get; }
        public string UrlPortail { get; }
        public int HeureDebut { get; }
        public int HeureFin { get; }
        public int ConservationMois { get; }
        public bool AnonymisationAuto { get; }
    }

    public sealed class CampagneInfo
    {
        public CampagneInfo(Guid id, string nom, Guid enqueteId, int statut, DateTime? envoiLe, string canaux, int heureDebut, int heureFin, int relance1Jours, int relance2Jours, string fetchXml)
        {
            Id = id; Nom = nom; EnqueteId = enqueteId; Statut = statut; EnvoiLe = envoiLe; Canaux = canaux; HeureDebut = heureDebut; HeureFin = heureFin;
            Relance1Jours = relance1Jours; Relance2Jours = relance2Jours; FetchXml = fetchXml;
        }
        public Guid Id { get; }
        public string Nom { get; }
        public Guid EnqueteId { get; }
        public int Statut { get; }
        public DateTime? EnvoiLe { get; }
        public string Canaux { get; }
        public int HeureDebut { get; }
        public int HeureFin { get; }
        public int Relance1Jours { get; }
        public int Relance2Jours { get; }
        public string FetchXml { get; }
    }

    public sealed class ContactCible
    {
        public ContactCible(Guid id, string email, string telephone, Guid? compteId = null) { Id = id; Email = email; Telephone = telephone; CompteId = compteId; }
        public Guid Id { get; }
        /// <summary>Compte dont le contact est le contact principal (campagne sur une vue de comptes).</summary>
        public Guid? CompteId { get; }
        public string Email { get; }
        public string Telephone { get; }
    }

    public sealed class RetourInfo
    {
        public RetourInfo(Guid id, string nom, int statut, DateTime echeanceUtc, bool escalade, Guid? reponseId)
        { Id = id; Nom = nom; Statut = statut; EcheanceUtc = echeanceUtc; Escalade = escalade; ReponseId = reponseId; }
        public Guid Id { get; }
        public string Nom { get; }
        public int Statut { get; }
        public DateTime EcheanceUtc { get; }
        public bool Escalade { get; }
        public Guid? ReponseId { get; }
    }

    public sealed class EscaladeRegle
    {
        public EscaladeRegle(int? heures, Guid? utilisateurId) { Heures = heures; UtilisateurId = utilisateurId; }
        public int? Heures { get; }
        public Guid? UtilisateurId { get; }
    }

    public static class Statuts
    {
        public const int InvCreee = 1, InvEnvoyee = 2, InvOuverte = 3, InvRepondue = 4, InvExpiree = 5, InvIgnoree = 6, InvInjoignable = 7, InvRefus = 8, InvRebond = 9;
        public const int CampBrouillon = 1, CampPlanifiee = 2, CampEnCours = 3, CampTerminee = 4, CampAnnulee = 5;
        public const int EnqPubliee = 2;
        public const int CanalEmail = 1, CanalTelephone = 2;
        public const int RepPartielle = 1, RepTerminee = 2;
    }

    /// <summary>Le CRM ne répond pas (réseau, 5xx, délai) : réessayer plus tard.</summary>
    public sealed class CrmIndisponibleException : Exception
    {
        public CrmIndisponibleException(string message, Exception inner = null) : base(message, inner) { }
    }

    public interface IEnquetesStore
    {
        // Portail
        InvitationInfo InvitationParHash(string jetonHash);
        EnqueteInfo Enquete(Guid id);
        EnqueteInfo EnqueteParCode(string code);
        VersionInfo Version(Guid id);
        string LangueContact(Guid contactId);
        /// <summary>Ouverture (pixel) ou clic : date renseignée si vide ; Envoyée → Ouverte.</summary>
        void MarquerVue(Guid invitationId, bool clic, DateTime maintenantUtc);
        bool ReponseExiste(Guid invitationId);
        Guid CreerReponse(ReponseACreer r);
        void AjouterFichier(Guid reponseId, FichierJoint f);
        void Desinscrire(Guid contactId, DateTime maintenantUtc);

        // Configuration et supervision
        ConfigurationInfo Configuration();
        /// <summary>Dernière note « inet_logo » avec pièce jointe d'une enquête ou de la configuration ; null si aucune.</summary>
        LogoInfo Logo(Guid objetId);
        /// <summary>Supervision : activité depuis une date (UTC).</summary>
        ActivitePeriode Activite(DateTime depuisUtc);
        IList<CampagneActive> CampagnesEnCours();
        /// <summary>L'utilisateur a-t-il le rôle Administrateur système ou Enquêtes – Responsable (directement ou par une équipe) ?</summary>
        bool AccesSupervision(Guid utilisateurId);
        void Supervision(Guid configurationId, DateTime vuUtc, string version, int fileAttente, string derniereErreur);

        // Campagnes
        IList<CampagneInfo> CampagnesActives();
        void MajCampagne(Guid id, IDictionary<string, object> colonnes);
        IList<ContactCible> Cibles(string fetchXml);
        /// <summary>Pour une cible vide : compte qui exécute la requête et nombre de contacts actifs qu'il voit.</summary>
        string DiagnosticCible();
        IList<InvitationInfo> InvitationsDeCampagne(Guid campagneId);
        void CreerInvitation(Guid enqueteId, Guid contactId, int canal, Guid campagneId, Guid? compteId = null);
        void DemanderRelance(Guid invitationId);
        int ReponsesPartielles(Guid campagneId);
        int DesinscritsDepuis(Guid campagneId, DateTime depuisUtc);

        // Rebonds et expiration
        IList<Guid> InvitationsAvecEmailEchoue(DateTime depuisUtc);
        IList<Guid> InvitationsExpirees(DateTime maintenantUtc);
        void ChangerStatutInvitation(Guid id, int statut);

        // Retours à traiter
        IList<RetourInfo> RetoursOuvertsNonEscalades();
        EscaladeRegle RegleEscalade(Guid reponseId);
        void Escalader(Guid retourId, Guid? utilisateurId);
        void Notifier(Guid utilisateurId, Guid retourId, string sujet, string texte);

        // Conservation
        IList<Guid> ReponsesAAnonymiser(DateTime avantUtc, int max);
        void Anonymiser(Guid reponseId);
    }
}
