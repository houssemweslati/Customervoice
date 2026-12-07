using Enquetes.Domain.Invitations;
using Enquetes.Domain.Model;
using Enquetes.Domain.Ports;
using Xunit;

namespace Enquetes.Domain.Tests
{
    public class InvitationHandlerTests
    {
        static readonly DateTime T0 = new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);
        static readonly Guid E = Guid.NewGuid(), C = Guid.NewGuid(), V = Guid.NewGuid();

        sealed class FakeInvitationStore : IInvitationStore
        {
            public DateTime? Last; public bool Publiee = true; public string Url = "https://enq.exemple.tn";
            public EnqueteSettings LoadSettings(Guid enqueteId) =>
                new EnqueteSettings(Publiee ? V : (Guid?)null, 30, 30, Url, "modele-1");
            public DateTime? LastSolicitationUtc(Guid contactId) => Last;
            public IReadOnlyDictionary<string, string> LoadVariables(Guid enqueteId, Guid contactId, Guid? incidentId) => new Dictionary<string, string>();
        }

        static InvitationHandler Handler(DateTime? lastSolicitation, bool publiee = true) =>
            new InvitationHandler(new FakeInvitationStore { Last = lastSolicitation, Publiee = publiee }, () => T0);

        [Fact] public void Email_envoye_avec_jeton_et_expiration()
        {
            var p = Handler(lastSolicitation: null).Prepare(E, C, Canal.Email);
            Assert.Equal(StatutInvitation.Envoyee, p.Statut);
            Assert.Equal(TokenService.Hash(p.JetonBrut), p.JetonHash);
            Assert.Equal(T0.AddDays(30), p.ExpirationUtc);
            Assert.Equal("https://enq.exemple.tn/r/" + p.JetonBrut, p.Lien);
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
