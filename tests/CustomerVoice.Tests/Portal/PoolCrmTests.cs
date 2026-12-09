using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CustomerVoice.Crm;
using CustomerVoice.Portal.Logique;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Xunit;

namespace CustomerVoice.Tests.Portal
{
    public class PoolCrmTests
    {
        /// <summary>Connexion simulée : compte les appels, peut échouer avant l'envoi (canal mort) ou en transport.</summary>
        sealed class FausseConnexion : IOrganizationService, IDisposable
        {
            public static int Crees, Liberees;
            public Func<Exception> Panne;
            public int EnCours, MaxSimultanes, Appels;
            public bool Liberee;
            public FausseConnexion() { Interlocked.Increment(ref Crees); }
            T Appel<T>(T r)
            {
                var n = Interlocked.Increment(ref EnCours); MaxSimultanes = Math.Max(MaxSimultanes, n);
                try { Appels++; var p = Panne?.Invoke(); if (p != null) throw p; Thread.Sleep(5); return r; }
                finally { Interlocked.Decrement(ref EnCours); }
            }
            public Guid Create(Entity e) => Appel(Guid.NewGuid());
            public Entity Retrieve(string n, Guid id, ColumnSet c) => Appel(new Entity(n) { Id = id });
            public void Update(Entity e) => Appel(0);
            public void Delete(string n, Guid id) => Appel(0);
            public OrganizationResponse Execute(OrganizationRequest r) => Appel(new OrganizationResponse());
            public EntityCollection RetrieveMultiple(QueryBase q) => Appel(new EntityCollection());
            public void Associate(string n, Guid id, Relationship r, EntityReferenceCollection c) => Appel(0);
            public void Disassociate(string n, Guid id, Relationship r, EntityReferenceCollection c) => Appel(0);
            public void Dispose() { Liberee = true; Interlocked.Increment(ref Liberees); }
        }

        static ConnexionCrm Cx(FausseConnexion f) => new ConnexionCrm(f, f);

        [Fact] public void Une_connexion_ne_sert_qu_un_appel_a_la_fois_et_le_pool_est_borne()
        {
            var toutes = new List<FausseConnexion>();
            var pool = new PoolCrm("crm", 3, () => { var f = new FausseConnexion(); lock (toutes) toutes.Add(f); return Cx(f); });
            Parallel.For(0, 40, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => pool.Retrieve("contact", Guid.NewGuid(), new ColumnSet()));
            Assert.True(toutes.Count >= 1 && toutes.Count <= 3);
            Assert.True(toutes.All(f => f.MaxSimultanes == 1));
            Assert.Equal(40, toutes.Sum(f => f.Appels));
        }

        [Fact] public void Canal_mort_avant_envoi_connexion_jetee_et_appel_rejoue()
        {
            var premiere = new FausseConnexion { Panne = () => new ObjectDisposedException("TransportSecurityProtocol") };
            var file = new Queue<FausseConnexion>(new[] { premiere, new FausseConnexion() });
            var pool = new PoolCrm("crm", 2, () => Cx(file.Dequeue()));
            pool.Update(new Entity("contact"));
            Assert.True(premiere.Liberee);
            Assert.Equal(0, file.Count);
        }

        [Fact] public void Erreur_de_transport_pas_de_rejeu_et_connexion_non_reutilisee()
        {
            var crees = 0;
            var pool = new PoolCrm("crm", 2, () => { crees++; return Cx(new FausseConnexion { Panne = crees == 1 ? () => new TimeoutException() : (Func<Exception>)null }); });
            Assert.Throws<TimeoutException>(() => pool.Create(new Entity("inet_reponse")));
            Assert.Equal(1, crees);   // pas de double écriture
            pool.Create(new Entity("inet_reponse"));
            Assert.Equal(2, crees);   // la connexion fautive n'a pas été remise dans le pool
        }

        [Fact] public void Erreur_metier_la_connexion_reste_dans_le_pool()
        {
            var crees = 0; var echec = true;
            var pool = new PoolCrm("crm", 2, () => { crees++; return Cx(new FausseConnexion { Panne = () => echec ? new InvalidOperationException("doublon") : null }); });
            Assert.Throws<InvalidOperationException>(() => pool.Create(new Entity("x")));
            echec = false;
            pool.Create(new Entity("x"));
            Assert.Equal(1, crees);
        }

        [Fact] public void Connexion_impossible_devient_crm_indisponible_sans_secret_dans_le_message()
        {
            var pool = new PoolCrm("crm", 2, () => throw new InvalidOperationException("Password=S3cret refusé"));
            var e = Assert.Throws<CrmIndisponibleException>(() => pool.Execute(new OrganizationRequest()));
            Assert.DoesNotContain("S3cret", e.Message);
            // le créneau est rendu : un nouvel essai est possible
            Assert.Throws<CrmIndisponibleException>(() => pool.Execute(new OrganizationRequest()));
            Assert.Throws<CrmIndisponibleException>(() => pool.Execute(new OrganizationRequest()));
        }

        [Fact] public void Pool_plein_attente_bornee_puis_crm_indisponible()
        {
            var bloque = new ManualResetEventSlim();
            var pool = new PoolCrm("crm", 1, () => Cx(new FausseConnexion { Panne = () => { bloque.Wait(2000); return null; } }), TimeSpan.FromMilliseconds(100));
            var t = Task.Run(() => pool.Delete("x", Guid.NewGuid()));
            Thread.Sleep(50);
            Assert.Throws<CrmIndisponibleException>(() => pool.Delete("x", Guid.NewGuid()));
            bloque.Set(); t.Wait();
        }

        [Fact] public void Liberer_jette_les_connexions_inactives()
        {
            var f = new FausseConnexion();
            var pool = new PoolCrm("crm", 2, () => Cx(f));
            pool.Delete("x", Guid.NewGuid());
            pool.Dispose();
            Assert.True(f.Liberee);
        }

        [Fact] public void Masquer_retire_mots_de_passe_et_secrets()
        {
            Assert.Equal("AuthType=AD;Url=https://crm/Org;Username=svc;Password=***", PoolCrm.Masquer("AuthType=AD;Url=https://crm/Org;Username=svc;Password=p@ss;w"));
            Assert.Equal("AuthType=ClientSecret;ClientId=a;ClientSecret=***;Url=u", PoolCrm.Masquer("AuthType=ClientSecret;ClientId=a;ClientSecret=xyz;Url=u"));
        }

        [Fact] public void Taille_du_pool_bornee()
        {
            Assert.Equal(1, PoolCrm.Taille("1")); Assert.Equal(1, PoolCrm.Taille("0")); Assert.Equal(50, PoolCrm.Taille("80"));
            Assert.Equal(8, PoolCrm.Taille("")); Assert.Equal(8, PoolCrm.Taille(null)); Assert.Equal(8, PoolCrm.Taille("abc"));
        }
    }
}
