using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CustomerVoice.Portal.Logique
{
    /// <summary>
    /// Journal du portail : un fichier par jour (App_Data\journal\portail-AAAAMMJJ.log), gardé 7 jours.
    /// Les secrets (mot de passe, secret client) sont masqués avant écriture. Le journal n'empêche jamais une requête :
    /// une écriture impossible est ignorée.
    /// </summary>
    public sealed class JournalPortail
    {
        public const int JoursConserves = 7;
        readonly string _dossier;
        readonly Func<DateTime> _maintenant;
        readonly object _verrou = new object();
        DateTime _dernierePurge = DateTime.MinValue;

        public JournalPortail(string dossier, Func<DateTime> maintenant) { _dossier = dossier; _maintenant = maintenant; }

        string Fichier(DateTime jour) { return Path.Combine(_dossier, "portail-" + jour.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log"); }

        public void Ecrire(string niveau, string message)
        {
            try
            {
                var t = _maintenant();
                var texte = PoolCrm.Masquer((message ?? "").Replace("\r\n", " | ").Replace("\n", " | ").Replace("\r", " | "));
                lock (_verrou)
                {
                    Directory.CreateDirectory(_dossier);
                    File.AppendAllText(Fichier(t), t.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + niveau + " " + texte + Environment.NewLine);
                    if (_dernierePurge.Date != t.Date) { Purger(t); _dernierePurge = t; }
                }
            }
            catch (Exception) { /* journal indisponible : la requête continue */ }
        }

        /// <summary>Type et message de l'exception et de ses causes, sur une ligne, secrets masqués (pas de pile d'appels).</summary>
        public static string Decrire(Exception e)
        {
            var parties = new List<string>();
            for (var x = e; x != null && parties.Count < 6; x = x.InnerException) parties.Add(x.GetType().Name + " : " + x.Message);
            return PoolCrm.Masquer(string.Join(" => ", parties));
        }

        /// <summary>Les dernières lignes du jour, la plus récente en dernier.</summary>
        public IReadOnlyList<string> Dernieres(int n)
        {
            try
            {
                var f = Fichier(_maintenant());
                lock (_verrou)
                    return File.Exists(f) ? File.ReadAllLines(f).Reverse().Take(n).Reverse().ToList() : new List<string>();
            }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Jours qui ont un journal, le plus récent d'abord.</summary>
        public IReadOnlyList<DateTime> Jours()
        {
            try
            {
                if (!Directory.Exists(_dossier)) return new List<DateTime>();
                return Directory.GetFiles(_dossier, "portail-*.log").Select(f =>
                {
                    DateTime j;
                    return DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f).Substring("portail-".Length), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out j) ? (DateTime?)j : null;
                }).Where(j => j.HasValue).Select(j => j.Value).OrderByDescending(j => j).ToList();
            }
            catch (Exception) { return new List<DateTime>(); }
        }

        /// <summary>Les n dernières lignes d'un jour, filtrées par niveau (null : toutes), la plus récente en dernier.</summary>
        public IReadOnlyList<string> Lire(DateTime jour, string niveau, int n)
        {
            try
            {
                var f = Fichier(jour);
                string[] lignes;
                lock (_verrou) lignes = File.Exists(f) ? File.ReadAllLines(f) : new string[0];
                return lignes.Where(l => string.IsNullOrEmpty(niveau) || l.Length > 9 && l.Substring(9).StartsWith(niveau + " ", StringComparison.Ordinal))
                    .Reverse().Take(n).Reverse().ToList();
            }
            catch (Exception) { return new List<string>(); }
        }

        void Purger(DateTime maintenant)
        {
            var limite = maintenant.Date.AddDays(-JoursConserves);
            foreach (var f in Directory.GetFiles(_dossier, "portail-*.log"))
            {
                DateTime jour;
                var nom = Path.GetFileNameWithoutExtension(f).Substring("portail-".Length);
                if (DateTime.TryParseExact(nom, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out jour) && jour < limite)
                    try { File.Delete(f); } catch (IOException) { }
            }
        }
    }
}
