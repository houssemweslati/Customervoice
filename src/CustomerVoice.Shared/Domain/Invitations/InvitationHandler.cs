using System;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;

namespace CustomerVoice.Domain.Invitations
{
    /// <summary>Valeurs CRM de <c>inet_invitation.inet_statut</c>.</summary>
    public enum StatutInvitation { Creee = 1, Envoyee = 2, Ouverte = 3, Repondue = 4, Expiree = 5, Ignoree = 6, Injoignable = 7, Refus = 8, Rebond = 9 }

    /// <summary>Pourquoi une invitation e-mail est ignorée (ou, au téléphone, ce dont l'agent est averti).</summary>
    public enum MotifIgnore { Aucun, Desinscrit, SansConsentement, SollicitationRecente }

    /// <summary>Résultat de la préparation. <see cref="JetonBrut"/> et <see cref="Lien"/> ne sont jamais enregistrés en base.</summary>
    public sealed class InvitationPreparation
    {
        public InvitationPreparation(StatutInvitation statut, Guid versionId, string jetonHash, DateTime? expirationUtc, string jetonBrut, string lien,
            MotifIgnore motif = MotifIgnore.Aucun)
        { Statut = statut; VersionId = versionId; JetonHash = jetonHash; ExpirationUtc = expirationUtc; JetonBrut = jetonBrut; Lien = lien; Motif = motif; }

        public MotifIgnore Motif { get; }
        public StatutInvitation Statut { get; }
        public Guid VersionId { get; }
        public string JetonHash { get; }
        public DateTime? ExpirationUtc { get; }
        public string JetonBrut { get; }
        public string Lien { get; }
    }

    /// <summary>Résultat d'une demande de relance. Sans envoi : aucun jeton, <see cref="NbRelances"/> inchangé.</summary>
    public sealed class RelancePreparation
    {
        public RelancePreparation(bool envoyer, string jetonBrut, string jetonHash, DateTime? expirationUtc, string lien, int nbRelances)
        { Envoyer = envoyer; JetonBrut = jetonBrut; JetonHash = jetonHash; ExpirationUtc = expirationUtc; Lien = lien; NbRelances = nbRelances; }

        public bool Envoyer { get; }
        public string JetonBrut { get; }
        public string JetonHash { get; }
        public DateTime? ExpirationUtc { get; }
        public string Lien { get; }
        public int NbRelances { get; }
    }

    public sealed class InvitationHandler
    {
        readonly IInvitationStore _store;
        readonly Func<DateTime> _utcNow;

        public InvitationHandler(IInvitationStore store, Func<DateTime> utcNow) { _store = store; _utcNow = utcNow; }

        /// <param name="suiviRetour">Enquête de suivi d'un retour clôturé : elle répond à la sollicitation précédente,
        /// donc le délai anti-sollicitation ne s'applique pas (désinscription et consentement, si).</param>
        public InvitationPreparation Prepare(Guid enqueteId, Guid contactId, Canal canal, bool suiviRetour = false)
        {
            var s = _store.LoadSettings(enqueteId);
            if (!s.VersionPublieeId.HasValue) throw new InvalidOperationException("L'enquête n'est pas publiée.");
            var version = s.VersionPublieeId.Value;

            var now = _utcNow();
            var motif = Motif(_store.LoadContact(contactId), s, now, suiviRetour);

            // Téléphone : l'agent décide ; le motif l'avertit seulement.
            if (canal == Canal.Telephone) return new InvitationPreparation(StatutInvitation.Creee, version, null, null, null, null, motif);

            if (string.IsNullOrWhiteSpace(s.UrlPortail))
                throw new InvalidOperationException("L'URL du portail n'est pas configurée (table inet_configuration).");

            if (motif != MotifIgnore.Aucun)
                return new InvitationPreparation(StatutInvitation.Ignoree, version, null, null, null, null, motif);

            var jeton = TokenService.NewToken();
            return new InvitationPreparation(StatutInvitation.Envoyee, version, TokenService.Hash(jeton),
                now.AddDays(s.ValiditeLiensJours), jeton, EmailLink.Build(s.UrlPortail, jeton));
        }

        /// <summary>Nombre maximal de relances par invitation.</summary>
        public const int MaxRelances = 2;

        /// <summary>
        /// Relance par e-mail avec un nouveau jeton (l'ancien lien cesse de fonctionner). Refusée si l'invitation n'est plus
        /// Envoyée ou Ouverte, déjà relancée <see cref="MaxRelances"/> fois, si son lien a expiré, ou si le contact s'est désinscrit
        /// ou n'a pas donné son consentement requis (le délai anti-sollicitation ne s'applique pas à une relance).
        /// </summary>
        public RelancePreparation PrepareRelance(Guid enqueteId, Guid contactId, StatutInvitation statut, int nbRelances, DateTime? expirationUtc)
        {
            var refus = new RelancePreparation(false, null, null, null, null, nbRelances);
            bool relancable = (statut == StatutInvitation.Envoyee || statut == StatutInvitation.Ouverte) && nbRelances < MaxRelances;
            if (!relancable) return refus;
            var now = _utcNow();
            if (expirationUtc.HasValue && expirationUtc.Value <= now) return refus;

            var s = _store.LoadSettings(enqueteId);
            if (Motif(_store.LoadContact(contactId), s, now, suiviRetour: true) != MotifIgnore.Aucun) return refus;
            if (string.IsNullOrWhiteSpace(s.UrlPortail))
                throw new InvalidOperationException("L'URL du portail n'est pas configurée (table inet_configuration).");
            var jeton = TokenService.NewToken();
            return new RelancePreparation(true, jeton, TokenService.Hash(jeton), now.AddDays(s.ValiditeLiensJours),
                EmailLink.Build(s.UrlPortail, jeton), nbRelances + 1);
        }

        /// <summary>Premier blocage dans l'ordre : désinscrit, sans consentement (si requis), sollicitation récente.</summary>
        static MotifIgnore Motif(ContactPolicy c, EnqueteSettings s, DateTime now, bool suiviRetour)
        {
            if (c == null) return MotifIgnore.Aucun;
            if (c.Desinscrit) return MotifIgnore.Desinscrit;
            if (s.ConsentementRequis && !c.Consentement) return MotifIgnore.SansConsentement;
            if (!suiviRetour && !SolicitationPolicy.PeutSolliciter(c.DerniereSollicitationUtc, s.DelaiSollicitationJours, now)) return MotifIgnore.SollicitationRecente;
            return MotifIgnore.Aucun;
        }
    }
}
