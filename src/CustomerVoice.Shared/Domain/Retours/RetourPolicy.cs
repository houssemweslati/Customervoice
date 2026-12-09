using System;
using CustomerVoice.Domain.Scoring;

namespace CustomerVoice.Domain.Retours
{
    /// <summary>Valeurs CRM de <c>inet_retour.inet_statut</c>.</summary>
    public enum StatutRetour { Nouveau = 1, EnCours = 2, ClientRappele = 3, Cloture = 4 }

    /// <summary>Règles de traitement d'un retour client (boucle fermée).</summary>
    public static class RetourPolicy
    {
        public const int DelaiParDefautHeures = 24;
        public const string CauseRacineObligatoire = "La cause racine est obligatoire pour clôturer un retour.";

        public static DateTime Echeance(DateTime creeLeUtc, int? delaiHeures)
        {
            return creeLeUtc.AddHours(delaiHeures.HasValue && delaiHeures.Value > 0 ? delaiHeures.Value : DelaiParDefautHeures);
        }

        public static bool DoitEscalader(StatutRetour s, DateTime echeanceUtc, int? escaladeHeures, bool dejaEscalade, DateTime maintenantUtc)
        {
            if (s == StatutRetour.Cloture || dejaEscalade) return false;
            var apres = escaladeHeures.HasValue && escaladeHeures.Value > 0 ? escaladeHeures.Value : 0;
            return maintenantUtc >= echeanceUtc.AddHours(apres);
        }

        /// <summary><c>null</c> si la clôture est permise, sinon le message d'erreur.</summary>
        public static string ValiderCloture(Guid? causeRacineId)
        {
            return causeRacineId.HasValue && causeRacineId.Value != Guid.Empty ? null : CauseRacineObligatoire;
        }

        /// <summary>Note de l'enquête de suivi : CSAT arrondie, sinon NPS brut, sinon rien.</summary>
        public static int? NoteDeSuivi(Scores s)
        {
            if (s == null) return null;
            if (s.CsatNote.HasValue) return (int)Math.Round(s.CsatNote.Value, MidpointRounding.AwayFromZero);
            return s.NpsBrut;
        }
    }
}
