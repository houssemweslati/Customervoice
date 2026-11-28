using System;
using System.Collections.Generic;
using Enquetes.Domain.Model;
using Enquetes.Domain.Rules;
using Enquetes.Domain.Scoring;

namespace Enquetes.Domain.Ports
{
    /// <summary>Valeurs CRM de <c>new_regle.new_typeaction</c>.</summary>
    public enum TypeAction { Incident = 1, Tache = 2, Notification = 3 }

    public sealed class ActionRegle
    {
        public ActionRegle(TypeAction type, string titreModele, Guid? fileId, int? priorite, Guid? destinataireId)
        { Type = type; TitreModele = titreModele; FileId = fileId; Priorite = priorite; DestinataireId = destinataireId; }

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
            IReadOnlyList<QuestionDefinition> questions, ResponseData data, Guid enqueteId)
        {
            ReponseId = reponseId; ContactId = contactId; NomContact = nomContact; NomEnquete = nomEnquete;
            Questions = questions; Data = data; EnqueteId = enqueteId;
        }

        public Guid ReponseId { get; }
        public Guid ContactId { get; }
        public string NomContact { get; }
        public string NomEnquete { get; }
        public IReadOnlyList<QuestionDefinition> Questions { get; }
        public ResponseData Data { get; }
        public Guid EnqueteId { get; }
    }

    public interface IResponseStore
    {
        ResponseContext Load(Guid reponseId);
        void SaveScores(Guid reponseId, Scores s);
        IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId);
        bool AlreadySucceeded(Guid regleId, Guid reponseId);
        void LogExecution(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string erreur);
    }

    public interface IActionExecutor
    {
        /// <summary>Exécute l'action et renvoie l'ID de l'enregistrement créé (ou de l'e-mail envoyé).</summary>
        string Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description);
    }
}
