using System;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Plugins.Crm;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins
{
    /// <summary>
    /// Update de inet_enquete filtré sur inet_demandepublication, PRÉ-opération (20) synchrone.
    /// Quand l'utilisateur (ou l'éditeur) passe la colonne à « oui », publie une version figée et écrit
    /// dans la cible : demande remise à « non », version publiée et statut Publiée. Remplace l'action
    /// personnalisée du plan 1, impossible à créer de façon fiable par l'API en on-prem 9.0.
    /// </summary>
    public sealed class PublishSurveyPlugin : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            if (context.MessageName != "Update") return;
            var target = context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as Entity : null;
            if (target == null || target.LogicalName != Enquete.Entity) return;
            if (!target.Contains(Enquete.DemandePublication) || !target.GetAttributeValue<bool>(Enquete.DemandePublication)) return;

            target[Enquete.DemandePublication] = false;
            try
            {
                new PublishHandler(new CrmSurveyStore(service, target), () => DateTime.UtcNow).Publish(target.Id);
            }
            catch (PublicationException ex)
            {
                // Une ligne par problème : affichées telles quelles à l'utilisateur (et à l'éditeur).
                throw new InvalidPluginExecutionException(string.Join("\n", ex.Erreurs));
            }
        }
    }
}
