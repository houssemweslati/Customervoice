using System;
using System.Collections.Generic;
using System.Linq;
using CustomerVoice.Domain.Model;
using Microsoft.Xrm.Sdk;

namespace CustomerVoice.Plugins.Crm
{
    /// <summary>Conversions entre valeurs CRM et modèle du domaine.</summary>
    internal static class CrmMapping
    {
        public static IReadOnlyList<string> Langues(string valeur)
        {
            var l = (valeur ?? "fr").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim().ToLowerInvariant()).Where(x => x == "fr" || x == "ar" || x == "en").Distinct().ToList();
            return l.Count == 0 ? new List<string> { "fr" } : l;
        }

        public static int Option(Entity e, string attribut, int defaut)
        {
            var o = e.GetAttributeValue<OptionSetValue>(attribut);
            return o == null ? defaut : o.Value;
        }

        public static int Int(Entity e, string attribut, int defaut)
        {
            var v = e.GetAttributeValue<int?>(attribut);
            return v ?? defaut;
        }

        public static Canal Canal(int valeur) { return valeur == Invitation.CanalTelephone ? Domain.Model.Canal.Telephone : Domain.Model.Canal.Email; }
        public static int Canal(Canal canal) { return canal == Domain.Model.Canal.Telephone ? Invitation.CanalTelephone : Invitation.CanalEmail; }
    
        /// <summary>Compte parent du contact (parentcustomerid de type account), ou null.</summary>
        public static EntityReference CompteDuContact(IOrganizationService service, Guid contactId)
        {
            var p = service.Retrieve("contact", contactId, new Microsoft.Xrm.Sdk.Query.ColumnSet("parentcustomerid")).GetAttributeValue<EntityReference>("parentcustomerid");
            return p != null && p.LogicalName == "account" ? p : null;
        }
    }
}
