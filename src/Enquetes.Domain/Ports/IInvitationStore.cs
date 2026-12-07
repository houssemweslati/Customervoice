using System;

namespace Enquetes.Domain.Ports
{
    /// <summary>Réglages d'envoi d'une enquête. <see cref="VersionPublieeId"/> est nul si l'enquête n'est pas publiée.</summary>
    public sealed class EnqueteSettings
    {
        public EnqueteSettings(Guid? versionPublieeId, int validiteLiensJours, int delaiSollicitationJours, string urlPortail, string modeleEmailId)
        {
            VersionPublieeId = versionPublieeId; ValiditeLiensJours = validiteLiensJours;
            DelaiSollicitationJours = delaiSollicitationJours; UrlPortail = urlPortail; ModeleEmailId = modeleEmailId;
        }

        public Guid? VersionPublieeId { get; }
        public int ValiditeLiensJours { get; }
        public int DelaiSollicitationJours { get; }
        public string UrlPortail { get; }
        public string ModeleEmailId { get; }
    }

    public interface IInvitationStore
    {
        EnqueteSettings LoadSettings(Guid enqueteId);
        /// <summary>Date de la dernière invitation non « Ignorée » du contact, toutes enquêtes confondues.</summary>
        DateTime? LastSolicitationUtc(Guid contactId);
        /// <summary>
        /// Valeurs des variables CRM (noms de <c>VariableTemplate.Noms</c>) pour une invitation ; une valeur introuvable est omise.
        /// </summary>
        System.Collections.Generic.IReadOnlyDictionary<string, string> LoadVariables(Guid enqueteId, Guid contactId, Guid? incidentId);
    }
}
