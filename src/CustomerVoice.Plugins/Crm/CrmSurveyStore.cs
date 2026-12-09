using System;
using System.Collections.Generic;
using System.Linq;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Logic;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Publishing;
using CustomerVoice.Domain.Rules;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Plugins.Crm
{
    public sealed class CrmSurveyStore : ISurveyStore
    {
        readonly IOrganizationService _service;
        readonly Entity _target;

        /// <param name="target">Cible de la mise à jour en cours (pré-opération) : la publication y est écrite.</param>
        public CrmSurveyStore(IOrganizationService service, Entity target) { _service = service; _target = target; }

        public SurveyDraft LoadDraft(Guid enqueteId)
        {
            var e = _service.Retrieve(Enquete.Entity, enqueteId, new ColumnSet(Enquete.Name, Enquete.Langues,
                Enquete.MessageFinFr, Enquete.MessageFinAr, Enquete.MessageFinEn, Enquete.Logique));
            // Valeurs envoyées dans la même requête que la demande de publication : pas encore enregistrées en pré-opération.
            if (_target != null)
                foreach (var col in new[] { Enquete.Name, Enquete.Langues, Enquete.MessageFinFr, Enquete.MessageFinAr, Enquete.MessageFinEn, Enquete.Logique })
                    if (_target.Contains(col)) e[col] = _target[col];

            var q = new QueryExpression(Question.Entity)
            {
                ColumnSet = new ColumnSet(Question.Cle, Question.Page, Question.Ordre, Question.LibelleFr, Question.LibelleAr,
                    Question.LibelleEn, Question.Type, Question.Obligatoire, Question.ConditionAffichage, Question.Indicateur, Question.Lignes),
            };
            q.Criteria.AddCondition(Question.Enquete, ConditionOperator.Equal, enqueteId);
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            q.AddOrder(Question.Page, OrderType.Ascending);
            q.AddOrder(Question.Ordre, OrderType.Ascending);

            var illisibles = new List<string>();
            var questions = new List<QuestionDefinition>();
            foreach (var row in _service.RetrieveMultiple(q).Entities)
            {
                var cle = row.GetAttributeValue<string>(Question.Cle);
                Condition condition = null;
                try { condition = RuleJson.ParseCondition(row.GetAttributeValue<string>(Question.ConditionAffichage)); }
                catch (Exception) { illisibles.Add("Question « " + cle + " » : condition d'affichage illisible."); }

                questions.Add(new QuestionDefinition(
                    cle,
                    CrmMapping.Int(row, Question.Page, 1),
                    CrmMapping.Int(row, Question.Ordre, 0),
                    new Libelle(row.GetAttributeValue<string>(Question.LibelleFr), row.GetAttributeValue<string>(Question.LibelleAr),
                        row.GetAttributeValue<string>(Question.LibelleEn)),
                    (QuestionType)(CrmMapping.Option(row, Question.Type, 6) - 1),
                    row.GetAttributeValue<bool>(Question.Obligatoire),
                    condition,
                    (Indicateur)(CrmMapping.Option(row, Question.Indicateur, 1) - 1),
                    LoadOptions(row.Id),
                    Lignes(row, cle, illisibles)));
            }
            SurveyLogic logique = null;
            try { logique = LogicJson.Parse(e.GetAttributeValue<string>(Enquete.Logique)); }
            catch (Exception) { illisibles.Add("Logique de l'enquête illisible."); }
            if (illisibles.Count > 0) throw new PublicationException(illisibles);

            return new SurveyDraft(enqueteId, e.GetAttributeValue<string>(Enquete.Name),
                CrmMapping.Langues(e.GetAttributeValue<string>(Enquete.Langues)),
                new Libelle(e.GetAttributeValue<string>(Enquete.MessageFinFr), e.GetAttributeValue<string>(Enquete.MessageFinAr),
                    e.GetAttributeValue<string>(Enquete.MessageFinEn)),
                questions, logique);
        }

        static IReadOnlyList<OptionDefinition> Lignes(Entity row, string cle, List<string> illisibles)
        {
            try { return LignesJson.Parse(row.GetAttributeValue<string>(Question.Lignes)); }
            catch (Exception) { illisibles.Add("Question « " + cle + " » : lignes de la matrice illisibles."); return new List<OptionDefinition>(); }
        }

        IReadOnlyList<OptionDefinition> LoadOptions(Guid questionId)
        {
            var q = new QueryExpression(OptionReponse.Entity)
            {
                ColumnSet = new ColumnSet(OptionReponse.Valeur, OptionReponse.LibelleFr, OptionReponse.LibelleAr,
                    OptionReponse.LibelleEn, OptionReponse.Ordre),
            };
            q.Criteria.AddCondition(OptionReponse.Question, ConditionOperator.Equal, questionId);
            q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            q.AddOrder(OptionReponse.Ordre, OrderType.Ascending);
            return _service.RetrieveMultiple(q).Entities.Select(o => new OptionDefinition(
                o.GetAttributeValue<string>(OptionReponse.Valeur),
                new Libelle(o.GetAttributeValue<string>(OptionReponse.LibelleFr), o.GetAttributeValue<string>(OptionReponse.LibelleAr),
                    o.GetAttributeValue<string>(OptionReponse.LibelleEn)),
                CrmMapping.Int(o, OptionReponse.Ordre, 0))).ToList();
        }

        public int LastVersionNumber(Guid enqueteId)
        {
            var q = new QueryExpression(EnqueteVersion.Entity) { ColumnSet = new ColumnSet(EnqueteVersion.Numero), TopCount = 1 };
            q.Criteria.AddCondition(EnqueteVersion.Enquete, ConditionOperator.Equal, enqueteId);
            q.AddOrder(EnqueteVersion.Numero, OrderType.Descending);
            var last = _service.RetrieveMultiple(q).Entities.FirstOrDefault();
            return last == null ? 0 : CrmMapping.Int(last, EnqueteVersion.Numero, 0);
        }

        public Guid CreateVersion(Guid enqueteId, int numero, string definition, string instantane, DateTime publieLeUtc)
        {
            var v = new Entity(EnqueteVersion.Entity);
            v[EnqueteVersion.Name] = "Version " + numero;
            v[EnqueteVersion.Enquete] = new EntityReference(Enquete.Entity, enqueteId);
            v[EnqueteVersion.Numero] = numero;
            v[EnqueteVersion.Definition] = definition;
            v[EnqueteVersion.Instantane] = instantane;
            v[EnqueteVersion.PublieeLe] = publieLeUtc;
            return _service.Create(v);
        }

        public void MarkPublished(Guid enqueteId, Guid versionId)
        {
            // Écrit dans la cible de la pré-opération : enregistré avec la mise à jour elle-même, sans second Update.
            _target[Enquete.VersionPubliee] = new EntityReference(EnqueteVersion.Entity, versionId);
            _target[Enquete.Statut] = new OptionSetValue(Enquete.StatutPubliee);
        }
    }
}
