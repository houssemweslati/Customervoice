using System;
using Enquetes.Domain.Ports;
using Enquetes.Domain.Rules;
using Enquetes.Domain.Scoring;

namespace Enquetes.Domain.Responses
{
    /// <summary>
    /// Réponse terminée : calcule et enregistre les scores, puis exécute chaque règle active vraie.
    /// Idempotent : une règle déjà réussie pour cette réponse n'est jamais rejouée. Une erreur d'action
    /// est journalisée et n'empêche pas les règles suivantes.
    /// </summary>
    public sealed class ResponseCompletedHandler
    {
        const string TitreParDefaut = "Réponse à l'enquête {enquete} — {contact}";
        readonly IResponseStore _store;
        readonly IActionExecutor _exec;

        public ResponseCompletedHandler(IResponseStore store, IActionExecutor exec) { _store = store; _exec = exec; }

        public void Handle(Guid reponseId)
        {
            var ctx = _store.Load(reponseId);
            var scores = ScoreCalculator.Compute(ctx.Questions, ctx.Data);
            _store.SaveScores(reponseId, scores);

            string description = null;
            foreach (var regle in _store.ActiveRules(ctx.EnqueteId))
            {
                if (_store.AlreadySucceeded(regle.Id, reponseId)) continue;
                if (regle.Conditions == null)
                {
                    _store.LogExecution(regle.Id, reponseId, false, null, "Conditions de la règle illisibles.");
                    continue;
                }
                if (!RuleEvaluator.Evaluate(regle.Conditions, ctx.Data, scores)) continue;

                try
                {
                    if (description == null) description = ResponseSummary.Format(ctx.Questions, ctx.Data);
                    var modele = string.IsNullOrWhiteSpace(regle.Action.TitreModele) ? TitreParDefaut : regle.Action.TitreModele;
                    var titre = modele.Replace("{contact}", ctx.NomContact ?? "").Replace("{enquete}", ctx.NomEnquete ?? "");
                    var cree = _exec.Execute(regle.Action, ctx.ContactId, reponseId, titre, description);
                    _store.LogExecution(regle.Id, reponseId, true, cree, null);
                }
                catch (Exception ex)
                {
                    _store.LogExecution(regle.Id, reponseId, false, null, ex.GetType().Name + " : " + ex.Message);
                }
            }
        }
    }
}
