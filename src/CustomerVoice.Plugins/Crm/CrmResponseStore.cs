using System;
using System.Collections.Generic;
using System.Linq;
using CustomerVoice.Domain.Invitations;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Responses;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Plugins.Crm
{
    public sealed class CrmResponseStore : IResponseStore
    {
        readonly IOrganizationService _service;
        readonly Dictionary<string, Guid> _reservations = new Dictionary<string, Guid>();

        public CrmResponseStore(IOrganizationService service) { _service = service; }

        /// <summary>
        /// Charge la réponse et l'instantané de sa version. Effets de bord idempotents : crée les lignes
        /// inet_reponsequestion si elles n'existent pas encore et passe l'invitation au statut « Répondue ».
        /// </summary>
        public ResponseContext Load(Guid reponseId)
        {
            var r = _service.Retrieve(Reponse.Entity, reponseId, new ColumnSet(Reponse.Version, Reponse.Contact,
                Reponse.Canal, Reponse.Donnees, Reponse.Invitation, Reponse.IgnorerRegles, Reponse.Compte));
            var versionRef = r.GetAttributeValue<EntityReference>(Reponse.Version);
            if (versionRef == null) throw new InvalidPluginExecutionException("La réponse n'indique pas de version d'enquête.");

            var version = _service.Retrieve(EnqueteVersion.Entity, versionRef.Id, new ColumnSet(EnqueteVersion.Instantane, EnqueteVersion.Enquete));
            var enqueteRef = version.GetAttributeValue<EntityReference>(EnqueteVersion.Enquete);
            var enquete = _service.Retrieve(Enquete.Entity, enqueteRef.Id, new ColumnSet(Enquete.Name));
            var questions = SnapshotJson.Parse(version.GetAttributeValue<string>(EnqueteVersion.Instantane) ?? "[]");
            var data = new ResponseData(CrmMapping.Canal(CrmMapping.Option(r, Reponse.Canal, Invitation.CanalEmail)),
                ResponseJson.Parse(r.GetAttributeValue<string>(Reponse.Donnees)));

            var contactRef = r.GetAttributeValue<EntityReference>(Reponse.Contact);
            var compteRef = r.GetAttributeValue<EntityReference>(Reponse.Compte);
            string nomContact = null;
            if (contactRef != null)
            {
                nomContact = _service.Retrieve("contact", contactRef.Id, new ColumnSet("fullname")).GetAttributeValue<string>("fullname");
                // Compte du contact, si la réponse ne l'indique pas (réponses du portail, anciennes invitations).
                if (compteRef == null)
                {
                    compteRef = CrmMapping.CompteDuContact(_service, contactRef.Id);
                    if (compteRef != null) { var maj = new Entity(Reponse.Entity, reponseId); maj[Reponse.Compte] = compteRef; _service.Update(maj); }
                }
            }
            else if (compteRef != null)
                nomContact = _service.Retrieve("account", compteRef.Id, new ColumnSet("name")).GetAttributeValue<string>("name");

            CreateAnswerLines(reponseId, questions, data);
            var invitation = r.GetAttributeValue<EntityReference>(Reponse.Invitation);
            MarkInvitationAnswered(invitation);
            Guid? retourId = null;
            if (invitation != null)
            {
                var retour = _service.Retrieve(Invitation.Entity, invitation.Id, new ColumnSet(Invitation.Retour))
                    .GetAttributeValue<EntityReference>(Invitation.Retour);
                if (retour != null) retourId = retour.Id;
            }

            return new ResponseContext(reponseId, contactRef == null ? Guid.Empty : contactRef.Id, nomContact,
                enquete.GetAttributeValue<string>(Enquete.Name), questions, data, enqueteRef.Id,
                r.GetAttributeValue<bool>(Reponse.IgnorerRegles), retourId);
        }

        public void SetFollowUpNote(Guid retourId, int note)
        {
            var e = new Entity(Retour.Entity, retourId);
            e[Retour.NoteSuivi] = note;
            _service.Update(e);
        }

        void CreateAnswerLines(Guid reponseId, IReadOnlyList<QuestionDefinition> questions, ResponseData data)
        {
            var q = new QueryExpression(ReponseQuestion.Entity) { ColumnSet = new ColumnSet(ReponseQuestion.Cle), TopCount = 1 };
            q.Criteria.AddCondition(ReponseQuestion.Reponse, ConditionOperator.Equal, reponseId);
            if (_service.RetrieveMultiple(q).Entities.Count > 0) return;

            // Uniquement les questions du questionnaire, texte borné : une réponse longue ne doit jamais bloquer le traitement.
            foreach (var ligne in AnswerLines.Build(questions, data, Limites.ValeurTexte))
            {
                var l = new Entity(ReponseQuestion.Entity);
                l[ReponseQuestion.Reponse] = new EntityReference(Reponse.Entity, reponseId);
                l[ReponseQuestion.Cle] = ligne.Cle;
                l[ReponseQuestion.Name] = ligne.Cle;
                l[ReponseQuestion.ValeurTexte] = ligne.Texte;
                if (ligne.Nombre.HasValue) l[ReponseQuestion.ValeurNombre] = ligne.Nombre.Value;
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
                    Regle.Priorite, Regle.Destinataire, Regle.DelaiHeures, Regle.Attribution, Regle.AttribueUtilisateur,
                    Regle.AttribueEquipe, Regle.EscaladeHeures, Regle.EscaladeUtilisateur),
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
                var attribution = (Attribution)CrmMapping.Option(e, Regle.Attribution, (int)Attribution.ProprietaireContact);
                var attribue = e.GetAttributeValue<EntityReference>(attribution == Attribution.Equipe ? Regle.AttribueEquipe : Regle.AttribueUtilisateur);
                var escalade = e.GetAttributeValue<EntityReference>(Regle.EscaladeUtilisateur);
                return new RegleActive(e.Id, e.GetAttributeValue<string>(Regle.Name), conditions,
                    new ActionRegle((TypeAction)CrmMapping.Option(e, Regle.TypeAction, (int)TypeAction.Incident),
                        e.GetAttributeValue<string>(Regle.TitreModele),
                        file == null ? (Guid?)null : file.Id,
                        e.GetAttributeValue<int?>(Regle.Priorite),
                        dest == null ? (Guid?)null : dest.Id,
                        e.GetAttributeValue<int?>(Regle.DelaiHeures),
                        attribution,
                        attribue == null ? (Guid?)null : attribue.Id,
                        e.GetAttributeValue<int?>(Regle.EscaladeHeures),
                        escalade == null ? (Guid?)null : escalade.Id));
            }).ToList();
        }

        public ResultatReservation TryClaim(Guid regleId, Guid reponseId)
        {
            var e = new Entity(RegleExecution.Entity);
            e[RegleExecution.Name] = "En cours";
            e[RegleExecution.Regle] = new EntityReference(Regle.Entity, regleId);
            e[RegleExecution.Reponse] = new EntityReference(Reponse.Entity, reponseId);
            e[RegleExecution.Resultat] = new OptionSetValue(RegleExecution.ResultatEnCours);
            try
            {
                _reservations[Key(regleId, reponseId)] = _service.Create(e);
                return ResultatReservation.Reservee;
            }
            catch (Exception)
            {
                // Clé alternative (inet_regle, inet_reponse) violée : une autre exécution a déjà réservé.
                var existante = Existing(regleId, reponseId);
                if (existante == null) throw;
                if (CrmMapping.Option(existante, RegleExecution.Resultat, RegleExecution.ResultatEnCours) != RegleExecution.ResultatErreur)
                    return ResultatReservation.DejaTraitee;
                var reprise = new Entity(RegleExecution.Entity, existante.Id);
                reprise[RegleExecution.Name] = "En cours";
                reprise[RegleExecution.Resultat] = new OptionSetValue(RegleExecution.ResultatEnCours);
                reprise[RegleExecution.Erreur] = null;
                _service.Update(reprise);
                _reservations[Key(regleId, reponseId)] = existante.Id;
                return ResultatReservation.Reservee;
            }
        }

        public void Complete(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string message)
        {
            Guid id;
            if (!_reservations.TryGetValue(Key(regleId, reponseId), out id)) id = Existing(regleId, reponseId).Id;
            var e = new Entity(RegleExecution.Entity, id);
            e[RegleExecution.Name] = succes ? (message == null ? "Succès" : "Succès avec avertissement") : "Erreur";
            e[RegleExecution.Resultat] = new OptionSetValue(succes ? RegleExecution.ResultatSucces : RegleExecution.ResultatErreur);
            e[RegleExecution.EnregistrementCree] = Texte.Tronquer(enregistrementCree, Limites.EnregistrementCree);
            e[RegleExecution.Erreur] = Texte.Tronquer(message, Limites.Erreur);
            _service.Update(e);
        }

        Entity Existing(Guid regleId, Guid reponseId)
        {
            var q = new QueryExpression(RegleExecution.Entity) { ColumnSet = new ColumnSet(RegleExecution.Resultat), TopCount = 1 };
            q.Criteria.AddCondition(RegleExecution.Regle, ConditionOperator.Equal, regleId);
            q.Criteria.AddCondition(RegleExecution.Reponse, ConditionOperator.Equal, reponseId);
            return _service.RetrieveMultiple(q).Entities.FirstOrDefault();
        }

        static string Key(Guid regleId, Guid reponseId) { return regleId.ToString("N") + reponseId.ToString("N"); }
    }
}
