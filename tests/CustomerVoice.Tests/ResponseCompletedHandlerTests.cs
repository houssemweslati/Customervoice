using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Ports;
using CustomerVoice.Domain.Responses;
using CustomerVoice.Domain.Rules;
using CustomerVoice.Domain.Scoring;
using Xunit;
using static CustomerVoice.Tests.TestData;

namespace CustomerVoice.Tests
{
    public class ResponseCompletedHandlerTests
    {
        enum Etat { EnCours, Succes, Erreur }
        sealed class Ligne { public Etat Etat; public string Cree; public string Message; }

        /// <summary>Imite new_regleexecution avec sa clé alternative (règle, réponse).</summary>
        sealed class FakeResponseStore : IResponseStore
        {
            public ResponseContext Context; public IReadOnlyList<RegleActive> Regles;
            public Scores SavedScores; public bool ThrowOnFirstSuccessWrite;
            public Dictionary<Guid, int> FollowUpNotes { get; } = new Dictionary<Guid, int>();
            public void SetFollowUpNote(Guid retourId, int note) => FollowUpNotes[retourId] = note;
            public Dictionary<Guid, Ligne> Lignes { get; } = new Dictionary<Guid, Ligne>();
            public ResponseContext Load(Guid reponseId) => Context;
            public void SaveScores(Guid reponseId, Scores s) => SavedScores = s;
            public IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId) => Regles;
            public ResultatReservation TryClaim(Guid regleId, Guid reponseId)
            {
                if (Lignes.TryGetValue(regleId, out var l) && l.Etat != Etat.Erreur) return ResultatReservation.DejaTraitee;
                Lignes[regleId] = new Ligne { Etat = Etat.EnCours };
                return ResultatReservation.Reservee;
            }
            public void Complete(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string message)
            {
                if (succes && ThrowOnFirstSuccessWrite) { ThrowOnFirstSuccessWrite = false; throw new TimeoutException("CRM indisponible"); }
                var l = Lignes[regleId]; l.Etat = succes ? Etat.Succes : Etat.Erreur; l.Cree = enregistrementCree; l.Message = message;
            }
        }

        sealed class Call { public TypeAction Type; public string Titre; public string Description; }

        sealed class FakeExecutor : IActionExecutor
        {
            public bool ThrowOnFirst; public string Avertissement; int _n;
            public List<Call> Calls { get; } = new List<Call>();
            public ActionResult Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description)
            {
                if (ThrowOnFirst && _n++ == 0) throw new InvalidOperationException("File d'attente introuvable");
                Calls.Add(new Call { Type = action.Type, Titre = titre, Description = description });
                return new ActionResult(Guid.NewGuid().ToString(), Avertissement);
            }
        }

        sealed class Result { public FakeResponseStore Store; public FakeExecutor Exec; public ResponseCompletedHandler Handler; public Guid ReponseId; }

        static RegleActive Regle(TypeAction type, string champ, string op, string valeur, string titre) =>
            new RegleActive(Guid.NewGuid(), "r", RuleJson.Parse(
                "{\"logique\":\"et\",\"conditions\":[{\"champ\":\"" + champ + "\",\"op\":\"" + op + "\",\"valeur\":\"" + valeur + "\"}]}"),
                new ActionRegle(type, titre, null, null, null));

        static RegleActive[] RegleIncident(string champ, string op, string valeur, string titre) =>
            new[] { Regle(TypeAction.Incident, champ, op, valeur, titre) };

        static RegleActive RegleTache(string champ, string op, string valeur, string titre) =>
            Regle(TypeAction.Tache, champ, op, valeur, titre);

        static Result Run(decimal sat, decimal nps, RegleActive[] regles = null, bool executorThrowsOnFirst = false,
            Action<FakeResponseStore> preparer = null, string avertissement = null, bool ignorerRegles = false, Guid? retourId = null)
        {
            var reponseId = Guid.NewGuid();
            var data = new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>
            {
                ["sat"] = AnswerValue.FromNombre(sat), ["nps"] = AnswerValue.FromNombre(nps),
            });
            var store = new FakeResponseStore
            {
                Context = new ResponseContext(reponseId, Guid.NewGuid(), "Amira Ben Salah", "Satisfaction après intervention",
                    DraftExemple().Questions, data, EnqueteId, ignorerRegles, retourId),
                Regles = regles ?? new RegleActive[0],
            };
            preparer?.Invoke(store);
            var exec = new FakeExecutor { ThrowOnFirst = executorThrowsOnFirst, Avertissement = avertissement };
            var handler = new ResponseCompletedHandler(store, exec);
            handler.Handle(reponseId);
            return new Result { Store = store, Exec = exec, Handler = handler, ReponseId = reponseId };
        }

        static Ligne LigneDe(Result r, RegleActive regle) => r.Store.Lignes[regle.Id];

        [Fact] public void Scores_enregistres() =>
            Assert.Equal(-100, Run(sat: 2, nps: 3).Store.SavedScores.NpsContribution);

        [Fact] public void Regle_vraie_cree_incident_avec_titre_et_resume()
        {
            var regles = RegleIncident("q:sat", "inferieurOuEgal", "2", "Client insatisfait — {contact}");
            var r = Run(sat: 2, nps: 3, regles: regles);
            var a = r.Exec.Calls.Single();
            Assert.Equal("Client insatisfait — Amira Ben Salah", a.Titre);
            Assert.Contains("Êtes-vous satisfait ? : 2", a.Description);
            Assert.Equal(Etat.Succes, LigneDe(r, regles[0]).Etat);
        }

        [Fact] public void Regle_fausse_rien()
        {
            var r = Run(sat: 5, nps: 10, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"));
            Assert.Empty(r.Exec.Calls); Assert.Empty(r.Store.Lignes);
        }

        [Fact] public void Relance_ne_duplique_pas()   // Review Focus 2
        {
            var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"));
            r.Handler.Handle(r.ReponseId);
            Assert.Single(r.Exec.Calls);
        }

        [Fact] public void Execution_concurrente_ne_duplique_pas()   // Review Focus 2, constat 2b
        {
            var regles = RegleIncident("q:sat","inferieurOuEgal","2","x");
            // Une autre tâche asynchrone a déjà réservé la règle pour cette réponse.
            var r = Run(sat: 2, nps: 3, regles: regles, preparer: s => s.Lignes[regles[0].Id] = new Ligne { Etat = Etat.EnCours });
            Assert.Empty(r.Exec.Calls);
        }

        [Fact] public void Echec_d_ecriture_du_succes_ne_duplique_pas_a_la_relance()   // constat 2a
        {
            var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"), preparer: s => s.ThrowOnFirstSuccessWrite = true);
            r.Handler.Handle(r.ReponseId);
            Assert.Single(r.Exec.Calls);
        }

        [Fact] public void Regle_en_erreur_reessayee_a_la_relance()
        {
            var regles = RegleIncident("q:sat","inferieurOuEgal","2","x");
            var r = Run(sat: 2, nps: 3, regles: regles, executorThrowsOnFirst: true);
            Assert.Equal(Etat.Erreur, LigneDe(r, regles[0]).Etat);
            r.Handler.Handle(r.ReponseId);
            Assert.Single(r.Exec.Calls); Assert.Equal(Etat.Succes, LigneDe(r, regles[0]).Etat);
        }

        [Fact] public void Erreur_journalisee_et_regles_suivantes_executees()
        {
            var i = RegleIncident("q:sat","inferieurOuEgal","2","a")[0]; var t = RegleTache("score:nps","inferieurOuEgal","6","b");
            var r = Run(sat: 2, nps: 3, executorThrowsOnFirst: true, regles: new[] { i, t });
            Assert.Equal(Etat.Erreur, LigneDe(r, i).Etat); Assert.False(string.IsNullOrEmpty(LigneDe(r, i).Message));
            Assert.Equal(Etat.Succes, LigneDe(r, t).Etat);
        }

        [Fact] public void Avertissement_conserve_avec_le_succes()   // constat 2a : incident créé mais mise en file impossible
        {
            var regles = RegleIncident("q:sat","inferieurOuEgal","2","x");
            var r = Run(sat: 2, nps: 3, regles: regles, avertissement: "Mise en file impossible");
            Assert.Equal(Etat.Succes, LigneDe(r, regles[0]).Etat);
            Assert.Equal("Mise en file impossible", LigneDe(r, regles[0]).Message);
        }

        [Fact] public void Conditions_illisibles_journalisees()
        {
            var regle = new RegleActive(Guid.NewGuid(), "r", null, new ActionRegle(TypeAction.Incident, "x", null, null, null));
            var r = Run(sat: 2, nps: 3, regles: new[] { regle });
            Assert.Empty(r.Exec.Calls); Assert.Equal(Etat.Erreur, LigneDe(r, regle).Etat);
        }

        [Fact] public void Reponse_de_demo_scores_sans_regles()
        {
            var regles = RegleIncident("q:sat","inferieurOuEgal","2","x");
            var r = Run(sat: 2, nps: 3, regles: regles, ignorerRegles: true);
            Assert.Equal(-100, r.Store.SavedScores.NpsContribution); Assert.Empty(r.Exec.Calls); Assert.Empty(r.Store.Lignes);
        }

        [Fact] public void Regle_valeur_non_numerique_ne_bloque_pas()  // Review Focus 5
        {
            var r = Run(sat: 2, nps: 3, regles: new[] { RegleIncident("q:sat","inferieur","abc","a")[0], RegleTache("q:sat","inferieurOuEgal","2","b") });
            Assert.Single(r.Exec.Calls);
        }

        [Fact] public void Reponse_de_suivi_note_le_retour() { var retour = Guid.NewGuid(); var r = Run(sat: 4, nps: 9, retourId: retour); Assert.Equal(4, r.Store.FollowUpNotes[retour]); }
    }
}
