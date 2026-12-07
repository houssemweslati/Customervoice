using System;
using Enquetes.Domain.Invitations;
using Enquetes.Domain.Variables;
using Enquetes.Plugins.Crm;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Enquetes.Plugins
{
    /// <summary>
    /// Create de inet_invitation. Pré-opération (20) : statut, version, hash et expiration.
    /// Post-opération (40), si « Envoyée » : e-mail depuis le modèle de l'enquête, avec le lien, puis envoi.
    /// Le jeton brut ne transite que par SharedVariables, jamais en base.
    /// </summary>
    public sealed class InvitationPlugin : PluginBase
    {
        const string VarLien = "enquetes.lien";
        const int PreOperation = 20, PostOperation = 40;

        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            if (context.MessageName != "Create") return;
            var target = context.InputParameters["Target"] as Entity;
            if (target == null || target.LogicalName != Invitation.Entity) return;

            if (context.Stage == PreOperation) Prepare(context, system, target);
            else if (context.Stage == PostOperation) SendEmail(context, service, system, target);
        }

        static void Prepare(IPluginExecutionContext context, IOrganizationService system, Entity target)
        {
            var enquete = target.GetAttributeValue<EntityReference>(Invitation.Enquete);
            var contact = target.GetAttributeValue<EntityReference>(Invitation.Contact);
            if (enquete == null) throw new InvalidPluginExecutionException("L'invitation doit indiquer une enquête.");
            if (contact == null) throw new InvalidPluginExecutionException("L'invitation doit indiquer un contact.");

            var canal = CrmMapping.Canal(CrmMapping.Option(target, Invitation.Canal, Invitation.CanalEmail));
            var store = new CrmInvitationStore(system);
            InvitationPreparation p;
            try { p = new InvitationHandler(store, () => DateTime.UtcNow).Prepare(enquete.Id, contact.Id, canal); }
            catch (InvalidOperationException ex) { throw new InvalidPluginExecutionException(ex.Message); }

            // Variables figées à la création : le portail et le questionnaire agent les reprennent telles quelles.
            var objetLie = target.GetAttributeValue<EntityReference>(Invitation.ObjetLie);
            var incidentId = objetLie != null && objetLie.LogicalName == "incident" ? objetLie.Id : (Guid?)null;
            target[Invitation.Variables] = InvitationVariables.ToJson(store.LoadVariables(enquete.Id, contact.Id, incidentId));

            target[Invitation.Canal] = new OptionSetValue(CrmMapping.Canal(canal));
            target[Invitation.Statut] = new OptionSetValue((int)p.Statut);
            target[Invitation.Version] = new EntityReference(EnqueteVersion.Entity, p.VersionId);
            target[Invitation.JetonHash] = p.JetonHash;
            target[Invitation.Expiration] = p.ExpirationUtc;
            if (p.Lien != null) context.SharedVariables[VarLien] = p.Lien;
        }

        static void SendEmail(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, Entity target)
        {
            if (!context.SharedVariables.Contains(VarLien)) return;
            var lien = (string)context.SharedVariables[VarLien];
            // Ne jamais laisser le lien (jeton brut) se propager aux pipelines enfants ou aux tâches asynchrones.
            context.SharedVariables.Remove(VarLien);
            var contact = target.GetAttributeValue<EntityReference>(Invitation.Contact);
            var enquete = target.GetAttributeValue<EntityReference>(Invitation.Enquete);

            var reglages = service.Retrieve(Enquete.Entity, enquete.Id, new ColumnSet(Enquete.ModeleEmail, Enquete.Name));
            Guid modeleId;
            Entity email;
            if (Guid.TryParse(reglages.GetAttributeValue<string>(Enquete.ModeleEmail), out modeleId))
            {
                var res = (InstantiateTemplateResponse)service.Execute(new InstantiateTemplateRequest
                {
                    TemplateId = modeleId, ObjectType = "contact", ObjectId = contact.Id,
                });
                email = res.EntityCollection.Entities[0];
            }
            else
            {
                email = new Entity("email");
                email["subject"] = "Votre avis nous intéresse — " + reglages.GetAttributeValue<string>(Enquete.Name);
                email["description"] = "<p>Bonjour,</p><p>Merci de prendre deux minutes pour répondre à notre enquête :</p>" + EmailLink.Marqueur;
            }

            var variables = InvitationVariables.FromJson(target.GetAttributeValue<string>(Invitation.Variables));
            email["subject"] = VariableTemplate.ApplyToText(email.GetAttributeValue<string>("subject"), variables);
            email["description"] = EmailLink.Insert(VariableTemplate.ApplyToText(email.GetAttributeValue<string>("description"), variables), lien);
            email["to"] = Parties(contact);
            email["from"] = Parties(CrmConfiguration.Expediteur(system, new EntityReference("systemuser", context.UserId)));
            email["regardingobjectid"] = new EntityReference(Invitation.Entity, context.PrimaryEntityId);
            var emailId = service.Create(email);
            service.Execute(new SendEmailRequest { EmailId = emailId, IssueSend = true, TrackingToken = "" });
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
