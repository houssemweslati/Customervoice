using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CustomerVoice.Installer.Logique;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class BackendSdkTests
    {
        /// <summary>Faux service CRM : répond aux requêtes par une fonction et garde la trace des écritures.</summary>
        sealed class FauxService : IOrganizationService
        {
            public readonly List<string> Fetchs = new List<string>();
            public readonly List<Entity> Crees = new List<Entity>();
            public readonly List<OrganizationRequest> Requetes = new List<OrganizationRequest>();
            public Func<string, IEnumerable<Entity>> Reponses = f => new Entity[0];
            public Guid Create(Entity e) { Crees.Add(e); return Guid.NewGuid(); }
            public Entity Retrieve(string n, Guid id, ColumnSet c) => new Entity(n, id) { ["fullname"] = "Admin", ["domainname"] = "CONTOSO\\admin" };
            public readonly List<Entity> Mises = new List<Entity>();
            public void Update(Entity e) { Mises.Add(e); }
            public readonly List<string> Supprimes = new List<string>();
            public Func<string, Exception> EchecSuppression = n => null;
            public void Delete(string n, Guid id) { var e = EchecSuppression(n); if (e != null) throw e; Supprimes.Add(n); }
            public OrganizationResponse Execute(OrganizationRequest r)
            {
                Requetes.Add(r);
                if (r is WhoAmIRequest) return new WhoAmIResponse { UserId = Guid.NewGuid(), BusinessUnitId = Guid.NewGuid() };
                if (r is RetrieveVersionRequest) return new RetrieveVersionResponse { Version = "9.1.0.643" };
                if (r is CreateRequest) { Crees.Add(((CreateRequest)r).Target); return new CreateResponse { id = Guid.NewGuid() }; }
                if (r is RetrieveEntityRequest)
                {
                    var n = ((RetrieveEntityRequest)r).LogicalName;
                    if (!TableExiste(n)) throw new InvalidOperationException("Could not find entity with name " + n + ".");
                    return new RetrieveEntityResponse { EntityMetadata = new Microsoft.Xrm.Sdk.Metadata.EntityMetadata { LogicalName = n, ObjectTypeCode = n == "contact" ? 2 : n == "account" ? 1 : n == "incident" ? 112 : 10000 } };
                }
                return new OrganizationResponse();
            }
            public Func<string, bool> TableExiste = t => true;
            public EntityCollection RetrieveMultiple(QueryBase q)
            {
                var f = q is FetchExpression ? ((FetchExpression)q).Query : "<fetch><entity name='" + ((QueryExpression)q).EntityName + "'></entity></fetch>";
                Fetchs.Add(f);
                var t = System.Text.RegularExpressions.Regex.Match(f, "entity name='([^']+)'").Groups[1].Value;
                if (!TableExiste(t)) throw new InvalidOperationException("The entity with a name = '" + t + "' with namemapping = 'Logical' was not found in the MetadataCache.");
                return new EntityCollection(Reponses(f).ToList());
            }
            public void Associate(string n, Guid id, Relationship r, EntityReferenceCollection c) { }
            public void Disassociate(string n, Guid id, Relationship r, EntityReferenceCollection c) { }
        }

        static readonly Guid EdInet = Guid.NewGuid(), EdContoso = Guid.NewGuid(), Sol = Guid.NewGuid();

        static FauxService AvecEditeurs(Guid editeurSolution) => new FauxService
        {
            Reponses = f =>
                f.Contains("entity name='publisher'") && f.Contains("value='contoso'") ? new[] { new Entity("publisher", EdContoso) { ["uniquename"] = "contoso", ["customizationprefix"] = "cto" } }
                : f.Contains("entity name='publisher'") && f.Contains("value='inet'") ? new[] { new Entity("publisher", EdInet) { ["uniquename"] = "inet", ["customizationprefix"] = "inet" } }
                : f.Contains("entity name='publisher'") ? new[] {
                    new Entity("publisher", EdInet) { ["uniquename"] = "inet", ["friendlyname"] = "INET", ["customizationprefix"] = "inet" },
                    new Entity("publisher", EdContoso) { ["uniquename"] = "contoso", ["friendlyname"] = "Contoso", ["customizationprefix"] = "cto" } }
                : f.Contains("entity name='solution'") ? new[] { new Entity("solution", Sol) { ["publisherid"] = new EntityReference("publisher", editeurSolution) } }
                : new Entity[0],
        };

        static BackendSdk Sdk(FauxService s) => new BackendSdk(s, Schema.Charger(), "https://crm.exemple.tn");

        static OptionsInstallation OptionsEditeur(string ed) => new OptionsInstallation { Editeur = ed };

        [Fact] public async Task Reattribution_de_la_solution_a_l_editeur_choisi()
        {
            var s = AvecEditeurs(EdInet);
            await Sdk(s).Executer(new ElementPlan(Categorie.Editeur, "contoso", ActionPlan.MettreAJour, ""), OptionsEditeur("contoso"), null, default);
            var m = s.Mises.Single(x => x.LogicalName == "solution");
            Assert.Equal(Sol, m.Id);
            Assert.Equal(EdContoso, ((EntityReference)m["publisherid"]).Id);
        }

        [Fact] public async Task Editeur_introuvable_erreur_claire_sans_modification()
        {
            var s = new FauxService();
            InvalidOperationException ex = null;
            try { await Sdk(s).Executer(new ElementPlan(Categorie.Editeur, "absent", ActionPlan.MettreAJour, ""), OptionsEditeur("absent"), null, default); }
            catch (InvalidOperationException e) { ex = e; }
            Assert.NotNull(ex);
            Assert.Contains("absent", ex.Message);
            Assert.Empty(s.Mises);
        }

        [Fact] public async Task Solution_d_un_autre_editeur_repasse_sur_inet_avant_les_creations()
        {
            var s = AvecEditeurs(EdContoso);
            await Sdk(s).Executer(new ElementPlan(Categorie.Solution, Schema.Solution, ActionPlan.AJour, ""), OptionsEditeur("contoso"), null, default);
            var m = s.Mises.Single(x => x.LogicalName == "solution");
            Assert.Equal(EdInet, ((EntityReference)m["publisherid"]).Id);
        }

        [Fact] public async Task Liste_des_editeurs_modifiables_du_crm()
        {
            var s = AvecEditeurs(EdInet);
            var l = await Sdk(s).Editeurs(default);
            Assert.Equal("inet|contoso", string.Join("|", l.Select(x => x.NomUnique)));
            Assert.Equal("cto", l[1].Prefixe);
            Assert.Contains(s.Fetchs, f => f.Contains("entity name='publisher'") && f.Contains("isreadonly"));
        }

        [Fact] public void Condition_fetchxml_echappe_les_valeurs()
        {
            Assert.Equal("<condition attribute='name' operator='eq' value='a&apos;b&lt;c' />", BackendSdk.C("name", "eq", "a'b<c"));
            Assert.Equal("<condition attribute='parentroleid' operator='null' />", BackendSdk.C("parentroleid", "null"));
            Assert.Contains("<fetch top='1'><entity name='role'><attribute name='roleid' /><filter>", BackendSdk.Fetch("role", "roleid", BackendSdk.C("name", "eq", "x"), "", 1));
        }

        [Fact] public void Connexion_lit_organisation_version_et_solution()
        {
            var s = new FauxService
            {
                Reponses = f => f.Contains("entity name='organization'") ? new[] { new Entity("organization") { ["name"] = "ContosoProd", ["languagecode"] = 1036 } }
                    : f.Contains("entity name='role'") ? new[] { new Entity("role") { ["name"] = "Administrateur système" } }
                    : f.Contains("entity name='solution'") ? new[] { new Entity("solution") { ["version"] = "2.0.0.0" } }
                    : new Entity[0],
            };
            var i = new BackendSdk(s, Schema.Charger(), "https://crm.contoso.local/ContosoProd").Connecter(CancellationToken.None).Result;
            Assert.Equal("ContosoProd", i.Organisation);
            Assert.Equal("9.1.0.643", i.Version);
            Assert.True(i.AdministrateurSysteme);
            Assert.False(i.EnLigne);
            Assert.Equal("2.0.0.0", i.VersionInstallee);
        }

        [Fact] public void Configuration_les_choix_deviennent_des_optionsetvalue()
        {
            var s = new FauxService();
            var b = new BackendSdk(s, Schema.Charger(), "https://crm/Org");
            b.Executer(new ElementPlan(Categorie.Configuration, "configuration", ActionPlan.Creer, null), new OptionsInstallation { UrlPortail = "https://enquetes/" }, new Progress<LigneJournal>(), CancellationToken.None).Wait();
            var c = s.Crees.Single(e => e.LogicalName == "inet_configuration");
            Assert.Equal("https://enquetes", c["inet_urlportail"]);
            Assert.True(c["inet_languepardefaut"] is OptionSetValue);
            Assert.True(c["inet_heuredebut"] is int);
        }

        [Fact] public void Formulaires_filtres_par_code_numerique_de_la_table()
        {
            var s = new FauxService();
            var l = new BackendSdk(s, Schema.Charger(), "https://crm/Org").ListeFormulaires(CancellationToken.None).Result;
            var f = s.Fetchs.Where(x => x.Contains("entity name='systemform'")).ToList();
            Assert.Equal(3, f.Count);
            Assert.Contains("<condition attribute='objecttypecode' operator='eq' value='2' />", f[0]);
            Assert.Contains("<condition attribute='objecttypecode' operator='eq' value='1' />", f[1]);
            Assert.Contains("<condition attribute='objecttypecode' operator='eq' value='112' />", f[2]);
        }

        [Fact] public void Tables_de_la_solution_absentes_sans_exception_ni_requete()
        {
            var s = new FauxService { TableExiste = t => !t.StartsWith("inet_") };
            var b = new BackendSdk(s, Schema.Charger(), "https://crm/Org");
            Assert.Equal(0, b.NombreCausesRacines(CancellationToken.None).Result);
            Assert.False(b.DemoPresente(CancellationToken.None).Result);
            Assert.False(s.Fetchs.Any(f => f.Contains("entity name='inet_")));
        }

        [Fact] public void Anciennes_custom_apis_cherchees_partout_ou_la_table_existe()
        {
            Assert.NotNull(new BackendSdk(new FauxService(), Schema.Charger(), "https://crm.contoso.local/ContosoProd").LireCustomApis(CancellationToken.None).Result);
            Assert.Null(new BackendSdk(new FauxService { TableExiste = t => t != "customapi" }, Schema.Charger(), "https://crm/Org").LireCustomApis(CancellationToken.None).Result);
        }

        static Func<string, IEnumerable<Entity>> Trouve(params string[] entites) =>
            f => entites.Any(n => f.Contains("entity name='" + n + "'")) ? new[] { new Entity("x", Guid.NewGuid()) } : new Entity[0];

        [Fact] public void Retrait_d_une_ancienne_custom_api_supprime_l_api_puis_son_type_de_plugin()
        {
            var s = new FauxService { Reponses = Trouve("customapi", "plugintype") };
            var b = new BackendSdk(s, Schema.Charger(), "https://crm/Org");
            var j = new List<LigneJournal>();
            b.Executer(new ElementPlan(Categorie.Obsolete, "inet_PublierEnquete", ActionPlan.Supprimer, ""), null, new Progress<LigneJournal>(j.Add), CancellationToken.None).Wait();
            Assert.Equal("customapi,plugintype", string.Join(",", s.Supprimes));
        }

        [Fact] public void Retrait_de_l_ancienne_dll_workflows_types_puis_assembly_et_dependance_signalee_sans_bloquer()
        {
            var s = new FauxService { Reponses = Trouve("pluginassembly", "plugintype") };
            new BackendSdk(s, Schema.Charger(), "https://crm/Org").Executer(new ElementPlan(Categorie.Obsolete, Obsoletes.AssemblyWorkflows, ActionPlan.Supprimer, ""), null, new Progress<LigneJournal>(_ => { }), CancellationToken.None).Wait();
            Assert.Equal("pluginassembly", s.Supprimes.Last());
            Assert.Contains("plugintype", s.Supprimes);

            var bloque = new FauxService { Reponses = Trouve("pluginassembly", "plugintype"), EchecSuppression = n => n == "plugintype" ? new InvalidOperationException("utilisé par un processus") : null };
            var msgs = new List<LigneJournal>();
            var journal = new SyncProgress(msgs.Add);
            new BackendSdk(bloque, Schema.Charger(), "https://crm/Org").Executer(new ElementPlan(Categorie.Obsolete, Obsoletes.AssemblyWorkflows, ActionPlan.Supprimer, ""), null, journal, CancellationToken.None).Wait();
            Assert.Contains(msgs, m => m.Niveau == "attention" && m.Texte.Contains("utilisé par un processus"));
            Assert.False(bloque.Supprimes.Contains("pluginassembly"));
        }

        sealed class SyncProgress : IProgress<LigneJournal> { readonly Action<LigneJournal> _a; public SyncProgress(Action<LigneJournal> a) { _a = a; } public void Report(LigneJournal v) { _a(v); } }

        [Fact] public void Profondeur_ramenee_au_niveau_autorise_par_le_privilege()
        {
            // prvReadUserQuery : pas de niveau Organisation → Division (le plus haut autorisé sous Organisation)
            Assert.Equal(PrivilegeDepth.Local, BackendSdk.ProfondeurAutorisee(PrivilegeDepth.Global, true, true, false, false));
            Assert.Equal(PrivilegeDepth.Global, BackendSdk.ProfondeurAutorisee(PrivilegeDepth.Global, true, true, true, true));
            Assert.Equal(PrivilegeDepth.Basic, BackendSdk.ProfondeurAutorisee(PrivilegeDepth.Deep, true, false, false, false));
            // privilège d'organisation seulement (ex. prvExportCustomization) : relevé à Organisation
            Assert.Equal(PrivilegeDepth.Global, BackendSdk.ProfondeurAutorisee(PrivilegeDepth.Basic, false, false, false, true));
        }

        [Fact] public void Privileges_en_double_fusionnes_au_niveau_le_plus_haut()
        {
            var a = Guid.NewGuid(); var b = Guid.NewGuid();
            var r = BackendSdk.Fusionner(new[] {
                new RolePrivilege { PrivilegeId = a, Depth = PrivilegeDepth.Basic }, new RolePrivilege { PrivilegeId = b, Depth = PrivilegeDepth.Local },
                new RolePrivilege { PrivilegeId = a, Depth = PrivilegeDepth.Global } });
            Assert.Equal(2, r.Length);
            Assert.Equal(PrivilegeDepth.Global, r.Single(x => x.PrivilegeId == a).Depth);
        }

        [Fact] public void Web_resource_creee_dans_la_solution()
        {
            var s = new FauxService();
            var b = new BackendSdk(s, Schema.Charger(), "https://crm/Org");
            b.Executer(new ElementPlan(Categorie.WebResource, "inet_/enquetes/a.html", ActionPlan.Creer, null, new WebResourceDef("inet_/enquetes/a.html", 1, new byte[] { 65 })),
                new OptionsInstallation(), new Progress<LigneJournal>(), CancellationToken.None).Wait();
            var r = s.Requetes.OfType<CreateRequest>().Single();
            Assert.Equal("EnquetesCRM", r.Parameters["SolutionUniqueName"]);
            Assert.Equal("QQ==", r.Target["content"]);
            Assert.Equal(1, ((OptionSetValue)r.Target["webresourcetype"]).Value);
        }
    }
}
