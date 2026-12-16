using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using CustomerVoice.Crm;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>Une connexion du pool et l'objet à libérer avec elle (le CrmServiceClient : il doit rester référencé tant que
    /// son proxy sert, sinon le ramasse-miettes le finalise et ferme le canal — « Cannot access a disposed object »).</summary>
    public sealed class ConnexionCrm
    {
        public ConnexionCrm(IOrganizationService service, IDisposable proprietaire) { Service = service; Proprietaire = proprietaire; }
        public IOrganizationService Service { get; }
        public IDisposable Proprietaire { get; }
    }

    /// <summary>
    /// Pool de connexions vers le CRM. Une connexion (proxy WCF du CrmServiceClient) ne sert qu'un appel à la fois : chaque
    /// appel en emprunte une (créée à la demande jusqu'à la taille du pool, réutilisée ensuite) puis la rend ; si toutes sont
    /// occupées, l'appel attend (2 minutes au plus) puis échoue en <see cref="CrmIndisponibleException"/> — la réponse part
    /// alors dans la file locale.
    /// Réparation automatique : un canal fermé ou en faute AVANT l'envoi (ObjectDisposedException, CommunicationObjectFaulted/
    /// Aborted) est jeté, une connexion neuve est ouverte et l'appel rejoué (2 fois au plus) — jamais de double écriture.
    /// Une connexion qui a subi une erreur de transport (délai, réseau) n'est pas remise dans le pool ; une erreur métier
    /// renvoyée par le CRM (FaultException) laisse la connexion saine.
    /// Création différée : le portail démarre même si le CRM est injoignable.
    /// </summary>
    public sealed class PoolCrm : IOrganizationService, IDisposable
    {
        readonly string _nom;
        readonly Func<ConnexionCrm> _connecter;
        readonly int _max;
        readonly TimeSpan _attente;
        readonly SemaphoreSlim _places;
        readonly object _verrou = new object();
        readonly Stack<ConnexionCrm> _libres = new Stack<ConnexionCrm>();
        volatile bool _retire;

        public PoolCrm(string nom, int taille, Func<ConnexionCrm> connecter, TimeSpan? attente = null)
        {
            _nom = nom; _connecter = connecter; _max = Math.Max(1, taille);
            _attente = attente ?? TimeSpan.FromMinutes(2);
            _places = new SemaphoreSlim(_max, _max);
        }

        /// <summary>Taille du pool depuis le Web.config (« CustomerVoice:ConnexionsCrm »), de 1 à 50, défaut 8.</summary>
        public static int Taille(string valeur)
        {
            int n;
            if (!int.TryParse(valeur, out n)) n = 8;
            return Math.Max(1, Math.Min(50, n));
        }

        /// <summary>Masque mots de passe et secrets d'une chaîne de connexion (journal, messages d'erreur).</summary>
        public static string Masquer(string chaine)
        {
            return Regex.Replace(chaine ?? "", @"(?i)\b(Password|ClientSecret|Secret|Pwd)\s*=[^;]*(;[^=;]*(?=;|$))?", "$1=***");
        }

        ConnexionCrm Emprunter()
        {
            if (!_places.Wait(_attente))
                throw new CrmIndisponibleException("Les " + _max + " connexions CRM du portail (« " + _nom + " ») sont occupées depuis plus de " + (int)_attente.TotalSeconds + " s.");
            try
            {
                lock (_verrou) { if (_libres.Count > 0) return _libres.Pop(); }
                try { return _connecter(); }
                catch (CrmIndisponibleException) { throw; }
                catch (Exception e) { throw new CrmIndisponibleException("Connexion au CRM impossible (" + _nom + ") : " + Masquer(e.Message), e); }
            }
            catch { _places.Release(); throw; }
        }

        void Rendre(ConnexionCrm c, bool saine)
        {
            if (saine && !_retire) { lock (_verrou) _libres.Push(c); }
            else Jeter(c);
            _places.Release();
        }

        static void Jeter(ConnexionCrm c) { try { if (c != null && c.Proprietaire != null) c.Proprietaire.Dispose(); } catch { } }

        static bool Morte(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is ObjectDisposedException) return true;
                var n = e.GetType().Name;
                if (n == "CommunicationObjectFaultedException" || n == "CommunicationObjectAbortedException") return true;
            }
            return false;
        }

        static bool Transport(Exception ex)
        {
            if (ex is TimeoutException || ex is System.Net.WebException || ex is System.IO.IOException) return true;
            var n = ex.GetType().Name;
            if (n.StartsWith("FaultException", StringComparison.Ordinal)) return false;   // erreur métier du CRM
            for (var t = ex.GetType(); t != null; t = t.BaseType) if (t.Name == "CommunicationException") return true;
            return false;
        }

        T Appel<T>(Func<IOrganizationService, T> action)
        {
            for (var essai = 0; ; essai++)
            {
                var c = Emprunter();
                try
                {
                    var r = action(c.Service);
                    Rendre(c, true);
                    return r;
                }
                catch (Exception ex)
                {
                    var morte = Morte(ex);
                    Rendre(c, !morte && !Transport(ex));
                    if (morte && essai < 2) continue;
                    throw;
                }
            }
        }

        /// <summary>Connexions ouvertes et inactives (supervision).</summary>
        public int Libres { get { lock (_verrou) return _libres.Count; } }
        /// <summary>Supervision : taille du pool et connexions en cours d'utilisation.</summary>
        public int Max { get { return _max; } }
        public int Occupees { get { return _max - _places.CurrentCount; } }

        /// <summary>Jette les connexions inactives (arrêt du site) ; les appels en cours se terminent normalement.</summary>
        public void Dispose()
        {
            _retire = true;
            lock (_verrou) while (_libres.Count > 0) Jeter(_libres.Pop());
        }

        public Guid Create(Entity entity) { return Appel(s => s.Create(entity)); }
        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) { return Appel(s => s.Retrieve(entityName, id, columnSet)); }
        public void Update(Entity entity) { Appel<object>(s => { s.Update(entity); return null; }); }
        public void Delete(string entityName, Guid id) { Appel<object>(s => { s.Delete(entityName, id); return null; }); }
        public OrganizationResponse Execute(OrganizationRequest request) { return Appel(s => s.Execute(request)); }
        public EntityCollection RetrieveMultiple(QueryBase query) { return Appel(s => s.RetrieveMultiple(query)); }
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) { Appel<object>(s => { s.Associate(entityName, entityId, relationship, relatedEntities); return null; }); }
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) { Appel<object>(s => { s.Disassociate(entityName, entityId, relationship, relatedEntities); return null; }); }
    }
}
