using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Enquetes.Domain.Invitations;
using Enquetes.Domain.Json;
using Enquetes.Domain.Model;
using Enquetes.Domain.Ports;
using Enquetes.Domain.Rules;
using Enquetes.Domain.Scoring;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Enquetes.Plugins.Crm
{
    public sealed class CrmResponseStore : IResponseStore
    {
        const int MaxErreur = 2000;
        readonly IOrganizationService _service;

        public CrmResponseStore(IOrganizationService service) { _service = service; }

        /// <summary>
        /// Charge la réponse et l'instantané de sa version. Effets de bord idempotents : crée les lignes
        /// new_reponsequestion si elles n'existent pas encore et passe l'invitation au statut « Répondue ».
        /// </summary>
        public ResponseContext Load(Guid reponseId)
        {
            var r = _service.Retrieve(Reponse.Entity, reponseId, new ColumnSet(Reponse.Version, Reponse.Contact,
                Reponse.Canal, Reponse.Donnees, Reponse.Invitation));
            var versionRef = r.GetAttributeValue<EntityReference>(Reponse.Version);
            if (versionRef == null) throw new InvalidPluginExecutionException("La réponse n'indique pas de version d'enquête.");

            var version = _service.Retrieve(EnqueteVersion.Entity, versionRef.Id, new ColumnSet(EnqueteVersion.Instantane, EnqueteVersion.Enquete));
            var enqueteRef = version.GetAttributeValue<EntityReference>(EnqueteVersion.Enquete);
            var enquete = _service.Retrieve(Enquete.Entity, enqueteRef.Id, new ColumnSet(Enquete.Name));
            var questions = SnapshotJson.Parse(version.GetAttributeValue<string>(EnqueteVersion.Instantane) ?? "[]");
            var data = new ResponseData(CrmMapping.Canal(CrmMapping.Option(r, Reponse.Canal, Invitation.CanalEmail)),
                ResponseJson.Parse(r.GetAttributeValue<string>(Reponse.Donnees)));

            var contactRef = r.GetAttributeValue<EntityReference>(Reponse.Contact);
            string nomContact = null;
            if (contactRef != null)
                nomContact = _service.Retrieve("contact", contactRef.Id, new ColumnSet("fullname")).GetAttributeValue<string>("fullname");

            CreateAnswerLines(reponseId, data);
            MarkInvitationAnswered(r.GetAttributeValue<EntityReference>(Reponse.Invitation));

            return new ResponseContext(reponseId, contactRef == null ? Guid.Empty : contactRef.Id, nomContact,
                enquete.GetAttributeValue<string>(Enquete.Name), questions, data, enqueteRef.Id);
        }

        void CreateAnswerLines(Guid reponseId, ResponseData data)
        {
            var q = new QueryExpression(ReponseQuestion.Entity) { ColumnSet = new ColumnSet(ReponseQuestion.Cle), TopCount = 1 };
            q.Criteria.AddCondition(ReponseQuestion.Reponse, ConditionOperator.Equal, reponseId);
            if (_service.RetrieveMultiple(q).Entities.Count > 0) return;

            foreach (var kv in data.Reponses)
            {
                var l = new Entity(ReponseQuestion.Entity);
                l[ReponseQuestion.Reponse] = new EntityReference(Reponse.Entity, reponseId);
                l[ReponseQuestion.Cle] = kv.Key;
                l[ReponseQuestion.Name] = kv.Key;
                var v = kv.Value;
                if (v.Nombre.HasValue) l[ReponseQuestion.ValeurNombre] = v.Nombre.Value;
                l[ReponseQuestion.ValeurTexte] = v.Nombre.HasValue ? v.Nombre.Value.ToString(CultureInfo.InvariantCulture)
                    : v.Booleen.HasValue ? (v.Booleen.Value ? "oui" : "non")
                    : v.Choix != null ? string.Join(", ", v.Choix) : v.Texte;
                _service.Create(l);
            }
        }

        void MarkInvitationAnswered(EntityReference invitation)
        {
            if (invitation == null) return;
            var i = new Entity(Invitation.Entity, invitation.Id);
            i[Invitation.Statut] = new OptionSetValue((int)StatutInvitation.Repondue);
            _service.Update(i);
        }

        public void SaveScores(Guid reponseId, Scores s)
        {
            var r = new Entity(Reponse.Entity, reponseId);
            r[Reponse.NpsBrut] = s.NpsBrut;
            r[Reponse.NpsContribution] = s.NpsContribution;
            r[Reponse.CsatNote] = s.CsatNote;
            r[Reponse.CsatContribution] = s.CsatContribution;
            r[Reponse.Ces] = s.Ces;
            _service.Update(r);
        }

        public IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId)
        {
            var q = new QueryExpression(Regle.Entity)
            {
                ColumnSet = new ColumnSet(Regle.Name, Regle.Conditions, Regle.TypeAction, Regle.TitreModele, Regle.File,
                    Regle.Priorite, Regle.Destinataire),
            };
            q.Criteria.AddCondition(Regle.Enquete, ConditionOperator.Equal, enqueteId);
            q.Criteria.AddCondition(Regle.Active, ConditionOperator.Equal, true);
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            q.AddOrder("createdon", OrderType.Ascending);

            return _service.RetrieveMultiple(q).Entities.Select(e =>
            {
                RegleConditions conditions = null;
                try { conditions = RuleJson.Parse(e.GetAttributeValue<string>(Regle.Conditions) ?? ""); }
                catch (Exception) { conditions = null; }
                var file = e.GetAttributeValue<EntityReference>(Regle.File);
                var dest = e.GetAttributeValue<EntityReference>(Regle.Destinataire);
                return new RegleActive(e.Id, e.GetAttributeValue<string>(Regle.Name), conditions,
                    new ActionRegle((TypeAction)CrmMapping.Option(e, Regle.TypeAction, (int)TypeAction.Incident),
                        e.GetAttributeValue<string>(Regle.TitreModele),
                        file == null ? (Guid?)null : file.Id,
                        e.GetAttributeValue<int?>(Regle.Priorite),
                        dest == null ? (Guid?)null : dest.Id));
            }).ToList();
        }

        public bool AlreadySucceeded(Guid regleId, Guid reponseId)
        {
            var q = new QueryExpression(RegleExecution.Entity) { ColumnSet = new ColumnSet(RegleExecution.Resultat), TopCount = 1 };
            q.Criteria.AddCondition(RegleExecution.Regle, ConditionOperator.Equal, regleId);
            q.Criteria.AddCondition(RegleExecution.Reponse, ConditionOperator.Equal, reponseId);
            q.Criteria.AddCondition(RegleExecution.Resultat, ConditionOperator.Equal, RegleExecution.ResultatSucces);
            return _service.RetrieveMultiple(q).Entities.Count > 0;
        }

        public void LogExecution(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string erreur)
        {
            var e = new Entity(RegleExecution.Entity);
            e[RegleExecution.Name] = succes ? "Succès" : "Erreur";
            e[RegleExecution.Regle] = new EntityReference(Regle.Entity, regleId);
            e[RegleExecution.Reponse] = new EntityReference(Reponse.Entity, reponseId);
            e[RegleExecution.Resultat] = new OptionSetValue(succes ? RegleExecution.ResultatSucces : RegleExecution.ResultatErreur);
            e[RegleExecution.EnregistrementCree] = enregistrementCree;
            e[RegleExecution.Erreur] = erreur != null && erreur.Length > MaxErreur ? erreur.Substring(0, MaxErreur) : erreur;
            _service.Create(e);
        }
    }
}
