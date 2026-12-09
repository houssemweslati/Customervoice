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
            var racine = Path.Combine(dossier, "webresources");
            var fichiers = new List<KeyValuePair<string, byte[]>>();
            if (Directory.Exists(racine))
                foreach (var f in Directory.GetFiles(racine, "*.*", SearchOption.AllDirectories))
                    fichiers.Add(new KeyValuePair<string, byte[]>(f.Substring(racine.Length).Replace('\\', '/').TrimStart('/'), File.ReadAllBytes(f)));
            p.WebResources = Logique.WebResources.Depuis(fichiers);
            string v;
            p.AssemblyPlugins = Dll(Path.Combine(dossier, "plugins", Plugins.Assembly + ".dll"), out v); p.VersionPlugins = v;
            p.AssemblyWorkflows = Dll(Path.Combine(dossier, "plugins", Workflows.Assembly + ".dll"), out v); p.VersionWorkflows = v;
            p.Description = string.Join("\n", new[]
            {
                p.AssemblyPlugins != null ? "✓ " + Plugins.Assembly + ".dll " + p.VersionPlugins : "⚠ " + Plugins.Assembly + ".dll absente : les étapes ne seront pas enregistrées.",
                p.AssemblyWorkflows != null ? "✓ " + Workflows.Assembly + ".dll " + p.VersionWorkflows : "⚠ " + Workflows.Assembly + ".dll absente : activités de workflow non enregistrées.",
                "✓ " + p.WebResources.Count + " web resource(s)",
            });
            return p;
        }

        static byte[] Dll(string chemin, out string version)
        {
            version = null;
            if (!File.Exists(chemin)) return null;
            version = AssemblyName.GetAssemblyName(chemin).Version.ToString();
            return File.ReadAllBytes(chemin);
        }
    }
}
