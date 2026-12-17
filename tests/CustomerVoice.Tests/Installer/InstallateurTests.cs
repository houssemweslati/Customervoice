using CustomerVoice;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using CustomerVoice.Installer.Logique;
using Xunit;

namespace CustomerVoice.Tests.Installer
{
    public class SchemaTests
    {
        static string Racine()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "CustomerVoice.sln"))) d = d.Parent;
            return d.FullName;
        }

        [Fact] public void Compte_sur_invitation_reponse_et_retour()
        {
            var s = Schema.Charger();
            foreach (var t in new[] { "inet_invitation", "inet_reponse", "inet_retour" })
                Assert.Equal("account", s.Table(t).Colonnes.Single(c => c.Nom == "inet_compte").Cible);
        }

        [Fact] public void Roles_lisent_contacts_et_comptes()
        {
            foreach (var r in Roles.Construire(Schema.Charger()))
            {
                Assert.Contains("prvReadAccount", r.Privileges.Select(p => p.NomStandard));
                Assert.Contains("prvReadContact", r.Privileges.Select(p => p.NomStandard));
            }
        }

        [Fact] public void Schema_charge_14_tables_et_contact()
        {
            var s = Schema.Charger();
            Assert.Equal(15, s.Tables.Count);
            Assert.True(s.Table("contact").Standard);
            Assert.Equal("inet_name", s.Table("inet_enquete").Colonnes[0].Nom);
            Assert.Equal(13, s.Table("inet_question").Colonnes.First(c => c.Nom == "inet_type").Options.Count);
            Assert.True(s.Table("inet_invitation").Activites);
            Assert.Equal("inet_Enquete", Schema.NomSchema("inet_enquete"));
        }

        [Fact] public void Chaque_nom_utilise_par_le_code_est_dans_le_schema()
        {
            var s = Schema.Charger();
            var connus = new HashSet<string>(s.Tables.Select(t => t.Nom).Concat(s.Tables.SelectMany(t => t.Colonnes.Select(c => c.Nom))).Concat(s.Tables.SelectMany(t => t.Cles.Select(k => k.Nom))));
            var r = Racine();
            Func<string, string, IEnumerable<string>> fichiers = (dossier, motif) => Directory.Exists(Path.Combine(r, dossier))
                ? Directory.GetFiles(Path.Combine(r, dossier), motif, SearchOption.AllDirectories).Where(f => !f.Contains("/obj/") && !f.Contains("/bin/") && !f.Contains("node_modules"))
                : Enumerable.Empty<string>();
            var sources = new[] { Path.Combine(r, "src/CustomerVoice.Plugins/Crm/Fields.cs") }
                .Concat(fichiers("src/CustomerVoice.Shared", "*.cs")).Concat(fichiers("src/CustomerVoice.Portal", "*.cs"))
                .Concat(fichiers("src/CustomerVoice.Portal", "*.cshtml")).Concat(fichiers("src/CustomerVoice.WebResources/src", "*.js"));
            var manquants = new SortedSet<string>();
            foreach (var f in sources)
                foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(r, f)), "inet_[a-z0-9_]+"))
                {
                    var n = m.Value.TrimEnd('_'); if (n.EndsWith("_value")) n = n.Substring(0, n.Length - 6);
                    if (n.EndsWith("id") && connus.Contains(n.Substring(0, n.Length - 2))) continue; // clé primaire
                    if (n.EndsWith("s") && connus.Contains(n.Substring(0, n.Length - 1))) continue; // ensemble d'entités
                    if (n.StartsWith("inet_sa_") || n.StartsWith("inet_cle_") || n == "inet_name" || n == "inet_" || n == "inet_libelle" || n == "inet_messagefin" || n == "inet_nb") continue;
                    if (!connus.Contains(n)) manquants.Add(n + " (" + Path.GetFileName(f) + ")");
                }
            Assert.Equal("", string.Join(", ", manquants));
        }

        static EtatSchema ToutInstalle(Schema s) => new EtatSchema(s.Tables.ToDictionary(t => t.Nom, t => new TableExistante(t.Activites,
            t.Colonnes.ToDictionary(c => c.Nom, c => new ColonneExistante(c.Type, c.Longueur, c.Libelle, c.Options.Select(o => o.Valeur).ToList())), t.Cles.Select(k => k.Nom).ToList(), true)));

        [Fact] public void Crm_vide_tout_est_a_creer_dans_l_ordre()
        {
            var p = ComparaisonSchema.Calculer(Schema.Charger(), new EtatSchema(new Dictionary<string, TableExistante>()));
            Assert.True(p.All(x => x.Action == ActionPlan.Creer));
            var cats = p.Select(x => x.Categorie == Categorie.Colonne && ((ColonneDef)x.Definition).Type == TypeColonne.Recherche ? "R" : x.Categorie.ToString()).ToList();
            Assert.True(cats.LastIndexOf("Table") < cats.IndexOf("Colonne"));
            Assert.True(cats.LastIndexOf("Colonne") < cats.IndexOf("R"));
            Assert.True(cats.LastIndexOf("R") < cats.IndexOf("Cle"));
            Assert.DoesNotContain("inet_enquete.inet_name", string.Join(",", p.Select(x => x.Cible)));
        }

        [Fact] public void Crm_a_jour_zero_ecriture_de_schema()   // Review Focus 3
        {
            var s = Schema.Charger();
            Assert.True(ComparaisonSchema.Calculer(s, ToutInstalle(s)).All(x => x.Action == ActionPlan.AJour));
        }

        [Fact] public void Existant_partiel_mise_a_jour_ou_conflit_jamais_de_retrecissement()   // Review Focus 2
        {
            var s = Schema.Charger();
            var e = ToutInstalle(s);
            var cols = e.Tables["inet_enquete"].Colonnes;
            cols["inet_langues"] = new ColonneExistante(TypeColonne.Texte, 10, "Langues", null);
            cols["inet_logo"] = new ColonneExistante(TypeColonne.Texte, 4000, "Logo", null);
            cols["inet_code"] = new ColonneExistante(TypeColonne.Entier, null, "Code", null);
            cols["inet_statut"] = new ColonneExistante(TypeColonne.Choix, null, "Statut", new[] { 1, 2, 99 });
            cols.Remove("inet_categorie");
            var p = ComparaisonSchema.Calculer(s, e).ToDictionary(x => x.Cible);
            Assert.Equal(ActionPlan.MettreAJour, p["inet_enquete.inet_langues"].Action);
            Assert.Equal(ActionPlan.AJour, p["inet_enquete.inet_logo"].Action);
            Assert.Equal(ActionPlan.Conflit, p["inet_enquete.inet_code"].Action);
            Assert.Equal("options 3", p["inet_enquete.inet_statut"].Detail);
            Assert.Equal(ActionPlan.Creer, p["inet_enquete.inet_categorie"].Action);
        }
    }

    public class ConnexionTests
    {
        [Fact] public void Secret_avec_caracteres_speciaux_jamais_affiche()   // Review Focus 1
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.SecretClient, Url = "https://org.crm4.dynamics.com", ClientId = "c", Autorite = "t", SecretClient = "a;b=c'd e\"f", MotDePasse = "p;w=d" };
            var m = p.Masque();
            Assert.DoesNotContain("a;b=c", m);
            Assert.DoesNotContain("p;w=d", m);
            Assert.Contains("SecretClient=****", m);
        }

        [Fact] public void Authentification_ad_identifiants_sans_champ_adfs()
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm.exemple.tn/Contoso", Domaine = "EXEMPLE", Utilisateur = "admin", MotDePasse = "x" };
            Assert.Empty(p.Erreurs());
            Assert.Equal("AuthType=AD;Url=https://crm.exemple.tn/Contoso;Domain=EXEMPLE;Username=EXEMPLE\\svc;Password=…;RequireNewInstance=true", PortailIis.ModeleChaine(p, "EXEMPLE\\svc"));
        }


        [Fact] public void Garde_fou_production()   // Review Focus 4
        {
            Assert.True(GardeFouProduction.ConfirmationRequise("ContosoPROD", "https://crm", false));
            Assert.True(GardeFouProduction.ConfirmationRequise("Contoso", "https://crm.exemple.tn/Prod", false));
            Assert.True(GardeFouProduction.ConfirmationRequise("Contoso", "https://crm", true));
            Assert.False(GardeFouProduction.ConfirmationRequise("Recette", "https://crm-rec", false));
            Assert.True(GardeFouProduction.Confirme("  ContosoPROD ", "ContosoPROD"));
            Assert.False(GardeFouProduction.Confirme("contosoprod", "ContosoPROD"));
            Assert.False(GardeFouProduction.Confirme("", "ContosoPROD"));
        }

        [Fact] public void Profil_incomplet_signale()
        {
            Assert.Equal(2, new ProfilConnexion { Mode = ModeConnexion.SecretClient, Url = "https://org.crm4.dynamics.com" }.Erreurs().Count);
            Assert.Empty(new ProfilConnexion { Mode = ModeConnexion.AdUtilisateurCourant, Url = "https://crm.exemple.tn/Org" }.Erreurs());
            Assert.NotEmpty(new ProfilConnexion { Mode = ModeConnexion.OAuth, Url = "pas une url" }.Erreurs());
        }

        [Fact] public void Chaine_ad_comme_crmfactory_login_garde_son_domaine_et_mot_de_passe_echappe()
        {
            // Comme Synchro2CRM : Username = login complet (DOMAINE\\compte) — ADFS (revendications) refuse un compte sans domaine (ID3242).
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm.contoso.local", Domaine = "Contoso", Utilisateur = "CONTOSO\\crmadmin", MotDePasse = "a;b='c" };
            var b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = p.Chaine() };
            Assert.Equal("AD", b["AuthType"]);
            Assert.Equal("https://crm.contoso.local", b["Url"]);
            Assert.Equal("Contoso", b["Domain"]);
            Assert.Equal("CONTOSO\\crmadmin", b["Username"]);
            Assert.Equal("a;b='c", b["Password"]);
            Assert.Equal("True", b["RequireNewInstance"]);
        }

        [Fact] public void Chaine_ad_login_sans_domaine_prefixe_par_le_domaine_saisi()
        {
            var b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm/Org", Domaine = "CONTOSO", Utilisateur = "crmadmin", MotDePasse = "x" }.Chaine() };
            Assert.Equal("CONTOSO\\crmadmin", b["Username"]); Assert.Equal("CONTOSO", b["Domain"]);
            var sansDomaine = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm/Org", Utilisateur = "CONTOSO\\crmadmin", MotDePasse = "x" }.Chaine() };
            Assert.Equal("CONTOSO", sansDomaine["Domain"]); Assert.Equal("CONTOSO\\crmadmin", sansDomaine["Username"]);
            var upn = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "https://crm/Org", Domaine = "CONTOSO", Utilisateur = "crmadmin@contoso.local", MotDePasse = "x" }.Chaine() };
            Assert.Equal("crmadmin@contoso.local", upn["Username"]);
        }

        [Fact] public void Chaine_ad_forme_windows_compte_seul_et_domaine_a_part()
        {
            // CRM on-premise sans ADFS (authentification Windows) : NetworkCredential(compte, mot de passe, domaine).
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "http://srv-crm:5555/CRMORG", Domaine = "CONTOSO", Utilisateur = "CONTOSO\\administrateur", MotDePasse = "x", Forme = FormeLogin.Windows };
            var b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = p.Chaine() };
            Assert.Equal("CONTOSO", b["Domain"]);
            Assert.Equal("administrateur", b["Username"]);
            p.Utilisateur = "administrateur";
            b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = p.Chaine() };
            Assert.Equal("administrateur", b["Username"]); Assert.Equal("CONTOSO", b["Domain"]);
            p.Utilisateur = "admin@contoso.local"; p.Domaine = "";
            b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = p.Chaine() };
            Assert.Equal("admin@contoso.local", b["Username"]); Assert.False(b.ContainsKey("Domain"));
        }

        [Fact] public void Forme_du_login_detectee_dans_le_wsdl_du_crm()
        {
            Assert.Equal(FormeLogin.Windows, ProfilConnexion.FormeDepuisWsdl("<wsdl><ms-xrm:Authentication>ActiveDirectory</ms-xrm:Authentication></wsdl>"));
            Assert.Equal(FormeLogin.Complet, ProfilConnexion.FormeDepuisWsdl("<ms-xrm:Authentication>Federation</ms-xrm:Authentication>"));
            Assert.Null(ProfilConnexion.FormeDepuisWsdl(""));
            Assert.Null(ProfilConnexion.FormeDepuisWsdl(null));
        }

        [Fact] public void Essais_une_seule_forme_si_le_crm_annonce_son_type_sinon_les_deux()
        {
            // Type annoncé par le CRM : une seule tentative (chaque échec compte pour le verrouillage du compte AD).
            Assert.Equal("Complet", string.Join(",", ProfilConnexion.Essais(FormeLogin.Complet)));
            Assert.Equal("Windows", string.Join(",", ProfilConnexion.Essais(FormeLogin.Windows)));
            Assert.Equal("Windows,Complet", string.Join(",", ProfilConnexion.Essais(null)));
        }

        [Fact] public void Chaine_du_portail_suit_la_forme_qui_a_marche()
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.AdIdentifiants, Url = "http://srv-crm:5555/CRMORG", Domaine = "CONTOSO", Utilisateur = "administrateur", Forme = FormeLogin.Windows };
            Assert.Equal("AuthType=AD;Url=http://srv-crm:5555/CRMORG;Domain=CONTOSO;Username=svc-enquetes;Password=…;RequireNewInstance=true", PortailIis.ModeleChaine(p, "CONTOSO\\svc-enquetes"));
            p.Forme = FormeLogin.Complet;
            Assert.Equal("AuthType=AD;Url=http://srv-crm:5555/CRMORG;Domain=CONTOSO;Username=CONTOSO\\svc-enquetes;Password=…;RequireNewInstance=true", PortailIis.ModeleChaine(p, "CONTOSO\\svc-enquetes"));
        }

        [Fact] public void Chaine_par_mode()
        {
            Func<ProfilConnexion, System.Data.Common.DbConnectionStringBuilder> L = p => new System.Data.Common.DbConnectionStringBuilder { ConnectionString = p.Chaine() };
            var courant = L(new ProfilConnexion { Mode = ModeConnexion.AdUtilisateurCourant, Url = "https://crm/Org" });
            Assert.Equal("AD", courant["AuthType"]); Assert.False(courant.ContainsKey("Password"));
            var oauth = L(new ProfilConnexion { Mode = ModeConnexion.OAuth, Url = "https://org.crm4.dynamics.com", Utilisateur = "a@b.com", MotDePasse = "x" });
            Assert.Equal("OAuth", oauth["AuthType"]); Assert.Equal("Never", oauth["LoginPrompt"]); Assert.Equal(ProfilConnexion.ClientPublic, oauth["AppId"]);
            var secret = L(new ProfilConnexion { Mode = ModeConnexion.SecretClient, Url = "https://org.crm4.dynamics.com", ClientId = "c", SecretClient = "s" });
            Assert.Equal("ClientSecret", secret["AuthType"]); Assert.Equal("s", secret["ClientSecret"]);
            var cert = L(new ProfilConnexion { Mode = ModeConnexion.Certificat, Url = "https://org.crm4.dynamics.com", ClientId = "c", Empreinte = "AB 12" });
            Assert.Equal("Certificate", cert["AuthType"]); Assert.Equal("AB12", cert["Thumbprint"]);
        }

        [Fact] public void Json_aller_retour()
        {
            var o = Json.Objet("{\"a\":\"x\\u00e9\\n\\\"\",\"b\":[1,2.5,true,null],\"c\":{\"d\":\"سلام\"}}");
            Assert.Equal("xé\n\"", o.S("a"));
            Assert.Equal(4, o.A("b").Count);
            Assert.Equal("سلام", o.O("c").S("d"));
            Assert.Equal(o.S("a"), Json.Objet(Json.Ecrire(o)).S("a"));
        }
    }

    public class DemoEtPlanTests
    {
        static readonly DateTime T0 = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        [Fact] public void Jeu_de_demo_conforme()
        {
            var j = Demo.Generer(T0);
            Assert.Equal(40, j.Contacts.Count);
            Assert.Equal(40, j.Contacts.Select(c => c.Email).Distinct().Count());
            Assert.True(j.Contacts.All(c => Regex.IsMatch(c.Email, "^[a-z]+\\.[a-z]+@exemple\\.invalid$")));
            Assert.Equal(300, j.Reponses.Count);
            Assert.True(j.Reponses.All(r => r.Le <= T0 && r.Le > T0.AddMonths(-12).AddDays(-31)));
            Assert.Equal(30, j.Reponses.Count(r => !r.IgnorerRegles));
            Assert.True(j.Reponses.Where(r => !r.IgnorerRegles).Min(r => r.Le) >= j.Reponses.Where(r => r.IgnorerRegles).Max(r => r.Le));
            Assert.True(j.Reponses.Where(r => r.Note <= 2).All(r => r.Motifs.Count > 0));
            Assert.True(j.Reponses.Count(r => r.Commentaire != null && Regex.IsMatch(r.Commentaire, "\\p{IsArabic}")) > 20);
            Func<IEnumerable<ReponseDemo>, double> nps = rs => 100.0 * (rs.Count(r => r.Nps >= 9) - rs.Count(r => r.Nps <= 6)) / rs.Count();
            Assert.True(nps(j.Reponses.Take(75)) < nps(j.Reponses.Skip(225)));
            Assert.Contains("\"motifs\":[", j.Reponses.First(r => r.Motifs.Count > 0).Donnees());
        }

        [Fact] public void Seul_le_marqueur_exact_designe_un_contact_de_demo()   // Review Focus 5
        {
            Assert.True(Demo.EstContactDemo("[ENQUETES-DEMO] Contact de démonstration"));
            Assert.False(Demo.EstContactDemo("Client réel vu à la démo du salon"));
            Assert.False(Demo.EstContactDemo("voir [ENQUETES-DEMO]"));
            Assert.False(Demo.EstContactDemo("[enquetes-demo] x"));
            Assert.False(Demo.EstContactDemo(null));
        }

        [Fact] public void Onglet_ajoute_une_seule_fois()
        {
            const string f = "<form><tabs><tab name=\"general\"><columns/></tab></tabs></form>";
            var x = BackendSdk.AjouterOnglet(f, 1036);
            Assert.Contains("inet_onglet_enquetes", x);
            Assert.Contains("inet_/enquetes/questionnaire.html", x);
            Assert.Contains("{9FDF5F91-88B1-47f4-AD53-C11EFC01A01D}", x);
            Assert.Contains("name=\"general\"", x);
        }

        sealed class FauxBackend : IBackend
        {
            public bool Installe; public bool AvecAssembly = true; public string Echec;
            public List<string> Executes = new();
            readonly Schema _s = Schema.Charger();
            public Task<InfosConnexion> Connecter(CancellationToken ct) => Task.FromResult(new InfosConnexion { Organisation = "Org", Version = "9.0.2.3034" });
            public Task<bool> SolutionExiste(CancellationToken ct) => Task.FromResult(Installe);
            public string EditeurActuel = "inet";
            public Task<string> EditeurSolution(CancellationToken ct) => Task.FromResult(Installe ? EditeurActuel : null);
            public Task<EtatSchema> LireSchema(Schema s, CancellationToken ct) => Task.FromResult(Installe
                ? new EtatSchema(s.Tables.ToDictionary(t => t.Nom, t => new TableExistante(t.Activites, t.Colonnes.ToDictionary(c => c.Nom, c => new ColonneExistante(c.Type, c.Longueur, c.Libelle, c.Options.Select(o => o.Valeur).ToList())), t.Cles.Select(k => k.Nom).ToList(), true)))
                : new EtatSchema(new Dictionary<string, TableExistante>()));
            public Task<bool> AuditOrganisation(CancellationToken ct) => Task.FromResult(Installe);
            public bool AnciensComposants;
            public Task<AssemblyExistante> LireAssembly(string nom, CancellationToken ct) => Task.FromResult(nom == Obsoletes.AssemblyWorkflows
                ? new AssemblyExistante(AnciensComposants, "1.0.0.0", null)
                : new AssemblyExistante(Installe, "2.0.0.0", Installe ? Empreinte.Sha256(new byte[] { 1 }) : null));
            public Task<IReadOnlyList<EtapeDef>> LireEtapes(CancellationToken ct) => Task.FromResult<IReadOnlyList<EtapeDef>>(Installe ? Plugins.Etapes : new EtapeDef[0]);
            public bool CloudApis;
            public Task<IReadOnlyList<string>> LireCustomApis(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(CloudApis ? (AnciensComposants ? Obsoletes.CustomApis.ToList() : new List<string>()) : null);
            public Task<IReadOnlyList<string>> LireRoles(CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>(Installe ? Roles.Construire(_s).Select(r => r.Nom).ToList() : new List<string>());
            public Task<IDictionary<string, string>> LireWebResources(IEnumerable<string> n, CancellationToken ct) => Task.FromResult<IDictionary<string, string>>(Installe ? new Dictionary<string, string> { ["inet_/enquetes/accueil.html"] = Convert.ToBase64String(new byte[] { 2 }) } : new Dictionary<string, string>());
            public Task<bool> ApplicationExiste(CancellationToken ct) => Task.FromResult(Installe);
            public static readonly Guid FormContact = Guid.NewGuid(), FormCompte = Guid.NewGuid(), FormIncident = Guid.NewGuid();
            public Task<IReadOnlyList<FormulaireInfo>> ListeFormulaires(CancellationToken ct) => Task.FromResult<IReadOnlyList<FormulaireInfo>>(new[] {
                new FormulaireInfo(FormContact, "contact", "Contact", Installe, true), new FormulaireInfo(FormCompte, "account", "Compte", false, true),
                new FormulaireInfo(FormIncident, "incident", "Incident", Installe, true) });
            public Task<int> NombreCausesRacines(CancellationToken ct) => Task.FromResult(Installe ? 5 : 0);
            public Task Executer(ElementPlan e, OptionsInstallation o, IProgress<LigneJournal> j, CancellationToken ct)
            {
                if (e.Cible == Echec) throw new InvalidOperationException("refus simulé");
                Executes.Add(e.Categorie + ":" + e.Cible); return Task.CompletedTask;
            }
            public Task<bool> DemoPresente(CancellationToken ct) => Task.FromResult(false);
            public Task<int> SupprimerDemo(IProgress<LigneJournal> j, CancellationToken ct) => Task.FromResult(0);
        }

        static OptionsInstallation OptionsAvec(Guid[] formulaires) { var o = Options(); o.Formulaires = formulaires; return o; }

        static OptionsInstallation Options(bool assembly = true) => new OptionsInstallation
        {
            AssemblyPlugins = assembly ? new byte[] { 1 } : null, VersionPlugins = "2.0.0.0", UrlPortail = "https://enq.exemple.tn",
            WebResources = new[] { new WebResourceDef("inet_/enquetes/accueil.html", 1, new byte[] { 2 }) },
        };

        sealed class Journal : IProgress<LigneJournal> { public List<LigneJournal> L = new(); public void Report(LigneJournal v) => L.Add(v); }

        [Fact] public async Task Editeur_choisi_recoit_la_solution_apres_la_publication_finale()
        {
            var b = new FauxBackend { Installe = true };
            var o = Options(); o.Editeur = "contoso";
            var plan = await Planificateur.Construire(b, Schema.Charger(), o, default);
            var e = plan.Single(x => x.Categorie == Categorie.Editeur);
            Assert.Equal(ActionPlan.MettreAJour, e.Action);
            Assert.Equal("contoso", e.Cible);
            await Executeur.Executer(plan, b, o, new Journal(), default);
            Assert.True(b.Executes.IndexOf("Editeur:contoso") > b.Executes.IndexOf("Publication:finale"));
        }

        [Fact] public async Task Sans_choix_l_editeur_inet_ne_change_rien()
        {
            var b = new FauxBackend();
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            Assert.Equal(ActionPlan.AJour, plan.Single(x => x.Categorie == Categorie.Editeur).Action);
            await Executeur.Executer(plan, b, Options(), new Journal(), default);
            Assert.False(b.Executes.Any(x => x.StartsWith("Editeur")));
        }

        [Fact] public async Task Solution_deja_a_un_autre_editeur_sans_choix_revient_a_inet()
        {
            var b = new FauxBackend { Installe = true, EditeurActuel = "contoso" };
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            var e = plan.Single(x => x.Categorie == Categorie.Editeur);
            Assert.Equal(ActionPlan.MettreAJour, e.Action);
            Assert.Equal("inet", e.Cible);
        }

        [Fact] public async Task Relance_avec_editeur_choisi_repasse_d_abord_sur_inet_puis_rend_la_solution()
        {
            var b = new FauxBackend { Installe = true, EditeurActuel = "contoso" };
            var o = Options(); o.Editeur = "contoso";
            var plan = await Planificateur.Construire(b, Schema.Charger(), o, default);
            Assert.Equal(ActionPlan.MettreAJour, plan.First().Action);
            Assert.Equal(ActionPlan.MettreAJour, plan.Single(x => x.Categorie == Categorie.Editeur).Action);
            await Executeur.Executer(plan, b, o, new Journal(), default);
            Assert.Equal("Solution:" + Schema.Solution, b.Executes.First());
            Assert.Equal("Editeur:contoso", b.Executes.Last());
        }

        [Fact] public async Task Installation_complete_dans_l_ordre()
        {
            var b = new FauxBackend();
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            var r = await Executeur.Executer(plan, b, Options(), new Journal(), default);
            Assert.True(r.Reussi);
            var ordre = b.Executes.Select(x => x.Split(':')[0]).Distinct().ToList();
            Assert.Equal(new[] { "Solution", "Table", "Colonne", "Cle", "Publication", "Assembly", "Etape", "Role", "WebResource", "Formulaire", "Application", "Audit", "Reference", "Configuration", "Verification" }, ordre.ToArray());
            Assert.Equal("Publication:finale", b.Executes[b.Executes.Count - 2]);
        }

        [Fact] public async Task Relance_sur_crm_a_jour_ne_reecrit_que_le_necessaire()   // Review Focus 3
        {
            var b = new FauxBackend { Installe = true };
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            await Executeur.Executer(plan, b, Options(), new Journal(), default);
            // Rôles (privilèges réappliqués, idempotent), application (plan de site), configuration, publication finale et contrôle.
            Assert.False(b.Executes.Any(x => x.StartsWith("Table") || x.StartsWith("Colonne") || x.StartsWith("Etape") || x.StartsWith("Assembly") || x.StartsWith("WebResource") || x.StartsWith("Publication:schéma")));
        }

        [Fact] public async Task Sans_assembly_les_etapes_sont_en_conflit_et_l_installation_continue()
        {
            var b = new FauxBackend();
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(assembly: false), default);
            Assert.Equal(ActionPlan.Conflit, plan.Single(x => x.Categorie == Categorie.Assembly && x.Cible == Plugins.Assembly).Action);
            Assert.True(plan.Where(x => x.Categorie == Categorie.Etape).All(x => x.Action == ActionPlan.Conflit));
            var j = new Journal();
            Assert.True((await Executeur.Executer(plan, b, Options(assembly: false), j, default)).Reussi);
            Assert.Contains(j.L, l => l.Niveau == "attention" && l.Texte.Contains("CustomerVoice.Plugins.dll"));
        }

        [Fact] public async Task Arret_a_la_premiere_erreur()
        {
            var b = new FauxBackend { Echec = "inet_retour" };
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            var r = await Executeur.Executer(plan, b, Options(), new Journal(), default);
            Assert.False(r.Reussi);
            Assert.Equal("inet_retour", r.EnEchec.Cible);
            Assert.False(b.Executes.Any(x => x.StartsWith("Colonne")));
        }

        [Fact] public void Chaine_portail_online_sans_secret()
        {
            var p = new ProfilConnexion { Mode = ModeConnexion.SecretClient, Url = "https://org.crm4.dynamics.com", ClientId = "x", SecretClient = "S3cr3t;=", Autorite = "contoso.onmicrosoft.com" };
            var a = PortailIis.ModeleChaine(p, "11111111-1111-1111-1111-111111111111");
            Assert.DoesNotContain("S3cr3t", a);
            Assert.StartsWith("AuthType=ClientSecret;Url=https://org.crm4.dynamics.com", a);
            Assert.Contains("ClientId=11111111-1111-1111-1111-111111111111", a);
        }

        [Fact] public void Roles_contiennent_les_privileges_de_base_pour_ouvrir_le_CRM()
        {
            var base_ = new[] { "prvReadEntity", "prvReadAttribute", "prvReadRelationship", "prvReadUserEntityUISettings", "prvReadWebResource", "prvReadRole",
                "prvReadBusinessUnit", "prvReadQuery", "prvReadUserQuery", "prvReadSystemForm", "prvReadUser", "prvReadTeam", "prvReadOrganization",
                "prvReadAppModule", "prvReadAppModuleComponent", "prvReadSavedQueryVisualization", "prvReadUserQueryVisualization", "prvReadUserSettings", "prvReadAsyncOperation" };
            foreach (var r in Roles.Construire(Schema.Charger()))
                foreach (var n in base_)
                    Assert.Contains(n, r.Privileges.Select(p => p.NomStandard));
            var agent = Roles.Construire(Schema.Charger()).Single(x => x.Nom == Roles.Agent);
            Assert.Equal(Profondeur.Utilisateur, agent.Privileges.First(p => p.NomStandard == "prvReadUserQuery").Profondeur);
            Assert.Equal(Profondeur.Organisation, agent.Privileges.Where(p => p.NomStandard == "prvReadEntity").Max(p => p.Profondeur));
        }

        [Fact] public void Chaque_role_peut_joindre_les_tables_liees_a_ce_quil_cree_ou_modifie()
        {
            // Le CRM exige prvAppendTo sur la table visée par chaque recherche renseignée (ex. inet_reponse → inet_enquete).
            var standard = new Dictionary<string, string> { { "contact", "prvAppendToContact" }, { "account", "prvAppendToAccount" }, { "incident", "prvAppendToIncident" },
                { "systemuser", "prvAppendToUser" }, { "queue", "prvAppendToQueue" }, { "team", "prvAppendToTeam" } };
            var schema = Schema.Charger();
            var manques = new List<string>();
            foreach (var r in Roles.Construire(schema))
            {
                var ecrit = r.Privileges.Where(p => p.NomStandard == null && (p.Type == TypePrivilege.Create || p.Type == TypePrivilege.Write)).Select(p => p.Table).Distinct();
                foreach (var t in ecrit)
                    foreach (var c in schema.Table(t).Colonnes.Where(c => c.Type == TypeColonne.Recherche))
                    {
                        var ok = standard.ContainsKey(c.Cible)
                            ? r.Privileges.Any(p => p.NomStandard == standard[c.Cible])
                            : r.Privileges.Any(p => p.Table == c.Cible && p.Type == TypePrivilege.AppendTo);
                        if (!ok) manques.Add(r.Nom + " : " + t + "." + c.Nom + " → " + c.Cible);
                    }
            }
            Assert.Equal("", string.Join(" ; ", manques.Distinct()));
        }

        [Fact] public void Onglet_seulement_sur_les_formulaires_choisis()
        {
            var b = new FauxBackend();
            var plan = Planificateur.Construire(b, Schema.Charger(), OptionsAvec(new[] { FauxBackend.FormCompte }), default).Result;
            var f = plan.Single(x => x.Categorie == Categorie.Formulaire);
            Assert.Equal(ActionPlan.MettreAJour, f.Action);
            Assert.Contains("compte « Compte »", f.Detail);
            Assert.DoesNotContain("Contact", f.Detail);
            Assert.Equal(new[] { FauxBackend.FormCompte }, ((IEnumerable<Guid>)f.Definition).ToArray());
            var aucun = Planificateur.Construire(b, Schema.Charger(), OptionsAvec(new Guid[0]), default).Result;
            Assert.False(aucun.Any(x => x.Categorie == Categorie.Formulaire));
        }

        [Fact] public void Roles_et_etapes()
        {
            var r = Roles.Construire(Schema.Charger());
            Assert.Equal(4, r.Count);
            var portail = r.Single(x => x.Nom == Roles.Portail);
            Assert.Contains(portail.Privileges, p => p.NomStandard == "prvCreateNote");
            Assert.Contains(portail.Privileges, p => p.Table == "inet_retour" && p.Type == TypePrivilege.Assign);
            Assert.Equal(9, Plugins.Etapes.Count);
            Assert.True(Plugins.Etapes.Single(e => e.Nom == "Enquêtes · relance (pré)").Equivalent(new EtapeDef("x", "CustomerVoice.Plugins.InvitationPlugin", "Update", "inet_invitation", 20, 0, "inet_demanderelance", "inet_expiration, inet_contact,inet_enquete,inet_nbrelances,inet_statut")));
            Assert.Contains("$webresource:inet_/enquetes/tableau.html", Application.PlanDeSite());
        }

        [Fact] public void Plan_de_site_une_seule_entree_sans_vues_CRM()
        {
            var plan = System.Xml.Linq.XDocument.Parse(Application.PlanDeSite());
            var entrees = plan.Descendants("SubArea").ToList();
            Assert.Single(entrees);
            Assert.Equal("$webresource:inet_/enquetes/tableau.html", (string)entrees[0].Attribute("Url"));
            Assert.Null(entrees[0].Attribute("Entity"));
            foreach (var p in new[] { "reponses", "invitations", "clients", "activite" }) Assert.Contains(p, WebResources.Pages);
        }

        [Fact] public async Task Anciennes_custom_apis_et_dll_workflows_retirees_avant_la_dll_des_plugins()
        {
            var b = new FauxBackend { CloudApis = true, AnciensComposants = true };
            var plan = await Planificateur.Construire(b, Schema.Charger(), Options(), default);
            var obs = plan.Where(x => x.Categorie == Categorie.Obsolete).ToList();
            Assert.Equal(new[] { "inet_PublierEnquete", "inet_EnvoyerEnquete", "inet_RelancerInvitation", "CustomerVoice.Workflows" }, obs.Select(x => x.Cible));
            Assert.True(obs.All(x => x.Action == ActionPlan.Supprimer));
            await Executeur.Executer(plan, b, Options(), new Journal(), default);
            Assert.True(b.Executes.FindLastIndex(x => x.StartsWith("Obsolete")) < b.Executes.FindIndex(x => x == "Assembly:" + Plugins.Assembly));
        }

        [Fact] public async Task Sans_anciens_composants_rien_a_retirer_ni_custom_api_ni_workflow()
        {
            foreach (var cloud in new[] { false, true })
            {
                var plan = await Planificateur.Construire(new FauxBackend { CloudApis = cloud }, Schema.Charger(), Options(), default);
                Assert.False(plan.Any(x => x.Categorie == Categorie.Obsolete));
                Assert.False(plan.Any(x => x.Cible == Obsoletes.AssemblyWorkflows));
            }
            Assert.False(Plugins.Types.Any(t => t.EndsWith("Api")));
        }
    }
}
