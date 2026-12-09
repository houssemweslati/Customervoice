using System;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Retours;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;

namespace CustomerVoice.Domain.Responses
{
    /// <summary>
    /// Réponse terminée : calcule et enregistre les scores, puis exécute chaque règle active vraie.
    /// Une règle n'est jamais exécutée deux fois pour la même réponse : elle est réservée (ligne de journal
    /// « En cours », unique) AVANT l'action ; relances et tâches concurrentes voient la réservation et passent.
    /// Seule une règle dont l'action a échoué sans rien créer est retentée. Une erreur n'arrête pas les règles suivantes.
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
            if (ctx.RetourId.HasValue)
            {
                var note = RetourPolicy.NoteDeSuivi(scores);
                if (note.HasValue) _store.SetFollowUpNote(ctx.RetourId.Value, note.Value);
            }
            if (ctx.IgnorerRegles) return;

            string description = null;
            foreach (var regle in _store.ActiveRules(ctx.EnqueteId))
            {
                if (regle.Conditions != null && !RuleEvaluator.Evaluate(regle.Conditions, ctx.Data, scores)) continue;
                if (_store.TryClaim(regle.Id, reponseId) == ResultatReservation.DejaTraitee) continue;

                if (regle.Conditions == null)
                {
                    _store.Complete(regle.Id, reponseId, false, null, "Conditions de la règle illisibles.");
                    continue;
                }

                ActionResult resultat;
                try
                {
                    if (description == null) description = ResponseSummary.Format(ctx.Questions, ctx.Data);
                    var modele = string.IsNullOrWhiteSpace(regle.Action.TitreModele) ? TitreParDefaut : regle.Action.TitreModele;
                    var titre = modele.Replace("{contact}", ctx.NomContact ?? "").Replace("{enquete}", ctx.NomEnquete ?? "");
                    resultat = _exec.Execute(regle.Action, ctx.ContactId, reponseId, titre, description);
                }
                catch (Exception ex)
                {
                    // Rien n'a été créé : la ligne passe en erreur et la règle sera retentée à la prochaine exécution.
                    _store.Complete(regle.Id, reponseId, false, null, ex.GetType().Name + " : " + ex.Message);
                    continue;
                }

                try { _store.Complete(regle.Id, reponseId, true, resultat.EnregistrementCree, resultat.Avertissement); }
                catch (Exception)
                {
                    // L'action est faite ; la ligne reste « En cours », ce qui suffit à empêcher toute ré-exécution.
                }
            }
        }
    }
}
