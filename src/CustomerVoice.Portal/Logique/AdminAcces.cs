using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>Accès à la supervision du portail : l'administrateur se connecte avec son compte CRM.</summary>
    public static class AdminAcces
    {
        /// <summary>Rôles qui ouvrent la supervision (en plus de l'Administrateur système, reconnu par son modèle de rôle).</summary>
        public const string RoleResponsable = "Enquêtes – Responsable";
        public static readonly Guid ModeleAdministrateurSysteme = new Guid("627090FF-40A3-4053-8790-584EDC5BE201");

        /// <summary>
        /// Chaîne CrmServiceClient pour vérifier les identifiants saisis : même CRM, même type d'authentification et même forme de
        /// login que la chaîne du portail. Null si la chaîne du portail n'a pas d'utilisateur (secret client, certificat) ou si un
        /// champ manque.
        /// </summary>
        public static string ChaineUtilisateur(string chainePortail, string login, string motDePasse)
        {
            login = (login ?? "").Trim();
            if (login.Length == 0 || string.IsNullOrEmpty(motDePasse)) return null;
            var p = new DbConnectionStringBuilder { ConnectionString = chainePortail ?? "" };
            string type = Val(p, "AuthType"), url = Val(p, "Url");
            if (url.Length == 0) return null;
            var b = new DbConnectionStringBuilder();
            var adfs = string.Equals(type, "IFD", StringComparison.OrdinalIgnoreCase) || string.Equals(type, "Claims", StringComparison.OrdinalIgnoreCase);
            if (string.Equals(type, "AD", StringComparison.OrdinalIgnoreCase) || adfs)
            {
                // AD, ou ADFS (IFD / Claims) : même domaine et même forme de compte que le portail.
                b["AuthType"] = adfs ? Val(p, "AuthType") : "AD"; b["Url"] = url;
                if (adfs && Val(p, "HomeRealmUri").Length > 0) b["HomeRealmUri"] = Val(p, "HomeRealmUri");
                var domainePortail = Val(p, "Domain");
                var complet = Val(p, "Username").Contains("\\");   // le portail a marché avec DOMAINE\compte (ADFS)
                if (login.Contains("@")) b["Username"] = login;
                else
                {
                    var i = login.IndexOf('\\');
                    var domaine = i > 0 ? login.Substring(0, i) : domainePortail;
                    var compte = i > 0 ? login.Substring(i + 1) : login;
                    if (domaine.Length > 0) b["Domain"] = domaine;
                    b["Username"] = complet && domaine.Length > 0 ? domaine + "\\" + compte : compte;
                }
                b["Password"] = motDePasse;
            }
            else if (string.Equals(type, "OAuth", StringComparison.OrdinalIgnoreCase))
            {
                b["AuthType"] = "OAuth"; b["Url"] = url; b["Username"] = login; b["Password"] = motDePasse;
                foreach (var k in new[] { "AppId", "ClientId", "RedirectUri" }) if (Val(p, k).Length > 0) b[k] = Val(p, k);
                b["LoginPrompt"] = "Never";
            }
            else return null;
            b["RequireNewInstance"] = "True";
            return b.ConnectionString;
        }

        static string Val(DbConnectionStringBuilder b, string cle)
        {
            object v;
            return b.TryGetValue(cle, out v) && v != null ? v.ToString().Trim() : "";
        }

        public static string Aleatoire()
        {
            var o = new byte[32];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(o);
            return Convert.ToBase64String(o).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>Comparaison à temps constant (jetons de session et anti-falsification).</summary>
        public static bool Egaux(string a, string b)
        {
            if (a == null || b == null) return false;
            var x = Encoding.UTF8.GetBytes(a); var y = Encoding.UTF8.GetBytes(b);
            var diff = x.Length ^ y.Length;
            for (var i = 0; i < Math.Min(x.Length, y.Length); i++) diff |= x[i] ^ y[i];
            return diff == 0;
        }
    }

    public sealed class SessionAdmin
    {
        public string Cle; public string Csrf; public Guid UtilisateurId; public string Nom; public DateTime DerniereActivite;
    }

    /// <summary>Sessions de supervision en mémoire : 30 minutes sans activité. Un recyclage du pool IIS les ferme toutes.</summary>
    public sealed class SessionsAdmin
    {
        public static readonly TimeSpan Duree = TimeSpan.FromMinutes(30);
        readonly Func<DateTime> _maintenant;
        readonly Dictionary<string, SessionAdmin> _sessions = new Dictionary<string, SessionAdmin>(StringComparer.Ordinal);

        public SessionsAdmin(Func<DateTime> maintenant) { _maintenant = maintenant; }

        public SessionAdmin Ouvrir(Guid utilisateurId, string nom)
        {
            var s = new SessionAdmin { Cle = AdminAcces.Aleatoire(), Csrf = AdminAcces.Aleatoire(), UtilisateurId = utilisateurId, Nom = nom, DerniereActivite = _maintenant() };
            lock (_sessions)
            {
                foreach (var k in _sessions.Where(x => _maintenant() - x.Value.DerniereActivite > Duree).Select(x => x.Key).ToList()) _sessions.Remove(k);
                _sessions[s.Cle] = s;
            }
            return s;
        }

        public SessionAdmin Valider(string cle)
        {
            if (string.IsNullOrEmpty(cle)) return null;
            lock (_sessions)
            {
                SessionAdmin s;
                if (!_sessions.TryGetValue(cle, out s)) return null;
                if (_maintenant() - s.DerniereActivite > Duree) { _sessions.Remove(cle); return null; }
                s.DerniereActivite = _maintenant();
                return s;
            }
        }

        public bool CsrfValide(string cle, string csrf)
        {
            SessionAdmin s;
            lock (_sessions) if (cle == null || !_sessions.TryGetValue(cle, out s)) return false;
            return AdminAcces.Egaux(s.Csrf, csrf);
        }

        public void Fermer(string cle) { if (cle != null) lock (_sessions) _sessions.Remove(cle); }
    }

    /// <summary>Contre les essais répétés : 5 échecs en 15 minutes bloquent l'adresse IP et le compte (et protègent le compte AD du verrouillage).</summary>
    public sealed class LimiteConnexions
    {
        public const int Maximum = 5;
        public static readonly TimeSpan Fenetre = TimeSpan.FromMinutes(15);
        readonly Func<DateTime> _maintenant;
        readonly Dictionary<string, List<DateTime>> _echecs = new Dictionary<string, List<DateTime>>(StringComparer.OrdinalIgnoreCase);

        public LimiteConnexions(Func<DateTime> maintenant) { _maintenant = maintenant; }

        public bool Bloque(string ip, string login)
        {
            lock (_echecs) return Nombre("ip:" + ip) >= Maximum || Nombre("compte:" + (login ?? "").Trim()) >= Maximum;
        }

        public void Echec(string ip, string login)
        {
            lock (_echecs)
            {
                if (_echecs.Count > 10000) _echecs.Clear();
                Ajouter("ip:" + ip); Ajouter("compte:" + (login ?? "").Trim());
            }
        }

        public void Reussite(string ip, string login) { lock (_echecs) { _echecs.Remove("compte:" + (login ?? "").Trim()); _echecs.Remove("ip:" + ip); } }

        int Nombre(string cle)
        {
            List<DateTime> l;
            if (!_echecs.TryGetValue(cle, out l)) return 0;
            l.RemoveAll(t => _maintenant() - t > Fenetre);
            return l.Count;
        }

        void Ajouter(string cle)
        {
            List<DateTime> l;
            if (!_echecs.TryGetValue(cle, out l)) _echecs[cle] = l = new List<DateTime>();
            l.Add(_maintenant());
        }
    }
}
