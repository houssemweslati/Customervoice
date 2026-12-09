using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Plugins.Crm
{
    internal static class CrmConfiguration
    {
        /// <summary>Expéditeur des e-mails : la file configurée, sinon <paramref name="parDefaut"/>.</summary>
        public static EntityReference Expediteur(IOrganizationService service, EntityReference parDefaut)
        {
            var q = new QueryExpression(Configuration.Entity) { ColumnSet = new ColumnSet(Configuration.FileExpeditrice), TopCount = 1 };
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            var c = service.RetrieveMultiple(q).Entities.FirstOrDefault();
            var file = c == null ? null : c.GetAttributeValue<EntityReference>(Configuration.FileExpeditrice);
            return file != null ? new EntityReference("queue", file.Id) : parDefaut;
        }
    }
}
