using System;
using System.Linq;
using Enquetes.Domain.Invitations;
using Enquetes.Domain.Ports;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Enquetes.Plugins.Crm
{
    public sealed class CrmInvitationStore : IInvitationStore
    {
        readonly IOrganizationService _service;

        public CrmInvitationStore(IOrganizationService service) { _service = service; }

        public EnqueteSettings LoadSettings(Guid enqueteId)
        {
            var e = _service.Retrieve(Enquete.Entity, enqueteId, new ColumnSet(Enquete.Statut, Enquete.VersionPubliee,
                Enquete.ValiditeLiensJours, Enquete.DelaiSollicitationJours, Enquete.ModeleEmail));
            var version = e.GetAttributeValue<EntityReference>(Enquete.VersionPubliee);
            bool publiee = CrmMapping.Option(e, Enquete.Statut, Enquete.StatutBrouillon) == Enquete.StatutPubliee && version != null;
            return new EnqueteSettings(publiee ? version.Id : (Guid?)null,
                CrmMapping.Int(e, Enquete.ValiditeLiensJours, 30),
                CrmMapping.Int(e, Enquete.DelaiSollicitationJours, 30),
                UrlPortail(),
                e.GetAttributeValue<string>(Enquete.ModeleEmail));
        }

        public DateTime? LastSolicitationUtc(Guid contactId)
        {
            var q = new QueryExpression(Invitation.Entity) { ColumnSet = new ColumnSet("createdon"), TopCount = 1 };
            q.Criteria.AddCondition(Invitation.Contact, ConditionOperator.Equal, contactId);
            q.Criteria.AddCondition(Invitation.Statut, ConditionOperator.NotEqual, (int)StatutInvitation.Ignoree);
            q.AddOrder("createdon", OrderType.Descending);
            var last = _service.RetrieveMultiple(q).Entities.FirstOrDefault();
            return last == null ? (DateTime?)null : last.GetAttributeValue<DateTime?>("createdon");
        }

        string UrlPortail()
        {
            var q = new QueryExpression(Configuration.Entity) { ColumnSet = new ColumnSet(Configuration.UrlPortail), TopCount = 1 };
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            var c = _service.RetrieveMultiple(q).Entities.FirstOrDefault();
            return c == null ? null : c.GetAttributeValue<string>(Configuration.UrlPortail);
        }
    }
}
