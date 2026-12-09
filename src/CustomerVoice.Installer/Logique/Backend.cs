using CustomerVoice;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>
    /// Lecture et écriture dans le CRM par la Web API (métadonnées comprises). Ne supprime jamais rien,
    /// sauf la démo, et seulement les enregistrements marqués.
    /// </summary>
    public sealed class Backend : IBackend
    {
        readonly CrmApi _api;
        readonly Schema _schema;
        int _langue = 1036;
        Guid _divisionRacine, _moi;
        readonly Dictionary<string, string> _ensembles = new Dictionary<string, string>();

        public Backend(CrmApi api, Schema schema) { _api = api; _schema = schema; }

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        object Libelle(string texte)
        {
            return D("@odata.type", "Microsoft.Dynamics.CRM.Label", "LocalizedLabels", new List<object> { D("@odata.type", "Microsoft.Dynamics.CRM.LocalizedLabel", "Label", texte, "LanguageCode", _langue) });
        }

        static string LibelleDe(Dictionary<string, object> o, string k)
        {
            var l = o.O(k);
            return l == null ? null : l.O("UserLocalizedLabel").S("Label") ?? l.A("LocalizedLabels").OfType<Dictionary<string, object>>().Select(x => x.S("Label")).FirstOrDefault();
        }

        async Task<string> Ensemble(string table, CancellationToken ct)
        {
            string s;
            if (_ensembles.TryGetValue(table, out s)) return s;
            var o = await _api.Get("EntityDefinitions(LogicalName='" + table + "')?$select=EntitySetName", ct).ConfigureAwait(false);
            return _ensembles[table] = o.S("EntitySetName");
        }

        string Bind(string ensemble, Guid id) { return "/" + ensemble + "(" + id + ")"; }

        // ---------- Lecture ----------

        /// <summary>Organisations du serveur (URL sans nom d'organisation, on-prem).</summary>
        public async Task<IReadOnlyList<InstanceCrm>> Decouvrir(string url, CancellationToken ct)
        {
            return Decouverte.Analyser(await _api.Envoyer(HttpMethod.Get, Decouverte.Adresse(url), null, ct).ConfigureAwait(false));
        }

        public async Task<InfosConnexion> Connecter(CancellationToken ct)
        {
            var moi = await _api.Get("WhoAmI", ct).ConfigureAwait(false);
            _moi = moi.G("UserId").Value;
            _divisionRacine = moi.G("BusinessUnitId").Value;
            var org = (await _api.Liste("organizations?$select=name,languagecode,isauditenabled", ct).ConfigureAwait(false)).First();
            _langue = org.I("languagecode") ?? 1036;
            var version = await _api.Get("RetrieveVersion()", ct).ConfigureAwait(false);
            var u = await _api.Get("systemusers(" + _moi + ")?$select=fullname,domainname", ct).ConfigureAwait(false);
            var roles = await _api.Liste("systemusers(" + _moi + ")/systemuserroles_association?$select=name", ct).ConfigureAwait(false);
            var sol = (await _api.Liste("solutions?$select=version&$filter=uniquename eq '" + Schema.Solution + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            // Division racine (les rôles s'y créent).
            var racine = (await _api.Liste("businessunits?$select=businessunitid&$filter=_parentbusinessunitid_value eq null", ct).ConfigureAwait(false)).FirstOrDefault();
            if (racine != null) _divisionRacine = racine.G("businessunitid").Value;
            return new InfosConnexion
            {
                Organisation = org.S("name"), Url = _api.Racine.Replace("/api/data/v9.0/", ""), Version = version.S("Version"),
                EnLigne = _api.Racine.IndexOf(".dynamics.com", StringComparison.OrdinalIgnoreCase) >= 0,
                Utilisateur = u.S("fullname") + " (" + u.S("domainname") + ")", UtilisateurId = _moi,
                AdministrateurSysteme = roles.Any(r => r.S("name") == "System Administrator" || r.S("name") == "Administrateur système"),
                VersionInstallee = sol == null ? null : sol.S("version"),
            };
        }

        public async Task<bool> SolutionExiste(CancellationToken ct)
        {
            return (await _api.Liste("solutions?$select=solutionid&$filter=uniquename eq '" + Schema.Solution + "'", ct).ConfigureAwait(false)).Count > 0;
        }

        static TypeColonne? Type(string t)
        {
            switch (t)
            {
                case "String": return TypeColonne.Texte;
                case "Memo": return TypeColonne.Multiligne;
                case "Integer": return TypeColonne.Entier;
                case "Decimal": return TypeColonne.Decimal;
                case "Boolean": return TypeColonne.OuiNon;
                case "DateTime": return TypeColonne.DateHeure;
                case "Picklist": return TypeColonne.Choix;
                case "Lookup": case "Customer": case "Owner": return TypeColonne.Recherche;
                default: return null;
            }
        }

        public async Task<EtatSchema> LireSchema(Schema s, CancellationToken ct)
        {
            var r = new Dictionary<string, TableExistante>();
            foreach (var t in s.Tables)
            {
                var e = await _api.GetOuNull("EntityDefinitions(LogicalName='" + t.Nom + "')?$select=LogicalName,HasActivities,IsAuditEnabled"
                    + "&$expand=Attributes($select=LogicalName,AttributeType,DisplayName),Keys($select=LogicalName)", ct).ConfigureAwait(false);
                if (e == null) continue;
                var longueurs = new Dictionary<string, int>();
                foreach (var cast in new[] { "StringAttributeMetadata", "MemoAttributeMetadata" })
                    foreach (var a in await _api.Liste("EntityDefinitions(LogicalName='" + t.Nom + "')/Attributes/Microsoft.Dynamics.CRM." + cast + "?$select=LogicalName,MaxLength", ct).ConfigureAwait(false))
                        if (a.I("MaxLength").HasValue) longueurs[a.S("LogicalName")] = a.I("MaxLength").Value;
                var options = new Dictionary<string, List<int>>();
                foreach (var a in await _api.Liste("EntityDefinitions(LogicalName='" + t.Nom + "')/Attributes/Microsoft.Dynamics.CRM.PicklistAttributeMetadata?$select=LogicalName&$expand=OptionSet($select=Options)", ct).ConfigureAwait(false))
                    options[a.S("LogicalName")] = a.O("OptionSet").A("Options").OfType<Dictionary<string, object>>().Select(o => o.I("Value") ?? 0).ToList();
                var cols = new Dictionary<string, ColonneExistante>();
                foreach (var a in e.A("Attributes").OfType<Dictionary<string, object>>())
                {
                    var nom = a.S("LogicalName");
                    if (!t.Colonnes.Any(c => c.Nom == nom)) continue;
                    var ty = Type(a.S("AttributeType"));
                    if (ty == null) continue;
                    int lg; List<int> op;
                    cols[nom] = new ColonneExistante(ty.Value, longueurs.TryGetValue(nom, out lg) ? (int?)lg : null, LibelleDe(a, "DisplayName"), options.TryGetValue(nom, out op) ? op : null);
                }
                r[t.Nom] = new TableExistante(e.B("HasActivities"), cols, e.A("Keys").OfType<Dictionary<string, object>>().Select(k => k.S("LogicalName")).ToList(),
                    e.O("IsAuditEnabled") != null && e.O("IsAuditEnabled").B("Value"));
            }
            return new EtatSchema(r);
        }

        public async Task<bool> AuditOrganisation(CancellationToken ct)
        {
            return (await _api.Liste("organizations?$select=isauditenabled", ct).ConfigureAwait(false)).First().B("isauditenabled");
        }

        public async Task<AssemblyExistante> LireAssembly(string nom, CancellationToken ct)
        {
            var a = (await _api.Liste("pluginassemblies?$select=version,description&$filter=name eq '" + nom + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            // L'empreinte du contenu est gardée dans la description à l'enregistrement.
            return a == null ? new AssemblyExistante(false, null, null) : new AssemblyExistante(true, a.S("version"), (a.S("description") ?? "").Replace("sha256:", ""));
        }

        public async Task<IReadOnlyList<EtapeDef>> LireEtapes(CancellationToken ct)
        {
            var r = new List<EtapeDef>();
            var etapes = await _api.Liste("sdkmessageprocessingsteps?$select=name,stage,mode,filteringattributes&$filter=startswith(name,'Enquêtes ·')"
                + "&$expand=plugintypeid($select=typename),sdkmessageid($select=name),sdkmessagefilterid($select=primaryobjecttypecode)", ct).ConfigureAwait(false);
            foreach (var e in etapes)
            {
                var images = await _api.Liste("sdkmessageprocessingstepimages?$select=attributes&$filter=_sdkmessageprocessingstepid_value eq " + e.G("sdkmessageprocessingstepid") + " and entityalias eq 'PreImage'", ct).ConfigureAwait(false);
                r.Add(new EtapeDef(e.S("name"), e.O("plugintypeid").S("typename"), e.O("sdkmessageid").S("name"), e.O("sdkmessagefilterid") == null ? "" : e.O("sdkmessagefilterid").S("primaryobjecttypecode"),
                    e.I("stage") ?? 0, e.I("mode") ?? 0, e.S("filteringattributes"), images.Select(i => i.S("attributes")).FirstOrDefault()));
            }
            return r;
        }

        public async Task<IReadOnlyList<string>> LireCustomApis(CancellationToken ct)
        {
            if (await _api.GetOuNull("EntityDefinitions(LogicalName='customapi')?$select=LogicalName", ct).ConfigureAwait(false) == null) return null;
            return (await _api.Liste("customapis?$select=uniquename&$filter=startswith(uniquename,'inet_')", ct).ConfigureAwait(false)).Select(a => a.S("uniquename")).ToList();
        }

        /// <summary>Custom API non liée, action (pas une fonction), exécutée par le plugin indiqué ; paramètres et propriétés de réponse.</summary>
        async Task CustomApi(CustomApiDef a, CancellationToken ct)
        {
            var type = (await _api.Liste("plugintypes?$select=plugintypeid&$filter=typename eq '" + a.Type + "'", ct).ConfigureAwait(false)).First().G("plugintypeid").Value;
            var id = await _api.Creer("customapis", D("uniquename", a.NomUnique, "name", a.NomUnique, "displayname", a.Libelle, "description", a.Description,
                "bindingtype", 0, "isfunction", false, "isprivate", false, "allowedcustomprocessingsteptype", 0, "plugintypeid@odata.bind", Bind("plugintypes", type)), ct, solution: true).ConfigureAwait(false);
            foreach (var p in a.Entrees)
                await _api.Creer("customapirequestparameters", D("uniquename", p.Nom, "name", a.NomUnique + "." + p.Nom, "displayname", p.Nom, "description", p.Description,
                    "type", p.Type, "isoptional", p.Facultatif, "customapiid@odata.bind", Bind("customapis", id)), ct, solution: true).ConfigureAwait(false);
            foreach (var p in a.Sorties)
                await _api.Creer("customapiresponseproperties", D("uniquename", p.Nom, "name", a.NomUnique + "." + p.Nom, "displayname", p.Nom, "description", p.Description,
                    "type", p.Type, "customapiid@odata.bind", Bind("customapis", id)), ct, solution: true).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<string>> LireRoles(CancellationToken ct)
        {
            return (await _api.Liste("roles?$select=name&$filter=startswith(name,'Enquêtes') and _parentroleid_value eq null", ct).ConfigureAwait(false)).Select(r => r.S("name")).ToList();
        }

        public async Task<IDictionary<string, string>> LireWebResources(IEnumerable<string> noms, CancellationToken ct)
        {
            var r = new Dictionary<string, string>();
            foreach (var w in await _api.Liste("webresourceset?$select=name,content&$filter=startswith(name,'inet_/')", ct).ConfigureAwait(false))
                r[w.S("name")] = w.S("content") ?? "";
            return r;
        }

        public async Task<bool> ApplicationExiste(CancellationToken ct)
        {
            return (await _api.Liste("appmodules?$select=appmoduleid&$filter=uniquename eq '" + Application.NomUnique + "'", ct).ConfigureAwait(false)).Count > 0;
        }

        async Task<List<Dictionary<string, object>>> FormulairesPrincipaux(CancellationToken ct)
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var t in Formulaires.Tables)
                r.AddRange(await _api.Liste("systemforms?$select=formid,name,formxml,objecttypecode&$filter=objecttypecode eq '" + t + "' and type eq 2 and formactivationstate eq 1", ct).ConfigureAwait(false));
            return r;
        }

        public async Task<IReadOnlyList<string>> FormulairesSansOnglet(CancellationToken ct)
        {
            return (await FormulairesPrincipaux(ct).ConfigureAwait(false)).Where(f => !(f.S("formxml") ?? "").Contains(Formulaires.Onglet))
                .Select(f => f.S("objecttypecode") + " « " + f.S("name") + " »").ToList();
        }

        public async Task<int> NombreCausesRacines(CancellationToken ct)
        {
            try { return (await _api.Liste("inet_causeracines?$select=inet_causeracineid", ct).ConfigureAwait(false)).Count; }
            catch (CrmException) { return 0; } // table pas encore créée
        }

        // ---------- Écriture ----------

        public async Task Executer(ElementPlan e, OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
        {
            switch (e.Categorie)
            {
                case Categorie.Solution: await CreerSolution(ct).ConfigureAwait(false); break;
                case Categorie.Table: await Table((TableDef)e.Definition, e.Action, ct).ConfigureAwait(false); break;
                case Categorie.Colonne: await Colonne((ColonneDef)e.Definition, e.Action, ct).ConfigureAwait(false); break;
                case Categorie.Cle: await Cle((CleDef)e.Definition, ct).ConfigureAwait(false); break;
                case Categorie.Publication: await _api.Action("PublishAllXml", null, ct).ConfigureAwait(false); break;
                case Categorie.Assembly:
                    if (e.Cible == Workflows.Assembly) await Assembly(Workflows.Assembly, o.AssemblyWorkflows, Workflows.Types, Workflows.Groupe, ct).ConfigureAwait(false);
                    else await Assembly(Plugins.Assembly, o.AssemblyPlugins, Plugins.Types, null, ct).ConfigureAwait(false);
                    break;
                case Categorie.Etape: await Etape((EtapeDef)e.Definition, ct).ConfigureAwait(false); break;
                case Categorie.CustomApi: await CustomApi((CustomApiDef)e.Definition, ct).ConfigureAwait(false); break;
                case Categorie.Role: await Role((RoleDef)e.Definition, ct).ConfigureAwait(false); break;
                case Categorie.WebResource: await WebResource((WebResourceDef)e.Definition, ct).ConfigureAwait(false); break;
                case Categorie.Formulaire: await Onglets(ct).ConfigureAwait(false); break;
                case Categorie.Application: await App(ct).ConfigureAwait(false); break;
                case Categorie.Audit: await Audit(e, ct).ConfigureAwait(false); break;
                case Categorie.Reference: foreach (var c in References.CausesRacines) await _api.Creer("inet_causeracines", D("inet_name", c, "inet_active", true), ct).ConfigureAwait(false); break;
                case Categorie.Configuration: await Configuration(o, ct).ConfigureAwait(false); break;
                case Categorie.CompteService: await CompteService(o.CompteService.Trim(), j, ct).ConfigureAwait(false); break;
                case Categorie.Verification: await Verifier(o, j, ct).ConfigureAwait(false); break;
                case Categorie.Demo: await ChargerDemo(j, ct).ConfigureAwait(false); break;
            }
        }

        Task AjouterASolution(Guid id, int type, CancellationToken ct)
        {
            return _api.Action("AddSolutionComponent", D("ComponentId", id, "ComponentType", type, "SolutionUniqueName", Schema.Solution, "AddRequiredComponents", false), ct);
        }

        async Task CreerSolution(CancellationToken ct)
        {
            var ed = (await _api.Liste("publishers?$select=publisherid,customizationprefix&$filter=uniquename eq '" + Schema.Editeur + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            Guid edId;
            if (ed == null)
                edId = await _api.Creer("publishers", D("uniquename", Schema.Editeur, "friendlyname", Schema.EditeurLibelle, "customizationprefix", "inet", "customizationoptionvalueprefix", Schema.PrefixeOptions), ct).ConfigureAwait(false);
            else
            {
                if (ed.S("customizationprefix") != "inet") throw new InvalidOperationException("L'éditeur « inet » existe avec un autre préfixe (" + ed.S("customizationprefix") + ").");
                edId = ed.G("publisherid").Value;
            }
            if (!await SolutionExiste(ct).ConfigureAwait(false))
                await _api.Creer("solutions", D("uniquename", Schema.Solution, "friendlyname", Schema.SolutionLibelle, "version", Schema.Version, "publisherid@odata.bind", Bind("publishers", edId)), ct).ConfigureAwait(false);
        }

        object Primaire(TableDef t)
        {
            return D("@odata.type", "Microsoft.Dynamics.CRM.StringAttributeMetadata", "SchemaName", "inet_Name", "IsPrimaryName", true, "MaxLength", 200,
                "FormatName", D("Value", "Text"), "RequiredLevel", D("Value", "None", "CanBeChanged", true), "DisplayName", Libelle("Nom"));
        }

        async Task Table(TableDef t, ActionPlan a, CancellationToken ct)
        {
            if (a == ActionPlan.Creer)
            {
                await _api.Creer("EntityDefinitions", D("@odata.type", "Microsoft.Dynamics.CRM.EntityMetadata", "SchemaName", t.NomSchema,
                    "DisplayName", Libelle(t.Libelle), "DisplayCollectionName", Libelle(t.LibellePluriel), "Description", Libelle(t.Description),
                    "OwnershipType", "UserOwned", "HasActivities", t.Activites, "HasNotes", true, "IsActivity", false, "PrimaryNameAttribute", "inet_name",
                    "Attributes", new List<object> { Primaire(t) }), ct, solution: true).ConfigureAwait(false);
                return;
            }
            await ModifierTable(t.Nom, m => m["HasActivities"] = true, ct).ConfigureAwait(false);
        }

        async Task ModifierTable(string table, Action<Dictionary<string, object>> modif, CancellationToken ct)
        {
            var m = await _api.Get("EntityDefinitions(LogicalName='" + table + "')", ct).ConfigureAwait(false);
            foreach (var k in m.Keys.Where(k => k.StartsWith("@", StringComparison.Ordinal) || k.Contains("@odata")).ToList()) m.Remove(k);
            modif(m);
            await _api.Put("EntityDefinitions(LogicalName='" + table + "')", m, ct).ConfigureAwait(false);
        }

        object MetadonneeColonne(ColonneDef c)
        {
            var d = D("SchemaName", c.NomSchema, "DisplayName", Libelle(c.Libelle), "RequiredLevel", D("Value", "None", "CanBeChanged", true));
            switch (c.Type)
            {
                case TypeColonne.Texte: d["@odata.type"] = "Microsoft.Dynamics.CRM.StringAttributeMetadata"; d["MaxLength"] = c.Longueur; d["FormatName"] = D("Value", "Text"); break;
                case TypeColonne.Multiligne: d["@odata.type"] = "Microsoft.Dynamics.CRM.MemoAttributeMetadata"; d["MaxLength"] = c.Longueur; d["Format"] = "TextArea"; break;
                case TypeColonne.Entier: d["@odata.type"] = "Microsoft.Dynamics.CRM.IntegerAttributeMetadata"; d["MinValue"] = int.MinValue; d["MaxValue"] = int.MaxValue; d["Format"] = "None"; break;
                case TypeColonne.Decimal: d["@odata.type"] = "Microsoft.Dynamics.CRM.DecimalAttributeMetadata"; d["Precision"] = 2; d["MinValue"] = -100000000000m; d["MaxValue"] = 100000000000m; break;
                case TypeColonne.OuiNon:
                    d["@odata.type"] = "Microsoft.Dynamics.CRM.BooleanAttributeMetadata"; d["DefaultValue"] = false;
                    d["OptionSet"] = D("@odata.type", "Microsoft.Dynamics.CRM.BooleanOptionSetMetadata", "IsGlobal", false, "OptionSetType", "Boolean",
                        "TrueOption", D("Value", 1, "Label", Libelle("Oui")), "FalseOption", D("Value", 0, "Label", Libelle("Non")));
                    break;
                case TypeColonne.DateHeure: d["@odata.type"] = "Microsoft.Dynamics.CRM.DateTimeAttributeMetadata"; d["Format"] = "DateAndTime"; break;
                case TypeColonne.Choix:
                    d["@odata.type"] = "Microsoft.Dynamics.CRM.PicklistAttributeMetadata";
                    d["OptionSet"] = D("@odata.type", "Microsoft.Dynamics.CRM.OptionSetMetadata", "IsGlobal", false, "OptionSetType", "Picklist",
                        "Options", c.Options.Select(o => (object)D("Value", o.Valeur, "Label", Libelle(o.Libelle))).ToList());
                    break;
            }
            return d;
        }

        async Task Colonne(ColonneDef c, ActionPlan a, CancellationToken ct)
        {
            var chemin = "EntityDefinitions(LogicalName='" + c.Table + "')/Attributes";
            if (a == ActionPlan.Creer)
            {
                if (c.Type == TypeColonne.Recherche)
                {
                    // Relation 1-N, suppression « supprimer le lien » (jamais en cascade).
                    var nom = ("inet_" + c.Cible.Replace("inet_", "") + "_" + c.Table.Replace("inet_", "") + "_" + c.Nom.Replace("inet_", ""));
                    if (nom.Length > 100) nom = nom.Substring(0, 100);
                    await _api.Creer("RelationshipDefinitions", D("@odata.type", "Microsoft.Dynamics.CRM.OneToManyRelationshipMetadata", "SchemaName", nom,
                        "ReferencedEntity", c.Cible, "ReferencingEntity", c.Table,
                        "CascadeConfiguration", D("Assign", "NoCascade", "Delete", "RemoveLink", "Merge", "NoCascade", "Reparent", "NoCascade", "Share", "NoCascade", "Unshare", "NoCascade"),
                        "Lookup", D("@odata.type", "Microsoft.Dynamics.CRM.LookupAttributeMetadata", "SchemaName", c.NomSchema, "DisplayName", Libelle(c.Libelle), "RequiredLevel", D("Value", "None", "CanBeChanged", true))),
                        ct, solution: true).ConfigureAwait(false);
                    return;
                }
                await _api.Creer(chemin, MetadonneeColonne(c), ct, solution: true).ConfigureAwait(false);
                return;
            }
            // Mise à jour : options manquantes ajoutées une à une, puis longueur et libellé (sans jamais rétrécir).
            if (c.Type == TypeColonne.Choix)
            {
                var exist = (await _api.Get(chemin + "(LogicalName='" + c.Nom + "')/Microsoft.Dynamics.CRM.PicklistAttributeMetadata?$select=LogicalName&$expand=OptionSet($select=Options)", ct).ConfigureAwait(false))
                    .O("OptionSet").A("Options").OfType<Dictionary<string, object>>().Select(x => x.I("Value") ?? 0).ToList();
                foreach (var o in c.Options.Where(x => !exist.Contains(x.Valeur)))
                    await _api.Action("InsertOptionValue", D("EntityLogicalName", c.Table, "AttributeLogicalName", c.Nom, "Value", o.Valeur, "Label", Libelle(o.Libelle), "SolutionUniqueName", Schema.Solution), ct).ConfigureAwait(false);
            }
            var type = c.Type == TypeColonne.Texte ? "StringAttributeMetadata" : c.Type == TypeColonne.Multiligne ? "MemoAttributeMetadata" : null;
            var m = await _api.Get(chemin + "(LogicalName='" + c.Nom + "')" + (type == null ? "" : "/Microsoft.Dynamics.CRM." + type), ct).ConfigureAwait(false);
            foreach (var k in m.Keys.Where(k => (k.StartsWith("@", StringComparison.Ordinal) && k != "@odata.type") || k.Contains("@odata.")).ToList()) m.Remove(k);
            if (!m.ContainsKey("@odata.type") && type != null) m["@odata.type"] = "Microsoft.Dynamics.CRM." + type;
            if (c.Longueur.HasValue && (m.I("MaxLength") ?? 0) < c.Longueur.Value) m["MaxLength"] = c.Longueur.Value;
            m["DisplayName"] = Libelle(c.Libelle);
            await _api.Put(chemin + "(LogicalName='" + c.Nom + "')", m, ct).ConfigureAwait(false);
        }

        Task Cle(CleDef k, CancellationToken ct)
        {
            return _api.Creer("EntityDefinitions(LogicalName='" + k.Table + "')/Keys", D("@odata.type", "Microsoft.Dynamics.CRM.EntityKeyMetadata",
                "SchemaName", Schema.NomSchema(k.Nom), "DisplayName", Libelle(k.Nom), "KeyAttributes", k.Colonnes.Cast<object>().ToList()), ct, solution: true);
        }

        /// <param name="groupe">Workflows : groupe affiché dans l'éditeur de processus (les types deviennent des activités de workflow).</param>
        async Task Assembly(string nom, byte[] contenu, IReadOnlyList<string> types, string groupe, CancellationToken ct)
        {
            var nomComplet = LireNomAssembly(contenu);
            var colonnes = D("name", nom, "content", Convert.ToBase64String(contenu), "isolationmode", 2, "sourcetype", 0,
                "version", nomComplet.Version.ToString(), "culture", "neutral", "publickeytoken", Jeton(nomComplet), "description", "sha256:" + Empreinte.Sha256(contenu));
            var a = (await _api.Liste("pluginassemblies?$select=pluginassemblyid&$filter=name eq '" + nom + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            Guid id;
            if (a == null) { id = await _api.Creer("pluginassemblies", colonnes, ct).ConfigureAwait(false); await AjouterASolution(id, 91, ct).ConfigureAwait(false); }
            else { id = a.G("pluginassemblyid").Value; await _api.Patch("pluginassemblies(" + id + ")", colonnes, ct).ConfigureAwait(false); }
            foreach (var type in types)
            {
                var existe = (await _api.Liste("plugintypes?$select=plugintypeid&$filter=typename eq '" + type + "' and _pluginassemblyid_value eq " + id, ct).ConfigureAwait(false)).Count > 0;
                if (existe) continue;
                var t = D("typename", type, "name", type, "friendlyname", type.Substring(type.LastIndexOf('.') + 1), "pluginassemblyid@odata.bind", Bind("pluginassemblies", id));
                if (groupe != null) t["workflowactivitygroupname"] = groupe + " (" + nomComplet.Version + ")";
                await _api.Creer("plugintypes", t, ct).ConfigureAwait(false);
            }
        }

        static AssemblyName LireNomAssembly(byte[] contenu)
        {
            var tmp = System.IO.Path.GetTempFileName();
            try { System.IO.File.WriteAllBytes(tmp, contenu); return AssemblyName.GetAssemblyName(tmp); }
            finally { try { System.IO.File.Delete(tmp); } catch (System.IO.IOException) { } }
        }

        static string Jeton(AssemblyName n)
        {
            var t = n.GetPublicKeyToken();
            if (t == null || t.Length == 0) throw new InvalidOperationException("CustomerVoice.Plugins.dll n'est pas signée (nom fort obligatoire).");
            return string.Concat(t.Select(b => b.ToString("x2")));
        }

        async Task Etape(EtapeDef e, CancellationToken ct)
        {
            var message = (await _api.Liste("sdkmessages?$select=sdkmessageid&$filter=name eq '" + e.Message + "'", ct).ConfigureAwait(false)).First().G("sdkmessageid").Value;
            var filtre = (await _api.Liste("sdkmessagefilters?$select=sdkmessagefilterid&$filter=primaryobjecttypecode eq '" + e.Table + "' and _sdkmessageid_value eq " + message, ct).ConfigureAwait(false)).First().G("sdkmessagefilterid").Value;
            var type = (await _api.Liste("plugintypes?$select=plugintypeid&$filter=typename eq '" + e.Type + "'", ct).ConfigureAwait(false)).First().G("plugintypeid").Value;
            var colonnes = D("name", e.Nom, "stage", e.Etape, "mode", e.Mode, "rank", 1, "supporteddeployment", 0, "asyncautodelete", e.Mode == 1,
                "filteringattributes", e.Filtre.Length == 0 ? null : e.Filtre, "sdkmessageid@odata.bind", Bind("sdkmessages", message),
                "sdkmessagefilterid@odata.bind", Bind("sdkmessagefilters", filtre), "plugintypeid@odata.bind", Bind("plugintypes", type));
            var x = (await _api.Liste("sdkmessageprocessingsteps?$select=sdkmessageprocessingstepid&$filter=name eq '" + CrmApi.Echapper(e.Nom) + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            Guid id;
            if (x == null) { id = await _api.Creer("sdkmessageprocessingsteps", colonnes, ct).ConfigureAwait(false); await AjouterASolution(id, 92, ct).ConfigureAwait(false); }
            else { id = x.G("sdkmessageprocessingstepid").Value; await _api.Patch("sdkmessageprocessingsteps(" + id + ")", colonnes, ct).ConfigureAwait(false); }
            var image = (await _api.Liste("sdkmessageprocessingstepimages?$select=sdkmessageprocessingstepimageid&$filter=_sdkmessageprocessingstepid_value eq " + id + " and entityalias eq 'PreImage'", ct).ConfigureAwait(false)).FirstOrDefault();
            if (e.ImageAvant.Length > 0)
            {
                var ic = D("name", "PreImage", "entityalias", "PreImage", "imagetype", 0, "messagepropertyname", "Target", "attributes", e.ImageAvant);
                if (image == null) { ic["sdkmessageprocessingstepid@odata.bind"] = Bind("sdkmessageprocessingsteps", id); await _api.Creer("sdkmessageprocessingstepimages", ic, ct).ConfigureAwait(false); }
                else await _api.Patch("sdkmessageprocessingstepimages(" + image.G("sdkmessageprocessingstepimageid") + ")", ic, ct).ConfigureAwait(false);
            }
        }

        static string Profondeur(Profondeur p)
        {
            return p == Logique.Profondeur.Organisation ? "Global" : p == Logique.Profondeur.DivisionEtSousDivisions ? "Deep" : p == Logique.Profondeur.Division ? "Local" : "Basic";
        }

        async Task Role(RoleDef r, CancellationToken ct)
        {
            var x = (await _api.Liste("roles?$select=roleid&$filter=name eq '" + CrmApi.Echapper(r.Nom) + "' and _businessunitid_value eq " + _divisionRacine, ct).ConfigureAwait(false)).FirstOrDefault();
            Guid id;
            if (x == null) { id = await _api.Creer("roles", D("name", r.Nom, "businessunitid@odata.bind", Bind("businessunits", _divisionRacine)), ct).ConfigureAwait(false); await AjouterASolution(id, 20, ct).ConfigureAwait(false); }
            else id = x.G("roleid").Value;
            var privileges = new List<object>();
            var parTable = new Dictionary<string, List<Dictionary<string, object>>>();
            foreach (var p in r.Privileges)
            {
                Guid? pid = null;
                if (p.NomStandard != null)
                {
                    var s = (await _api.Liste("privileges?$select=privilegeid&$filter=name eq '" + p.NomStandard + "'", ct).ConfigureAwait(false)).FirstOrDefault();
                    if (s != null) pid = s.G("privilegeid");
                }
                else
                {
                    List<Dictionary<string, object>> liste;
                    if (!parTable.TryGetValue(p.Table, out liste))
                        parTable[p.Table] = liste = (await _api.Get("EntityDefinitions(LogicalName='" + p.Table + "')?$select=Privileges", ct).ConfigureAwait(false)).A("Privileges").OfType<Dictionary<string, object>>().ToList();
                    var t = liste.FirstOrDefault(z => z.S("PrivilegeType") == p.Type.ToString());
                    if (t != null) pid = t.G("PrivilegeId");
                }
                if (pid.HasValue) privileges.Add(D("@odata.type", "Microsoft.Dynamics.CRM.RolePrivilege", "PrivilegeId", pid.Value, "Depth", Profondeur(p.Profondeur), "BusinessUnitId", _divisionRacine));
            }
            // AddPrivilegesRole relève la profondeur et ne retire rien : idempotent.
            await _api.Action("roles(" + id + ")/Microsoft.Dynamics.CRM.AddPrivilegesRole", D("Privileges", privileges), ct).ConfigureAwait(false);
        }

        async Task WebResource(WebResourceDef w, CancellationToken ct)
        {
            var x = (await _api.Liste("webresourceset?$select=webresourceid&$filter=name eq '" + w.Nom + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            var c = D("content", Convert.ToBase64String(w.Contenu));
            if (x == null)
            {
                c["name"] = w.Nom; c["displayname"] = w.Libelle; c["webresourcetype"] = w.Type;
                await _api.Creer("webresourceset", c, ct, solution: true).ConfigureAwait(false);
            }
            else await _api.Patch("webresourceset(" + x.G("webresourceid") + ")", c, ct).ConfigureAwait(false);
        }

        /// <summary>Ajoute l'onglet « Enquêtes » (questionnaire agent) aux formulaires principaux de contact et d'incident, s'il manque.</summary>
        async Task Onglets(CancellationToken ct)
        {
            foreach (var f in await FormulairesPrincipaux(ct).ConfigureAwait(false))
            {
                var xml = f.S("formxml");
                if (string.IsNullOrEmpty(xml) || xml.Contains(Formulaires.Onglet)) continue;
                var nouveau = AjouterOnglet(xml, _langue);
                await _api.Patch("systemforms(" + f.G("formid") + ")", D("formxml", nouveau), ct).ConfigureAwait(false);
            }
        }

        public static string AjouterOnglet(string formXml, int langue)
        {
            var doc = XDocument.Parse(formXml);
            var tabs = doc.Root.Element("tabs") ?? throw new InvalidOperationException("Formulaire sans onglets.");
            Func<string> g = () => "{" + Guid.NewGuid() + "}";
            var tab = new XElement("tab", new XAttribute("name", Formulaires.Onglet), new XAttribute("id", g()), new XAttribute("IsUserDefined", "1"),
                new XAttribute("expanded", "true"), new XAttribute("showlabel", "true"), new XAttribute("verticallayout", "true"),
                new XElement("labels", new XElement("label", new XAttribute("description", "Enquêtes"), new XAttribute("languagecode", langue))),
                new XElement("columns", new XElement("column", new XAttribute("width", "100%"), new XElement("sections",
                    new XElement("section", new XAttribute("name", "inet_section_enquetes"), new XAttribute("id", g()), new XAttribute("showlabel", "false"),
                        new XAttribute("showbar", "false"), new XAttribute("IsUserDefined", "1"), new XAttribute("columns", "1"),
                        new XElement("labels", new XElement("label", new XAttribute("description", "Enquêtes"), new XAttribute("languagecode", langue))),
                        new XElement("rows", new XElement("row", new XElement("cell", new XAttribute("id", g()), new XAttribute("showlabel", "false"), new XAttribute("rowspan", "16"),
                            new XElement("labels", new XElement("label", new XAttribute("description", "Questionnaire"), new XAttribute("languagecode", langue))),
                            new XElement("control", new XAttribute("id", Formulaires.Controle), new XAttribute("classid", "{9FDF5F91-88B1-47f4-AD53-C11EFC01A01D}"),
                                new XElement("parameters", new XElement("Url", "inet_/enquetes/questionnaire.html"), new XElement("PassParameters", "true"),
                                    new XElement("Security", "false"), new XElement("Scrolling", "auto"), new XElement("Border", "false"),
                                    new XElement("ShowOnMobileClient", "false")))))))))));
            tabs.Add(tab);
            return doc.ToString(SaveOptions.DisableFormatting);
        }

        async Task App(CancellationToken ct)
        {
            var plan = Application.PlanDeSite();
            var sm = (await _api.Liste("sitemaps?$select=sitemapid&$filter=sitemapnameunique eq '" + Application.NomUnique + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            Guid smId;
            if (sm == null) smId = await _api.Creer("sitemaps", D("sitemapname", Application.Nom, "sitemapnameunique", Application.NomUnique, "sitemapxml", plan, "isappaware", true), ct, solution: true).ConfigureAwait(false);
            else { smId = sm.G("sitemapid").Value; await _api.Patch("sitemaps(" + smId + ")", D("sitemapxml", plan), ct).ConfigureAwait(false); }
            var app = (await _api.Liste("appmodules?$select=appmoduleid&$filter=uniquename eq '" + Application.NomUnique + "'", ct).ConfigureAwait(false)).FirstOrDefault();
            Guid appId;
            if (app == null)
            {
                // Icône par défaut des applications (web resource système msdyn_/Images/AppModule_Default_Icon.png).
                var icone = (await _api.Liste("webresourceset?$select=webresourceid&$filter=name eq 'msdyn_/Images/AppModule_Default_Icon.png'", ct).ConfigureAwait(false)).FirstOrDefault();
                var c = D("name", Application.Nom, "uniquename", Application.NomUnique, "clienttype", 4, "description", "Enquêtes de satisfaction : conception, campagnes, retours, tableau de bord.");
                if (icone != null) c["webresourceid"] = icone.G("webresourceid");
                appId = await _api.Creer("appmodules", c, ct, solution: true).ConfigureAwait(false);
            }
            else appId = app.G("appmoduleid").Value;
            var composants = new List<object> { D("@odata.type", "Microsoft.Dynamics.CRM.sitemap", "sitemapid", smId) };
            foreach (var t in Application.Tables)
            {
                var md = await _api.GetOuNull("EntityDefinitions(LogicalName='" + t + "')?$select=MetadataId", ct).ConfigureAwait(false);
                if (md != null) composants.Add(D("@odata.type", "Microsoft.Dynamics.CRM.entity", "entityid", md.G("MetadataId")));
            }
            await _api.Action("AddAppComponents", D("AppId", appId, "Components", composants), ct).ConfigureAwait(false);
            // Rôles de la solution associés à l'application : ses utilisateurs la voient.
            foreach (var r in await _api.Liste("roles?$select=roleid&$filter=startswith(name,'Enquêtes') and _businessunitid_value eq " + _divisionRacine, ct).ConfigureAwait(false))
            {
                try { await _api.Envoyer(System.Net.Http.HttpMethod.Post, "appmodules(" + appId + ")/appmoduleroles_association/$ref", D("@odata.id", _api.Racine + "roles(" + r.G("roleid") + ")"), ct).ConfigureAwait(false); }
                catch (CrmException) { /* déjà associé */ }
            }
            await _api.Action("PublishXml", D("ParameterXml", "<importexportxml><appmodules><appmodule>" + appId + "</appmodule></appmodules><sitemaps><sitemap>" + smId + "</sitemap></sitemaps></importexportxml>"), ct).ConfigureAwait(false);
        }

        async Task Audit(ElementPlan e, CancellationToken ct)
        {
            if (e.Cible == "organisation")
            {
                var org = (await _api.Liste("organizations?$select=organizationid", ct).ConfigureAwait(false)).First();
                await _api.Patch("organizations(" + org.G("organizationid") + ")", D("isauditenabled", true), ct).ConfigureAwait(false);
                return;
            }
            await ModifierTable(e.Cible, m => m["IsAuditEnabled"] = D("Value", true, "CanBeChanged", true, "ManagedPropertyLogicalName", "canmodifyauditsettings"), ct).ConfigureAwait(false);
        }

        async Task Configuration(OptionsInstallation o, CancellationToken ct)
        {
            var c = D("inet_name", "Configuration");
            if (!string.IsNullOrWhiteSpace(o.UrlPortail)) c["inet_urlportail"] = o.UrlPortail.Trim().TrimEnd('/');
            if (o.FileExpeditrice.HasValue) c["inet_fileexpeditrice@odata.bind"] = Bind("queues", o.FileExpeditrice.Value);
            var x = (await _api.Liste("inet_configurations?$select=inet_configurationid&$filter=statecode eq 0&$top=1", ct).ConfigureAwait(false)).FirstOrDefault();
            if (x == null)
            {
                foreach (var kv in D("inet_languepardefaut", 1, "inet_conservationmois", 24, "inet_anonymisationauto", true, "inet_heuredebut", 9, "inet_heurefin", 19, "inet_consentementrequis", false)) c[kv.Key] = kv.Value;
                await _api.Creer("inet_configurations", c, ct).ConfigureAwait(false);
            }
            else await _api.Patch("inet_configurations(" + x.G("inet_configurationid") + ")", c, ct).ConfigureAwait(false);
        }

        /// <summary>On-prem : utilisateur AD existant (DOMAINE\compte). Online : utilisateur d'application (identifiant d'application), créé s'il manque.</summary>
        async Task CompteService(string compte, IProgress<LigneJournal> j, CancellationToken ct)
        {
            Guid appId;
            Dictionary<string, object> u;
            if (Guid.TryParse(compte, out appId))
            {
                u = (await _api.Liste("systemusers?$select=systemuserid&$filter=applicationid eq " + appId, ct).ConfigureAwait(false)).FirstOrDefault();
                if (u == null)
                {
                    var id = await _api.Creer("systemusers", D("applicationid", appId, "firstname", "Service", "lastname", "Enquêtes", "internalemailaddress", "service.enquetes@exemple.invalid",
                        "businessunitid@odata.bind", Bind("businessunits", _divisionRacine)), ct).ConfigureAwait(false);
                    u = D("systemuserid", id.ToString());
                    j.Report(new LigneJournal("info", "Utilisateur d'application créé pour " + appId));
                }
            }
            else
            {
                u = (await _api.Liste("systemusers?$select=systemuserid&$filter=domainname eq '" + CrmApi.Echapper(compte) + "'", ct).ConfigureAwait(false)).FirstOrDefault();
                if (u == null) throw new InvalidOperationException("Compte « " + compte + " » introuvable dans le CRM : ajoutez d'abord cet utilisateur AD au CRM.");
            }
            var role = (await _api.Liste("roles?$select=roleid&$filter=name eq '" + Roles.Portail + "' and _businessunitid_value eq " + _divisionRacine, ct).ConfigureAwait(false)).First();
            try { await _api.Envoyer(System.Net.Http.HttpMethod.Post, "systemusers(" + u.G("systemuserid") + ")/systemuserroles_association/$ref", D("@odata.id", _api.Racine + "roles(" + role.G("roleid") + ")"), ct).ConfigureAwait(false); }
            catch (CrmException ex) when (ex.Message.IndexOf("duplicate", StringComparison.OrdinalIgnoreCase) >= 0 || ex.Message.IndexOf("Cannot insert duplicate", StringComparison.OrdinalIgnoreCase) >= 0) { }
        }

        async Task Verifier(OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
        {
            var manques = new List<string>();
            foreach (var t in _schema.Tables.Where(x => !x.Standard))
                if (await _api.GetOuNull("EntityDefinitions(LogicalName='" + t.Nom + "')?$select=LogicalName", ct).ConfigureAwait(false) == null) manques.Add("table " + t.Nom);
            var etapes = await LireEtapes(ct).ConfigureAwait(false);
            if (o.AssemblyPlugins != null) foreach (var e in Plugins.Etapes) if (!etapes.Any(x => x.Equivalent(e) && x.Nom == e.Nom)) manques.Add("étape « " + e.Nom + " »");
            var wr = await LireWebResources(null, ct).ConfigureAwait(false);
            foreach (var w in o.WebResources) if (!wr.ContainsKey(w.Nom)) manques.Add("web resource " + w.Nom);
            if (!await ApplicationExiste(ct).ConfigureAwait(false)) manques.Add("application");
            if (manques.Count > 0) throw new InvalidOperationException("Contrôle final : manquant — " + string.Join(", ", manques));
            j.Report(new LigneJournal("ok", "Contrôle final : tables, étapes, web resources et application présents."));
        }

        // ---------- Solution gérée ----------

        /// <summary>Exporte la solution EnquetesCRM (gérée par défaut) : à importer dans les autres environnements (recette, production).</summary>
        public async Task<byte[]> ExporterSolution(bool geree, CancellationToken ct)
        {
            await _api.Action("PublishAllXml", null, ct).ConfigureAwait(false);
            var r = Json.Objet(await _api.Action("ExportSolution", D("SolutionName", Schema.Solution, "Managed", geree), ct).ConfigureAwait(false));
            return Convert.FromBase64String(r.S("ExportSolutionFile"));
        }

        /// <summary>Importe un fichier de solution (.zip) ; les personnalisations non gérées existantes ne sont pas écrasées.</summary>
        public Task ImporterSolution(byte[] zip, CancellationToken ct)
        {
            return _api.Action("ImportSolution", D("CustomizationFile", Convert.ToBase64String(zip), "OverwriteUnmanagedCustomizations", false,
                "PublishWorkflows", true, "ImportJobId", Guid.NewGuid()), ct);
        }

        // ---------- Démo ----------

        public async Task<bool> DemoPresente(CancellationToken ct)
        {
            try { return (await _api.Liste("inet_enquetes?$select=inet_enqueteid&$filter=inet_code eq '" + Demo.CodeEnquete + "'", ct).ConfigureAwait(false)).Count > 0; }
            catch (CrmException) { return false; }
        }

        async Task ChargerDemo(IProgress<LigneJournal> j, CancellationToken ct)
        {
            if (await DemoPresente(ct).ConfigureAwait(false)) { j.Report(new LigneJournal("attention", "La démo est déjà chargée : rien à faire.")); return; }
            var jeu = Demo.Generer(DateTime.UtcNow);
            var contacts = new List<Guid>();
            foreach (var c in jeu.Contacts)
                contacts.Add(await _api.Creer("contacts", D("firstname", c.Prenom, "lastname", c.Nom, "emailaddress1", c.Email, "mobilephone", c.Telephone, "description", c.Description, "inet_consentementenquete", true), ct).ConfigureAwait(false));
            j.Report(new LigneJournal("info", contacts.Count + " contacts de démonstration créés."));
            var enq = await _api.Creer("inet_enquetes", D("inet_name", jeu.NomEnquete, "inet_code", Demo.CodeEnquete, "inet_langues", "fr,ar,en", "inet_statut", 1,
                "inet_validiteliensjours", 30, "inet_delaisollicitationjours", 0, "inet_messagefin_fr", "Merci pour votre réponse !", "inet_messagefin_ar", "شكرا على إجابتك!", "inet_messagefin_en", "Thank you for your answer!"), ct).ConfigureAwait(false);
            foreach (var q in jeu.Questions)
            {
                var qid = await _api.Creer("inet_questions", D("inet_name", q.Cle, "inet_cle", q.Cle, "inet_page", q.Page, "inet_ordre", q.Ordre, "inet_type", q.Type, "inet_indicateur", q.Indicateur,
                    "inet_obligatoire", q.Obligatoire, "inet_libelle_fr", q.Fr, "inet_libelle_ar", q.Ar, "inet_libelle_en", q.En, "inet_conditionaffichage", q.Condition,
                    "inet_enquete@odata.bind", Bind("inet_enquetes", enq)), ct).ConfigureAwait(false);
                for (int i = 0; i < q.Options.Count; i++)
                    await _api.Creer("inet_optionreponses", D("inet_name", q.Options[i][0], "inet_valeur", q.Options[i][0], "inet_libelle_fr", q.Options[i][1], "inet_libelle_ar", q.Options[i][2],
                        "inet_libelle_en", q.Options[i][3], "inet_ordre", i + 1, "inet_question@odata.bind", Bind("inet_questions", qid)), ct).ConfigureAwait(false);
            }
            await _api.Patch("inet_enquetes(" + enq + ")", D("inet_demandepublication", true), ct).ConfigureAwait(false);
            var version = (await _api.Get("inet_enquetes(" + enq + ")?$select=_inet_versionpubliee_value", ct).ConfigureAwait(false)).G("_inet_versionpubliee_value")
                ?? throw new InvalidOperationException("La publication de l'enquête de démo n'a pas créé de version (plugins enregistrés ?).");
            foreach (var r in jeu.Regles)
                await _api.Creer("inet_regles", D("inet_name", r.Nom, "inet_conditions", r.Conditions, "inet_typeaction", r.Action, "inet_titremodele", r.Titre, "inet_active", true,
                    "inet_delaiheures", r.Action == 4 ? (object)24 : null, "inet_attribution", r.Action == 4 ? (object)1 : null, "inet_escaladeheures", r.Action == 4 ? (object)24 : null,
                    "inet_destinataire@odata.bind", r.Action == 2 || r.Action == 3 ? Bind("systemusers", _moi) : null,
                    "inet_enquete@odata.bind", Bind("inet_enquetes", enq)).Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value), ct).ConfigureAwait(false);
            int n = 0;
            foreach (var r in jeu.Reponses)
            {
                await _api.Creer("inet_reponses", D("inet_name", jeu.NomEnquete + " — " + r.Le.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "overriddencreatedon", r.Le,
                    "inet_version@odata.bind", Bind("inet_enqueteversions", version), "inet_contact@odata.bind", Bind("contacts", contacts[r.Contact]),
                    "inet_canal", r.Canal, "inet_donnees", r.Donnees(), "inet_statut", 2, "inet_ignorerregles", r.IgnorerRegles), ct).ConfigureAwait(false);
                if (++n % 50 == 0) j.Report(new LigneJournal("info", n + " réponses de démonstration créées…"));
            }
            j.Report(new LigneJournal("ok", "Démo chargée : les scores et les règles (" + Demo.ReponsesAvecRegles + " réponses récentes) sont calculés en arrière-plan."));
        }

        /// <summary>Supprime uniquement l'enquête de code DEMO, ce qui en dépend, et les contacts au marqueur exact.</summary>
        public async Task<int> SupprimerDemo(IProgress<LigneJournal> j, CancellationToken ct)
        {
            int n = 0;
            Func<string, Guid, Task> suppr = async (ens, id) => { await _api.Supprimer(ens + "(" + id + ")", ct).ConfigureAwait(false); n++; };
            foreach (var e in await _api.Liste("inet_enquetes?$select=inet_enqueteid&$filter=inet_code eq '" + Demo.CodeEnquete + "'", ct).ConfigureAwait(false))
            {
                var id = e.G("inet_enqueteid").Value;
                var versions = await _api.Liste("inet_enqueteversions?$select=inet_enqueteversionid&$filter=_inet_enquete_value eq " + id, ct).ConfigureAwait(false);
                foreach (var v in versions)
                    foreach (var r in await _api.Liste("inet_reponses?$select=inet_reponseid&$filter=_inet_version_value eq " + v.G("inet_enqueteversionid"), ct).ConfigureAwait(false))
                    {
                        var rid = r.G("inet_reponseid").Value;
                        foreach (var x in await _api.Liste("inet_regleexecutions?$select=inet_regleexecutionid&$filter=_inet_reponse_value eq " + rid, ct).ConfigureAwait(false)) await suppr("inet_regleexecutions", x.G("inet_regleexecutionid").Value).ConfigureAwait(false);
                        foreach (var x in await _api.Liste("inet_reponsequestions?$select=inet_reponsequestionid&$filter=_inet_reponse_value eq " + rid, ct).ConfigureAwait(false)) await suppr("inet_reponsequestions", x.G("inet_reponsequestionid").Value).ConfigureAwait(false);
                        foreach (var x in await _api.Liste("inet_retours?$select=inet_retourid&$filter=_inet_reponse_value eq " + rid, ct).ConfigureAwait(false)) await suppr("inet_retours", x.G("inet_retourid").Value).ConfigureAwait(false);
                        await suppr("inet_reponses", rid).ConfigureAwait(false);
                    }
                foreach (var x in await _api.Liste("inet_invitations?$select=inet_invitationid&$filter=_inet_enquete_value eq " + id, ct).ConfigureAwait(false)) await suppr("inet_invitations", x.G("inet_invitationid").Value).ConfigureAwait(false);
                foreach (var x in await _api.Liste("inet_regles?$select=inet_regleid&$filter=_inet_enquete_value eq " + id, ct).ConfigureAwait(false)) await suppr("inet_regles", x.G("inet_regleid").Value).ConfigureAwait(false);
                foreach (var q in await _api.Liste("inet_questions?$select=inet_questionid&$filter=_inet_enquete_value eq " + id, ct).ConfigureAwait(false))
                {
                    foreach (var x in await _api.Liste("inet_optionreponses?$select=inet_optionreponseid&$filter=_inet_question_value eq " + q.G("inet_questionid"), ct).ConfigureAwait(false)) await suppr("inet_optionreponses", x.G("inet_optionreponseid").Value).ConfigureAwait(false);
                    await suppr("inet_questions", q.G("inet_questionid").Value).ConfigureAwait(false);
                }
                await _api.Patch("inet_enquetes(" + id + ")", D("inet_versionpubliee@odata.bind", null), ct).ConfigureAwait(false);
                foreach (var v in versions) await suppr("inet_enqueteversions", v.G("inet_enqueteversionid").Value).ConfigureAwait(false);
                await suppr("inet_enquetes", id).ConfigureAwait(false);
            }
            // Contacts : marqueur exact en tête de description, vérifié ici en plus du filtre.
            foreach (var c in await _api.Liste("contacts?$select=contactid,description&$filter=startswith(description,'" + Demo.Marqueur + "')", ct).ConfigureAwait(false))
            {
                if (!Demo.EstContactDemo(c.S("description"))) continue;
                var cid = c.G("contactid").Value;
                foreach (var t in await _api.Liste("tasks?$select=activityid&$filter=_regardingobjectid_value eq " + cid, ct).ConfigureAwait(false)) await suppr("tasks", t.G("activityid").Value).ConfigureAwait(false);
                foreach (var i in await _api.Liste("incidents?$select=incidentid&$filter=_customerid_value eq " + cid, ct).ConfigureAwait(false)) await suppr("incidents", i.G("incidentid").Value).ConfigureAwait(false);
                await suppr("contacts", cid).ConfigureAwait(false);
            }
            j.Report(new LigneJournal("ok", n + " enregistrements de démonstration supprimés."));
            return n;
        }
    }
}
