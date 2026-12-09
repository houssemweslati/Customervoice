using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Publishing;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    public class PublishHandlerTests
    {
        static readonly DateTime T0 = new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

        sealed class FakeSurveyStore : ISurveyStore
        {
            public sealed class V { public int Numero; public string Definition; public string Instantane; public DateTime PublieLe; public Guid Id; }
            readonly SurveyDraft _draft; readonly int _last;
            public FakeSurveyStore(SurveyDraft draft, int lastVersion) { _draft = draft; _last = lastVersion; }
            public Guid EnqueteId => _draft.Id;
            public List<V> Versions { get; } = new List<V>();
            public Guid? PublishedVersionId { get; private set; }
            public SurveyDraft LoadDraft(Guid enqueteId) => _draft;
            public int LastVersionNumber(Guid enqueteId) => _last;
            public Guid CreateVersion(Guid enqueteId, int numero, string definition, string instantane, DateTime publieLeUtc)
            { var v = new V { Numero = numero, Definition = definition, Instantane = instantane, PublieLe = publieLeUtc, Id = Guid.NewGuid() }; Versions.Add(v); return v.Id; }
            public void MarkPublished(Guid enqueteId, Guid versionId) => PublishedVersionId = versionId;
        }

        [Fact] public void Publie_version_suivante()
        {
            var store = new FakeSurveyStore(DraftExemple(), lastVersion: 2);
            var id = new PublishHandler(store, () => T0).Publish(store.EnqueteId);
            var v = store.Versions.Single();
            Assert.Equal(3, v.Numero); Assert.Equal(T0, v.PublieLe);
            Assert.Equal(SurveyJsCompiler.Compile(DraftExemple()), v.Definition);
            Assert.Equal(id, store.PublishedVersionId);
        }

        [Fact] public void Brouillon_invalide_refuse_sans_rien_creer()
        {
            var store = new FakeSurveyStore(DraftSansArabe("sat"), lastVersion: 0);
            var ex = Assert.Throws<PublicationException>(() => new PublishHandler(store, () => T0).Publish(store.EnqueteId));
            Assert.Contains("Question « sat » : libellé arabe manquant.", ex.Erreurs);
            Assert.Empty(store.Versions); Assert.Null(store.PublishedVersionId);
        }
    }
}
