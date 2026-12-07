using System;
using Enquetes.Domain.Model;
using Enquetes.Domain.Ports;

namespace Enquetes.Domain.Invitations
{
    /// <summary>Valeurs CRM de <c>inet_invitation.inet_statut</c>.</summary>
    public enum StatutInvitation { Creee = 1, Envoyee = 2, Ouverte = 3, Repondue = 4, Expiree = 5, Ignoree = 6, Injoignable = 7, Refus = 8 }

    /// <summary>Résultat de la préparation. <see cref="JetonBrut"/> et <see cref="Lien"/> ne sont jamais enregistrés en base.</summary>
    public sealed class InvitationPreparation
    {
        public InvitationPreparation(StatutInvitation statut, Guid versionId, string jetonHash, DateTime? expirationUtc, string jetonBrut, string lien)
        { Statut = statut; VersionId = versionId; JetonHash = jetonHash; ExpirationUtc = expirationUtc; JetonBrut = jetonBrut; Lien = lien; }

        public StatutInvitation Statut { get; }
        public Guid VersionId { get; }
        public string JetonHash { get; }
        public DateTime? ExpirationUtc { get; }
        public string JetonBrut { get; }
        public string Lien { get; }
    }

    public sealed class InvitationHandler
    {
        readonly IInvitationStore _store;
        readonly Func<DateTime> _utcNow;

        public InvitationHandler(IInvitationStore store, Func<DateTime> utcNow) { _store = store; _utcNow = utcNow; }

        public InvitationPreparation Prepare(Guid enqueteId, Guid contactId, Canal canal)
        {
            var s = _store.LoadSettings(enqueteId);
            if (!s.VersionPublieeId.HasValue) throw new InvalidOperationException("L'enquête n'est pas publiée.");
            var version = s.VersionPublieeId.Value;

            // Téléphone : l'agent décide, pas de lien ni d'anti-sollicitation.
            if (canal == Canal.Telephone) return new InvitationPreparation(StatutInvitation.Creee, version, null, null, null, null);

            if (string.IsNullOrWhiteSpace(s.UrlPortail))
                throw new InvalidOperationException("L'URL du portail n'est pas configurée (table inet_configuration).");

            var now = _utcNow();
            if (!SolicitationPolicy.PeutSolliciter(_store.LastSolicitationUtc(contactId), s.DelaiSollicitationJours, now))
                return new InvitationPreparation(StatutInvitation.Ignoree, version, null, null, null, null);

            var jeton = TokenService.NewToken();
            return new InvitationPreparation(StatutInvitation.Envoyee, version, TokenService.Hash(jeton),
                now.AddDays(s.ValiditeLiensJours), jeton, EmailLink.Build(s.UrlPortail, jeton));
        }
    }
}
