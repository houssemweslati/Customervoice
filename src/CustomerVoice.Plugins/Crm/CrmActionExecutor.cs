using System;
using System.Net;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Responses;
using CustomerVoice.Domain.Retours;
using Microsoft.Xrm.Sdk.Query;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins.Crm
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
            // Client de la réponse : le contact, sinon le compte (réponse « au nom du compte » saisie par un agent).
            var compte = _service.Retrieve(Reponse.Entity, reponseId, new ColumnSet(Reponse.Compte)).GetAttributeValue<EntityReference>(Reponse.Compte);
            var client = contactId != Guid.Empty ? new EntityReference("contact", contactId) : compte;
            switch (action.Type)
            {
                case TypeAction.Incident: return Incident(action, client, titre, description);
                case TypeAction.Tache: return Tache(action, client, titre, description);
                case TypeAction.Notification: return Notification(action, client, titre, description);
                case TypeAction.Retour: return RetourATraiter(action, client, compte, reponseId, titre, description);
                default: throw new InvalidOperationException("Type d'action inconnu : " + action.Type);
            }
        }

        ActionResult Incident(ActionRegle a, EntityReference client, string titre, string description)
        {
            if (client == null) throw new InvalidOperationException("Impossible de créer un incident : la réponse n'a ni contact ni compte.");
            var i = new Entity("incident");
            i["title"] = Texte.Tronquer(titre, Limites.TitreIncident);
            i["description"] = Texte.Tronquer(description, Limites.DescriptionIncident);
            i["customerid"] = client;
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

        ActionResult Tache(ActionRegle a, EntityReference client, string titre, string description)
        {
            var t = new Entity("task");
            t["subject"] = Texte.Tronquer(titre, Limites.SujetActivite);
            t["description"] = Texte.Tronquer(description, Limites.DescriptionIncident);
            if (client != null) t["regardingobjectid"] = client;
            if (a.DestinataireId.HasValue) t["ownerid"] = new EntityReference("systemuser", a.DestinataireId.Value);
            return new ActionResult(_service.Create(t).ToString(), null);
        }

        ActionResult Notification(ActionRegle a, EntityReference client, string titre, string description)
        {
            if (!a.DestinataireId.HasValue) throw new InvalidOperationException("Notification sans destinataire.");
            var e = new Entity("email");
            e["subject"] = Texte.Tronquer(titre, Limites.SujetActivite);
            e["description"] = "<p>" + WebUtility.HtmlEncode(description ?? "").Replace("\n", "<br/>") + "</p>";
            e["to"] = Parties(new EntityReference("systemuser", a.DestinataireId.Value));
            e["from"] = Parties(_expediteur);
            if (client != null) e["regardingobjectid"] = client;
            var id = _service.Create(e);
            try { _service.Execute(new SendEmailRequest { EmailId = id, IssueSend = true, TrackingToken = "" }); }
            catch (Exception ex) { return new ActionResult(id.ToString(), "E-mail créé mais non envoyé : " + ex.Message); }
            return new ActionResult(id.ToString(), null);
        }

        ActionResult RetourATraiter(ActionRegle a, EntityReference client, EntityReference compte, Guid reponseId, string titre, string description)
        {
            if (client == null) throw new InvalidOperationException("Impossible de créer un retour : la réponse n'a ni contact ni compte.");
            var reponse = _service.Retrieve(Reponse.Entity, reponseId, new ColumnSet(Reponse.Version));
            var version = reponse.GetAttributeValue<EntityReference>(Reponse.Version);
            var enquete = version == null ? null
                : _service.Retrieve(EnqueteVersion.Entity, version.Id, new ColumnSet(EnqueteVersion.Enquete)).GetAttributeValue<EntityReference>(EnqueteVersion.Enquete);

            var proprietaire = Proprietaire(a, client);
            var r = new Entity(Retour.Entity);
            r[Retour.Name] = Texte.Tronquer(titre, Limites.TitreIncident);
            r[Retour.Reponse] = new EntityReference(Reponse.Entity, reponseId);
            if (client.LogicalName == "contact") r[Retour.Contact] = client;
            if (compte != null) r[Retour.Compte] = compte;
            if (enquete != null) r[Retour.Enquete] = new EntityReference(Enquete.Entity, enquete.Id);
            r[Retour.Statut] = new OptionSetValue((int)StatutRetour.Nouveau);
            r[Retour.Echeance] = RetourPolicy.Echeance(DateTime.UtcNow, a.DelaiHeures);
            if (proprietaire != null) r["ownerid"] = proprietaire;
            var id = _service.Create(r);

            // Le retour existe : un échec de notification n'est qu'un avertissement (jamais de doublon).
            if (proprietaire == null || proprietaire.LogicalName != "systemuser") return new ActionResult(id.ToString(), null);
            try
            {
                var e = new Entity("email");
                e["subject"] = Texte.Tronquer("Nouveau retour à traiter : " + titre, Limites.SujetActivite);
                e["description"] = "<p>" + WebUtility.HtmlEncode(description ?? "").Replace("\n", "<br/>") + "</p>";
                e["to"] = Parties(proprietaire);
                e["from"] = Parties(_expediteur);
                e["regardingobjectid"] = new EntityReference(Retour.Entity, id);
                var emailId = _service.Create(e);
                _service.Execute(new SendEmailRequest { EmailId = emailId, IssueSend = true, TrackingToken = "" });
                return new ActionResult(id.ToString(), null);
            }
            catch (Exception ex) { return new ActionResult(id.ToString(), "Retour créé mais notification non envoyée : " + ex.Message); }
        }

        /// <summary>Utilisateur ou équipe indiqués par la règle ; à défaut, le propriétaire du client (contact ou compte).</summary>
        EntityReference Proprietaire(ActionRegle a, EntityReference client)
        {
            if (a.AttribueId.HasValue && a.Attribution == Attribution.Utilisateur) return new EntityReference("systemuser", a.AttribueId.Value);
            if (a.AttribueId.HasValue && a.Attribution == Attribution.Equipe) return new EntityReference("team", a.AttribueId.Value);
            return _service.Retrieve(client.LogicalName, client.Id, new ColumnSet("ownerid")).GetAttributeValue<EntityReference>("ownerid");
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
