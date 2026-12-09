using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CustomerVoice.Installer.Logique
{
    // ---------- Plugins ----------

    public sealed class EtapeDef
    {
        public EtapeDef(string nom, string type, string message, string table, int etape, int mode, string filtre, string image = null)
        { Nom = nom; Type = type; Message = message; Table = table; Etape = etape; Mode = mode; Filtre = filtre ?? ""; ImageAvant = image ?? ""; }
        public string Nom { get; }
        public string Type { get; }
        public string Message { get; }
        public string Table { get; }
        /// <summary>20 pré-opération, 40 post-opération.</summary>
        public int Etape { get; }
        /// <summary>0 synchrone, 1 asynchrone.</summary>
        public int Mode { get; }
        public string Filtre { get; }
        /// <summary>Colonnes de l'image avant « PreImage » (vide : pas d'image).</summary>
        public string ImageAvant { get; }

        public bool Equivalent(EtapeDef e)
        {
            return e != null && e.Type == Type && e.Message == Message && e.Table == Table && e.Etape == Etape && e.Mode == Mode
                && Norm(e.Filtre) == Norm(Filtre) && Norm(e.ImageAvant) == Norm(ImageAvant);
        }
        static string Norm(string s) { return string.Join(",", (s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).OrderBy(x => x)); }
    }

    public sealed class AssemblyExistante
    {
        public AssemblyExistante(bool existe, string version, string empreinte) { Existe = existe; Version = version; Empreinte = empreinte; }
        public bool Existe { get; }
        public string Version { get; }
        public string Empreinte { get; }
    }

    public static class Plugins
    {
        public const string Assembly = "CustomerVoice.Plugins";
        const string P = "CustomerVoice.Plugins.";
        const string ImageRelance = "inet_statut,inet_nbrelances,inet_enquete,inet_contact,inet_expiration";

        /// <summary>Étapes de docs/registration.md.</summary>
        public static readonly IReadOnlyList<EtapeDef> Etapes = new[]
        {
            new EtapeDef("Enquêtes · publication", P + "PublishSurveyPlugin", "Update", "inet_enquete", 20, 0, "inet_demandepublication"),
            new EtapeDef("Enquêtes · invitation (pré)", P + "InvitationPlugin", "Create", "inet_invitation", 20, 0, ""),
            new EtapeDef("Enquêtes · invitation (post)", P + "InvitationPlugin", "Create", "inet_invitation", 40, 0, ""),
            new EtapeDef("Enquêtes · relance (pré)", P + "InvitationPlugin", "Update", "inet_invitation", 20, 0, "inet_demanderelance", ImageRelance),
            new EtapeDef("Enquêtes · relance (post)", P + "InvitationPlugin", "Update", "inet_invitation", 40, 0, "inet_demanderelance"),
            new EtapeDef("Enquêtes · réponse terminée (création)", P + "ResponseCompletedPlugin", "Create", "inet_reponse", 40, 1, ""),
            new EtapeDef("Enquêtes · réponse terminée (mise à jour)", P + "ResponseCompletedPlugin", "Update", "inet_reponse", 40, 1, "inet_statut"),
            new EtapeDef("Enquêtes · retour (pré)", P + "RetourPlugin", "Update", "inet_retour", 20, 0, "inet_statut", "inet_causeracine"),
            new EtapeDef("Enquêtes · retour (post)", P + "RetourPlugin", "Update", "inet_retour", 40, 0, "inet_statut"),
        };

        /// <summary>Types à enregistrer : plugins des étapes et des Custom APIs.</summary>
        public static IReadOnlyList<string> Types { get { return Etapes.Select(e => e.Type).Concat(CustomApis.Toutes.Select(a => a.Type)).Distinct().ToList(); } }

        public static IReadOnlyList<ElementPlan> Comparer(IReadOnlyList<EtapeDef> existantes)
        {
            var r = new List<ElementPlan>();
            foreach (var e in Etapes)
            {
                var x = existantes.FirstOrDefault(s => s.Nom == e.Nom);
                r.Add(new ElementPlan(Categorie.Etape, e.Nom, x == null ? ActionPlan.Creer : x.Equivalent(e) ? ActionPlan.AJour : ActionPlan.MettreAJour,
                    x == null ? e.Message + " " + e.Table : x.Equivalent(e) ? "" : "réglages différents", e));
            }
            return r;
        }

        public static ElementPlan ComparerAssembly(AssemblyExistante a, string version, string empreinte)
        {
            return Assemblies.Comparer(Assembly, a, version, empreinte);
        }
    }

    /// <summary>Custom Workflow Activities (CustomerVoice.Workflows.dll).</summary>
    public static class Workflows
    {
        public const string Assembly = "CustomerVoice.Workflows";
        public const string Groupe = "Enquêtes CRM";
        const string P = "CustomerVoice.Workflows.";
        public static readonly IReadOnlyList<string> Types = new[]
        {
            P + "EnvoyerEnquete", P + "RelancerInvitation", P + "ExpirerInvitations", P + "CloturerCampagne",
            P + "TraiterCampagnes", P + "EscaladerRetours", P + "AnonymiserReponses",
        };
    }

    public static class Assemblies
    {
        /// <summary>Comparaison d'une assembly (plugins ou workflows) par version et empreinte du contenu.</summary>
        public static ElementPlan Comparer(string nom, AssemblyExistante a, string version, string empreinte)
        {
            if (empreinte == null) return new ElementPlan(Categorie.Assembly, nom, ActionPlan.Conflit, nom + ".dll absente du dossier crm\\plugins : compiler sous Windows (voir LISEZMOI)");
            if (a == null || !a.Existe) return new ElementPlan(Categorie.Assembly, nom, ActionPlan.Creer, "version " + version);
            if (a.Version != version || a.Empreinte != empreinte) return new ElementPlan(Categorie.Assembly, nom, ActionPlan.MettreAJour, a.Version + " → " + version);
            return new ElementPlan(Categorie.Assembly, nom, ActionPlan.AJour, version);
        }
    }

    // ---------- Custom APIs (online, ou on-prem si la table customapi existe) ----------

    /// <summary>Types Dataverse des paramètres : 0 Boolean, 7 Integer, 10 String, 12 Guid.</summary>
    public sealed class ParametreApi
    {
        public ParametreApi(string nom, int type, bool facultatif = false, string description = null) { Nom = nom; Type = type; Facultatif = facultatif; Description = description ?? nom; }
        public string Nom { get; }
        public int Type { get; }
        public bool Facultatif { get; }
        public string Description { get; }
    }

    public sealed class CustomApiDef
    {
        public CustomApiDef(string nomUnique, string libelle, string description, string type, IReadOnlyList<ParametreApi> entrees, IReadOnlyList<ParametreApi> sorties)
        { NomUnique = nomUnique; Libelle = libelle; Description = description; Type = type; Entrees = entrees; Sorties = sorties; }
        public string NomUnique { get; }
        public string Libelle { get; }
        public string Description { get; }
        public string Type { get; }
        public IReadOnlyList<ParametreApi> Entrees { get; }
        public IReadOnlyList<ParametreApi> Sorties { get; }
    }

    public static class CustomApis
    {
        public const int Booleen = 0, Entier = 7, Texte = 10, Guid = 12;

        public static readonly IReadOnlyList<CustomApiDef> Toutes = new[]
        {
            new CustomApiDef("inet_PublierEnquete", "Publier une enquête", "Publie une nouvelle version figée de l'enquête (erreurs : une par ligne).", "CustomerVoice.Plugins.PublierEnqueteApi",
                new[] { new ParametreApi("EnqueteId", Guid) }, new[] { new ParametreApi("VersionId", Guid), new ParametreApi("Numero", Entier) }),
            new CustomApiDef("inet_EnvoyerEnquete", "Envoyer une enquête", "Crée une invitation pour un contact (exclusions appliquées) et envoie l'e-mail.", "CustomerVoice.Plugins.EnvoyerEnqueteApi",
                new[] { new ParametreApi("EnqueteId", Guid), new ParametreApi("ContactId", Guid), new ParametreApi("Canal", Entier, true), new ParametreApi("IncidentId", Guid, true) },
                new[] { new ParametreApi("InvitationId", Guid), new ParametreApi("Statut", Entier), new ParametreApi("Motif", Entier) }),
            new CustomApiDef("inet_RelancerInvitation", "Relancer une invitation", "Relance avec un nouveau lien si la relance est permise.", "CustomerVoice.Plugins.RelancerInvitationApi",
                new[] { new ParametreApi("InvitationId", Guid) }, new[] { new ParametreApi("Relancee", Booleen) }),
        };

        /// <summary>existantes = null : la table customapi n'existe pas (on-prem 9.0) → rien à faire.</summary>
        public static IReadOnlyList<ElementPlan> Comparer(IReadOnlyList<string> existantes, bool assemblyDisponible)
        {
            if (existantes == null) return new[] { new ElementPlan(Categorie.CustomApi, "Custom APIs", ActionPlan.AJour, "non disponibles sur cette version (déclencheurs de colonnes utilisés)") };
            return Toutes.Select(a => !assemblyDisponible
                ? new ElementPlan(Categorie.CustomApi, a.NomUnique, ActionPlan.Conflit, "assembly des plugins absente", a)
                : new ElementPlan(Categorie.CustomApi, a.NomUnique, existantes.Contains(a.NomUnique) ? ActionPlan.AJour : ActionPlan.Creer, a.Libelle, a)).ToList();
        }
    }

    // ---------- Rôles ----------

    public enum Profondeur { Utilisateur = 1, Division = 2, DivisionEtSousDivisions = 4, Organisation = 8 }

    public enum TypePrivilege { Create, Read, Write, Delete, Append, AppendTo, Assign }

    /// <summary>Privilège sur une table de la solution (résolu par les métadonnées) ou privilège standard par son nom.</summary>
    public sealed class PrivilegeDef
    {
        public PrivilegeDef(string table, TypePrivilege type, Profondeur profondeur) { Table = table; Type = type; Profondeur = profondeur; }
        public PrivilegeDef(string nomStandard, Profondeur profondeur) { NomStandard = nomStandard; Profondeur = profondeur; }
        public string Table { get; }
        public TypePrivilege Type { get; }
        public string NomStandard { get; }
        public Profondeur Profondeur { get; }
        public override string ToString() { return (NomStandard ?? "prv" + Type + " " + Table) + " (" + Profondeur + ")"; }
    }

    public sealed class RoleDef
    {
        public RoleDef(string nom, IReadOnlyList<PrivilegeDef> privileges) { Nom = nom; Privileges = privileges; }
        public string Nom { get; }
        public IReadOnlyList<PrivilegeDef> Privileges { get; }
    }

    public static class Roles
    {
        public const string Responsable = "Enquêtes – Responsable", Agent = "Enquêtes – Agent", Lecteur = "Enquêtes – Lecteur", Portail = "Enquêtes – Portail";
        static readonly TypePrivilege[] Tous = { TypePrivilege.Create, TypePrivilege.Read, TypePrivilege.Write, TypePrivilege.Delete, TypePrivilege.Append, TypePrivilege.AppendTo, TypePrivilege.Assign };

        public static IReadOnlyList<RoleDef> Construire(Schema s)
        {
            var tables = s.Tables.Where(t => !t.Standard).Select(t => t.Nom).ToList();
            Func<string, TypePrivilege[], Profondeur, IEnumerable<PrivilegeDef>> p = (t, types, d) => types.Select(x => new PrivilegeDef(t, x, d));
            var R = new[] { TypePrivilege.Read };
            var CRWA = new[] { TypePrivilege.Create, TypePrivilege.Read, TypePrivilege.Write, TypePrivilege.Append, TypePrivilege.AppendTo };
            var O = Profondeur.Organisation;

            var responsable = tables.SelectMany(t => p(t, Tous, O)).ToList();

            var agent = tables.SelectMany(t => p(t, R, O)).ToList();
            foreach (var t in new[] { "inet_invitation", "inet_reponse", "inet_reponsequestion" }) agent.AddRange(p(t, CRWA.Where(x => x != TypePrivilege.Read).ToArray(), Profondeur.Utilisateur));
            agent.AddRange(p("inet_retour", new[] { TypePrivilege.Write, TypePrivilege.Append, TypePrivilege.AppendTo }, Profondeur.Division));
            agent.AddRange(p("inet_demandergpd", new[] { TypePrivilege.Create, TypePrivilege.Append }, Profondeur.Utilisateur));

            var lecteur = tables.SelectMany(t => p(t, R, O)).ToList();

            // Compte du Service Enquêtes : lecture de tout, écriture de ce que le portail et les tâches modifient.
            var portail = tables.SelectMany(t => p(t, R, O)).ToList();
            foreach (var t in new[] { "inet_invitation", "inet_reponse", "inet_reponsequestion" }) portail.AddRange(p(t, new[] { TypePrivilege.Create, TypePrivilege.Write, TypePrivilege.Append, TypePrivilege.AppendTo }, O));
            foreach (var t in new[] { "inet_campagne", "inet_configuration" }) portail.AddRange(p(t, new[] { TypePrivilege.Write, TypePrivilege.AppendTo }, O));
            portail.AddRange(p("inet_retour", new[] { TypePrivilege.Write, TypePrivilege.Assign, TypePrivilege.AppendTo }, O));
            portail.AddRange(p("inet_enquete", new[] { TypePrivilege.AppendTo }, O));
            portail.AddRange(p("inet_enqueteversion", new[] { TypePrivilege.AppendTo }, O));
            foreach (var n in new[] { "prvReadContact", "prvWriteContact", "prvAppendToContact", "prvReadQuery", "prvReadUserQuery", "prvReadUser", "prvAppendToUser",
                "prvReadQueue", "prvAppendToQueue", "prvCreateActivity", "prvReadActivity", "prvWriteActivity", "prvAppendActivity", "prvSendEmail",
                "prvCreateNote", "prvReadNote", "prvWriteNote", "prvDeleteNote", "prvAppendNote", "prvReadIncident", "prvReadBusinessUnit" })
                portail.Add(new PrivilegeDef(n, O));
            agent.Add(new PrivilegeDef("prvReadContact", Profondeur.Division));

            return new[] { new RoleDef(Responsable, responsable), new RoleDef(Agent, agent), new RoleDef(Lecteur, lecteur), new RoleDef(Portail, portail) };
        }
    }

    // ---------- Web resources, application, formulaires, référentiels ----------

    public sealed class WebResourceDef
    {
        public WebResourceDef(string nom, int type, byte[] contenu) { Nom = nom; Type = type; Contenu = contenu; }
        /// <summary>inet_/enquetes/accueil.html</summary>
        public string Nom { get; }
        /// <summary>1 HTML, 2 CSS, 3 JScript, 5 PNG, 10 SVG.</summary>
        public int Type { get; }
        public byte[] Contenu { get; }
        public string Libelle { get { return "Enquêtes — " + Nom.Substring(Nom.LastIndexOf('/') + 1); } }
    }

    public static class WebResources
    {
        public static readonly IReadOnlyList<string> Pages = new[] { "accueil", "editeur", "regles", "campagnes", "retours", "questionnaire", "tableau", "admin" };

        /// <summary>Fichiers du dossier crm/webresources (chemins relatifs à inet_/…).</summary>
        public static IReadOnlyList<WebResourceDef> Depuis(IEnumerable<KeyValuePair<string, byte[]>> fichiers)
        {
            var r = new List<WebResourceDef>();
            foreach (var f in fichiers)
            {
                var nom = f.Key.Replace('\\', '/').TrimStart('/');
                var ext = nom.Substring(nom.LastIndexOf('.') + 1).ToLowerInvariant();
                int type = ext == "html" || ext == "htm" ? 1 : ext == "css" ? 2 : ext == "js" ? 3 : ext == "png" ? 5 : ext == "svg" ? 10 : 0;
                if (type == 0 || !nom.StartsWith("inet_/", StringComparison.Ordinal)) continue;
                r.Add(new WebResourceDef(nom, type, f.Value));
            }
            return r.OrderBy(x => x.Nom, StringComparer.Ordinal).ToList();
        }

        /// <summary>existantes : nom → contenu base64 actuel.</summary>
        public static IReadOnlyList<ElementPlan> Comparer(IReadOnlyList<WebResourceDef> attendues, IDictionary<string, string> existantes)
        {
            return attendues.Select(w =>
            {
                string actuel;
                if (!existantes.TryGetValue(w.Nom, out actuel)) return new ElementPlan(Categorie.WebResource, w.Nom, ActionPlan.Creer, Taille(w.Contenu.Length), w);
                return actuel == Convert.ToBase64String(w.Contenu)
                    ? new ElementPlan(Categorie.WebResource, w.Nom, ActionPlan.AJour, "", w)
                    : new ElementPlan(Categorie.WebResource, w.Nom, ActionPlan.MettreAJour, "contenu modifié, " + Taille(w.Contenu.Length), w);
            }).ToList();
        }

        static string Taille(int n) { return (n / 1024) + " Ko"; }
    }

    public static class Application
    {
        public const string NomUnique = "inet_EnquetesCRM";
        public const string Nom = "Enquêtes CRM";

        /// <summary>Plan de site : une zone, deux groupes, une entrée par page (web resources) et les tables utiles.</summary>
        public static string PlanDeSite()
        {
            Func<string, string, string, string> page = (id, titre, wr) =>
                "<SubArea Id=\"inet_sa_" + id + "\" Url=\"$webresource:inet_/enquetes/" + wr + ".html\" Client=\"All,Outlook,OutlookLaptopClient,OutlookWorkstationClient,Web\" AvailableOffline=\"false\" PassParams=\"false\">"
                + "<Titles><Title LCID=\"1036\" Title=\"" + titre + "\"/><Title LCID=\"1033\" Title=\"" + titre + "\"/></Titles></SubArea>";
            Func<string, string, string> table = (t, titre) =>
                "<SubArea Id=\"inet_sa_" + t + "\" Entity=\"" + t + "\"><Titles><Title LCID=\"1036\" Title=\"" + titre + "\"/><Title LCID=\"1033\" Title=\"" + titre + "\"/></Titles></SubArea>";
            return "<SiteMap IntroducedVersion=\"7.0.0.0\"><Area Id=\"inet_zone\" ShowGroups=\"true\" IntroducedVersion=\"7.0.0.0\">"
                + "<Titles><Title LCID=\"1036\" Title=\"Enquêtes\"/><Title LCID=\"1033\" Title=\"Surveys\"/></Titles>"
                + "<Group Id=\"inet_groupe_pilotage\" IsProfile=\"false\"><Titles><Title LCID=\"1036\" Title=\"Pilotage\"/><Title LCID=\"1033\" Title=\"Monitoring\"/></Titles>"
                + page("tableau", "Tableau de bord", "tableau") + page("retours", "Retours à traiter", "retours") + page("questionnaire", "Questionnaire agent", "questionnaire")
                + "</Group><Group Id=\"inet_groupe_conception\" IsProfile=\"false\"><Titles><Title LCID=\"1036\" Title=\"Conception\"/><Title LCID=\"1033\" Title=\"Design\"/></Titles>"
                + page("accueil", "Enquêtes", "accueil") + page("campagnes", "Campagnes", "campagnes") + page("admin", "Administration", "admin")
                + "</Group><Group Id=\"inet_groupe_donnees\" IsProfile=\"false\"><Titles><Title LCID=\"1036\" Title=\"Données\"/><Title LCID=\"1033\" Title=\"Data\"/></Titles>"
                + table("inet_reponse", "Réponses") + table("inet_invitation", "Invitations") + table("inet_retour", "Retours") + table("contact", "Contacts")
                + "</Group></Area></SiteMap>";
        }

        /// <summary>Tables de l'application (ajoutées comme composants).</summary>
        public static readonly IReadOnlyList<string> Tables = new[] { "inet_enquete", "inet_reponse", "inet_invitation", "inet_retour", "inet_campagne", "contact", "incident" };
    }

    public static class Formulaires
    {
        public const string Onglet = "inet_onglet_enquetes";
        public const string Controle = "WebResource_inet_questionnaire";
        public static readonly IReadOnlyList<string> Tables = new[] { "contact", "incident" };
    }

    public static class References
    {
        public static readonly IReadOnlyList<string> CausesRacines = new[]
        {
            "Délai d'intervention", "Qualité de l'intervention", "Accueil et communication", "Facturation", "Produit ou équipement défectueux",
        };
    }

    public static class Empreinte
    {
        public static string Sha256(byte[] b)
        {
            using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(b).Select(x => x.ToString("x2")));
        }
    }
}
