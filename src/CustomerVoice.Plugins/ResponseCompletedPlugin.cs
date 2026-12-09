using CustomerVoice.Domain.Responses;
using CustomerVoice.Plugins.Crm;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins
{
    /// <summary>
    /// Create et Update (filtre inet_statut) de inet_reponse, post-opération ASYNCHRONE.
    /// Ne fait rien tant que la réponse n'est pas « Terminée ». Tourne en compte système :
    /// le compte du portail ou l'agent n'ont pas le droit de créer incidents, tâches et journaux.
    /// </summary>
    public sealed class ResponseCompletedPlugin : PluginBase
    {
        protected override void Run(IPluginExecutionContext context, IOrganizationService service, IOrganizationService system, ITracingService tracing)
        {
            if (context.MessageName != "Create" && context.MessageName != "Update") return;
            var target = context.InputParameters["Target"] as Entity;
            if (target == null || target.LogicalName != Reponse.Entity || !target.Contains(Reponse.Statut)) return;
            if (CrmMapping.Option(target, Reponse.Statut, Reponse.StatutPartielle) != Reponse.StatutTerminee) return;

            var expediteur = CrmConfiguration.Expediteur(system, new EntityReference("systemuser", context.InitiatingUserId));
            new ResponseCompletedHandler(new CrmResponseStore(system), new CrmActionExecutor(system, expediteur))
                .Handle(context.PrimaryEntityId);
        }
    }
}
