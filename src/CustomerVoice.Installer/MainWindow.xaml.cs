using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using CustomerVoice.Installer.Logique;
using Microsoft.Win32;

namespace CustomerVoice.Installer
{
    /// <summary>
    /// Assistant en 5 étapes. Toute la logique est dans CustomerVoice.Installer.Logique (testée) ;
    /// cette fenêtre ne fait que recueillir les paramètres, afficher le plan et le journal.
    /// </summary>
    public partial class MainWindow : Window
    {
        readonly Schema _schema = Schema.Charger();
        readonly MagasinProfils _profils;
        readonly ObservableCollection<string> _journal = new ObservableCollection<string>();
        readonly List<LigneJournal> _lignes = new List<LigneJournal>();
        CrmApi _api;
        Backend _backend;
        InfosConnexion _infos;
        ProfilConnexion _profil;
        IReadOnlyList<ElementPlan> _plan;
        OptionsInstallation _options;
        CancellationTokenSource _annulation;
        bool _occupe;

        public MainWindow()
        {
            InitializeComponent();
            _profils = new MagasinProfils(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnquetesCRM", "profils"), new Dpapi());
            Journal.ItemsSource = _journal;
            Profils.ItemsSource = _profils.Tous();
            Mode.SelectedIndex = 0;
            Afficher(0);
            Paquet.Text = DecrirePaquet();
        }

        // ---------- Navigation ----------

        void Afficher(int i)
        {
            Assistant.SelectedIndex = i;
            var noms = new[] { "Connexion", "Options", "Plan", "Installation", "Terminé" };
            Etapes.Text = string.Join("  ›  ", noms.Select((n, k) => k == i ? "● " + (k + 1) + " " + n : (k + 1) + " " + n));
            BoutonRetour.IsEnabled = i > 0 && i < 3;
            BoutonSuivant.Content = i == 2 ? "Installer" : i == 4 ? "Fermer" : "Suivant ›";
            BoutonSuivant.IsEnabled = i != 3;
        }

        void Retour_Click(object sender, RoutedEventArgs e) { if (!_occupe && Assistant.SelectedIndex > 0) Afficher(Assistant.SelectedIndex - 1); }

        async void Suivant_Click(object sender, RoutedEventArgs e)
        {
            if (_occupe) return;
            switch (Assistant.SelectedIndex)
            {
                case 0:
                    if (_infos == null && !await Connecter()) return;
                    if (!ProductionConfirmee()) { Message("Recopiez exactement le nom de l'organisation de production (" + _infos.Organisation + ")."); return; }
                    await ChargerFiles();
                    Afficher(1);
                    break;
                case 1:
                    if (!string.IsNullOrWhiteSpace(UrlPortail.Text) && !UrlPortail.Text.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    { Message("L'URL du portail doit commencer par https://"); return; }
                    if (await CalculerPlan()) Afficher(2);
                    break;
                case 2:
                    if (!ProductionConfirmee()) { Afficher(0); return; }
                    Afficher(3);
                    await Installer();
                    break;
                case 4:
                    Close();
                    break;
            }
        }

        bool ProductionConfirmee()
        {
            if (_infos == null) return false;
            if (!GardeFouProduction.ConfirmationRequise(_infos.Organisation, _profil.Url, _profil.MarqueProduction)) return true;
            BlocProduction.Visibility = Visibility.Visible;
            return GardeFouProduction.Confirme(ConfirmationProd.Text, _infos.Organisation);
        }

        void Message(string texte) { MessageBox.Show(this, texte, "Enquêtes CRM", MessageBoxButton.OK, MessageBoxImage.Warning); }

        async Task<T> Occupe<T>(string statut, Func<CancellationToken, Task<T>> f)
        {
            _occupe = true; Statut.Text = statut; Cursor = System.Windows.Input.Cursors.Wait;
            _annulation = new CancellationTokenSource();
            try { return await f(_annulation.Token); }
            finally { _occupe = false; Cursor = null; Statut.Text = ""; }
        }

        // ---------- 1. Connexion ----------

        void Profils_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var p = Profils.SelectedItem as ProfilConnexion;
            if (p == null) return;
            NomProfil.Text = p.Nom; Mode.SelectedIndex = (int)p.Mode; Url.Text = p.Url; Domaine.Text = p.Domaine; Utilisateur.Text = p.Utilisateur;
            MotDePasse.Password = p.MotDePasse ?? ""; ClientId.Text = p.ClientId; Autorite.Text = p.Autorite; Secret.Password = p.SecretClient ?? "";
            Empreinte.Text = p.Empreinte; Production.IsChecked = p.MarqueProduction;
        }

        void Mode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (BlocIdentifiants == null) return;
            var m = (ModeConnexion)Math.Max(0, Mode.SelectedIndex);
            BlocIdentifiants.Visibility = m == ModeConnexion.AdIdentifiants || m == ModeConnexion.Ifd ? Visibility.Visible : Visibility.Collapsed;
            BlocApplication.Visibility = m == ModeConnexion.Ifd || m == ModeConnexion.SecretClient || m == ModeConnexion.Certificat || m == ModeConnexion.OAuth ? Visibility.Visible : Visibility.Collapsed;
            BlocSecret.Visibility = m == ModeConnexion.SecretClient ? Visibility.Visible : Visibility.Collapsed;
            BlocCertificat.Visibility = m == ModeConnexion.Certificat ? Visibility.Visible : Visibility.Collapsed;
            EtiquetteClient.Text = m == ModeConnexion.Ifd ? "Identifiant du client ADFS (Add-AdfsClient)" : m == ModeConnexion.OAuth ? "Identifiant d'application (facultatif)" : "Identifiant d'application (client)";
            EtiquetteAutorite.Text = m == ModeConnexion.Ifd ? "Serveur ADFS (https://adfs.exemple.tn)" : m == ModeConnexion.OAuth ? "Locataire (facultatif)" : "Locataire Entra ID (domaine ou GUID)";
            _infos = null;
        }

        ProfilConnexion LireProfil()
        {
            return new ProfilConnexion
            {
                Nom = string.IsNullOrWhiteSpace(NomProfil.Text) ? "Profil" : NomProfil.Text.Trim(), Mode = (ModeConnexion)Mode.SelectedIndex, Url = Url.Text.Trim(),
                Domaine = Domaine.Text.Trim(), Utilisateur = Utilisateur.Text.Trim(), MotDePasse = MotDePasse.Password, ClientId = ClientId.Text.Trim(),
                SecretClient = Secret.Password, Autorite = Autorite.Text.Trim(), Empreinte = Empreinte.Text.Trim(), MarqueProduction = Production.IsChecked == true,
            };
        }

        async void Tester_Click(object sender, RoutedEventArgs e) { if (!_occupe) await Connecter(); }

        async Task<bool> Connecter()
        {
            var p = LireProfil();
            var erreurs = p.Erreurs();
            if (erreurs.Count > 0) { Message(string.Join("\n", erreurs)); return false; }
            _infos = null; InfosOrg.Text = ""; CodeAppareil.Text = "";
            if (_api != null) _api.Dispose();
            _api = new CrmApi(p, msg => Dispatcher.Invoke(() => CodeAppareil.Text = msg));
            _backend = new Backend(_api, _schema);
            try
            {
                var infos = await Occupe("Connexion à " + p.UrlOrganisation + "…", ct => _backend.Connecter(ct));
                _infos = infos; _profil = p;
                var b = new StringBuilder();
                b.AppendLine("✓ Connecté à « " + infos.Organisation + " » (version " + infos.Version + (infos.EnLigne ? ", online" : ", on-prem") + ")");
                b.AppendLine("Utilisateur : " + infos.Utilisateur);
                b.AppendLine(infos.AdministrateurSysteme ? "✓ Rôle Administrateur système" : "⚠ Rôle Administrateur système non détecté : l'installation risque d'échouer.");
                b.AppendLine(infos.VersionSupportee ? "✓ Version 9.x prise en charge" : "⚠ Version non prise en charge (9.0 minimum).");
                b.AppendLine(infos.VersionInstallee == null ? "Solution EnquetesCRM : non installée" : "Solution EnquetesCRM : version " + infos.VersionInstallee + " (mise à jour)");
                InfosOrg.Text = b.ToString();
                BlocProduction.Visibility = GardeFouProduction.ConfirmationRequise(infos.Organisation, p.Url, p.MarqueProduction) ? Visibility.Visible : Visibility.Collapsed;
                if (Memoriser.IsChecked == true) { _profils.Enregistrer(p); Profils.ItemsSource = _profils.Tous(); }
                return true;
            }
            catch (Exception ex)
            {
                InfosOrg.Text = "✗ Connexion impossible : " + ex.Message;
                return false;
            }
        }

        async Task ChargerFiles()
        {
            try
            {
                var files = await _api.Liste("queues?$select=queueid,name&$filter=statecode eq 0&$orderby=name", CancellationToken.None);
                var l = new List<KeyValuePair<Guid?, string>> { new KeyValuePair<Guid?, string>(null, "— utilisateur qui déclenche l'envoi —") };
                l.AddRange(files.Select(f => new KeyValuePair<Guid?, string>(f.G("queueid"), f.S("name"))));
                Files.ItemsSource = l; Files.SelectedIndex = 0;
            }
            catch (Exception) { Files.ItemsSource = null; }
        }

        // ---------- 2. Options et 3. Plan ----------

        static string DossierPaquet()
        {
            var exe = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            foreach (var d in new[] { Path.Combine(exe, "..", "crm"), Path.Combine(exe, "crm") })
                if (Directory.Exists(d)) return Path.GetFullPath(d);
            return null;
        }

        static string DecrirePaquet()
        {
            var d = DossierPaquet();
            if (d == null) return "⚠ Dossier « crm » introuvable à côté de l'installateur : web resources et plugins ne seront pas installés.";
            var dll = Path.Combine(d, "plugins", "CustomerVoice.Plugins.dll");
            var nb = Directory.Exists(Path.Combine(d, "webresources")) ? Directory.GetFiles(Path.Combine(d, "webresources"), "*.*", SearchOption.AllDirectories).Count(f => f.EndsWith(".html") || f.EndsWith(".js")) : 0;
            return "Paquet : " + d + "\n" + (File.Exists(dll) ? "✓ CustomerVoice.Plugins.dll" : "⚠ CustomerVoice.Plugins.dll absente (compiler les plugins sous Windows) : les étapes ne seront pas enregistrées.") + "\n✓ " + nb + " fichiers de web resources";
        }

        OptionsInstallation LireOptions()
        {
            var d = DossierPaquet();
            var wr = new List<KeyValuePair<string, byte[]>>();
            byte[] dll = null; string version = null;
            if (d != null)
            {
                var racine = Path.Combine(d, "webresources");
                if (Directory.Exists(racine))
                    foreach (var f in Directory.GetFiles(racine, "*.*", SearchOption.AllDirectories))
                        wr.Add(new KeyValuePair<string, byte[]>(f.Substring(racine.Length).Replace('\\', '/').TrimStart('/'), File.ReadAllBytes(f)));
                var chemin = Path.Combine(d, "plugins", "CustomerVoice.Plugins.dll");
                if (File.Exists(chemin)) { dll = File.ReadAllBytes(chemin); version = AssemblyName.GetAssemblyName(chemin).Version.ToString(); }
            }
            return new OptionsInstallation
            {
                UrlPortail = UrlPortail.Text.Trim(), FileExpeditrice = Files.SelectedValue as Guid?, ChargerDemo = ChargerDemo.IsChecked == true,
                OngletsFormulaires = Onglets.IsChecked == true, AssemblyPlugins = dll, VersionPlugins = version, WebResources = WebResources.Depuis(wr),
                CompteService = CompteService.Text.Trim(),
            };
        }

        async Task<bool> CalculerPlan()
        {
            _options = LireOptions();
            try
            {
                _plan = await Occupe("Lecture de l'existant…", ct => Planificateur.Construire(_backend, _schema, _options, ct));
                GrillePlan.ItemsSource = _plan;
                var n = _plan.GroupBy(x => x.Action).ToDictionary(g => g.Key, g => g.Count());
                Func<ActionPlan, int> c = a => n.ContainsKey(a) ? n[a] : 0;
                ResumePlan.Text = c(ActionPlan.Creer) + " à créer, " + c(ActionPlan.MettreAJour) + " à mettre à jour, " + c(ActionPlan.AJour) + " déjà à jour"
                    + (c(ActionPlan.Conflit) > 0 ? ", " + c(ActionPlan.Conflit) + " conflit(s) laissé(s) tel(s) quel(s) — voir le détail" : "")
                    + ". Rien n'est supprimé ni rétréci dans le CRM.";
                return true;
            }
            catch (Exception ex) { Message("Lecture de l'existant impossible : " + ex.Message); return false; }
        }

        // ---------- 4. Installation ----------

        async Task Installer()
        {
            _journal.Clear(); _lignes.Clear();
            var total = Math.Max(1, _plan.Count(x => x.Action == ActionPlan.Creer || x.Action == ActionPlan.MettreAJour));
            var fait = 0;
            var progres = new Progress<LigneJournal>(l =>
            {
                _lignes.Add(l); _journal.Add(l.ToString()); Journal.ScrollIntoView(l.ToString());
                if (l.Niveau == "info" && (l.Texte.StartsWith("Création") || l.Texte.StartsWith("Mise à jour"))) Progression.Value = 100.0 * ++fait / total;
            });
            ((IProgress<LigneJournal>)progres).Report(new LigneJournal("info", "Connexion : " + _profil.Masque()));
            ResultatInstallation r;
            try { r = await Occupe("Installation en cours…", ct => Executeur.Executer(_plan, _backend, _options, progres, ct)); }
            catch (Exception ex) { r = new ResultatInstallation { Erreur = ex.Message }; }
            Progression.Value = 100;
            TitreFin.Text = r.Reussi ? "Installation terminée" : "Installation interrompue";
            TexteFin.Text = r.Reussi
                ? "La solution est installée. Étapes suivantes : déployer le Service Enquêtes avec l'appsettings.json ci-dessous, puis ouvrir l'application « Enquêtes CRM »."
                : "Erreur sur « " + (r.EnEchec == null ? "" : r.EnEchec.Cible) + " » : " + r.Erreur + "\nCorrigez la cause puis relancez l'installateur : il reprend là où il s'est arrêté, sans rien refaire.";
            Afficher(4);
        }

        // ---------- 5. Terminé ----------

        void AppSettings_Click(object sender, RoutedEventArgs e)
        {
            var d = new SaveFileDialog { FileName = "appsettings.json", Filter = "JSON|*.json" };
            if (d.ShowDialog(this) != true) return;
            File.WriteAllText(d.FileName, ConfigurationService.AppSettings(_profil, CompteService.Text.Trim(), TimeZoneInfo.Local.Id), new UTF8Encoding(false));
            Message("appsettings.json enregistré. Le secret ou le mot de passe du compte du service se saisit sur le serveur (variable d'environnement), jamais dans ce fichier.");
        }

        void EnregistrerJournal_Click(object sender, RoutedEventArgs e)
        {
            var d = new SaveFileDialog { FileName = "installation-enquetes-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".log", Filter = "Journal|*.log" };
            if (d.ShowDialog(this) == true) File.WriteAllLines(d.FileName, _lignes.Select(l => l.ToString()), new UTF8Encoding(false));
        }

        async void SupprimerDemo_Click(object sender, RoutedEventArgs e)
        {
            if (_occupe || _backend == null) return;
            if (MessageBox.Show(this, "Supprimer l'enquête de démonstration (code DEMO), ses réponses, ses règles et les contacts marqués [ENQUETES-DEMO] ?\nAucune autre donnée n'est touchée.",
                "Enquêtes CRM", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var progres = new Progress<LigneJournal>(l => { _lignes.Add(l); _journal.Add(l.ToString()); });
            try
            {
                var n = await Occupe("Suppression de la démo…", ct => _backend.SupprimerDemo(progres, ct));
                Message(n + " enregistrements de démonstration supprimés.");
            }
            catch (Exception ex) { Message("Suppression interrompue : " + ex.Message); }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_occupe && MessageBox.Show(this, "Une opération est en cours. Quitter quand même ? (une relance reprendra le travail)", "Enquêtes CRM", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            { e.Cancel = true; return; }
            if (_annulation != null) _annulation.Cancel();
            if (_api != null) _api.Dispose();
            base.OnClosing(e);
        }
    }
}
