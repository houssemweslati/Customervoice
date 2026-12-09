using System;
using CustomerVoice.Domain.Model;

namespace CustomerVoice.Domain.Ports
{
    /// <summary>Accès aux enquêtes et versions (implémenté par le CRM dans les plugins, par une imitation dans les tests).</summary>
    public interface ISurveyStore
    {
        SurveyDraft LoadDraft(Guid enqueteId);
        /// <summary>Numéro de la dernière version publiée, 0 si aucune.</summary>
        int LastVersionNumber(Guid enqueteId);
        Guid CreateVersion(Guid enqueteId, int numero, string definition, string instantane, DateTime publieLeUtc);
        void MarkPublished(Guid enqueteId, Guid versionId);
    }
}
