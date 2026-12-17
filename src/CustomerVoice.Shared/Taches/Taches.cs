using System;
using System.Collections.Generic;
using System.Linq;
using CustomerVoice.Crm;
using CustomerVoice.Domain.Retours;

namespace CustomerVoice.Taches
{
    /// <summary>Règles des campagnes, sans accès au CRM.</summary>
    public static class RegleCampagne
    {
        public static bool DansPlage(DateTime heureLocale, int debut, int fin) { return heureLocale.Hour >= debut && heureLocale.Hour < fin; }

        /// <summary>Canal d'une cible : e-mail si demandé et adresse connue, sinon appel si demandé ; null = exclue.</summary>
        public static int? Canal(ContactCible c, string canaux)
        {
            var l = (canaux ?? "").Split(',').Select(x => x.Trim()).ToList();
            if (l.Contains("email") && !string.IsNullOrWhiteSpace(c.Email)) return Statuts.CanalEmail;
            if (l.Contains("telephone")) return Statuts.CanalTelephone;
            return null;
        }

        /// <summary>1re relance à J+r1, 2e à J+r2 (depuis l'invitation), sur une invitation e-mail Envoyée ou Ouverte et encore valide.</summary>
        public static bool RelanceDue(InvitationInfo i, CampagneInfo c, DateTime maintenant)
        {
            if (i.Canal != Statuts.CanalEmail || (i.Statut != Statuts.InvEnvoyee && i.Statut != Statuts.InvOuverte)) return false;
            if (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= maintenant) return false;
            if (i.NbRelances == 0 && c.Relance1Jours > 0) return maintenant >= i.CreeLe.AddDays(c.Relance1Jours);
            if (i.NbRelances == 1 && c.Relance1Jours > 0 && c.Relance2Jours > c.Relance1Jours) return maintenant >= i.CreeLe.AddDays(c.Relance2Jours);
            return false;
        }

        static readonly int[] Finals = { Statuts.InvRepondue, Statuts.InvExpiree, Statuts.InvRebond, Statuts.InvIgnoree, Statuts.InvRefus, Statuts.InvInjoignable };

        /// <summary>Terminée quand toutes les cibles ont leur invitation et que chacune est finie ou que son lien a expiré.</summary>
        public static bool Terminee(IList<InvitationInfo> invitations, bool toutesCreees, DateTime maintenant)
        {
            return toutesCreees && invitations.All(i => Finals.Contains(i.Statut) || (i.ExpirationUtc.HasValue && i.ExpirationUtc.Value <= maintenant)
                || (i.Canal == Statuts.CanalTelephone && i.Statut != Statuts.InvCreee));
        }

        public static Dictionary<string, object> Compteurs(int cibles, int sansCanal, IList<InvitationInfo> inv, int partielles, int desinscrits)
        {
            Func<Func<InvitationInfo, bool>, int> n = f => inv.Count(f);
            return new Dictionary<string, object>
            {
                { "inet_nbcibles", cibles },
                { "inet_nbexclus", sansCanal + n(i => i.Statut == Statuts.InvIgnoree) },
                { "inet_nbenvoyes", n(i => i.Statut == Statuts.InvEnvoyee || i.Statut == Statuts.InvOuverte || i.Statut == Statuts.InvRepondue || i.Statut == Statuts.InvExpiree
                    || i.Statut == Statuts.InvRebond || (i.Canal == Statuts.CanalTelephone && i.Statut != Statuts.InvIgnoree)) },
                { "inet_nbouverts", n(i => i.OuvertLe != null || i.CliqueLe != null || i.Statut == Statuts.InvOuverte || i.Statut == Statuts.InvRepondue) },
                { "inet_nbcommences", partielles + n(i => i.Statut == Statuts.InvRepondue) },
                { "inet_nbtermines", n(i => i.Statut == Statuts.InvRepondue) },
                { "inet_nbrebonds", n(i => i.Statut == Statuts.InvRebond) },
                { "inet_nbdesinscrits", desinscrits },
            };
        }
    }

    /// <summary>Lance, envoie par lots dans la plage horaire, relance, compte et termine les campagnes. Renvoie la dernière erreur ou null.</summary>
    public sealed class CampagneRunner
    {
        readonly IEnquetesStore _store; readonly Func<DateTime> _maintenant; readonly TimeZoneInfo _fuseau; readonly int _lot;

        /// <param name="lot">Invitations créées par passage et par campagne (le bac à sable limite une exécution à 2 minutes).</param>
        public CampagneRunner(IEnquetesStore store, Func<DateTime> maintenant, TimeZoneInfo fuseau, int lot = 50)
        { _store = store; _maintenant = maintenant; _fuseau = fuseau; _lot = lot; }

        public string Executer()
        {
            string derniere = null;
            foreach (var c in _store.CampagnesActives())
            {
                try { Traiter(c); }
                catch (Exception e) { derniere = "Campagne « " + c.Nom + " » : " + e.Message; }
            }
            return derniere;
        }

        void Traiter(CampagneInfo c)
        {
            var now = _maintenant();
            var local = TimeZoneInfo.ConvertTimeFromUtc(now, _fuseau);
            if (c.Statut == Statuts.CampPlanifiee)
            {
                if (c.EnvoiLe == null || c.EnvoiLe > now) return;
                if (string.IsNullOrWhiteSpace(c.FetchXml)) throw new InvalidOperationException("la requête de la cible est vide (replanifier la campagne).");
            }
            var cibles = _store.Cibles(c.FetchXml);
            var invitations = _store.InvitationsDeCampagne(c.Id);
            // Une vue vide n'est pas une campagne finie : souvent une vue « Mes contacts » exécutée avec le compte du portail.
            if (cibles.Count == 0 && invitations.Count == 0)
                throw new InvalidOperationException("la vue ne renvoie aucun contact actif (vue vide, comptes sans contact principal, filtre « Mes contacts », ou droits de lecture du compte du portail) — "
                    + _store.DiagnosticCible() + ".");
            if (c.Statut == Statuts.CampPlanifiee) _store.MajCampagne(c.Id, new Dictionary<string, object> { { "inet_statut", Statuts.CampEnCours } });
            var dejaInvites = new HashSet<Guid>(invitations.Where(i => i.ContactId.HasValue).Select(i => i.ContactId.Value));
            var restantes = cibles.Where(x => !dejaInvites.Contains(x.Id)).ToList();
            var sansCanal = restantes.Count(x => RegleCampagne.Canal(x, c.Canaux) == null);
            var aCreer = restantes.Where(x => RegleCampagne.Canal(x, c.Canaux) != null).ToList();
            var dansPlage = RegleCampagne.DansPlage(local, c.HeureDebut, c.HeureFin);
            if (dansPlage)
            {
                foreach (var x in aCreer.Take(_lot)) _store.CreerInvitation(c.EnqueteId, x.Id, RegleCampagne.Canal(x, c.Canaux).Value, c.Id, x.CompteId);
                foreach (var i in invitations.Where(i => RegleCampagne.RelanceDue(i, c, now)).Take(_lot)) _store.DemanderRelance(i.Id);
                if (aCreer.Count > 0) invitations = _store.InvitationsDeCampagne(c.Id);
            }
            var toutesCreees = aCreer.Count <= (dansPlage ? _lot : 0);
            var colonnes = RegleCampagne.Compteurs(cibles.Count, sansCanal, invitations, _store.ReponsesPartielles(c.Id), _store.DesinscritsDepuis(c.Id, c.EnvoiLe ?? now));
            if (RegleCampagne.Terminee(invitations, toutesCreees, now) && (invitations.Count > 0 || cibles.Count == sansCanal)) colonnes["inet_statut"] = Statuts.CampTerminee;
            _store.MajCampagne(c.Id, colonnes);
        }
    }

    /// <summary>Rebonds (e-mail d'invitation en échec → Rebond) et expiration des liens (→ Expirée).</summary>
    public sealed class SuiviInvitations
    {
        readonly IEnquetesStore _store; readonly Func<DateTime> _maintenant;
        public SuiviInvitations(IEnquetesStore store, Func<DateTime> maintenant) { _store = store; _maintenant = maintenant; }

        /// <summary>Renvoie le nombre d'invitations modifiées.</summary>
        public int Executer()
        {
            var now = _maintenant();
            var n = 0;
            foreach (var id in _store.InvitationsAvecEmailEchoue(now.AddDays(-2))) { _store.ChangerStatutInvitation(id, Statuts.InvRebond); n++; }
            foreach (var id in _store.InvitationsExpirees(now)) { _store.ChangerStatutInvitation(id, Statuts.InvExpiree); n++; }
            return n;
        }
    }

    /// <summary>Escalade des retours : non clôturé, pas encore escaladé, échéance + délai de la règle dépassés. Une seule fois par retour.</summary>
    public sealed class EscaladeRunner
    {
        readonly IEnquetesStore _store; readonly Func<DateTime> _maintenant;
        public EscaladeRunner(IEnquetesStore store, Func<DateTime> maintenant) { _store = store; _maintenant = maintenant; }

        public int Executer()
        {
            var n = 0;
            var now = _maintenant();
            foreach (var r in _store.RetoursOuvertsNonEscalades())
            {
                if (now < r.EcheanceUtc) continue;
                var regle = r.ReponseId.HasValue ? _store.RegleEscalade(r.ReponseId.Value) : null;
                if (regle == null || regle.Heures == null) continue;
                if (!RetourPolicy.DoitEscalader((StatutRetour)r.Statut, r.EcheanceUtc, regle.Heures, r.Escalade, now)) continue;
                _store.Escalader(r.Id, regle.UtilisateurId);
                n++;
                if (regle.UtilisateurId.HasValue)
                {
                    try { _store.Notifier(regle.UtilisateurId.Value, r.Id, "Retour escaladé : " + r.Nom, "Le retour « " + r.Nom + " » a dépassé son délai de traitement et vous a été attribué."); }
                    catch (Exception) { /* le retour est escaladé ; la notification n'est qu'un plus */ }
                }
            }
            return n;
        }
    }

    /// <summary>Anonymisation des réponses plus anciennes que la durée de conservation (si activée).</summary>
    public sealed class AnonymisationRunner
    {
        readonly IEnquetesStore _store; readonly Func<DateTime> _maintenant;
        public AnonymisationRunner(IEnquetesStore store, Func<DateTime> maintenant) { _store = store; _maintenant = maintenant; }

        public int Executer(ConfigurationInfo cfg, int max = 200)
        {
            if (!cfg.AnonymisationAuto || cfg.ConservationMois <= 0) return 0;
            var ids = _store.ReponsesAAnonymiser(_maintenant().AddMonths(-cfg.ConservationMois), max);
            foreach (var id in ids) _store.Anonymiser(id);
            return ids.Count;
        }
    }
}
