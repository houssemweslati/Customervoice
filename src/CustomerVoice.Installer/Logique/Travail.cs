using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>Installation en arrière-plan : la page web suit le journal par tranches (« depuis n lignes »).</summary>
    public sealed class Travail
    {
        readonly object _verrou = new object();
        readonly List<LigneJournal> _lignes = new List<LigneJournal>();
        CancellationTokenSource _annulation;

        public bool EnCours { get; private set; }
        public bool Termine { get; private set; }
        public bool Reussi { get; private set; }
        public string Erreur { get; private set; }

        sealed class Journal : IProgress<LigneJournal>
        {
            readonly Travail _t;
            public Journal(Travail t) { _t = t; }
            public void Report(LigneJournal l) { lock (_t._verrou) _t._lignes.Add(new LigneJournal(l.Niveau, Diagnostic.Masquer(l.Texte))); }
        }

        public void Demarrer(Func<IProgress<LigneJournal>, CancellationToken, Task<ResultatInstallation>> travail)
        {
            lock (_verrou)
            {
                if (EnCours) throw new InvalidOperationException("Une opération est déjà en cours.");
                EnCours = true; Termine = false; Reussi = false; Erreur = null; _lignes.Clear();
                _annulation = new CancellationTokenSource();
            }
            var j = new Journal(this);
            var ct = _annulation.Token;
            Task.Run(async () =>
            {
                ResultatInstallation r;
                try { r = await travail(j, ct).ConfigureAwait(false); }
                catch (Exception e) { r = new ResultatInstallation { Erreur = Diagnostic.Message(e) }; j.Report(new LigneJournal("erreur", r.Erreur)); }
                lock (_verrou) { Reussi = r.Reussi; Erreur = r.Erreur == null ? null : Diagnostic.Masquer(r.Erreur); Termine = true; EnCours = false; }
            });
        }

        public void Annuler() { var a = _annulation; if (a != null) a.Cancel(); }

        public IReadOnlyList<LigneJournal> Lignes(int depuis)
        {
            lock (_verrou) return _lignes.Skip(Math.Max(0, depuis)).ToList();
        }
    }

    /// <summary>Contenu du paquet à côté du site (App_Data\paquet) : DLL des plugins et des workflows, web resources.</summary>
    public sealed class Paquet
    {
        public IReadOnlyList<WebResourceDef> WebResources { get; private set; }
        public byte[] AssemblyPlugins { get; private set; }
        public string VersionPlugins { get; private set; }
        public byte[] AssemblyWorkflows { get; private set; }
        public string VersionWorkflows { get; private set; }
        public string Description { get; private set; }

        public static Paquet Lire(string dossier)
        {
            var p = new Paquet { WebResources = new WebResourceDef[0] };
            if (string.IsNullOrEmpty(dossier) || !Directory.Exists(dossier))
            {
                p.Description = "⚠ Dossier du paquet introuvable (" + dossier + ") : copiez-y crm\\plugins et crm\\webresources.";
                return p;
            }
            p.WebResources = LireWebResources(Path.Combine(dossier, "webresources"));
            string v;
            p.AssemblyPlugins = Dll(Path.Combine(dossier, "plugins", Plugins.Assembly + ".dll"), out v); p.VersionPlugins = v;
            p.AssemblyWorkflows = Dll(Path.Combine(dossier, "plugins", Workflows.Assembly + ".dll"), out v); p.VersionWorkflows = v;
            p.Decrire(null);
            return p;
        }

        /// <summary>
        /// Paquet du site (App_Data\paquet) ; ce qui y manque est pris dans la solution compilée quand le site tourne depuis
        /// le dépôt (Visual Studio) : src\CustomerVoice.Plugins|Workflows\bin\(Release|Debug)\net462 et crm\webresources.
        /// </summary>
        public static Paquet Trouver(string dossierPaquet, string racineSite)
        {
            var p = Lire(dossierPaquet);
            if (p.AssemblyPlugins != null && p.AssemblyWorkflows != null && p.WebResources.Count > 0) return p;
            var depot = Depot(racineSite);
            if (depot == null) return p;
            if (p.WebResources.Count == 0) p.WebResources = LireWebResources(Path.Combine(depot, "crm", "webresources"));
            string v;
            if (p.AssemblyPlugins == null) { p.AssemblyPlugins = Dll(Compilee(depot, Plugins.Assembly), out v); p.VersionPlugins = v; }
            if (p.AssemblyWorkflows == null) { p.AssemblyWorkflows = Dll(Compilee(depot, Workflows.Assembly), out v); p.VersionWorkflows = v; }
            p.Decrire(depot);
            return p;
        }

        /// <summary>Racine du dépôt : premier dossier parent (4 niveaux au plus) contenant src\ et crm\.</summary>
        static string Depot(string racineSite)
        {
            var d = string.IsNullOrEmpty(racineSite) ? null : new DirectoryInfo(racineSite);
            for (int i = 0; d != null && i < 5; i++, d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "src")) && Directory.Exists(Path.Combine(d.FullName, "crm"))) return d.FullName;
            return null;
        }

        /// <summary>DLL la plus récente parmi bin\Release et bin\Debug du projet (net462).</summary>
        static string Compilee(string depot, string assembly)
        {
            var bin = Path.Combine(depot, "src", assembly, "bin");
            if (!Directory.Exists(bin)) return null;
            return Directory.GetFiles(bin, assembly + ".dll", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }

        static IReadOnlyList<WebResourceDef> LireWebResources(string racine)
        {
            var fichiers = new List<KeyValuePair<string, byte[]>>();
            if (Directory.Exists(racine))
                foreach (var f in Directory.GetFiles(racine, "*.*", SearchOption.AllDirectories))
                    fichiers.Add(new KeyValuePair<string, byte[]>(f.Substring(racine.Length).Replace('\\', '/').TrimStart('/'), File.ReadAllBytes(f)));
            return Logique.WebResources.Depuis(fichiers);
        }

        void Decrire(string depot)
        {
            var l = new List<string>
            {
                AssemblyPlugins != null ? "✓ " + Plugins.Assembly + ".dll " + VersionPlugins : "⚠ " + Plugins.Assembly + ".dll absente : les étapes ne seront pas enregistrées (compilez la solution).",
                AssemblyWorkflows != null ? "✓ " + Workflows.Assembly + ".dll " + VersionWorkflows : "⚠ " + Workflows.Assembly + ".dll absente : activités de workflow non enregistrées (compilez la solution).",
                (WebResources.Count > 0 ? "✓ " : "⚠ ") + WebResources.Count + " web resource(s)",
            };
            if (depot != null) l.Add("ℹ Fichiers manquants du paquet pris dans la compilation de la solution (" + depot + ").");
            Description = string.Join("\n", l);
        }

        static byte[] Dll(string chemin, out string version)
        {
            version = null;
            if (string.IsNullOrEmpty(chemin) || !File.Exists(chemin)) return null;
            version = AssemblyName.GetAssemblyName(chemin).Version.ToString();
            return File.ReadAllBytes(chemin);
        }
    }
}
