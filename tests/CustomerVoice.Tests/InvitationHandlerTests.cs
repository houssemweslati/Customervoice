using CustomerVoice.Domain.Invitations;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;
using Xunit;

namespace CustomerVoice.Tests
{
    public class InvitationHandlerTests
    {
        static readonly DateTime T0 = new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);
        static readonly Guid E = Guid.NewGuid(), C = Guid.NewGuid(), V = Guid.NewGuid();

        sealed class FakeInvitationStore : IInvitationStore
        {
            public ContactPolicy Contact = new ContactPolicy(false, true, null); public bool Publiee = true; public string Url = "https://enq.exemple.tn";
            public bool ConsentementRequis;
            public EnqueteSettings LoadSettings(Guid enqueteId) =>
                new EnqueteSettings(Publiee ? V : (Guid?)null, 30, 30, Url, "modele-1", ConsentementRequis);
            public ContactPolicy LoadContact(Guid contactId) => Contact;
            public IReadOnlyDictionary<string, string> LoadVariables(Guid enqueteId, Guid contactId, Guid? incidentId) => new Dictionary<string, string>();
        }

        static InvitationHandler Handler(DateTime? lastSolicitation = null, bool publiee = true, ContactPolicy contact = null, bool consentementRequis = false) =>
            new InvitationHandler(new FakeInvitationStore
            {
                Contact = contact ?? new ContactPolicy(false, true, lastSolicitation), Publiee = publiee, ConsentementRequis = consentementRequis,
            }, () => T0);

        [Fact] public void Desinscrit_ignore_par_email() { var p = Handler(contact: new ContactPolicy(true, true, null)).Prepare(E, C, Canal.Email); Assert.Equal(StatutInvitation.Ignoree, p.Statut); Assert.Equal(MotifIgnore.Desinscrit, p.Motif); Assert.Null(p.JetonHash); }
        [Fact] public void Sans_consentement_ignore_si_requis() { Assert.Equal(MotifIgnore.SansConsentement, Handler(contact: new ContactPolicy(false, false, null), consentementRequis: true).Prepare(E, C, Canal.Email).Motif); Assert.Equal(StatutInvitation.Envoyee, Handler(contact: new ContactPolicy(false, false, null), consentementRequis: false).Prepare(E, C, Canal.Email).Statut); }
        [Fact] public void Telephone_jamais_bloque_mais_motif_signale() { var p = Handler(contact: new ContactPolicy(true, true, null)).Prepare(E, C, Canal.Telephone); Assert.Equal(StatutInvitation.Creee, p.Statut); Assert.Equal(MotifIgnore.Desinscrit, p.Motif); }
        [Fact] public void Relance_nouveau_jeton() { var r = Handler(null).PrepareRelance(E, C, StatutInvitation.Ouverte, 1, T0.AddDays(5)); Assert.True(r.Envoyer); Assert.Equal(TokenService.Hash(r.JetonBrut), r.JetonHash); Assert.Equal(2, r.NbRelances); Assert.Equal(T0.AddDays(30), r.ExpirationUtc); Assert.StartsWith("https://enq.exemple.tn/survey/", r.Lien); }
        [Fact] public void Relance_refusee_apres_reponse_ou_deux_relances()   // Review Focus 2
        {
            foreach (var s in new[]{ StatutInvitation.Repondue, StatutInvitation.Expiree, StatutInvitation.Rebond, StatutInvitation.Ignoree })
            { var r = Handler(null).PrepareRelance(E, C, s, 0, T0.AddDays(5)); Assert.False(r.Envoyer); Assert.Null(r.JetonHash); Assert.Equal(0, r.NbRelances); }
            Assert.False(Handler(null).PrepareRelance(E, C, StatutInvitation.Envoyee, 2, T0.AddDays(5)).Envoyer);
        }
        [Fact] public void Suivi_de_retour_passe_la_sollicitation_recente_pas_la_desinscription()
        {
            Assert.Equal(StatutInvitation.Envoyee, Handler(contact: new ContactPolicy(false, true, T0.AddDays(-3))).Prepare(E, C, Canal.Email, suiviRetour: true).Statut);
            Assert.Equal(MotifIgnore.Desinscrit, Handler(contact: new ContactPolicy(true, true, T0.AddDays(-3))).Prepare(E, C, Canal.Email, suiviRetour: true).Motif);
        }
        [Fact] public void Relance_refusee_si_desinscrit_ou_sans_consentement()   // revue I1
        {
            Assert.False(Handler(contact: new ContactPolicy(true, true, null)).PrepareRelance(E, C, StatutInvitation.Envoyee, 0, T0.AddDays(5)).Envoyer);
            Assert.False(Handler(contact: new ContactPolicy(false, false, null), consentementRequis: true).PrepareRelance(E, C, StatutInvitation.Envoyee, 0, T0.AddDays(5)).Envoyer);
            Assert.True(Handler(contact: new ContactPolicy(false, true, T0.AddDays(-1))).PrepareRelance(E, C, StatutInvitation.Envoyee, 0, T0.AddDays(5)).Envoyer);
        }
        [Fact] public void Relance_refusee_si_lien_expire()   // revue I2
        {
            var r = Handler(null).PrepareRelance(E, C, StatutInvitation.Envoyee, 0, T0.AddDays(-1));
            Assert.False(r.Envoyer); Assert.Null(r.JetonHash); Assert.Equal(0, r.NbRelances);
        }
        [Fact] public void Sollicitation_recente_motif() => Assert.Equal(MotifIgnore.SollicitationRecente, Handler(contact: new ContactPolicy(false, true, T0.AddDays(-3))).Prepare(E, C, Canal.Email).Motif);

        [Fact] public void Email_envoye_avec_jeton_et_expiration()
        {
            var p = Handler(lastSolicitation: null).Prepare(E, C, Canal.Email);
            Assert.Equal(StatutInvitation.Envoyee, p.Statut);
            Assert.Equal(TokenService.Hash(p.JetonBrut), p.JetonHash);
            Assert.Equal(T0.AddDays(30), p.ExpirationUtc);
            Assert.Equal("https://enq.exemple.tn/survey/" + p.JetonBrut, p.Lien);
            Assert.Equal(V, p.VersionId);
        }

        [Fact] public void Email_ignore_si_sollicite_recemment()
        {
            var p = Handler(lastSolicitation: T0.AddDays(-3)).Prepare(E, C, Canal.Email);
            Assert.Equal(StatutInvitation.Ignoree, p.Statut); Assert.Null(p.JetonBrut); Assert.Null(p.JetonHash);
        }

        [Fact] public void Telephone_sans_jeton_ni_controle()
        {
            var p = Handler(lastSolicitation: T0.AddDays(-1)).Prepare(E, C, Canal.Telephone);
            Assert.Equal(StatutInvitation.Creee, p.Statut); Assert.Null(p.JetonHash);
        }

        [Fact] public void Enquete_non_publiee_refusee() =>
            Assert.Throws<InvalidOperationException>(() => Handler(null, publiee: false).Prepare(E, C, Canal.Email));

        [Fact] public void Url_portail_absente_refusee_pour_email()
        {
            var h = new InvitationHandler(new FakeInvitationStore { Url = "  " }, () => T0);
            var ex = Assert.Throws<InvalidOperationException>(() => h.Prepare(E, C, Canal.Email));
            Assert.Contains("URL du portail", ex.Message);
        }
    }
}
