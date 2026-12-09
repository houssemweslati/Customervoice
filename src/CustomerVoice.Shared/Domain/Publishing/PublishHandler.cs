using System;
using System.Collections.Generic;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Ports;

namespace CustomerVoice.Domain.Publishing
{
    /// <summary>Publication refusée ; <see cref="Erreurs"/> liste les problèmes, chacun nommant sa question.</summary>
    public sealed class PublicationException : Exception
    {
        public PublicationException(IReadOnlyList<string> erreurs) : base(string.Join("\n", erreurs)) { Erreurs = erreurs; }
        public IReadOnlyList<string> Erreurs { get; }
    }

    /// <summary>Valide le brouillon puis le fige dans une nouvelle version (jamais modifiée ensuite).</summary>
    public sealed class PublishHandler
    {
        readonly ISurveyStore _store;
        readonly Func<DateTime> _utcNow;

        public PublishHandler(ISurveyStore store, Func<DateTime> utcNow) { _store = store; _utcNow = utcNow; }

        public Guid Publish(Guid enqueteId)
        {
            var draft = _store.LoadDraft(enqueteId);
            var erreurs = PublicationValidator.Validate(draft);
            if (erreurs.Count > 0) throw new PublicationException(erreurs);

            var numero = _store.LastVersionNumber(enqueteId) + 1;
            var versionId = _store.CreateVersion(enqueteId, numero,
                SurveyJsCompiler.Compile(draft), SnapshotJson.Serialize(draft.Questions), _utcNow());
            _store.MarkPublished(enqueteId, versionId);
            return versionId;
        }
    }
}
