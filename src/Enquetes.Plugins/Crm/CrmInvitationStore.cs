using System;
using System.Collections.Generic;
using System.Globalization;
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

        public IReadOnlyDictionary<string, string> LoadVariables(Guid enqueteId, Guid contactId, Guid? incidentId)
        {
            var v = new Dictionary<string, string>();
            var enquete = _service.Retrieve(Enquete.Entity, enqueteId, new ColumnSet(Enquete.Name));
            Put(v, "enquete.nom", enquete.GetAttributeValue<string>(Enquete.Name));

            var contact = _service.Retrieve("contact", contactId, new ColumnSet("firstname", "lastname", "owningbusinessunit"));
            Put(v, "contact.prenom", contact.GetAttributeValue<string>("firstname"));
            Put(v, "contact.nom", contact.GetAttributeValue<string>("lastname"));
            var bu = contact.GetAttributeValue<EntityReference>("owningbusinessunit");
            if (bu != null)
                Put(v, "agence", _service.Retrieve("businessunit", bu.Id, new ColumnSet("name")).GetAttributeValue<string>("name"));

            if (incidentId.HasValue)
            {
                var incident = _service.Retrieve("incident", incidentId.Value, new ColumnSet("ticketnumber", "title", "modifiedon"));
                Put(v, "incident.numero", incident.GetAttributeValue<string>("ticketnumber"));
                Put(v, "incident.titre", incident.GetAttributeValue<string>("title"));
                var modifie = incident.GetAttributeValue<DateTime?>("modifiedon");
                if (modifie.HasValue) Put(v, "date.intervention", modifie.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
            }
            return v;
        }

        static void Put(Dictionary<string, string> v, string nom, string valeur) { if (!string.IsNullOrEmpty(valeur)) v[nom] = valeur; }

        string UrlPortail()
        {
            var q = new QueryExpression(Configuration.Entity) { ColumnSet = new ColumnSet(Configuration.UrlPortail), TopCount = 1 };
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            var c = _service.RetrieveMultiple(q).Entities.FirstOrDefault();
            return c == null ? null : c.GetAttributeValue<string>(Configuration.UrlPortail);
        }
    }
}
