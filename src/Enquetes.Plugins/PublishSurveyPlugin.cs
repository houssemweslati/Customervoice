using System;
using Enquetes.Domain.Publishing;
using Enquetes.Plugins.Crm;
using Microsoft.Xrm.Sdk;

namespace Enquetes.Plugins
{
    /// <summary>Action new_PublierEnquete (liée à new_enquete), post-opération synchrone.</summary>
    public sealed class PublishSurveyPlugin : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            var target = context.InputParameters.Contains("Target") ? context.InputParameters["Target"] as EntityReference : null;
            if (target == null || target.LogicalName != Enquete.Entity)
                throw new InvalidPluginExecutionException("new_PublierEnquete doit être appelée sur une enquête.");
            try
            {
                var versionId = new PublishHandler(new CrmSurveyStore(service), () => DateTime.UtcNow).Publish(target.Id);
                context.OutputParameters[Enquete.SortieVersionId] = versionId.ToString();
            }
            catch (PublicationException ex)
            {
                // Une ligne par problème : affichées telles quelles à l'éditeur (plan 4).
                throw new InvalidPluginExecutionException(string.Join("\n", ex.Erreurs));
            }
        }
    }
}
