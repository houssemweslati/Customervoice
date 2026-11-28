using Enquetes.Domain.Model;
using Enquetes.Domain.Ports;
using Enquetes.Domain.Responses;
using Enquetes.Domain.Rules;
using Enquetes.Domain.Scoring;
using Xunit;
using static Enquetes.Domain.Tests.TestData;

namespace Enquetes.Domain.Tests
{
    public class ResponseCompletedHandlerTests
    {
        sealed class Log { public Guid Regle; public bool Succes; public string Cree; public string Erreur; }

        sealed class FakeResponseStore : IResponseStore
        {
            public ResponseContext Context; public IReadOnlyList<RegleActive> Regles;
            public Scores SavedScores; public List<Log> Logs { get; } = new List<Log>();
            public ResponseContext Load(Guid reponseId) => Context;
            public void SaveScores(Guid reponseId, Scores s) => SavedScores = s;
            public IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId) => Regles;
            public bool AlreadySucceeded(Guid regleId, Guid reponseId) => Logs.Any(l => l.Regle == regleId && l.Succes);
            public void LogExecution(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string erreur) =>
                Logs.Add(new Log { Regle = regleId, Succes = succes, Cree = enregistrementCree, Erreur = erreur });
        }

        sealed class Call { public TypeAction Type; public string Titre; public string Description; }

        sealed class FakeExecutor : IActionExecutor
        {
            public bool ThrowOnFirst; int _n;
            public List<Call> Calls { get; } = new List<Call>();
            public string Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description)
            {
                if (ThrowOnFirst && _n++ == 0) throw new InvalidOperationException("File d'attente introuvable");
                Calls.Add(new Call { Type = action.Type, Titre = titre, Description = description });
                return Guid.NewGuid().ToString();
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

        static Result Run(decimal sat, decimal nps, RegleActive[] regles = null, bool executorThrowsOnFirst = false)
        {
            var reponseId = Guid.NewGuid();
            var data = new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>
            {
                ["sat"] = AnswerValue.FromNombre(sat), ["nps"] = AnswerValue.FromNombre(nps),
            });
            var store = new FakeResponseStore
            {
                Context = new ResponseContext(reponseId, Guid.NewGuid(), "Amira Ben Salah", "Satisfaction après intervention",
                    DraftExemple().Questions, data, EnqueteId),
                Regles = regles ?? new RegleActive[0],
            };
            var exec = new FakeExecutor { ThrowOnFirst = executorThrowsOnFirst };
            var handler = new ResponseCompletedHandler(store, exec);
            handler.Handle(reponseId);
            return new Result { Store = store, Exec = exec, Handler = handler, ReponseId = reponseId };
        }

        [Fact] public void Scores_enregistres() =>
            Assert.Equal(-100, Run(sat: 2, nps: 3).Store.SavedScores.NpsContribution);

        [Fact] public void Regle_vraie_cree_incident_avec_titre_et_resume()
        {
            var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat", "inferieurOuEgal", "2", "Client insatisfait — {contact}"));
            var a = r.Exec.Calls.Single();
            Assert.Equal("Client insatisfait — Amira Ben Salah", a.Titre);
            Assert.Contains("Êtes-vous satisfait ? : 2", a.Description);
            Assert.True(r.Store.Logs.Single().Succes);
        }

        [Fact] public void Regle_fausse_rien() => Assert.Empty(Run(sat: 5, nps: 10, regles: RegleIncident("q:sat","inferieurOuEgal","2","x")).Exec.Calls);

        [Fact] public void Relance_ne_duplique_pas()   // Review Focus 2
        {
            var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"));
            r.Handler.Handle(r.ReponseId);
            Assert.Single(r.Exec.Calls);
        }

        [Fact] public void Erreur_journalisee_et_regles_suivantes_executees()
        {
            var r = Run(sat: 2, nps: 3, executorThrowsOnFirst: true,
                        regles: new[] { RegleIncident("q:sat","inferieurOuEgal","2","a")[0], RegleTache("score:nps","inferieurOuEgal","6","b") });
            Assert.False(r.Store.Logs[0].Succes); Assert.False(string.IsNullOrEmpty(r.Store.Logs[0].Erreur));
            Assert.True(r.Store.Logs[1].Succes);
        }

        [Fact] public void Regle_valeur_non_numerique_ne_bloque_pas()  // Review Focus 5
        {
            var r = Run(sat: 2, nps: 3, regles: new[] { RegleIncident("q:sat","inferieur","abc","a")[0], RegleTache("q:sat","inferieurOuEgal","2","b") });
            Assert.Single(r.Exec.Calls);
        }
    }
}
