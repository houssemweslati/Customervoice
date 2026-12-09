using System;
using System.Collections.Generic;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;

namespace CustomerVoice.Domain.Ports
{
    /// <summary>Valeurs CRM de <c>inet_regle.inet_typeaction</c>.</summary>
    public enum TypeAction { Incident = 1, Tache = 2, Notification = 3, Retour = 4 }

    /// <summary>Valeurs CRM de <c>inet_regle.inet_attribution</c>.</summary>
    public enum Attribution { ProprietaireContact = 1, Utilisateur = 2, Equipe = 3 }

    public sealed class ActionRegle
    {
        public ActionRegle(TypeAction type, string titreModele, Guid? fileId, int? priorite, Guid? destinataireId,
            int? delaiHeures = null, Attribution attribution = Attribution.ProprietaireContact, Guid? attribueId = null,
            int? escaladeHeures = null, Guid? escaladeUtilisateurId = null)
        {
            Type = type; TitreModele = titreModele; FileId = fileId; Priorite = priorite; DestinataireId = destinataireId;
            DelaiHeures = delaiHeures; Attribution = attribution; AttribueId = attribueId;
            EscaladeHeures = escaladeHeures; EscaladeUtilisateurId = escaladeUtilisateurId;
        }

        /// <summary>Retour à traiter : délai de traitement (SLA) en heures.</summary>
        public int? DelaiHeures { get; }
        public Attribution Attribution { get; }
        /// <summary>Utilisateur ou équipe selon <see cref="Attribution"/>.</summary>
        public Guid? AttribueId { get; }
        public int? EscaladeHeures { get; }
        public Guid? EscaladeUtilisateurId { get; }

        public TypeAction Type { get; }
        /// <summary>Titre avec les marqueurs <c>{contact}</c> et <c>{enquete}</c>.</summary>
        public string TitreModele { get; }
        public Guid? FileId { get; }
        public int? Priorite { get; }
        public Guid? DestinataireId { get; }
    }

    public sealed class RegleActive
    {
        public RegleActive(Guid id, string nom, RegleConditions conditions, ActionRegle action)
        { Id = id; Nom = nom; Conditions = conditions; Action = action; }

        public Guid Id { get; }
        public string Nom { get; }
        /// <summary><c>null</c> si les conditions stockées sont illisibles (la règle est alors journalisée en erreur).</summary>
        public RegleConditions Conditions { get; }
        public ActionRegle Action { get; }
    }

    public sealed class ResponseContext
    {
        public ResponseContext(Guid reponseId, Guid contactId, string nomContact, string nomEnquete,
            IReadOnlyList<QuestionDefinition> questions, ResponseData data, Guid enqueteId,
            bool ignorerRegles = false, Guid? retourId = null)
        {
            ReponseId = reponseId; ContactId = contactId; NomContact = nomContact; NomEnquete = nomEnquete;
            Questions = questions; Data = data; EnqueteId = enqueteId; IgnorerRegles = ignorerRegles; RetourId = retourId;
        }

        /// <summary>Réponse de démonstration (ou historique) : scores calculés, règles jamais exécutées.</summary>
        public bool IgnorerRegles { get; }
        /// <summary>Retour à traiter dont cette réponse est l'enquête de suivi, le cas échéant.</summary>
        public Guid? RetourId { get; }

        public Guid ReponseId { get; }
        public Guid ContactId { get; }
        public string NomContact { get; }
        public string NomEnquete { get; }
        public IReadOnlyList<QuestionDefinition> Questions { get; }
        public ResponseData Data { get; }
        public Guid EnqueteId { get; }
    }

    public enum ResultatReservation { Reservee, DejaTraitee }

    public interface IResponseStore
    {
        ResponseContext Load(Guid reponseId);
        void SaveScores(Guid reponseId, Scores s);
        IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId);

        /// <summary>
        /// Réserve le couple (règle, réponse) AVANT d'agir : crée la ligne de journal « En cours », unique par clé alternative.
        /// <see cref="ResultatReservation.DejaTraitee"/> si une ligne existe déjà en cours ou en succès (autre tâche, relance) ;
        /// une ligne en erreur est reprise (nouvelle tentative).
        /// </summary>
        ResultatReservation TryClaim(Guid regleId, Guid reponseId);

        /// <summary>Clôt la ligne réservée : succès (avec l'enregistrement créé et un éventuel avertissement) ou erreur.</summary>
        void Complete(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string message);

        /// <summary>Note de l'enquête de suivi, portée sur le retour à traiter.</summary>
        void SetFollowUpNote(Guid retourId, int note);
    }

    /// <summary>Résultat d'une action : l'enregistrement créé et, le cas échéant, un avertissement (ex. mise en file impossible).</summary>
    public sealed class ActionResult
    {
        public ActionResult(string enregistrementCree, string avertissement) { EnregistrementCree = enregistrementCree; Avertissement = avertissement; }
        public string EnregistrementCree { get; }
        public string Avertissement { get; }
    }

    public interface IActionExecutor
    {
        /// <summary>
        /// Exécute l'action. Ne lève d'exception que si rien n'a été créé ; un échec secondaire après création
        /// devient un avertissement, pour que l'action ne soit jamais rejouée.
        /// </summary>
        ActionResult Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description);
    }
}
