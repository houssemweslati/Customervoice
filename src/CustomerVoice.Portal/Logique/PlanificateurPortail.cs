using System;
using CustomerVoice.Crm;
using CustomerVoice.Taches;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>
    /// Tâches de fond exécutées par le portail à chaque passage de son minuteur (1 min) :
    /// campagnes (lancement, envoi par lots dans la plage horaire, relances, fin), rebonds et expirations, escalades, anonymisation.
    /// Seul planificateur de la solution (ni workflow ni Custom API). Un seul portail doit tourner (pas de ferme web).
    /// </summary>
    public sealed class PlanificateurPortail
    {
        readonly IEnquetesStore _store; readonly Func<DateTime> _maintenant; readonly TimeZoneInfo _fuseau;

        public PlanificateurPortail(IEnquetesStore store, Func<DateTime> maintenant, string fuseau)
        {
            _store = store; _maintenant = maintenant;
            try { _fuseau = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(fuseau) ? "W. Central Africa Standard Time" : fuseau); }
            catch (TimeZoneNotFoundException) { _fuseau = TimeZoneInfo.Utc; }
            catch (InvalidTimeZoneException) { _fuseau = TimeZoneInfo.Utc; }
        }

        /// <summary>Renvoie la dernière erreur (pour la supervision) ou null.</summary>
        public string Executer()
        {
            string erreur = null;
            Action<string, Action> etape = (nom, a) => { try { a(); } catch (Exception e) { erreur = nom + " : " + e.Message; } };
            etape("Campagnes", () => { var e = new CampagneRunner(_store, _maintenant, _fuseau, 50).Executer(); if (e != null) erreur = e; });
            etape("Invitations", () => new SuiviInvitations(_store, _maintenant).Executer());
            etape("Escalades", () => new EscaladeRunner(_store, _maintenant).Executer());
            etape("Anonymisation", () => new AnonymisationRunner(_store, _maintenant).Executer(_store.Configuration(), 200));
            return erreur;
        }
    }
}
