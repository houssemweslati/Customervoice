using System;

namespace CustomerVoice.Domain.Invitations
{
    /// <summary>Anti-sollicitation : pas de nouvelle enquête par e-mail avant <c>delaiJours</c> jours.</summary>
    public static class SolicitationPolicy
    {
        public static bool PeutSolliciter(DateTime? derniereSollicitationUtc, int delaiJours, DateTime maintenantUtc)
        {
            if (delaiJours <= 0 || !derniereSollicitationUtc.HasValue) return true;
            return maintenantUtc - derniereSollicitationUtc.Value >= TimeSpan.FromDays(delaiJours);
        }
    }
}
