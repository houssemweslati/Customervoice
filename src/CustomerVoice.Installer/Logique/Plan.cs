using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CustomerVoice.Installer.Logique
{
    public sealed class InfosConnexion
    {
        public string Organisation { get; set; }
        public string Url { get; set; }
        public string Version { get; set; }
        public bool EnLigne { get; set; }
        public string Utilisateur { get; set; }
        public Guid UtilisateurId { get; set; }
        public bool AdministrateurSysteme { get; set; }
        public string VersionInstallee { get; set; }
        public bool VersionSupportee { get { Version v; return System.Version.TryParse(Version, out v) && v.Major >= 9; } }
    }

    public sealed class OptionsInstallation
    {
        public string UrlPortail { get; set; }
        public Guid? FileExpeditrice { get; set; }
        public bool ChargerDemo { get; set; }
        public bool OngletsFormulaires { get; set; } = true;
        /// <summary>Formulaires qui reçoivent l'onglet « Enquêtes » ; null : tous les formulaires principaux actifs.</summary>
        public IReadOnlyList<Guid> Formulaires { get; set; }
        /// <summary>Contenu de CustomerVoice.Plugins.dll (null : absente).</summary>
        public byte[] AssemblyPlugins { get; set; }
        public string VersionPlugins { get; set; }
        public IReadOnlyList<WebResourceDef> WebResources { get; set; } = new WebResourceDef[0];
        /// <summary>On-prem : DOMAINE\compte du service. Online : identifiant d'application (GUID) de l'utilisateur d'application.</summary>
        public string CompteService { get; set; }
        /// <summary>Nom unique de l'éditeur du CRM qui reçoit la solution ; vide : « inet ». Les noms techniques gardent le préfixe inet_.</summary>
        public string Editeur { get; set; }
    }

    /// <summary>Formulaire principal d'une table (contact, compte, incident) proposé à l'étape Options.</summary>
    public sealed class FormulaireInfo
    {
        public FormulaireInfo(Guid id, string table, string nom, bool aOnglet, bool parDefaut) { Id = id; Table = table; Nom = nom; AOnglet = aOnglet; ParDefaut = parDefaut; }
        public Guid Id { get; }
        public string Table { get; }
        public string Nom { get; }
        public bool AOnglet { get; }
        /// <summary>Formulaire principal par défaut de la table.</summary>
        public bool ParDefaut { get; }
        public string Libelle { get { return (Table == "account" ? "compte" : Table) + " « " + Nom + " »"; } }
    }

    /// <summary>Éditeur (publisher) du CRM proposé à l'étape Options.</summary>
    public sealed class InfosEditeur
    {
        public InfosEditeur(string nomUnique, string libelle, string prefixe) { NomUnique = nomUnique; Libelle = libelle; Prefixe = prefixe; }
        public string NomUnique { get; }
        public string Libelle { get; }
        public string Prefixe { get; }
    }

    public sealed class LigneJournal
    {
        public LigneJournal(string niveau, string texte) { Le = DateTime.Now; Niveau = niveau; Texte = texte; }
        public DateTime Le { get; }
        /// <summary>info, ok, attention, erreur</summary>
        public string Niveau { get; }
        public string Texte { get; }
        public override string ToString() { return Le.ToString("HH:mm:ss") + " " + Niveau.ToUpperInvariant().PadRight(9) + Texte; }
    }

    /// <summary>Lecture de l'existant et écriture dans le CRM : la seule partie qui parle au CRM.</summary>
    public interface IBackend
    {
        Task<InfosConnexion> Connecter(CancellationToken ct);
        Task<bool> SolutionExiste(CancellationToken ct);
        /// <summary>Nom unique de l'éditeur de la solution ; null si la solution n'existe pas.</summary>
        Task<string> EditeurSolution(CancellationToken ct);
        Task<EtatSchema> LireSchema(Schema s, CancellationToken ct);
        Task<bool> AuditOrganisation(CancellationToken ct);
        Task<AssemblyExistante> LireAssembly(string nom, CancellationToken ct);
        Task<IReadOnlyList<EtapeDef>> LireEtapes(CancellationToken ct);
        /// <summary>Custom APIs inet_* présentes (versions précédentes, à retirer) ; null si la table customapi n'existe pas.</summary>
        Task<IReadOnlyList<string>> LireCustomApis(CancellationToken ct);
        Task<IReadOnlyList<string>> LireRoles(CancellationToken ct);
        Task<IDictionary<string, string>> LireWebResources(IEnumerable<string> noms, CancellationToken ct);
        Task<bool> ApplicationExiste(CancellationToken ct);
        /// <summary>Formulaires principaux actifs de contact, compte et incident, avec la présence de l'onglet « Enquêtes ».</summary>
        Task<IReadOnlyList<FormulaireInfo>> ListeFormulaires(CancellationToken ct);
        Task<int> NombreCausesRacines(CancellationToken ct);
        Task Executer(ElementPlan e, OptionsInstallation o, IProgress<LigneJournal> journal, CancellationToken ct);
        Task<bool> DemoPresente(CancellationToken ct);
        Task<int> SupprimerDemo(IProgress<LigneJournal> journal, CancellationToken ct);
    }

    public static class Planificateur
    {
        public static async Task<IReadOnlyList<ElementPlan>> Construire(IBackend b, Schema s, OptionsInstallation o, CancellationToken ct)
        {
            var plan = new List<ElementPlan>();
            var solution = await b.SolutionExiste(ct).ConfigureAwait(false);
            var actuel = solution ? await b.EditeurSolution(ct).ConfigureAwait(false) : Schema.Editeur;
            var surInet = string.Equals(actuel, Schema.Editeur, StringComparison.OrdinalIgnoreCase);
            plan.Add(new ElementPlan(Categorie.Solution, Schema.Solution, !solution ? ActionPlan.Creer : surInet ? ActionPlan.AJour : ActionPlan.MettreAJour,
                !solution ? "éditeur « inet » et solution non gérée" : surInet ? "" : "repasse sous l'éditeur « inet » le temps de l'installation"));

            var etat = await b.LireSchema(s, ct).ConfigureAwait(false);
            var schema = ComparaisonSchema.Calculer(s, etat);
            plan.AddRange(schema);
            if (schema.Any(x => x.Action == ActionPlan.Creer || x.Action == ActionPlan.MettreAJour))
                plan.Add(new ElementPlan(Categorie.Publication, "schéma", ActionPlan.MettreAJour, "publier les tables avant les plugins"));

            // Composants des versions précédentes, retirés avant la mise à jour de la DLL des plugins.
            plan.AddRange(Obsoletes.Comparer(await b.LireCustomApis(ct).ConfigureAwait(false), await b.LireAssembly(Obsoletes.AssemblyWorkflows, ct).ConfigureAwait(false)));

            var empreinte = o.AssemblyPlugins == null ? null : Empreinte.Sha256(o.AssemblyPlugins);
            var assembly = Plugins.ComparerAssembly(await b.LireAssembly(Plugins.Assembly, ct).ConfigureAwait(false), o.VersionPlugins, empreinte);
            plan.Add(assembly);
            if (assembly.Action != ActionPlan.Conflit) plan.AddRange(Plugins.Comparer(await b.LireEtapes(ct).ConfigureAwait(false)));
            else plan.AddRange(Plugins.Etapes.Select(e => new ElementPlan(Categorie.Etape, e.Nom, ActionPlan.Conflit, "assembly des plugins absente", e)));

            var roles = await b.LireRoles(ct).ConfigureAwait(false);
            foreach (var r in Roles.Construire(s))
                plan.Add(new ElementPlan(Categorie.Role, r.Nom, roles.Contains(r.Nom) ? ActionPlan.MettreAJour : ActionPlan.Creer, r.Privileges.Count + " privilèges", r));

            plan.AddRange(WebResources.Comparer(o.WebResources, await b.LireWebResources(o.WebResources.Select(w => w.Nom), ct).ConfigureAwait(false)));

            if (o.OngletsFormulaires)
            {
                var tous = await b.ListeFormulaires(ct).ConfigureAwait(false);
                var choisis = o.Formulaires == null ? tous : tous.Where(f => o.Formulaires.Contains(f.Id)).ToList();
                if (choisis.Count > 0)
                {
                    var sans = choisis.Where(f => !f.AOnglet).ToList();
                    plan.Add(new ElementPlan(Categorie.Formulaire, string.Join(", ", choisis.Select(f => f.Libelle)), sans.Count > 0 ? ActionPlan.MettreAJour : ActionPlan.AJour,
                        sans.Count > 0 ? "onglet « Enquêtes » sur " + string.Join(", ", sans.Select(f => f.Libelle)) : "", sans.Select(f => f.Id).ToList()));
                }
            }

            plan.Add(new ElementPlan(Categorie.Application, Application.Nom, await b.ApplicationExiste(ct).ConfigureAwait(false) ? ActionPlan.MettreAJour : ActionPlan.Creer, "application et plan de site"));
            plan.AddRange(ComparaisonSchema.Audit(s, etat, await b.AuditOrganisation(ct).ConfigureAwait(false)));
            var causes = await b.NombreCausesRacines(ct).ConfigureAwait(false);
            plan.Add(new ElementPlan(Categorie.Reference, "causes racines", causes == 0 ? ActionPlan.Creer : ActionPlan.AJour, causes == 0 ? References.CausesRacines.Count + " valeurs" : causes + " existantes"));
            plan.Add(new ElementPlan(Categorie.Configuration, "inet_configuration", ActionPlan.MettreAJour, "URL du portail" + (o.FileExpeditrice.HasValue ? ", file expéditrice" : "")));
            if (!string.IsNullOrWhiteSpace(o.CompteService))
                plan.Add(new ElementPlan(Categorie.CompteService, o.CompteService.Trim(), ActionPlan.MettreAJour, "rôle « " + Roles.Portail + " »"));
            plan.Add(new ElementPlan(Categorie.Publication, "finale", ActionPlan.MettreAJour, "web resources, formulaires et application"));
            plan.Add(new ElementPlan(Categorie.Verification, "contrôle final", ActionPlan.MettreAJour, ""));
            // Les composants sont créés sous l'éditeur « inet » (son préfixe doit correspondre à celui de la solution),
            // puis la solution est attribuée à l'éditeur choisi. Une relance la repasse d'abord sur « inet ».
            var editeur = string.IsNullOrWhiteSpace(o.Editeur) ? Schema.Editeur : o.Editeur.Trim();
            // Si la solution repasse sur « inet » au début, elle doit être rendue à la fin, même à l'éditeur qu'elle avait.
            var memeEditeur = surInet && string.Equals(actuel, editeur, StringComparison.OrdinalIgnoreCase);
            plan.Add(new ElementPlan(Categorie.Editeur, editeur, memeEditeur ? ActionPlan.AJour : ActionPlan.MettreAJour,
                memeEditeur ? "" : "solution attribuée à cet éditeur (préfixe des composants inchangé : " + Schema.Prefixe + ")"));
            if (o.ChargerDemo) plan.Add(new ElementPlan(Categorie.Demo, "jeu de démonstration", ActionPlan.Creer, Demo.NombreContacts + " contacts, " + Demo.NombreReponses + " réponses"));
            return plan;
        }
    }

    public sealed class ResultatInstallation
    {
        public bool Reussi { get; set; }
        public int Executes { get; set; }
        public ElementPlan EnEchec { get; set; }
        public string Erreur { get; set; }
    }

    public static class Executeur
    {
        /// <summary>Exécute le plan dans l'ordre ; saute « à jour » et « conflit » ; s'arrête à la première erreur. Une relance reprend là où il s'est arrêté.</summary>
        public static async Task<ResultatInstallation> Executer(IReadOnlyList<ElementPlan> plan, IBackend b, OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
        {
            var r = new ResultatInstallation();
            foreach (var e in plan)
            {
                ct.ThrowIfCancellationRequested();
                if (e.Action == ActionPlan.AJour) continue;
                if (e.Action == ActionPlan.Conflit) { j.Report(new LigneJournal("attention", e.Categorie + " " + e.Cible + " : " + e.Detail)); continue; }
                j.Report(new LigneJournal("info", (e.Action == ActionPlan.Creer ? "Création " : e.Action == ActionPlan.Supprimer ? "Retrait " : "Mise à jour ") + e.Categorie + " " + e.Cible));
                try
                {
                    await b.Executer(e, o, j, ct).ConfigureAwait(false);
                    r.Executes++;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    j.Report(new LigneJournal("erreur", e.Categorie + " " + e.Cible + " : " + ex.Message));
                    r.EnEchec = e; r.Erreur = ex.Message;
                    return r;
                }
            }
            r.Reussi = true;
            j.Report(new LigneJournal("ok", "Installation terminée : " + r.Executes + " opérations."));
            return r;
        }
    }
}
