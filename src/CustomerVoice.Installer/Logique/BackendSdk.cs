using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace CustomerVoice.Installer.Logique
{
    /// <summary>
    /// Lecture et écriture dans le CRM par le SDK (IOrganizationService, service SOAP de l'organisation), comme CrmServiceClient :
    /// même authentification que les autres applications .NET du client (AD, OAuth, secret client). Ne supprime jamais rien,
    /// sauf la démo, et seulement les enregistrements marqués.
    /// </summary>
    public sealed class BackendSdk : IBackend
    {
        readonly IOrganizationService _s;
        readonly Schema _schema;
        readonly string _url;
        int _langue = 1036;
        Guid _divisionRacine, _moi;

        public BackendSdk(IOrganizationService service, Schema schema, string url) { _s = service; _schema = schema; _url = (url ?? "").TrimEnd('/'); }

        static Task<T> Async<T>(Func<T> f, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.Run(f, ct); }
        static Task Async(Action f, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.Run(f, ct); }

        Label Libelle(string texte) { return new Label(texte ?? "", _langue); }

        static string LibelleDe(Label l)
        {
            if (l == null) return null;
            if (l.UserLocalizedLabel != null) return l.UserLocalizedLabel.Label;
            return l.LocalizedLabels.Select(x => x.Label).FirstOrDefault();
        }

        // ---------- Requêtes FetchXML ----------

        /// <summary>Condition FetchXML : valeur échappée (aucune injection possible par les noms saisis).</summary>
        public static string C(string attribut, string operateur, object valeur = null)
        {
            if (valeur == null) return "<condition attribute='" + attribut + "' operator='" + operateur + "' />";
            var v = valeur is Guid ? ((Guid)valeur).ToString("D") : Convert.ToString(valeur, CultureInfo.InvariantCulture);
            return "<condition attribute='" + attribut + "' operator='" + operateur + "' value='" + SecurityElement.Escape(v) + "' />";
        }

        public static string Fetch(string entite, string colonnes, string conditions = "", string suite = "", int? haut = null)
        {
            var attrs = string.Concat((colonnes ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(c => "<attribute name='" + c.Trim() + "' />"));
            return "<fetch" + (haut.HasValue ? " top='" + haut.Value + "'" : "") + "><entity name='" + entite + "'>" + attrs
                + (string.IsNullOrEmpty(conditions) ? "" : "<filter>" + conditions + "</filter>") + suite + "</entity></fetch>";
        }

        List<Entity> Liste(string entite, string colonnes, string conditions = "", string suite = "", int? haut = null)
        {
            return _s.RetrieveMultiple(new FetchExpression(Fetch(entite, colonnes, conditions, suite, haut))).Entities.ToList();
        }

        Entity Premier(string entite, string colonnes, string conditions = "") { return Liste(entite, colonnes, conditions, "", 1).FirstOrDefault(); }

        static T Val<T>(Entity e, string attribut)
        {
            object v;
            if (e == null || !e.Attributes.TryGetValue(attribut, out v) || v == null) return default(T);
            var a = v as AliasedValue;
            if (a != null) v = a.Value;
            if (v is T) return (T)v;
            var o = v as OptionSetValue;
            if (o != null && typeof(T) == typeof(int)) return (T)(object)o.Value;
            var r = v as EntityReference;
            if (r != null && typeof(T) == typeof(Guid)) return (T)(object)r.Id;
            return default(T);
        }

        /// <summary>Choix (picklist) de la solution : OptionSetValue ; sinon la valeur telle quelle.</summary>
        object Valeur(string table, string colonne, object v)
        {
            if (v is int)
            {
                var t = _schema.Tables.FirstOrDefault(x => x.Nom == table);
                var c = t == null ? null : t.Colonnes.FirstOrDefault(x => x.Nom == colonne);
                if (c != null && c.Type == TypeColonne.Choix) return new OptionSetValue((int)v);
            }
            return v;
        }

        Entity Enregistrement(string table, params object[] kv)
        {
            var e = new Entity(table);
            for (int i = 0; i < kv.Length; i += 2)
                if (kv[i + 1] != null) e[(string)kv[i]] = Valeur(table, (string)kv[i], kv[i + 1]);
            return e;
        }

        Guid CreerDansSolution(Entity e)
        {
            var r = new CreateRequest { Target = e };
            r.Parameters["SolutionUniqueName"] = Schema.Solution;
            return ((CreateResponse)_s.Execute(r)).id;
        }

        EntityMetadata EntiteOuNull(string table, EntityFilters filtres)
        {
            try { return ((RetrieveEntityResponse)_s.Execute(new RetrieveEntityRequest { LogicalName = table, EntityFilters = filtres })).EntityMetadata; }
            catch (Exception e) when (Introuvable(e)) { return null; }
        }

        readonly Dictionary<string, bool> _tables = new Dictionary<string, bool>();

        /// <summary>La table existe-t-elle ? (métadonnées, sans requête de données : pas d'exception sur une installation neuve). Une table trouvée est mémorisée ; une table absente est revérifiée (l'installation la crée).</summary>
        bool TableExiste(string table)
        {
            bool r;
            lock (_tables) if (_tables.TryGetValue(table, out r) && r) return true;
            r = EntiteOuNull(table, EntityFilters.Entity) != null;
            lock (_tables) _tables[table] = r;
            return r;
        }

        /// <summary>Table absente : faute renvoyée par le CRM (« Could not find entity », code 0x80040217).</summary>
        static bool Introuvable(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException)
            {
                var m = x.Message ?? "";
                if (m.IndexOf("Could not find", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("0x80040217", StringComparison.OrdinalIgnoreCase) >= 0
                    || m.IndexOf("was not found in the MetadataCache", StringComparison.OrdinalIgnoreCase) >= 0
                    || m.IndexOf("does not exist", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("introuvable", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        // ---------- Lecture ----------

        public Task<InfosConnexion> Connecter(CancellationToken ct)
        {
            return Async(() =>
            {
                var moi = (WhoAmIResponse)_s.Execute(new WhoAmIRequest());
                _moi = moi.UserId;
                _divisionRacine = moi.BusinessUnitId;
                var org = Liste("organization", "name,languagecode,isauditenabled").First();
                _langue = Val<int>(org, "languagecode") == 0 ? 1036 : Val<int>(org, "languagecode");
                var version = ((RetrieveVersionResponse)_s.Execute(new RetrieveVersionRequest())).Version;
                var u = _s.Retrieve("systemuser", _moi, new ColumnSet("fullname", "domainname"));
                var roles = Liste("role", "name", "", "<link-entity name='systemuserroles' from='roleid' to='roleid' intersect='true'>"
                    + "<filter>" + C("systemuserid", "eq", _moi) + "</filter></link-entity>");
                var sol = Premier("solution", "version", C("uniquename", "eq", Schema.Solution));
                var racine = Premier("businessunit", "businessunitid", C("parentbusinessunitid", "null"));
                if (racine != null) _divisionRacine = racine.Id;
                return new InfosConnexion
                {
                    Organisation = Val<string>(org, "name"), Url = _url, Version = version,
                    EnLigne = _url.IndexOf(".dynamics.com", StringComparison.OrdinalIgnoreCase) >= 0,
                    Utilisateur = Val<string>(u, "fullname") + " (" + Val<string>(u, "domainname") + ")", UtilisateurId = _moi,
                    AdministrateurSysteme = roles.Any(r => Val<string>(r, "name") == "System Administrator" || Val<string>(r, "name") == "Administrateur système"),
                    VersionInstallee = sol == null ? null : Val<string>(sol, "version"),
                };
            }, ct);
        }

        public Task<bool> SolutionExiste(CancellationToken ct)
        {
            return Async(() => Premier("solution", "solutionid", C("uniquename", "eq", Schema.Solution)) != null, ct);
        }

        static TypeColonne? Type(AttributeMetadata a)
        {
            switch (a.AttributeType.HasValue ? a.AttributeType.Value.ToString() : "")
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

        public Task<EtatSchema> LireSchema(Schema s, CancellationToken ct)
        {
            return Async(() =>
            {
                var r = new Dictionary<string, TableExistante>();
                foreach (var t in s.Tables)
                {
                    ct.ThrowIfCancellationRequested();
                    var e = EntiteOuNull(t.Nom, EntityFilters.Entity | EntityFilters.Attributes);
                    if (e == null) continue;
                    var cols = new Dictionary<string, ColonneExistante>();
                    foreach (var a in e.Attributes ?? new AttributeMetadata[0])
                    {
                        if (!t.Colonnes.Any(c => c.Nom == a.LogicalName)) continue;
                        var ty = Type(a);
                        if (ty == null) continue;
                        int? longueur = a is StringAttributeMetadata ? ((StringAttributeMetadata)a).MaxLength : a is MemoAttributeMetadata ? ((MemoAttributeMetadata)a).MaxLength : null;
                        var p = a as PicklistAttributeMetadata;
                        var options = p == null || p.OptionSet == null ? null : p.OptionSet.Options.Select(o => o.Value ?? 0).ToList();
                        cols[a.LogicalName] = new ColonneExistante(ty.Value, longueur, LibelleDe(a.DisplayName), options);
                    }
                    r[t.Nom] = new TableExistante(AvecActivites(e), cols, (e.Keys ?? new EntityKeyMetadata[0]).Select(k => k.LogicalName).ToList(),
                        e.IsAuditEnabled != null && e.IsAuditEnabled.Value);
                }
                return new EtatSchema(r);
            }, ct);
        }

        /// <summary>EntityMetadata.HasActivities (SDK 9.x) lu sans en dépendre à la compilation ; absent : false (la mise à jour, idempotente, sera proposée).</summary>
        static bool AvecActivites(EntityMetadata e)
        {
            var p = e.GetType().GetProperty("HasActivities");
            return p != null && (p.GetValue(e) as bool?) == true;
        }

        public Task<bool> AuditOrganisation(CancellationToken ct)
        {
            return Async(() => Val<bool>(Liste("organization", "isauditenabled").First(), "isauditenabled"), ct);
        }

        public Task<AssemblyExistante> LireAssembly(string nom, CancellationToken ct)
        {
            return Async(() =>
            {
                var a = Premier("pluginassembly", "version,description", C("name", "eq", nom));
                // L'empreinte du contenu est gardée dans la description à l'enregistrement.
                return a == null ? new AssemblyExistante(false, null, null) : new AssemblyExistante(true, Val<string>(a, "version"), (Val<string>(a, "description") ?? "").Replace("sha256:", ""));
            }, ct);
        }

        public Task<IReadOnlyList<EtapeDef>> LireEtapes(CancellationToken ct)
        {
            return Async<IReadOnlyList<EtapeDef>>(() =>
            {
                var r = new List<EtapeDef>();
                var etapes = Liste("sdkmessageprocessingstep", "sdkmessageprocessingstepid,name,stage,mode,filteringattributes", C("name", "like", "Enquêtes ·%"),
                    "<link-entity name='plugintype' from='plugintypeid' to='eventhandler' alias='t' link-type='outer'><attribute name='typename' /></link-entity>"
                    + "<link-entity name='sdkmessage' from='sdkmessageid' to='sdkmessageid' alias='m' link-type='outer'><attribute name='name' /></link-entity>"
                    + "<link-entity name='sdkmessagefilter' from='sdkmessagefilterid' to='sdkmessagefilterid' alias='f' link-type='outer'><attribute name='primaryobjecttypecode' /></link-entity>");
                foreach (var e in etapes)
                {
                    var image = Premier("sdkmessageprocessingstepimage", "attributes", C("sdkmessageprocessingstepid", "eq", e.Id) + C("entityalias", "eq", "PreImage"));
                    r.Add(new EtapeDef(Val<string>(e, "name"), Val<string>(e, "t.typename"), Val<string>(e, "m.name"), Val<string>(e, "f.primaryobjecttypecode") ?? "",
                        Val<int>(e, "stage"), Val<int>(e, "mode"), Val<string>(e, "filteringattributes"), image == null ? null : Val<string>(image, "attributes")));
                }
                return r;
            }, ct);
        }

        public Task<IReadOnlyList<string>> LireCustomApis(CancellationToken ct)
        {
            return Async<IReadOnlyList<string>>(() =>
            {
                // Anciennes Custom APIs à retirer, partout où la table existe (une installation sur site a pu en créer en partie).
                if (EntiteOuNull("customapi", EntityFilters.Entity) == null) return null;
                return Liste("customapi", "uniquename", C("uniquename", "like", "inet[_]%")).Select(a => Val<string>(a, "uniquename")).ToList();
            }, ct);
        }

        /// <summary>Retire un composant des versions précédentes ; une dépendance (processus qui l'utilise) est signalée sans bloquer.</summary>
        void SupprimerObsolete(ElementPlan e, IProgress<LigneJournal> j)
        {
            try
            {
                if (e.Cible == Obsoletes.AssemblyWorkflows)
                {
                    var a = Premier("pluginassembly", "pluginassemblyid", C("name", "eq", Obsoletes.AssemblyWorkflows));
                    if (a == null) return;
                    foreach (var t in Liste("plugintype", "plugintypeid", C("pluginassemblyid", "eq", a.Id))) _s.Delete("plugintype", t.Id);
                    _s.Delete("pluginassembly", a.Id);
                    return;
                }
                if (!Obsoletes.TypesCustomApis.TryGetValue(e.Cible, out var type)) return;   // jamais d'autre nom
                var api = Premier("customapi", "customapiid", C("uniquename", "eq", e.Cible));
                if (api != null) _s.Delete("customapi", api.Id);   // paramètres et propriétés de réponse supprimés avec elle
                var pt = Premier("plugintype", "plugintypeid", C("typename", "eq", type));
                if (pt != null) _s.Delete("plugintype", pt.Id);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                j?.Report(new LigneJournal("attention", e.Cible + " non retiré : " + ex.Message + " (supprimez-le à la main une fois ses dépendances retirées)."));
            }
        }

        public Task<IReadOnlyList<string>> LireRoles(CancellationToken ct)
        {
            return Async<IReadOnlyList<string>>(() => Liste("role", "name", C("name", "like", "Enquêtes%") + C("parentroleid", "null")).Select(r => Val<string>(r, "name")).ToList(), ct);
        }

        public Task<IDictionary<string, string>> LireWebResources(IEnumerable<string> noms, CancellationToken ct)
        {
            return Async<IDictionary<string, string>>(() =>
            {
                var r = new Dictionary<string, string>();
                foreach (var w in Liste("webresource", "name,content", C("name", "like", "inet[_]/%")))
                    r[Val<string>(w, "name")] = Val<string>(w, "content") ?? "";
                return r;
            }, ct);
        }

        public Task<bool> ApplicationExiste(CancellationToken ct)
        {
            return Async(() => Premier("appmodule", "appmoduleid", C("uniquename", "eq", Application.NomUnique)) != null, ct);
        }

        /// <summary>
        /// Formulaires principaux actifs des tables visées. systemform.objecttypecode se filtre par le code numérique de la
        /// table (2 = contact, 112 = incident…) : un nom logique est refusé (« Expected type of attribute value: System.Int32 »).
        /// </summary>
        List<Entity> FormulairesPrincipaux()
        {
            var r = new List<Entity>();
            foreach (var t in Formulaires.Tables)
            {
                var m = EntiteOuNull(t, EntityFilters.Entity);
                if (m == null || !m.ObjectTypeCode.HasValue) continue;
                foreach (var f in Liste("systemform", "formid,name,formxml,isdefault", C("objecttypecode", "eq", m.ObjectTypeCode.Value) + C("type", "eq", 2) + C("formactivationstate", "eq", 1)))
                {
                    f["inet_table"] = t;   // nom lisible pour le plan (l'attribut lu n'est pas toujours une chaîne)
                    r.Add(f);
                }
            }
            return r;
        }

        public Task<IReadOnlyList<FormulaireInfo>> ListeFormulaires(CancellationToken ct)
        {
            return Async<IReadOnlyList<FormulaireInfo>>(() => FormulairesPrincipaux().Select(f => new FormulaireInfo(f.Id, Val<string>(f, "inet_table"), Val<string>(f, "name") ?? "",
                (Val<string>(f, "formxml") ?? "").Contains(Formulaires.Onglet), f.Contains("isdefault") && Val<bool>(f, "isdefault"))).ToList(), ct);
        }

        public Task<int> NombreCausesRacines(CancellationToken ct)
        {
            return Async(() => TableExiste("inet_causeracine") ? Liste("inet_causeracine", "inet_causeracineid").Count : 0, ct);
        }

        // ---------- Écriture ----------

        public Task Executer(ElementPlan e, OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
        {
            return Async(() =>
            {
                switch (e.Categorie)
                {
                    case Categorie.Solution: CreerSolution(); break;
                    case Categorie.Editeur: AttribuerEditeur(e.Cible); break;
                    case Categorie.Table: Table((TableDef)e.Definition, e.Action); break;
                    case Categorie.Colonne: Colonne((ColonneDef)e.Definition, e.Action); break;
                    case Categorie.Cle: Cle((CleDef)e.Definition); break;
                    case Categorie.Publication: _s.Execute(new PublishAllXmlRequest()); break;
                    case Categorie.Assembly: Assembly(Plugins.Assembly, o.AssemblyPlugins, Plugins.Types, null); break;
                    case Categorie.Etape: Etape((EtapeDef)e.Definition); break;
                    case Categorie.Obsolete: SupprimerObsolete(e, j); break;
                    case Categorie.Role: Role((RoleDef)e.Definition); break;
                    case Categorie.WebResource: WebResource((WebResourceDef)e.Definition); break;
                    case Categorie.Formulaire: Onglets(e.Definition as IEnumerable<Guid>); break;
                    case Categorie.Application: App(); break;
                    case Categorie.Audit: Audit(e); break;
                    case Categorie.Reference: foreach (var c in References.CausesRacines) _s.Create(Enregistrement("inet_causeracine", "inet_name", c, "inet_active", true)); break;
                    case Categorie.Configuration: Configuration(o); break;
                    case Categorie.CompteService: CompteService(o.CompteService.Trim(), j); break;
                    case Categorie.Verification: Verifier(o, j, ct); break;
                    case Categorie.Demo: ChargerDemo(j); break;
                }
            }, ct);
        }

        void AjouterASolution(Guid id, int type)
        {
            _s.Execute(new AddSolutionComponentRequest { ComponentId = id, ComponentType = type, SolutionUniqueName = Schema.Solution, AddRequiredComponents = false });
        }

        void CreerSolution()
        {
            var ed = Premier("publisher", "publisherid,customizationprefix", C("uniquename", "eq", Schema.Editeur));
            Guid edId;
            if (ed == null)
                edId = _s.Create(Enregistrement("publisher", "uniquename", Schema.Editeur, "friendlyname", Schema.EditeurLibelle, "customizationprefix", "inet", "customizationoptionvalueprefix", Schema.PrefixeOptions));
            else
            {
                if (Val<string>(ed, "customizationprefix") != "inet") throw new InvalidOperationException("L'éditeur « inet » existe avec un autre préfixe (" + Val<string>(ed, "customizationprefix") + ").");
                edId = ed.Id;
            }
            var sol = Premier("solution", "solutionid,publisherid", C("uniquename", "eq", Schema.Solution));
            if (sol == null)
                _s.Create(Enregistrement("solution", "uniquename", Schema.Solution, "friendlyname", Schema.SolutionLibelle, "version", Schema.Version, "publisherid", new EntityReference("publisher", edId)));
            else if (Val<EntityReference>(sol, "publisherid") == null || Val<EntityReference>(sol, "publisherid").Id != edId)
                // Solution attribuée à un autre éditeur lors d'une installation précédente : les créations exigent le préfixe de l'éditeur de la solution.
                _s.Update(new Entity("solution", sol.Id) { ["publisherid"] = new EntityReference("publisher", edId) });
        }

        /// <summary>Dernière étape : la solution (non gérée) passe à l'éditeur choisi. Seul l'éditeur change ; aucun composant n'est renommé.</summary>
        void AttribuerEditeur(string nomUnique)
        {
            var ed = Premier("publisher", "publisherid", C("uniquename", "eq", nomUnique));
            if (ed == null) throw new InvalidOperationException("Éditeur « " + nomUnique + " » introuvable dans le CRM.");
            var sol = Premier("solution", "solutionid", C("uniquename", "eq", Schema.Solution));
            if (sol == null) throw new InvalidOperationException("Solution « " + Schema.Solution + " » introuvable.");
            _s.Update(new Entity("solution", sol.Id) { ["publisherid"] = new EntityReference("publisher", ed.Id) });
        }

        public Task<string> EditeurSolution(CancellationToken ct)
        {
            return Async(() =>
            {
                var sol = Premier("solution", "publisherid", C("uniquename", "eq", Schema.Solution));
                var r = sol == null ? null : Val<EntityReference>(sol, "publisherid");
                if (r == null) return null;
                var ed = Premier("publisher", "uniquename", C("publisherid", "eq", r.Id.ToString("D")));
                return ed == null ? null : Val<string>(ed, "uniquename");
            }, ct);
        }

        /// <summary>Éditeurs modifiables du CRM (sans les éditeurs système en lecture seule), pour l'étape Options.</summary>
        public Task<IReadOnlyList<InfosEditeur>> Editeurs(CancellationToken ct)
        {
            return Async<IReadOnlyList<InfosEditeur>>(() => Liste("publisher", "publisherid,uniquename,friendlyname,customizationprefix", C("isreadonly", "eq", 0), "<order attribute='friendlyname' />")
                .Select(p => new InfosEditeur(Val<string>(p, "uniquename"), Val<string>(p, "friendlyname"), Val<string>(p, "customizationprefix"))).ToList(), ct);
        }

        static AttributeRequiredLevelManagedProperty Facultatif() { return new AttributeRequiredLevelManagedProperty(AttributeRequiredLevel.None); }

        void Table(TableDef t, ActionPlan a)
        {
            if (a == ActionPlan.Creer)
            {
                _s.Execute(new CreateEntityRequest
                {
                    Entity = new EntityMetadata
                    {
                        SchemaName = t.NomSchema, DisplayName = Libelle(t.Libelle), DisplayCollectionName = Libelle(t.LibellePluriel), Description = Libelle(t.Description),
                        OwnershipType = OwnershipTypes.UserOwned, IsActivity = false,
                    },
                    PrimaryAttribute = new StringAttributeMetadata
                    {
                        SchemaName = "inet_Name", MaxLength = 200, FormatName = StringFormatName.Text, RequiredLevel = Facultatif(), DisplayName = Libelle("Nom"),
                    },
                    HasActivities = t.Activites, HasNotes = true, SolutionUniqueName = Schema.Solution,
                });
                return;
            }
            var m = EntiteOuNull(t.Nom, EntityFilters.Entity);
            _s.Execute(new UpdateEntityRequest { Entity = m, HasActivities = true, MergeLabels = true, SolutionUniqueName = Schema.Solution });
        }

        AttributeMetadata MetadonneeColonne(ColonneDef c)
        {
            AttributeMetadata a;
            switch (c.Type)
            {
                case TypeColonne.Texte: a = new StringAttributeMetadata { MaxLength = c.Longueur, FormatName = StringFormatName.Text }; break;
                case TypeColonne.Multiligne: a = new MemoAttributeMetadata { MaxLength = c.Longueur, Format = StringFormat.TextArea }; break;
                case TypeColonne.Entier: a = new IntegerAttributeMetadata { MinValue = int.MinValue, MaxValue = int.MaxValue, Format = IntegerFormat.None }; break;
                case TypeColonne.Decimal: a = new DecimalAttributeMetadata { Precision = 2, MinValue = -100000000000m, MaxValue = 100000000000m }; break;
                case TypeColonne.OuiNon:
                    a = new BooleanAttributeMetadata
                    {
                        DefaultValue = false,
                        OptionSet = new BooleanOptionSetMetadata(new OptionMetadata(Libelle("Oui"), 1), new OptionMetadata(Libelle("Non"), 0)),
                    };
                    break;
                case TypeColonne.DateHeure: a = new DateTimeAttributeMetadata { Format = DateTimeFormat.DateAndTime }; break;
                case TypeColonne.Choix:
                    var os = new OptionSetMetadata { IsGlobal = false, OptionSetType = OptionSetType.Picklist };
                    foreach (var o in c.Options) os.Options.Add(new OptionMetadata(Libelle(o.Libelle), o.Valeur));
                    a = new PicklistAttributeMetadata { OptionSet = os };
                    break;
                default: throw new InvalidOperationException("Type de colonne non géré : " + c.Type);
            }
            a.SchemaName = c.NomSchema;
            a.DisplayName = Libelle(c.Libelle);
            a.RequiredLevel = Facultatif();
            return a;
        }

        void Colonne(ColonneDef c, ActionPlan a)
        {
            if (a == ActionPlan.Creer)
            {
                if (c.Type == TypeColonne.Recherche)
                {
                    // Relation 1-N, suppression « supprimer le lien » (jamais en cascade).
                    var nom = "inet_" + c.Cible.Replace("inet_", "") + "_" + c.Table.Replace("inet_", "") + "_" + c.Nom.Replace("inet_", "");
                    if (nom.Length > 100) nom = nom.Substring(0, 100);
                    _s.Execute(new CreateOneToManyRequest
                    {
                        OneToManyRelationship = new OneToManyRelationshipMetadata
                        {
                            SchemaName = nom, ReferencedEntity = c.Cible, ReferencingEntity = c.Table,
                            CascadeConfiguration = new CascadeConfiguration
                            {
                                Assign = CascadeType.NoCascade, Delete = CascadeType.RemoveLink, Merge = CascadeType.NoCascade,
                                Reparent = CascadeType.NoCascade, Share = CascadeType.NoCascade, Unshare = CascadeType.NoCascade,
                            },
                        },
                        Lookup = new LookupAttributeMetadata { SchemaName = c.NomSchema, DisplayName = Libelle(c.Libelle), RequiredLevel = Facultatif() },
                        SolutionUniqueName = Schema.Solution,
                    });
                    return;
                }
                _s.Execute(new CreateAttributeRequest { EntityName = c.Table, Attribute = MetadonneeColonne(c), SolutionUniqueName = Schema.Solution });
                return;
            }
            // Mise à jour : options manquantes ajoutées une à une, puis longueur et libellé (sans jamais rétrécir).
            var existant = ((RetrieveAttributeResponse)_s.Execute(new RetrieveAttributeRequest { EntityLogicalName = c.Table, LogicalName = c.Nom })).AttributeMetadata;
            var p = existant as PicklistAttributeMetadata;
            if (c.Type == TypeColonne.Choix && p != null)
            {
                var valeurs = p.OptionSet.Options.Select(o => o.Value ?? 0).ToList();
                foreach (var o in c.Options.Where(x => !valeurs.Contains(x.Valeur)))
                    _s.Execute(new InsertOptionValueRequest { EntityLogicalName = c.Table, AttributeLogicalName = c.Nom, Value = o.Valeur, Label = Libelle(o.Libelle), SolutionUniqueName = Schema.Solution });
            }
            var texte = existant as StringAttributeMetadata;
            var memo = existant as MemoAttributeMetadata;
            if (c.Longueur.HasValue && texte != null && (texte.MaxLength ?? 0) < c.Longueur.Value) texte.MaxLength = c.Longueur.Value;
            if (c.Longueur.HasValue && memo != null && (memo.MaxLength ?? 0) < c.Longueur.Value) memo.MaxLength = c.Longueur.Value;
            existant.DisplayName = Libelle(c.Libelle);
            _s.Execute(new UpdateAttributeRequest { EntityName = c.Table, Attribute = existant, MergeLabels = true, SolutionUniqueName = Schema.Solution });
        }

        void Cle(CleDef k)
        {
            _s.Execute(new CreateEntityKeyRequest
            {
                EntityName = k.Table, SolutionUniqueName = Schema.Solution,
                EntityKey = new EntityKeyMetadata { SchemaName = Schema.NomSchema(k.Nom), DisplayName = Libelle(k.Nom), KeyAttributes = k.Colonnes.ToArray() },
            });
        }

        /// <param name="groupe">Workflows : groupe affiché dans l'éditeur de processus (les types deviennent des activités de workflow).</param>
        void Assembly(string nom, byte[] contenu, IReadOnlyList<string> types, string groupe)
        {
            var nomComplet = LireNomAssembly(contenu);
            var colonnes = Enregistrement("pluginassembly", "name", nom, "content", Convert.ToBase64String(contenu), "isolationmode", new OptionSetValue(2), "sourcetype", new OptionSetValue(0),
                "version", nomComplet.Version.ToString(), "description", "sha256:" + Empreinte.Sha256(contenu));
            var a = Premier("pluginassembly", "pluginassemblyid", C("name", "eq", nom));
            Guid id;
            if (a == null) { id = _s.Create(colonnes); AjouterASolution(id, 91); }
            else { id = a.Id; colonnes.Id = id; _s.Update(colonnes); }
            foreach (var type in types)
            {
                if (Premier("plugintype", "plugintypeid", C("typename", "eq", type) + C("pluginassemblyid", "eq", id)) != null) continue;
                var t = Enregistrement("plugintype", "typename", type, "name", type, "friendlyname", type.Substring(type.LastIndexOf('.') + 1), "pluginassemblyid", new EntityReference("pluginassembly", id));
                if (groupe != null) t["workflowactivitygroupname"] = groupe + " (" + nomComplet.Version + ")";
                _s.Create(t);
            }
        }

        static AssemblyName LireNomAssembly(byte[] contenu)
        {
            var tmp = System.IO.Path.GetTempFileName();
            try { System.IO.File.WriteAllBytes(tmp, contenu); return AssemblyName.GetAssemblyName(tmp); }
            finally { try { System.IO.File.Delete(tmp); } catch (System.IO.IOException) { } }
        }

        void Etape(EtapeDef e)
        {
            var message = Premier("sdkmessage", "sdkmessageid", C("name", "eq", e.Message)) ?? throw new InvalidOperationException("Message SDK introuvable : " + e.Message);
            // Comme Synchro2CRM : QueryExpression (primaryobjecttypecode accepte le nom logique de la table).
            var q = new QueryExpression("sdkmessagefilter") { ColumnSet = new ColumnSet(false), TopCount = 1 };
            q.Criteria.AddCondition("sdkmessageid", ConditionOperator.Equal, message.Id);
            q.Criteria.AddCondition("primaryobjecttypecode", ConditionOperator.Equal, e.Table);
            var filtre = _s.RetrieveMultiple(q).Entities.FirstOrDefault()
                ?? throw new InvalidOperationException("Filtre de message introuvable : " + e.Message + " / " + e.Table);
            var type = Premier("plugintype", "plugintypeid", C("typename", "eq", e.Type)) ?? throw new InvalidOperationException("Type de plugin introuvable : " + e.Type);
            var colonnes = Enregistrement("sdkmessageprocessingstep", "name", e.Nom, "stage", new OptionSetValue(e.Etape), "mode", new OptionSetValue(e.Mode), "rank", 1,
                "supporteddeployment", new OptionSetValue(0), "asyncautodelete", e.Mode == 1,
                "sdkmessageid", new EntityReference("sdkmessage", message.Id), "sdkmessagefilterid", new EntityReference("sdkmessagefilter", filtre.Id),
                "eventhandler", new EntityReference("plugintype", type.Id));
            colonnes["filteringattributes"] = e.Filtre.Length == 0 ? null : e.Filtre;
            var x = Premier("sdkmessageprocessingstep", "sdkmessageprocessingstepid", C("name", "eq", e.Nom));
            Guid id;
            if (x == null) { id = _s.Create(colonnes); AjouterASolution(id, 92); }
            else { id = x.Id; colonnes.Id = id; _s.Update(colonnes); }
            var image = Premier("sdkmessageprocessingstepimage", "sdkmessageprocessingstepimageid", C("sdkmessageprocessingstepid", "eq", id) + C("entityalias", "eq", "PreImage"));
            if (e.ImageAvant.Length > 0)
            {
                var ic = Enregistrement("sdkmessageprocessingstepimage", "name", "PreImage", "entityalias", "PreImage", "imagetype", new OptionSetValue(0), "messagepropertyname", "Target", "attributes", e.ImageAvant);
                if (image == null) { ic["sdkmessageprocessingstepid"] = new EntityReference("sdkmessageprocessingstep", id); _s.Create(ic); }
                else { ic.Id = image.Id; _s.Update(ic); }
            }
        }

        static PrivilegeDepth Profondeur(Profondeur p)
        {
            return p == Logique.Profondeur.Organisation ? PrivilegeDepth.Global : p == Logique.Profondeur.DivisionEtSousDivisions ? PrivilegeDepth.Deep
                : p == Logique.Profondeur.Division ? PrivilegeDepth.Local : PrivilegeDepth.Basic;
        }

        /// <summary>
        /// Profondeur demandée ramenée au niveau le plus élevé que le privilège accepte sans la dépasser ; s'il n'en accepte
        /// aucun en dessous (privilège d'organisation seulement), le plus bas qu'il accepte. Ex. : prvReadUserQuery refuse Organisation.
        /// </summary>
        public static PrivilegeDepth ProfondeurAutorisee(PrivilegeDepth demandee, bool basic, bool local, bool deep, bool global)
        {
            var ok = new[] { basic, local, deep, global };
            for (int d = (int)demandee; d >= 0; d--) if (ok[d]) return (PrivilegeDepth)d;
            for (int d = (int)demandee + 1; d < 4; d++) if (ok[d]) return (PrivilegeDepth)d;
            return demandee;
        }

        void Role(RoleDef r)
        {
            var x = Premier("role", "roleid", C("name", "eq", r.Nom) + C("businessunitid", "eq", _divisionRacine));
            Guid id;
            if (x == null) { id = _s.Create(Enregistrement("role", "name", r.Nom, "businessunitid", new EntityReference("businessunit", _divisionRacine))); AjouterASolution(id, 20); }
            else id = x.Id;
            var privileges = new List<RolePrivilege>();
            var parTable = new Dictionary<string, SecurityPrivilegeMetadata[]>();
            foreach (var p in r.Privileges)
            {
                Guid? pid = null;
                if (p.NomStandard != null)
                {
                    var s = Premier("privilege", "privilegeid", C("name", "eq", p.NomStandard));
                    if (s != null) pid = s.Id;
                }
                else
                {
                    SecurityPrivilegeMetadata[] liste;
                    if (!parTable.TryGetValue(p.Table, out liste))
                    {
                        var m = EntiteOuNull(p.Table, EntityFilters.Privileges);
                        parTable[p.Table] = liste = m == null || m.Privileges == null ? new SecurityPrivilegeMetadata[0] : m.Privileges;
                    }
                    var t = liste.FirstOrDefault(z => z.PrivilegeType.ToString() == p.Type.ToString());
                    if (t != null) pid = t.PrivilegeId;
                }
                if (pid.HasValue) privileges.Add(new RolePrivilege { PrivilegeId = pid.Value, Depth = Profondeur(p.Profondeur), BusinessUnitId = _divisionRacine });
            }
            // Niveaux autorisés par chaque privilège (canbebasic…canbeglobal), lus en une requête.
            if (privileges.Count > 0)
            {
                var valeurs = string.Concat(privileges.Select(rp => "<value>" + rp.PrivilegeId.ToString("D") + "</value>").Distinct());
                var niveaux = Liste("privilege", "privilegeid,canbebasic,canbelocal,canbedeep,canbeglobal", "<condition attribute='privilegeid' operator='in'>" + valeurs + "</condition>")
                    .ToDictionary(en => en.Id);
                foreach (var rp in privileges)
                {
                    Entity n;
                    if (niveaux.TryGetValue(rp.PrivilegeId, out n))
                        rp.Depth = ProfondeurAutorisee(rp.Depth, Val<bool>(n, "canbebasic"), Val<bool>(n, "canbelocal"), Val<bool>(n, "canbedeep"), Val<bool>(n, "canbeglobal"));
                }
            }
            // AddPrivilegesRole relève la profondeur et ne retire rien : idempotent. Un privilège demandé deux fois n'est envoyé qu'une fois.
            _s.Execute(new AddPrivilegesRoleRequest { RoleId = id, Privileges = Fusionner(privileges) });
        }

        /// <summary>Un seul exemplaire de chaque privilège, au niveau le plus haut demandé.</summary>
        public static RolePrivilege[] Fusionner(IEnumerable<RolePrivilege> privileges)
        {
            return privileges.GroupBy(p => p.PrivilegeId).Select(g => g.OrderByDescending(p => (int)p.Depth).First()).ToArray();
        }

        void WebResource(WebResourceDef w)
        {
            var x = Premier("webresource", "webresourceid", C("name", "eq", w.Nom));
            var c = new Entity("webresource") { ["content"] = Convert.ToBase64String(w.Contenu) };
            if (x == null)
            {
                c["name"] = w.Nom; c["displayname"] = w.Libelle; c["webresourcetype"] = new OptionSetValue(w.Type);
                CreerDansSolution(c);
            }
            else { c.Id = x.Id; _s.Update(c); }
        }

        /// <summary>Ajoute l'onglet « Enquêtes » (questionnaire agent) aux formulaires principaux de contact et d'incident, s'il manque.</summary>
        /// <summary>Ajoute l'onglet aux formulaires choisis (tous si null) qui ne l'ont pas encore ; n'en retire jamais.</summary>
        void Onglets(IEnumerable<Guid> choisis)
        {
            var ids = choisis == null ? null : new HashSet<Guid>(choisis);
            foreach (var f in FormulairesPrincipaux().Where(x => ids == null || ids.Contains(x.Id)))
            {
                var xml = Val<string>(f, "formxml");
                if (string.IsNullOrEmpty(xml) || xml.Contains(Formulaires.Onglet)) continue;
                _s.Update(new Entity("systemform", f.Id) { ["formxml"] = AjouterOnglet(xml, _langue) });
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

        void App()
        {
            var plan = Application.PlanDeSite();
            var sm = Premier("sitemap", "sitemapid", C("sitemapnameunique", "eq", Application.NomUnique));
            Guid smId;
            if (sm == null) smId = CreerDansSolution(new Entity("sitemap") { ["sitemapname"] = Application.Nom, ["sitemapnameunique"] = Application.NomUnique, ["sitemapxml"] = plan, ["isappaware"] = true });
            else { smId = sm.Id; _s.Update(new Entity("sitemap", smId) { ["sitemapxml"] = plan }); }
            var app = Premier("appmodule", "appmoduleid", C("uniquename", "eq", Application.NomUnique));
            Guid appId;
            if (app == null)
            {
                // Icône par défaut des applications (web resource système msdyn_/Images/AppModule_Default_Icon.png).
                var icone = Premier("webresource", "webresourceid", C("name", "eq", "msdyn_/Images/AppModule_Default_Icon.png"));
                var c = new Entity("appmodule") { ["name"] = Application.Nom, ["uniquename"] = Application.NomUnique, ["clienttype"] = 4, ["description"] = "Enquêtes de satisfaction : conception, campagnes, retours, tableau de bord." };
                if (icone != null) c["webresourceid"] = icone.Id;
                appId = CreerDansSolution(c);
            }
            else appId = app.Id;
            var composants = new EntityReferenceCollection { new EntityReference("sitemap", smId) };
            foreach (var t in Application.Tables)
            {
                var md = EntiteOuNull(t, EntityFilters.Entity);
                if (md != null && md.MetadataId.HasValue) composants.Add(new EntityReference("entity", md.MetadataId.Value));
            }
            _s.Execute(new AddAppComponentsRequest { AppId = appId, Components = composants });
            // Rôles de la solution associés à l'application : ses utilisateurs la voient.
            foreach (var r in Liste("role", "roleid", C("name", "like", "Enquêtes%") + C("businessunitid", "eq", _divisionRacine)))
            {
                try { _s.Associate("appmodule", appId, new Relationship("appmoduleroles_association"), new EntityReferenceCollection { new EntityReference("role", r.Id) }); }
                catch (Exception) { /* déjà associé */ }
            }
            _s.Execute(new PublishXmlRequest { ParameterXml = "<importexportxml><appmodules><appmodule>" + appId + "</appmodule></appmodules><sitemaps><sitemap>" + smId + "</sitemap></sitemaps></importexportxml>" });
        }

        void Audit(ElementPlan e)
        {
            if (e.Cible == "organisation")
            {
                var org = Liste("organization", "organizationid").First();
                _s.Update(new Entity("organization", org.Id) { ["isauditenabled"] = true });
                return;
            }
            var m = EntiteOuNull(e.Cible, EntityFilters.Entity);
            m.IsAuditEnabled = new BooleanManagedProperty(true);
            _s.Execute(new UpdateEntityRequest { Entity = m, MergeLabels = true, SolutionUniqueName = Schema.Solution });
        }

        void Configuration(OptionsInstallation o)
        {
            var c = new Entity("inet_configuration") { ["inet_name"] = "Configuration" };
            if (!string.IsNullOrWhiteSpace(o.UrlPortail)) c["inet_urlportail"] = o.UrlPortail.Trim().TrimEnd('/');
            if (o.FileExpeditrice.HasValue) c["inet_fileexpeditrice"] = new EntityReference("queue", o.FileExpeditrice.Value);
            var x = Premier("inet_configuration", "inet_configurationid", C("statecode", "eq", 0));
            if (x == null)
            {
                foreach (var kv in new Dictionary<string, object> { { "inet_languepardefaut", 1 }, { "inet_conservationmois", 24 }, { "inet_anonymisationauto", true }, { "inet_heuredebut", 9 }, { "inet_heurefin", 19 }, { "inet_consentementrequis", false } })
                    c[kv.Key] = Valeur("inet_configuration", kv.Key, kv.Value);
                _s.Create(c);
            }
            else { c.Id = x.Id; _s.Update(c); }
        }

        /// <summary>On-prem : utilisateur AD existant (DOMAINE\compte). Online : utilisateur d'application (identifiant d'application), créé s'il manque.</summary>
        void CompteService(string compte, IProgress<LigneJournal> j)
        {
            Guid appId, userId;
            if (Guid.TryParse(compte, out appId))
            {
                var u = Premier("systemuser", "systemuserid", C("applicationid", "eq", appId));
                if (u == null)
                {
                    userId = _s.Create(new Entity("systemuser") { ["applicationid"] = appId, ["firstname"] = "Service", ["lastname"] = "Enquêtes", ["internalemailaddress"] = "service.enquetes@exemple.invalid", ["businessunitid"] = new EntityReference("businessunit", _divisionRacine) });
                    j.Report(new LigneJournal("info", "Utilisateur d'application créé pour " + appId));
                }
                else userId = u.Id;
            }
            else
            {
                var u = Premier("systemuser", "systemuserid", C("domainname", "eq", compte)) ?? throw new InvalidOperationException("Compte « " + compte + " » introuvable dans le CRM : ajoutez d'abord cet utilisateur AD au CRM.");
                userId = u.Id;
            }
            var role = Premier("role", "roleid", C("name", "eq", Roles.Portail) + C("businessunitid", "eq", _divisionRacine)) ?? throw new InvalidOperationException("Rôle « " + Roles.Portail + " » introuvable.");
            try { _s.Associate("systemuser", userId, new Relationship("systemuserroles_association"), new EntityReferenceCollection { new EntityReference("role", role.Id) }); }
            catch (Exception ex) when ((ex.Message ?? "").IndexOf("duplicate", StringComparison.OrdinalIgnoreCase) >= 0 || (ex.Message ?? "").IndexOf("existe déjà", StringComparison.OrdinalIgnoreCase) >= 0) { }
        }

        void Verifier(OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
        {
            var manques = new List<string>();
            foreach (var t in _schema.Tables.Where(x => !x.Standard))
                if (EntiteOuNull(t.Nom, EntityFilters.Entity) == null) manques.Add("table " + t.Nom);
            var etapes = LireEtapes(ct).Result;
            if (o.AssemblyPlugins != null) foreach (var e in Plugins.Etapes) if (!etapes.Any(x => x.Equivalent(e) && x.Nom == e.Nom)) manques.Add("étape « " + e.Nom + " »");
            var wr = LireWebResources(null, ct).Result;
            foreach (var w in o.WebResources) if (!wr.ContainsKey(w.Nom)) manques.Add("web resource " + w.Nom);
            if (Premier("appmodule", "appmoduleid", C("uniquename", "eq", Application.NomUnique)) == null) manques.Add("application");
            if (manques.Count > 0) throw new InvalidOperationException("Contrôle final : manquant — " + string.Join(", ", manques));
            j.Report(new LigneJournal("ok", "Contrôle final : tables, étapes, web resources et application présents."));
        }

        // ---------- Solution gérée ----------

        /// <summary>Exporte la solution EnquetesCRM (gérée par défaut) : à importer dans les autres environnements (recette, production).</summary>
        public Task<byte[]> ExporterSolution(bool geree, CancellationToken ct)
        {
            return Async(() =>
            {
                _s.Execute(new PublishAllXmlRequest());
                return ((ExportSolutionResponse)_s.Execute(new ExportSolutionRequest { SolutionName = Schema.Solution, Managed = geree })).ExportSolutionFile;
            }, ct);
        }

        /// <summary>Importe un fichier de solution (.zip) ; les personnalisations non gérées existantes ne sont pas écrasées.</summary>
        public Task ImporterSolution(byte[] zip, CancellationToken ct)
        {
            return Async(() => { _s.Execute(new ImportSolutionRequest { CustomizationFile = zip, OverwriteUnmanagedCustomizations = false, PublishWorkflows = true, ImportJobId = Guid.NewGuid() }); }, ct);
        }

        /// <summary>Files actives (expéditrice des e-mails).</summary>
        public Task<IReadOnlyList<KeyValuePair<Guid, string>>> Files(CancellationToken ct)
        {
            return Async<IReadOnlyList<KeyValuePair<Guid, string>>>(() => Liste("queue", "queueid,name", C("statecode", "eq", 0), "<order attribute='name' />")
                .Select(q => new KeyValuePair<Guid, string>(q.Id, Val<string>(q, "name"))).ToList(), ct);
        }

        // ---------- Démo ----------

        public Task<bool> DemoPresente(CancellationToken ct) { return Async(() => DemoPresenteSync(), ct); }

        bool DemoPresenteSync()
        {
            return TableExiste("inet_enquete") && Premier("inet_enquete", "inet_enqueteid", C("inet_code", "eq", Demo.CodeEnquete)) != null;
        }

        void ChargerDemo(IProgress<LigneJournal> j)
        {
            if (DemoPresenteSync()) { j.Report(new LigneJournal("attention", "La démo est déjà chargée : rien à faire.")); return; }
            var jeu = Demo.Generer(DateTime.UtcNow);
            var contacts = new List<Guid>();
            foreach (var c in jeu.Contacts)
                contacts.Add(_s.Create(Enregistrement("contact", "firstname", c.Prenom, "lastname", c.Nom, "emailaddress1", c.Email, "mobilephone", c.Telephone, "description", c.Description, "inet_consentementenquete", true)));
            j.Report(new LigneJournal("info", contacts.Count + " contacts de démonstration créés."));
            var enq = _s.Create(Enregistrement("inet_enquete", "inet_name", jeu.NomEnquete, "inet_code", Demo.CodeEnquete, "inet_langues", "fr,ar,en", "inet_statut", 1,
                "inet_validiteliensjours", 30, "inet_delaisollicitationjours", 0, "inet_messagefin_fr", "Merci pour votre réponse !", "inet_messagefin_ar", "شكرا على إجابتك!", "inet_messagefin_en", "Thank you for your answer!"));
            foreach (var q in jeu.Questions)
            {
                var qid = _s.Create(Enregistrement("inet_question", "inet_name", q.Cle, "inet_cle", q.Cle, "inet_page", q.Page, "inet_ordre", q.Ordre, "inet_type", q.Type, "inet_indicateur", q.Indicateur,
                    "inet_obligatoire", q.Obligatoire, "inet_libelle_fr", q.Fr, "inet_libelle_ar", q.Ar, "inet_libelle_en", q.En, "inet_conditionaffichage", q.Condition,
                    "inet_enquete", new EntityReference("inet_enquete", enq)));
                for (int i = 0; i < q.Options.Count; i++)
                    _s.Create(Enregistrement("inet_optionreponse", "inet_name", q.Options[i][0], "inet_valeur", q.Options[i][0], "inet_libelle_fr", q.Options[i][1], "inet_libelle_ar", q.Options[i][2],
                        "inet_libelle_en", q.Options[i][3], "inet_ordre", i + 1, "inet_question", new EntityReference("inet_question", qid)));
            }
            _s.Update(new Entity("inet_enquete", enq) { ["inet_demandepublication"] = true });
            var version = Val<EntityReference>(_s.Retrieve("inet_enquete", enq, new ColumnSet("inet_versionpubliee")), "inet_versionpubliee")
                ?? throw new InvalidOperationException("La publication de l'enquête de démo n'a pas créé de version (plugins enregistrés ?).");
            foreach (var r in jeu.Regles)
                _s.Create(Enregistrement("inet_regle", "inet_name", r.Nom, "inet_conditions", r.Conditions, "inet_typeaction", r.Action, "inet_titremodele", r.Titre, "inet_active", true,
                    "inet_delaiheures", r.Action == 4 ? (object)24 : null, "inet_attribution", r.Action == 4 ? (object)1 : null, "inet_escaladeheures", r.Action == 4 ? (object)24 : null,
                    "inet_destinataire", r.Action == 2 || r.Action == 3 ? new EntityReference("systemuser", _moi) : null,
                    "inet_enquete", new EntityReference("inet_enquete", enq)));
            int n = 0;
            foreach (var r in jeu.Reponses)
            {
                _s.Create(Enregistrement("inet_reponse", "inet_name", jeu.NomEnquete + " — " + r.Le.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "overriddencreatedon", r.Le,
                    "inet_version", new EntityReference("inet_enqueteversion", version.Id), "inet_contact", new EntityReference("contact", contacts[r.Contact]),
                    "inet_canal", r.Canal, "inet_donnees", r.Donnees(), "inet_statut", 2, "inet_ignorerregles", r.IgnorerRegles));
                if (++n % 50 == 0) j.Report(new LigneJournal("info", n + " réponses de démonstration créées…"));
            }
            j.Report(new LigneJournal("ok", "Démo chargée : les scores et les règles (" + Demo.ReponsesAvecRegles + " réponses récentes) sont calculés en arrière-plan."));
        }

        /// <summary>Supprime uniquement l'enquête de code DEMO, ce qui en dépend, et les contacts au marqueur exact.</summary>
        public Task<int> SupprimerDemo(IProgress<LigneJournal> j, CancellationToken ct)
        {
            return Async(() =>
            {
                int n = 0;
                Action<string, Guid> suppr = (table, id) => { ct.ThrowIfCancellationRequested(); _s.Delete(table, id); n++; };
                foreach (var e in Liste("inet_enquete", "inet_enqueteid", C("inet_code", "eq", Demo.CodeEnquete)))
                {
                    var id = e.Id;
                    var versions = Liste("inet_enqueteversion", "inet_enqueteversionid", C("inet_enquete", "eq", id));
                    foreach (var v in versions)
                        foreach (var r in Liste("inet_reponse", "inet_reponseid", C("inet_version", "eq", v.Id)))
                        {
                            foreach (var x in Liste("inet_regleexecution", "inet_regleexecutionid", C("inet_reponse", "eq", r.Id))) suppr("inet_regleexecution", x.Id);
                            foreach (var x in Liste("inet_reponsequestion", "inet_reponsequestionid", C("inet_reponse", "eq", r.Id))) suppr("inet_reponsequestion", x.Id);
                            foreach (var x in Liste("inet_retour", "inet_retourid", C("inet_reponse", "eq", r.Id))) suppr("inet_retour", x.Id);
                            suppr("inet_reponse", r.Id);
                        }
                    foreach (var x in Liste("inet_invitation", "inet_invitationid", C("inet_enquete", "eq", id))) suppr("inet_invitation", x.Id);
                    foreach (var x in Liste("inet_regle", "inet_regleid", C("inet_enquete", "eq", id))) suppr("inet_regle", x.Id);
                    foreach (var q in Liste("inet_question", "inet_questionid", C("inet_enquete", "eq", id)))
                    {
                        foreach (var x in Liste("inet_optionreponse", "inet_optionreponseid", C("inet_question", "eq", q.Id))) suppr("inet_optionreponse", x.Id);
                        suppr("inet_question", q.Id);
                    }
                    _s.Update(new Entity("inet_enquete", id) { ["inet_versionpubliee"] = null });
                    foreach (var v in versions) suppr("inet_enqueteversion", v.Id);
                    suppr("inet_enquete", id);
                }
                // Contacts : marqueur exact en tête de description, vérifié ici en plus du filtre.
                foreach (var c in Liste("contact", "contactid,description", C("description", "like", Demo.Marqueur.Replace("[", "[[]") + "%")))
                {
                    if (!Demo.EstContactDemo(Val<string>(c, "description"))) continue;
                    foreach (var t in Liste("task", "activityid", C("regardingobjectid", "eq", c.Id))) suppr("task", t.Id);
                    foreach (var i in Liste("incident", "incidentid", C("customerid", "eq", c.Id))) suppr("incident", i.Id);
                    suppr("contact", c.Id);
                }
                j.Report(new LigneJournal("ok", n + " enregistrements de démonstration supprimés."));
                return n;
            }, ct);
        }
    }
}
