using System;
using System.Linq;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Domain.Variables;
using CustomerVoice.Plugins.Crm;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Plugins
{
    /// <summary>
    /// Create de inet_invitation. Pré-opération (20) : statut, motif, version, hash, expiration et variables.
    /// Post-opération (40) : si « Envoyée », e-mail depuis le modèle de l'enquête, avec le lien, puis envoi ;
    /// sauf « Ignorée », date de dernière sollicitation du contact.
    /// Update de inet_invitation filtré sur inet_demanderelance. Pré-opération (20) : nouveau jeton si la relance est permise,
    /// déclencheur toujours remis à non. Post-opération (40) : e-mail « Rappel : ».
    /// Le jeton brut ne transite que par SharedVariables, jamais en base.
    /// </summary>
    public sealed class InvitationPlugin : PluginBase
    {
        const string VarLien = "enquetes.lien";
        const string PreImage = "PreImage";
        const int PreOperation = 20, PostOperation = 40;

        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            var target = context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as Entity : null;
            if (target == null || target.LogicalName != Invitation.Entity) return;

            if (context.MessageName == "Create")
            {
                if (context.Stage == PreOperation) Prepare(context, system, target);
                else if (context.Stage == PostOperation) AfterCreate(context, service, system, target);
            }
            else if (context.MessageName == "Update")
            {
                if (context.Stage == PreOperation) PrepareRelance(context, system, target);
                else if (context.Stage == PostOperation) AfterRelance(context, service, system, target);
            }
        }

        static void AfterCreate(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, Entity target)
        {
            var statut = CrmMapping.Option(target, Invitation.Statut, (int)StatutInvitation.Creee);
            if (statut != (int)StatutInvitation.Ignoree)
            {
                var contact = target.GetAttributeValue<EntityReference>(Invitation.Contact);
                var maj = new Entity(ContactCols.Entity, contact.Id);
                maj[ContactCols.DerniereSollicitation] = DateTime.UtcNow;
                system.Update(maj);
            }
            SendEmail(context, service, system, target, target.GetAttributeValue<EntityReference>(Invitation.Contact),
                target.GetAttributeValue<EntityReference>(Invitation.Enquete), target.GetAttributeValue<string>(Invitation.Variables), null);
        }

        static void PrepareRelance(IPluginExecutionContext context, IOrganizationService system, Entity target)
        {
            if (!target.Contains(Invitation.DemandeRelance)) return;
            bool demandee = target.GetAttributeValue<bool>(Invitation.DemandeRelance);
            target[Invitation.DemandeRelance] = false;   // toujours remis à non
            if (!demandee) return;

            var avant = Avant(context, system, new ColumnSet(Invitation.Statut, Invitation.NbRelances, Invitation.Enquete,
                Invitation.Contact, Invitation.Expiration));
            var enquete = avant.GetAttributeValue<EntityReference>(Invitation.Enquete);
            var contact = avant.GetAttributeValue<EntityReference>(Invitation.Contact);
            if (enquete == null || contact == null) return;
            var statut = (StatutInvitation)CrmMapping.Option(avant, Invitation.Statut, (int)StatutInvitation.Creee);
            RelancePreparation r;
            try
            {
                r = new InvitationHandler(new CrmInvitationStore(system), () => DateTime.UtcNow)
                    .PrepareRelance(enquete.Id, contact.Id, statut, CrmMapping.Int(avant, Invitation.NbRelances, 0),
                        avant.GetAttributeValue<DateTime?>(Invitation.Expiration));
            }
            catch (InvalidOperationException ex) { throw new InvalidPluginExecutionException(ex.Message); }
            if (!r.Envoyer) return;

            target[Invitation.JetonHash] = r.JetonHash;
            target[Invitation.Expiration] = r.ExpirationUtc;
            target[Invitation.NbRelances] = r.NbRelances;
            target[Invitation.DerniereRelance] = DateTime.UtcNow;
            context.SharedVariables[VarLien] = r.Lien;
        }

        static void AfterRelance(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, Entity target)
        {
            if (!context.SharedVariables.Contains(VarLien)) return;
            var inv = system.Retrieve(Invitation.Entity, context.PrimaryEntityId,
                new ColumnSet(Invitation.Contact, Invitation.Enquete, Invitation.Variables));
            SendEmail(context, service, system, target, inv.GetAttributeValue<EntityReference>(Invitation.Contact),
                inv.GetAttributeValue<EntityReference>(Invitation.Enquete), inv.GetAttributeValue<string>(Invitation.Variables), "Rappel : ");
        }

        /// <summary>Image avant enregistrée sur l'étape, sinon lecture.</summary>
        static Entity Avant(IPluginExecutionContext context, IOrganizationService system, ColumnSet colonnes)
        {
            if (context.PreEntityImages.Contains(PreImage))
            {
                var image = context.PreEntityImages[PreImage];
                if (colonnes.Columns.All(image.Contains)) return image;
            }
            return system.Retrieve(Invitation.Entity, context.PrimaryEntityId, colonnes);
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
            try { p = new InvitationHandler(store, () => DateTime.UtcNow).Prepare(enquete.Id, contact.Id, canal, target.GetAttributeValue<EntityReference>(Invitation.Retour) != null); }
            catch (InvalidOperationException ex) { throw new InvalidPluginExecutionException(ex.Message); }

            // Variables figées à la création : le portail et le questionnaire agent les reprennent telles quelles.
            var objetLie = target.GetAttributeValue<EntityReference>(Invitation.ObjetLie);
            var incidentId = objetLie != null && objetLie.LogicalName == "incident" ? objetLie.Id : (Guid?)null;
            target[Invitation.Variables] = InvitationVariables.ToJson(store.LoadVariables(enquete.Id, contact.Id, incidentId));

            // Compte du contact (société parente) si l'appelant ne l'a pas indiqué : scores et suivi par compte.
            if (target.GetAttributeValue<EntityReference>(Invitation.Compte) == null)
            {
                var compte = CrmMapping.CompteDuContact(system, contact.Id);
                if (compte != null) target[Invitation.Compte] = compte;
            }

            target[Invitation.Canal] = new OptionSetValue(CrmMapping.Canal(canal));
            target[Invitation.Statut] = new OptionSetValue((int)p.Statut);
            target[Invitation.Version] = new EntityReference(EnqueteVersion.Entity, p.VersionId);
            target[Invitation.JetonHash] = p.JetonHash;
            target[Invitation.Expiration] = p.ExpirationUtc;
            if (p.Motif != MotifIgnore.Aucun) target[Invitation.MotifIgnore] = new OptionSetValue((int)p.Motif);
            if (p.Lien != null) context.SharedVariables[VarLien] = p.Lien;
        }

        static void SendEmail(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, Entity target,
            EntityReference contact, EntityReference enquete, string variablesJson, string prefixeObjet)
        {
            if (!context.SharedVariables.Contains(VarLien)) return;
            var lien = (string)context.SharedVariables[VarLien];
            // Ne jamais laisser le lien (jeton brut) se propager aux pipelines enfants ou aux tâches asynchrones.
            context.SharedVariables.Remove(VarLien);

            // E-mail créé et envoyé en SYSTEM : l'appelant peut être le compte du Service Enquêtes (rôle Portail, sans droit e-mail).
            service = system;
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
                email["description"] = EmailLink.MarqueurLogo + "<p>Bonjour,</p><p>Merci de prendre deux minutes pour répondre à notre enquête :</p>" + EmailLink.Marqueur;
            }

            var variables = InvitationVariables.FromJson(variablesJson);
            email["subject"] = VariableTemplate.Sujet(prefixeObjet, email.GetAttributeValue<string>("subject"), variables, Limites.SujetActivite);
            email["description"] = EmailLink.Insert(VariableTemplate.ApplyToHtml(email.GetAttributeValue<string>("description"), variables), lien, enquete.Id);
            email["to"] = Parties(contact);
            email["from"] = Parties(CrmConfiguration.Expediteur(system, new EntityReference("systemuser", context.InitiatingUserId)));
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
