using System;

namespace CustomerVoice.Domain.Ports
{
    /// <summary>Réglages d'envoi d'une enquête. <see cref="VersionPublieeId"/> est nul si l'enquête n'est pas publiée.</summary>
    public sealed class EnqueteSettings
    {
        public EnqueteSettings(Guid? versionPublieeId, int validiteLiensJours, int delaiSollicitationJours, string urlPortail, string modeleEmailId,
            bool consentementRequis = false)
        {
            VersionPublieeId = versionPublieeId; ValiditeLiensJours = validiteLiensJours;
            DelaiSollicitationJours = delaiSollicitationJours; UrlPortail = urlPortail; ModeleEmailId = modeleEmailId;
            ConsentementRequis = consentementRequis;
        }

        /// <summary>Vrai : un e-mail n'est envoyé qu'aux contacts ayant donné leur consentement.</summary>
        public bool ConsentementRequis { get; }

        public Guid? VersionPublieeId { get; }
        public int ValiditeLiensJours { get; }
        public int DelaiSollicitationJours { get; }
        public string UrlPortail { get; }
        public string ModeleEmailId { get; }
    }

    /// <summary>Ce que le contact autorise (colonnes <c>contact.inet_*</c>).</summary>
    public sealed class ContactPolicy
    {
        public ContactPolicy(bool desinscrit, bool consentement, DateTime? derniereSollicitationUtc)
        { Desinscrit = desinscrit; Consentement = consentement; DerniereSollicitationUtc = derniereSollicitationUtc; }

        public bool Desinscrit { get; }
        public bool Consentement { get; }
        public DateTime? DerniereSollicitationUtc { get; }
    }

    public interface IInvitationStore
    {
        EnqueteSettings LoadSettings(Guid enqueteId);
        ContactPolicy LoadContact(Guid contactId);
        /// <summary>
        /// Valeurs des variables CRM (noms de <c>VariableTemplate.Noms</c>) pour une invitation ; une valeur introuvable est omise.
        /// </summary>
        System.Collections.Generic.IReadOnlyDictionary<string, string> LoadVariables(Guid enqueteId, Guid contactId, Guid? incidentId);
    }
}
