using System;
using System.Net;
using Enquetes.Domain.Ports;
using Enquetes.Domain.Responses;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;

namespace Enquetes.Plugins.Crm
{
    /// <summary>Exécute les actions des règles : incident (+ file d'attente), tâche, notification par e-mail.</summary>
    public sealed class CrmActionExecutor : IActionExecutor
    {
        readonly IOrganizationService _service;
        readonly EntityReference _expediteur;

        /// <param name="expediteur">Expéditeur des notifications (file configurée ou utilisateur).</param>
        public CrmActionExecutor(IOrganizationService service, EntityReference expediteur) { _service = service; _expediteur = expediteur; }

        public ActionResult Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description)
        {
            switch (action.Type)
            {
                case TypeAction.Incident: return Incident(action, contactId, titre, description);
                case TypeAction.Tache: return Tache(action, contactId, titre, description);
                case TypeAction.Notification: return Notification(action, contactId, titre, description);
                default: throw new InvalidOperationException("Type d'action inconnu : " + action.Type);
            }
        }

        ActionResult Incident(ActionRegle a, Guid contactId, string titre, string description)
        {
            if (contactId == Guid.Empty) throw new InvalidOperationException("Impossible de créer un incident : la réponse n'a pas de contact.");
            var i = new Entity("incident");
            i["title"] = Texte.Tronquer(titre, Limites.TitreIncident);
            i["description"] = Texte.Tronquer(description, Limites.DescriptionIncident);
            i["customerid"] = new EntityReference("contact", contactId);
            if (a.Priorite.HasValue) i["prioritycode"] = new OptionSetValue(a.Priorite.Value);
            var id = _service.Create(i);
            if (!a.FileId.HasValue) return new ActionResult(id.ToString(), null);
            try
            {
                _service.Execute(new AddToQueueRequest { DestinationQueueId = a.FileId.Value, Target = new EntityReference("incident", id) });
                return new ActionResult(id.ToString(), null);
            }
            catch (Exception ex)
            {
                // L'incident existe : surtout ne pas échouer, sinon la règle serait retentée et l'incident dupliqué.
                return new ActionResult(id.ToString(), "Incident créé mais mise en file impossible : " + ex.Message);
            }
        }

        ActionResult Tache(ActionRegle a, Guid contactId, string titre, string description)
        {
            var t = new Entity("task");
            t["subject"] = Texte.Tronquer(titre, Limites.SujetActivite);
            t["description"] = Texte.Tronquer(description, Limites.DescriptionIncident);
            if (contactId != Guid.Empty) t["regardingobjectid"] = new EntityReference("contact", contactId);
            if (a.DestinataireId.HasValue) t["ownerid"] = new EntityReference("systemuser", a.DestinataireId.Value);
            return new ActionResult(_service.Create(t).ToString(), null);
        }

        ActionResult Notification(ActionRegle a, Guid contactId, string titre, string description)
        {
            if (!a.DestinataireId.HasValue) throw new InvalidOperationException("Notification sans destinataire.");
            var e = new Entity("email");
            e["subject"] = Texte.Tronquer(titre, Limites.SujetActivite);
            e["description"] = "<p>" + WebUtility.HtmlEncode(description ?? "").Replace("\n", "<br/>") + "</p>";
            e["to"] = Parties(new EntityReference("systemuser", a.DestinataireId.Value));
            e["from"] = Parties(_expediteur);
            if (contactId != Guid.Empty) e["regardingobjectid"] = new EntityReference("contact", contactId);
            var id = _service.Create(e);
            try { _service.Execute(new SendEmailRequest { EmailId = id, IssueSend = true, TrackingToken = "" }); }
            catch (Exception ex) { return new ActionResult(id.ToString(), "E-mail créé mais non envoyé : " + ex.Message); }
            return new ActionResult(id.ToString(), null);
        }

        static EntityCollection Parties(EntityReference party)
        {
            var p = new Entity("activityparty");
            p["partyid"] = party;
            var c = new EntityCollection();
            c.Entities.Add(p);
            return c;
        }
    }
}
