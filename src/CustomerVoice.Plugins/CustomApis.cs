using System;
using CustomerVoice.Plugins.Crm;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins
{
    // Custom APIs (Dataverse online, et on-prem quand la table customapi existe). Elles ne dupliquent aucune règle :
    // elles passent par les mêmes déclencheurs que les web resources, donc par les plugins déjà enregistrés
    // (publication, invitation, relance). Pratiques depuis Power Automate ou une autre application.

    /// <summary>
    /// inet_PublierEnquete — entrée EnqueteId (Guid) ; sorties VersionId (Guid), Numero (Integer).
    /// Erreurs de publication : une par ligne, comme dans l'éditeur.
    /// </summary>
    public sealed class PublierEnqueteApi : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            var id = Api.Guid(context, "EnqueteId");
            var demande = new Entity(Enquete.Entity, id);
            demande[Enquete.DemandePublication] = true;
            service.Update(demande); // PublishSurveyPlugin publie (ou refuse) dans cette même transaction
            var e = service.Retrieve(Enquete.Entity, id, new Microsoft.Xrm.Sdk.Query.ColumnSet(Enquete.VersionPubliee));
            var v = e.GetAttributeValue<EntityReference>(Enquete.VersionPubliee);
            if (v == null) throw new InvalidPluginExecutionException("La publication n'a pas créé de version.");
            context.OutputParameters["VersionId"] = v.Id;
            context.OutputParameters["Numero"] = service.Retrieve(EnqueteVersion.Entity, v.Id, new Microsoft.Xrm.Sdk.Query.ColumnSet(EnqueteVersion.Numero)).GetAttributeValue<int>(EnqueteVersion.Numero);
        }
    }

    /// <summary>
    /// inet_EnvoyerEnquete — entrées EnqueteId (Guid), ContactId (Guid), Canal (Integer, 1 e-mail / 2 téléphone, facultatif),
    /// IncidentId (Guid, facultatif) ; sorties InvitationId (Guid), Statut (Integer), Motif (Integer, 0 aucun).
    /// Les exclusions (désinscription, consentement, anti-sollicitation) s'appliquent comme pour une campagne.
    /// </summary>
    public sealed class EnvoyerEnqueteApi : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            var inv = new Entity(Invitation.Entity);
            inv[Invitation.Enquete] = new EntityReference(Enquete.Entity, Api.Guid(context, "EnqueteId"));
            inv[Invitation.Contact] = new EntityReference("contact", Api.Guid(context, "ContactId"));
            var canal = context.InputParameters.Contains("Canal") && context.InputParameters["Canal"] is int c ? c : Invitation.CanalEmail;
            if (canal != Invitation.CanalEmail && canal != Invitation.CanalTelephone) throw new InvalidPluginExecutionException("Canal : 1 (e-mail) ou 2 (téléphone).");
            inv[Invitation.Canal] = new OptionSetValue(canal);
            if (context.InputParameters.Contains("IncidentId") && context.InputParameters["IncidentId"] is Guid incident && incident != Guid.Empty)
                inv[Invitation.ObjetLie] = new EntityReference("incident", incident);
            var id = service.Create(inv); // InvitationPlugin : statut, jeton, variables, e-mail
            var r = service.Retrieve(Invitation.Entity, id, new Microsoft.Xrm.Sdk.Query.ColumnSet(Invitation.Statut, Invitation.MotifIgnore));
            context.OutputParameters["InvitationId"] = id;
            context.OutputParameters["Statut"] = CrmMapping.Option(r, Invitation.Statut, 1);
            context.OutputParameters["Motif"] = CrmMapping.Option(r, Invitation.MotifIgnore, 0);
        }
    }

    /// <summary>inet_RelancerInvitation — entrée InvitationId (Guid) ; sortie Relancee (Boolean) : faux si la relance n'est plus permise.</summary>
    public sealed class RelancerInvitationApi : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            var id = Api.Guid(context, "InvitationId");
            var cols = new Microsoft.Xrm.Sdk.Query.ColumnSet(Invitation.NbRelances);
            var avant = CrmMapping.Int(service.Retrieve(Invitation.Entity, id, cols), Invitation.NbRelances, 0);
            var demande = new Entity(Invitation.Entity, id);
            demande[Invitation.DemandeRelance] = true;
            service.Update(demande); // InvitationPlugin : nouveau jeton et e-mail « Rappel : » si permis
            context.OutputParameters["Relancee"] = CrmMapping.Int(service.Retrieve(Invitation.Entity, id, cols), Invitation.NbRelances, 0) > avant;
        }
    }

    static class Api
    {
        public static Guid Guid(IPluginExecutionContext c, string nom)
        {
            if (c.InputParameters.Contains(nom) && c.InputParameters[nom] is Guid g && g != System.Guid.Empty) return g;
            throw new InvalidPluginExecutionException("Paramètre « " + nom + " » obligatoire.");
        }
    }
}
