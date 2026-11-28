using System;
using System.Net;
using Enquetes.Domain.Ports;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;

namespace Enquetes.Plugins.Crm
{
    /// <summary>Exécute les actions des règles : incident (+ file d'attente), tâche, notification par e-mail.</summary>
    public sealed class CrmActionExecutor : IActionExecutor
    {
        readonly IOrganizationService _service;
        readonly Guid _expediteurId;

        public CrmActionExecutor(IOrganizationService service, Guid expediteurId) { _service = service; _expediteurId = expediteurId; }

        public string Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description)
        {
            switch (action.Type)
            {
                case TypeAction.Incident: return Incident(action, contactId, titre, description);
                case TypeAction.Tache: return Tache(action, contactId, titre, description);
                case TypeAction.Notification: return Notification(action, contactId, titre, description);
                default: throw new InvalidOperationException("Type d'action inconnu : " + action.Type);
            }
        }

        string Incident(ActionRegle a, Guid contactId, string titre, string description)
        {
            if (contactId == Guid.Empty) throw new InvalidOperationException("Impossible de créer un incident : la réponse n'a pas de contact.");
            var i = new Entity("incident");
            i["title"] = titre;
            i["description"] = description;
            i["customerid"] = new EntityReference("contact", contactId);
            if (a.Priorite.HasValue) i["prioritycode"] = new OptionSetValue(a.Priorite.Value);
            var id = _service.Create(i);
            if (a.FileId.HasValue)
                _service.Execute(new AddToQueueRequest { DestinationQueueId = a.FileId.Value, Target = new EntityReference("incident", id) });
            return id.ToString();
        }

        string Tache(ActionRegle a, Guid contactId, string titre, string description)
        {
            var t = new Entity("task");
            t["subject"] = titre;
            t["description"] = description;
            if (contactId != Guid.Empty) t["regardingobjectid"] = new EntityReference("contact", contactId);
            if (a.DestinataireId.HasValue) t["ownerid"] = new EntityReference("systemuser", a.DestinataireId.Value);
            return _service.Create(t).ToString();
        }

        string Notification(ActionRegle a, Guid contactId, string titre, string description)
        {
            if (!a.DestinataireId.HasValue) throw new InvalidOperationException("Notification sans destinataire.");
            var e = new Entity("email");
            e["subject"] = titre;
            e["description"] = "<p>" + WebUtility.HtmlEncode(description ?? "").Replace("\n", "<br/>") + "</p>";
            e["to"] = Parties(new EntityReference("systemuser", a.DestinataireId.Value));
            e["from"] = Parties(new EntityReference("systemuser", _expediteurId));
            if (contactId != Guid.Empty) e["regardingobjectid"] = new EntityReference("contact", contactId);
            var id = _service.Create(e);
            _service.Execute(new SendEmailRequest { EmailId = id, IssueSend = true, TrackingToken = "" });
            return id.ToString();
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
