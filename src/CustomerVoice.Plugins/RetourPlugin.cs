using System;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Domain.Retours;
using CustomerVoice.Plugins.Crm;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Plugins
{
    /// <summary>
    /// Update de inet_retour filtré sur inet_statut.
    /// Pré-opération (20) : clôture refusée sans cause racine ; dates de rappel et de clôture.
    /// Post-opération (40) : à la clôture, invitation e-mail à l'enquête de suivi si la case est cochée (une seule fois).
    /// </summary>
    public sealed class RetourPlugin : PluginBase
    {
        const int PreOperation = 20, PostOperation = 40;
        const string PreImage = "PreImage";

        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            if (context.MessageName != "Update") return;
            var target = context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as Entity : null;
            if (target == null || target.LogicalName != Retour.Entity || !target.Contains(Retour.Statut)) return;
            var statut = (StatutRetour)CrmMapping.Option(target, Retour.Statut, (int)StatutRetour.Nouveau);

            if (context.Stage == PreOperation) Avant(context, system, target, statut);
            else if (context.Stage == PostOperation && statut == StatutRetour.Cloture) EnvoyerSuivi(context, system, target);
        }

        static void Avant(IPluginExecutionContext context, IOrganizationService system, Entity target, StatutRetour statut)
        {
            if (statut == StatutRetour.Cloture)
            {
                EntityReference cause = target.Contains(Retour.CauseRacine)
                    ? target.GetAttributeValue<EntityReference>(Retour.CauseRacine)
                    : Image(context, system, Retour.CauseRacine).GetAttributeValue<EntityReference>(Retour.CauseRacine);
                var erreur = RetourPolicy.ValiderCloture(cause == null ? (Guid?)null : cause.Id);
                if (erreur != null) throw new InvalidPluginExecutionException(erreur);
                target[Retour.ClotureLe] = DateTime.UtcNow;
            }
            else if (statut == StatutRetour.ClientRappele)
            {
                target[Retour.RappeleLe] = DateTime.UtcNow;
            }
        }

        static void EnvoyerSuivi(IPluginExecutionContext context, IOrganizationService system, Entity target)
        {
            var r = system.Retrieve(Retour.Entity, context.PrimaryEntityId,
                new ColumnSet(Retour.EnvoyerSuivi, Retour.SuiviEnvoye, Retour.Enquete, Retour.Contact));
            if (!r.GetAttributeValue<bool>(Retour.EnvoyerSuivi) || r.GetAttributeValue<bool>(Retour.SuiviEnvoye)) return;
            var enquete = r.GetAttributeValue<EntityReference>(Retour.Enquete);
            var contact = r.GetAttributeValue<EntityReference>(Retour.Contact);
            if (enquete == null || contact == null) return;

            var suiviRef = system.Retrieve(Enquete.Entity, enquete.Id, new ColumnSet(Enquete.EnqueteSuivi))
                .GetAttributeValue<EntityReference>(Enquete.EnqueteSuivi);
            if (suiviRef == null) return;
            var suivi = system.Retrieve(Enquete.Entity, suiviRef.Id, new ColumnSet(Enquete.Statut, Enquete.VersionPubliee));
            if (CrmMapping.Option(suivi, Enquete.Statut, Enquete.StatutBrouillon) != Enquete.StatutPubliee
                || suivi.GetAttributeValue<EntityReference>(Enquete.VersionPubliee) == null) return;

            var inv = new Entity(Invitation.Entity);
            inv[Invitation.Enquete] = new EntityReference(Enquete.Entity, suiviRef.Id);
            inv[Invitation.Contact] = contact;
            inv[Invitation.Canal] = new OptionSetValue(Invitation.CanalEmail);
            inv[Invitation.Retour] = new EntityReference(Retour.Entity, context.PrimaryEntityId);
            system.Create(inv);

            var maj = new Entity(Retour.Entity, context.PrimaryEntityId);
            maj[Retour.SuiviEnvoye] = true;
            system.Update(maj);
        }

        static Entity Image(IPluginExecutionContext context, IOrganizationService system, string colonne)
        {
            if (context.PreEntityImages.Contains(PreImage) && context.PreEntityImages[PreImage].Contains(colonne))
                return context.PreEntityImages[PreImage];
            return system.Retrieve(Retour.Entity, context.PrimaryEntityId, new ColumnSet(colonne));
        }
    }
}
