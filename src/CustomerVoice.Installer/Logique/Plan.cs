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
        /// <summary>Contenu de CustomerVoice.Plugins.dll (null : absente).</summary>
        public byte[] AssemblyPlugins { get; set; }
        public string VersionPlugins { get; set; }
        public IReadOnlyList<WebResourceDef> WebResources { get; set; } = new WebResourceDef[0];
        /// <summary>On-prem : DOMAINE\compte du service. Online : identifiant d'application (GUID) de l'utilisateur d'application.</summary>
        public string CompteService { get; set; }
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
        Task<EtatSchema> LireSchema(Schema s, CancellationToken ct);
        Task<bool> AuditOrganisation(CancellationToken ct);
        Task<AssemblyExistante> LireAssembly(CancellationToken ct);
        Task<IReadOnlyList<EtapeDef>> LireEtapes(CancellationToken ct);
        /// <summary>Custom APIs de la solution déjà présentes ; null si la table customapi n'existe pas (on-prem 9.0).</summary>
        Task<IReadOnlyList<string>> LireCustomApis(CancellationToken ct);
        Task<IReadOnlyList<string>> LireRoles(CancellationToken ct);
        Task<IDictionary<string, string>> LireWebResources(IEnumerable<string> noms, CancellationToken ct);
        Task<bool> ApplicationExiste(CancellationToken ct);
        /// <summary>Formulaires principaux de contact et incident sans l'onglet « Enquêtes ».</summary>
        Task<IReadOnlyList<string>> FormulairesSansOnglet(CancellationToken ct);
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
            plan.Add(new ElementPlan(Categorie.Solution, Schema.Solution, solution ? ActionPlan.AJour : ActionPlan.Creer, solution ? "" : "éditeur « inet » et solution non gérée"));

            var etat = await b.LireSchema(s, ct).ConfigureAwait(false);
            var schema = ComparaisonSchema.Calculer(s, etat);
            plan.AddRange(schema);
            if (schema.Any(x => x.Action == ActionPlan.Creer || x.Action == ActionPlan.MettreAJour))
                plan.Add(new ElementPlan(Categorie.Publication, "schéma", ActionPlan.MettreAJour, "publier les tables avant les plugins"));

            var empreinte = o.AssemblyPlugins == null ? null : Empreinte.Sha256(o.AssemblyPlugins);
            var assembly = Plugins.ComparerAssembly(await b.LireAssembly(ct).ConfigureAwait(false), o.VersionPlugins, empreinte);
            plan.Add(assembly);
            if (assembly.Action != ActionPlan.Conflit) plan.AddRange(Plugins.Comparer(await b.LireEtapes(ct).ConfigureAwait(false)));
            else plan.AddRange(Plugins.Etapes.Select(e => new ElementPlan(Categorie.Etape, e.Nom, ActionPlan.Conflit, "assembly des plugins absente", e)));
            plan.AddRange(CustomApis.Comparer(await b.LireCustomApis(ct).ConfigureAwait(false), assembly.Action != ActionPlan.Conflit));

            var roles = await b.LireRoles(ct).ConfigureAwait(false);
            foreach (var r in Roles.Construire(s))
                plan.Add(new ElementPlan(Categorie.Role, r.Nom, roles.Contains(r.Nom) ? ActionPlan.MettreAJour : ActionPlan.Creer, r.Privileges.Count + " privilèges", r));

            plan.AddRange(WebResources.Comparer(o.WebResources, await b.LireWebResources(o.WebResources.Select(w => w.Nom), ct).ConfigureAwait(false)));

            if (o.OngletsFormulaires)
            {
                var sans = await b.FormulairesSansOnglet(ct).ConfigureAwait(false);
                plan.Add(new ElementPlan(Categorie.Formulaire, "Contact et Incident", sans.Count > 0 ? ActionPlan.MettreAJour : ActionPlan.AJour,
                    sans.Count > 0 ? "onglet « Enquêtes » sur " + string.Join(", ", sans) : ""));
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
                j.Report(new LigneJournal("info", (e.Action == ActionPlan.Creer ? "Création " : "Mise à jour ") + e.Categorie + " " + e.Cible));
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

    /// <summary>appsettings.json du Service Enquêtes, sans aucun secret.</summary>
    public static class ConfigurationService
    {
        public static string AppSettings(ProfilConnexion p, string compteService, string fuseau)
        {
            var enLigne = p.UrlOrganisation.IndexOf(".dynamics.com", StringComparison.OrdinalIgnoreCase) >= 0;
            var crm = new Dictionary<string, object>
            {
                { "Url", p.UrlOrganisation },
                { "Authentification", enLigne ? "ClientSecret" : (p.Mode == ModeConnexion.Ifd ? "Adfs" : "Windows") },
                { "Utilisateur", enLigne ? "" : (p.Mode == ModeConnexion.Ifd ? "" : (compteService ?? "")) },
                { "ClientId", enLigne ? (compteService ?? "") : (p.Mode == ModeConnexion.Ifd ? "" : "") },
                { "Autorite", enLigne ? (p.Autorite ?? "") : (p.Mode == ModeConnexion.Ifd ? (p.Autorite ?? "") : "") },
                { "DelaiSecondes", 60 },
            };
            var o = new Dictionary<string, object>
            {
                { "Crm", crm },
                { "Portail", new Dictionary<string, object> { { "DossierFile", "" }, { "FuseauHoraire", fuseau ?? "" }, { "RequetesParMinute", 60 }, { "TachesDesactivees", false } } },
                { "Logging", new Dictionary<string, object> { { "LogLevel", new Dictionary<string, object> { { "Default", "Information" }, { "Microsoft.AspNetCore", "Warning" }, { "System.Net.Http.HttpClient", "Warning" } } } } },
                { "AllowedHosts", "*" },
            };
            return Json.Ecrire(o);
        }
    }
}
