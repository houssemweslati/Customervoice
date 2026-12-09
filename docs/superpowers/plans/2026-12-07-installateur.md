# Installateur Enquêtes CRM — Plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** une application Windows qui se connecte à un Dynamics 365 CE (on-prem v9 ou online), affiche un plan, installe ou met à jour de façon rejouable la solution Enquêtes CRM (schéma, plugins, rôles, configuration), puis charge ou supprime un jeu de démo.

**Architecture :** toute la logique décidable sans CRM vit dans `Enquetes.Installer.Core` (netstandard2.0, testée hors ligne) : le manifeste du schéma, les comparaisons avec l'existant, le plan, l'exécution ordonnée, la génération de la démo, les chaînes de connexion et les ViewModels de l'assistant. `Enquetes.Installer.Crm` (net48, SDK CRM) implémente une seule interface, `IInstallerBackend`, qui lit et écrit dans le CRM. `Enquetes.Installer` (WPF net48) ne contient que les vues XAML et la composition.

**Tech Stack :** C# 7.3 ; netstandard2.0 (Core) ; .NET Framework 4.8 + `Microsoft.CrmSdk.XrmTooling.CoreAssembly` 9.1.x (Crm, WPF) ; tests xUnit (exécutés hors ligne via `scripts/test.sh`, comme au plan 1).

**Spec :** `docs/superpowers/specs/2026-12-07-installateur-design.md` (et `2026-11-28-enquetes-conception-v1.md` pour le produit).

## Global Constraints

- Préfixe d'éditeur **`inet_`** ; éditeur `inet` (nom affiché « INET »), préfixe de valeurs d'options 52710 ; solution non gérée **`EnquetesCRM`**. Le provisoire `new_` disparaît partout, plugins compris.
- Valeurs des groupes d'options **explicites** et identiques à celles du plan 1 (1, 2, 3…) : le code s'y réfère.
- Rien n'est jamais supprimé ni rétréci par l'installation : seuls la création, l'agrandissement, l'ajout d'options et la mise à jour de libellés sont permis. Seule la suppression de la démo supprime, et uniquement des enregistrements marqués.
- Relations : comportement de suppression **RemoveLink** partout (jamais Cascade, jamais Restrict).
- API utilisables : uniquement celles disponibles en on-prem 9.0 et en online (pas d'API personnalisée, de variables d'environnement ni de paquets de plugins).
- Délai d'attente du service : 10 minutes. Une seule publication des personnalisations (`PublishAllXml`), après le schéma.
- Les secrets ne sont jamais journalisés ni écrits en clair : on écrit `****` dans les journaux et on chiffre avec DPAPI sur disque.
- Les sources du domaine (plan 1) restent en C# 7.3, compatibles netstandard2.0.
- Hors ligne : `scripts/test.sh` (tests) et `scripts/build-plugins-stub.sh` (compilation contre `tools/XrmStub`). Le projet WPF n'est compilable que sous Windows.

## Review Focus

1. **Mot de passe ou secret contenant `;`, `=`, `'` ou des espaces** : la chaîne de connexion reste valide et restitue exactement le secret. Le journal n'en montre jamais la valeur.
2. **CRM déjà partiellement installé** (installation interrompue, colonne créée à la main avec une autre longueur ou un autre type) : le plan annonce « à mettre à jour » ou « conflit » sans rien casser, et une relance termine le travail.
3. **Relance complète sur un CRM à jour** : zéro écriture.
4. **Nom d'organisation ou URL contenant « prod », dans n'importe quelle casse** : la confirmation est exigée, et une confirmation mal recopiée bloque l'installation.
5. **Suppression de la démo sur un CRM qui contient aussi de vraies données** : seuls les enregistrements marqués disparaissent, y compris un vrai contact dont la description *mentionne* « démo » sans porter le marqueur exact.

---

## Structure des fichiers

```
src/Enquetes.Installer.Core/            netstandard2.0 (net8.0 hors ligne via -p:DomainTfm)
  Schema/        SchemaModel.cs, SchemaManifest.cs, SchemaSnapshot.cs, SchemaDiff.cs, SchemaMarkdown.cs
  Plugins/       PluginManifest.cs, StepDiff.cs
  Security/      RoleManifest.cs
  Connection/    ConnectionProfile.cs, ConnectionStringFactory.cs, ProfileStore.cs, ProductionGuard.cs
  Demo/          DemoMarkers.cs, DemoGenerator.cs, DemoComments.cs
  Install/       PlanItem.cs, IInstallerBackend.cs, InstallPlanner.cs, InstallRunner.cs
  Wizard/        ObservableObject.cs, RelayCommand.cs, WizardViewModel.cs (+ un ViewModel par étape)
src/Enquetes.Installer.Crm/             net48 (net8.0 + XrmStub hors ligne)
  CrmBackend.cs, SchemaReader.cs, SchemaWriter.cs, PluginRegistrar.cs, RoleWriter.cs, DemoWriter.cs, Verifier.cs
src/Enquetes.Installer/                 WPF net48
  App.xaml(.cs), MainWindow.xaml, Views/*.xaml, DpapiProtector.cs
tests/Enquetes.Installer.Core.Tests/    net8.0, xUnit (shim hors ligne)
```

---

### Task 1 : Manifeste du schéma `inet_`

**Files :**
- Create : `src/Enquetes.Installer.Core/Enquetes.Installer.Core.csproj` (même astuce `DomainTfm` que le domaine ; `ProjectReference` vers `CustomerVoice.Domain`), `Schema/SchemaModel.cs`, `Schema/SchemaManifest.cs`
- Create : `tests/Enquetes.Installer.Core.Tests/*.csproj` (copie du projet de tests du plan 1 : shim compris, le shim est partagé par un lien `Compile Include="..\CustomerVoice.Tests\Shim\**"`), `SchemaManifestTests.cs`
- Modify : `scripts/test.sh` (exécute aussi le second projet de tests)

**Interfaces :**
- Produces :
  - `enum AttrType { Text, Memo, Integer, Decimal, Boolean, DateTime, Choice, Lookup }`
  - `sealed class OptionDef { int Value; string Label }`
  - `sealed class AttributeDef { string LogicalName; string SchemaName; string Label; AttrType Type; int? MaxLength; IReadOnlyList<OptionDef> Options; string LookupTarget; }`
  - `sealed class KeyDef { string LogicalName; IReadOnlyList<string> Attributes }`
  - `sealed class EntityDef { string LogicalName; string SchemaName; string DisplayName; string PluralName; bool ActivitiesEnabled; IReadOnlyList<AttributeDef> Attributes; IReadOnlyList<KeyDef> Keys }` : la colonne principale `inet_name` (texte 200) est la première de `Attributes`.
  - `sealed class SchemaManifest { const string Prefix = "inet_"; const string PublisherUniqueName = "inet"; const int OptionValuePrefix = 52710; const string SolutionUniqueName = "EnquetesCRM"; IReadOnlyList<EntityDef> Entities; EntityDef Entity(string logicalName); static SchemaManifest Build(); }`

Contenu : exactement les tables et colonnes de `docs/schema.md`, `new_` étant remplacé par `inet_`, plus ces ajouts :
- `inet_enquete.inet_code` (texte 20) et `inet_enquete.inet_demandepublication` (oui/non) ;
- `inet_reponse.inet_ignorerregles` (oui/non) ;
- `inet_configuration.inet_fileexpeditrice` (recherche `queue`).

L'action personnalisée disparaît. `SchemaName` = préfixe + nom en PascalCase (`inet_Enquete`, `inet_JetonHash`). Clés : `inet_invitation` → `inet_cle_jeton` (`inet_jetonhash`) ; `inet_regleexecution` → `inet_cle_regle_reponse` (`inet_regle`, `inet_reponse`). Seule `inet_invitation` a `ActivitiesEnabled = true`.

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Dix_tables_prefixees() { var m = SchemaManifest.Build(); Assert.Equal(10, m.Entities.Count); Assert.True(m.Entities.All(e => e.LogicalName.StartsWith("inet_") && e.Attributes.All(a => a.LogicalName.StartsWith("inet_")))); }
[Fact] public void Colonne_principale_en_premier() => Assert.True(SchemaManifest.Build().Entities.All(e => e.Attributes[0].LogicalName == "inet_name" && e.Attributes[0].MaxLength == 200));
[Fact] public void Ajouts_de_l_installateur_presents() { var m = SchemaManifest.Build(); Assert.Equal(AttrType.Boolean, Attr(m,"inet_enquete","inet_demandepublication").Type); Assert.Equal(20, Attr(m,"inet_enquete","inet_code").MaxLength); Assert.Equal(AttrType.Boolean, Attr(m,"inet_reponse","inet_ignorerregles").Type); Assert.Equal("queue", Attr(m,"inet_configuration","inet_fileexpeditrice").LookupTarget); }
[Fact] public void Options_du_plan_1() { var m = SchemaManifest.Build(); Assert.Equal(new[]{1,2,3,4,5,6,7,8}, Attr(m,"inet_invitation","inet_statut").Options.Select(o=>o.Value).ToArray()); Assert.Equal(new[]{1,2,3}, Attr(m,"inet_regleexecution","inet_resultat").Options.Select(o=>o.Value).ToArray()); }
[Fact] public void Cles_alternatives() { var m = SchemaManifest.Build(); Assert.Equal(new[]{"inet_jetonhash"}, m.Entity("inet_invitation").Keys.Single().Attributes.ToArray()); Assert.Equal(new[]{"inet_regle","inet_reponse"}, m.Entity("inet_regleexecution").Keys.Single().Attributes.ToArray()); }
[Fact] public void Cibles_de_recherche_connues() { var m = SchemaManifest.Build(); var std = new[]{"contact","incident","systemuser","queue"}; Assert.True(m.Entities.SelectMany(e=>e.Attributes).Where(a=>a.Type==AttrType.Lookup).All(a => std.Contains(a.LookupTarget) || m.Entities.Any(e=>e.LogicalName==a.LookupTarget))); }
[Fact] public void Longueurs_de_la_relecture() { var m = SchemaManifest.Build(); Assert.Equal(1048576, Attr(m,"inet_reponse","inet_donnees").MaxLength); Assert.Equal(10000, Attr(m,"inet_reponsequestion","inet_valeurtexte").MaxLength); Assert.Equal(4000, Attr(m,"inet_regleexecution","inet_erreur").MaxLength); }
```
`Attr(m, entity, attr)` est une aide locale au test.

- [ ] **Step 2 : Lancer et vérifier l'échec** : `scripts/test.sh SchemaManifestTests` → échec de compilation.
- [ ] **Step 3 : Implémenter `SchemaModel.cs` et `SchemaManifest.Build()`**
- [ ] **Step 4 : Vérifier** : `scripts/test.sh SchemaManifestTests` → 7 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): manifeste du schéma inet_"`

---

### Task 2 : Comparaison schéma ↔ existant

**Files :** Create `Schema/SchemaSnapshot.cs`, `Schema/SchemaDiff.cs`, `Install/PlanItem.cs` ; Test `SchemaDiffTests.cs`

**Interfaces :**
- Consumes : `SchemaManifest`, `EntityDef`, `AttributeDef`, `KeyDef` (Task 1).
- Produces :
  - `sealed class AttributeSnapshot { AttrType Type; int? MaxLength; string Label; IReadOnlyList<int> OptionValues }`
  - `sealed class EntitySnapshot { bool ActivitiesEnabled; IReadOnlyDictionary<string, AttributeSnapshot> Attributes; IReadOnlyCollection<string> Keys }`
  - `sealed class SchemaSnapshot { IReadOnlyDictionary<string, EntitySnapshot> Entities }` (seulement les tables du manifeste qui existent)
  - `enum PlanAction { Create, Update, UpToDate, Conflict }`
  - `enum PlanCategory { Solution, Table, Column, Key, Publish, Assembly, Step, Role, Configuration, Verification, Demo }`
  - `sealed class PlanItem { PlanCategory Category; string Target; PlanAction Action; string Detail; object Definition }`
  - `static IReadOnlyList<PlanItem> SchemaDiff.Compute(SchemaManifest m, SchemaSnapshot s)`

Règles :
- **Ordre du plan** : toutes les tables, puis toutes les colonnes non-recherche, puis les recherches, puis les clés.
- **Table** : absente → `Create`, et ses colonnes et clés suivent en `Create`. Présente → `UpToDate`, sauf si les activités doivent être activées et ne le sont pas → `Update`.
- **Colonne** :
  - absente → `Create` ;
  - type différent → `Conflict`, avec le détail `type existant X, attendu Y — laissé tel quel` ;
  - longueur existante plus petite → `Update`, plus grande → `UpToDate` (on ne rétrécit jamais) ;
  - libellé différent → `Update` ;
  - options manquantes → `Update`, options en trop → ignorées.
- **Clé** : absente → `Create`, sinon `UpToDate`.
- `Definition` porte l'`EntityDef`, l'`AttributeDef` ou le `KeyDef` concerné.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public void Crm_vierge_tout_a_creer() { var p = SchemaDiff.Compute(M, Vide); Assert.True(p.All(i => i.Action == PlanAction.Create)); Assert.Equal(10, p.Count(i => i.Category == PlanCategory.Table)); }
[Fact] public void Ordre_tables_colonnes_recherches_cles() { var p = SchemaDiff.Compute(M, Vide); var idx = p.Select((i,n)=>(i,n)); Assert.True(idx.Where(x=>x.i.Category==PlanCategory.Table).Max(x=>x.n) < idx.Where(x=>x.i.Category==PlanCategory.Column).Min(x=>x.n)); Assert.True(idx.Where(x=>x.i.Category==PlanCategory.Column && ((AttributeDef)x.i.Definition).Type==AttrType.Lookup).Min(x=>x.n) > idx.Where(x=>x.i.Category==PlanCategory.Column && ((AttributeDef)x.i.Definition).Type!=AttrType.Lookup).Max(x=>x.n)); Assert.Equal(PlanCategory.Key, p.Last().Category); }
[Fact] public void Crm_a_jour_rien_a_faire() => Assert.True(SchemaDiff.Compute(M, Complet(M)).All(i => i.Action == PlanAction.UpToDate));   // Review Focus 3
[Fact] public void Colonne_plus_courte_agrandie_plus_longue_conservee() { var s = Complet(M, "inet_invitation","inet_jetonhash", maxLength: 32); Assert.Equal(PlanAction.Update, Item(SchemaDiff.Compute(M,s),"inet_invitation.inet_jetonhash").Action); var s2 = Complet(M, "inet_invitation","inet_jetonhash", maxLength: 100); Assert.Equal(PlanAction.UpToDate, Item(SchemaDiff.Compute(M,s2),"inet_invitation.inet_jetonhash").Action); }
[Fact] public void Type_different_conflit_sans_modification() { var s = Complet(M, "inet_reponse","inet_npsbrut", type: AttrType.Text); var i = Item(SchemaDiff.Compute(M,s),"inet_reponse.inet_npsbrut"); Assert.Equal(PlanAction.Conflict, i.Action); Assert.Contains("laissé tel quel", i.Detail); }   // Review Focus 2
[Fact] public void Options_manquantes_ajoutees_options_en_trop_ignorees() { Assert.Equal(PlanAction.Update, Item(SchemaDiff.Compute(M, Complet(M,"inet_regleexecution","inet_resultat", options: new[]{1,2})),"inet_regleexecution.inet_resultat").Action); Assert.Equal(PlanAction.UpToDate, Item(SchemaDiff.Compute(M, Complet(M,"inet_regleexecution","inet_resultat", options: new[]{1,2,3,9})),"inet_regleexecution.inet_resultat").Action); }
[Fact] public void Installation_interrompue_complete_le_reste() { var s = CompletSauf(M, "inet_regleexecution"); var p = SchemaDiff.Compute(M, s); Assert.True(p.Where(i => i.Action != PlanAction.UpToDate).All(i => i.Target.StartsWith("inet_regleexecution"))); }   // Review Focus 2
```
`M`, `Vide`, `Complet(...)`, `CompletSauf(...)` et `Item(plan, "table.colonne")` sont des aides locales qui construisent des instantanés à partir du manifeste. `Target` vaut `table`, `table.colonne` ou `table.cle`.

- [ ] **Step 2 : Échec** : `scripts/test.sh SchemaDiffTests` → échec de compilation.
- [ ] **Step 3 : Implémenter**
- [ ] **Step 4 : Vérifier** : `scripts/test.sh SchemaDiffTests` → 7 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): comparaison du schéma et plan"`

---

### Task 3 : Étapes de plugins, assembly et rôles

**Files :** Create `Plugins/PluginManifest.cs`, `Plugins/StepDiff.cs`, `Security/RoleManifest.cs` ; Test `PluginAndRoleTests.cs`

**Interfaces :**
- Consumes : `PlanItem`, `PlanAction`, `PlanCategory` (Task 2) ; `SchemaManifest` (Task 1).
- Produces :
  - `sealed class StepDef { string Name; string PluginType; string Message; string Entity; int Stage; int Mode; string FilteringAttributes }` (Mode 0 = synchrone, 1 = asynchrone)
  - `static class PluginManifest { const string AssemblyName = "CustomerVoice.Plugins"; IReadOnlyList<StepDef> Steps }`
  - `sealed class ExistingStep` (mêmes champs que `StepDef`) ; `sealed class AssemblyState { bool Exists; string Version; string ContentSha256 }`
  - `static IReadOnlyList<PlanItem> StepDiff.Compute(IReadOnlyList<StepDef> attendu, IReadOnlyList<ExistingStep> existant)` : rapprochement par `Name` ; tout écart de champ → `Update`.
  - `static PlanItem StepDiff.Assembly(AssemblyState existant, string version, string sha256)` : absent → `Create` ; version ou empreinte différente → `Update` ; sinon `UpToDate`.
  - `enum Depth { User = 1, BusinessUnit = 2, ParentChild = 4, Organization = 8 }` ; `sealed class RolePrivilege { string Name; Depth Depth }` ; `sealed class RoleDef { string Name; IReadOnlyList<RolePrivilege> Privileges }`
  - `static IReadOnlyList<RoleDef> RoleManifest.Build(SchemaManifest m)`

Étapes (valeurs exactes) :

| Name | PluginType | Message | Entity | Stage | Mode | Filtering |
|---|---|---|---|---|---|---|
| Enquêtes · publication | CustomerVoice.Plugins.PublishSurveyPlugin | Update | inet_enquete | 20 | 0 | inet_demandepublication |
| Enquêtes · invitation (pré) | CustomerVoice.Plugins.InvitationPlugin | Create | inet_invitation | 20 | 0 | |
| Enquêtes · invitation (post) | CustomerVoice.Plugins.InvitationPlugin | Create | inet_invitation | 40 | 0 | |
| Enquêtes · réponse terminée (création) | CustomerVoice.Plugins.ResponseCompletedPlugin | Create | inet_reponse | 40 | 1 | |
| Enquêtes · réponse terminée (mise à jour) | CustomerVoice.Plugins.ResponseCompletedPlugin | Update | inet_reponse | 40 | 1 | inet_statut |

Rôles : « Enquêtes – Responsable », « Enquêtes – Agent », « Enquêtes – Lecteur » et « Enquêtes – Portail », avec les droits de `docs/schema.md` (plan 1, Task 5). Les noms de privilège sont `prv{Create|Read|Write|Delete|Append|AppendTo}{SchemaName}`. Responsable et Lecteur : profondeur Organization ; Agent : User sur invitation, réponse et réponse-question, Organization en lecture ailleurs ; Portail : Organization.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public void Cinq_etapes_dont_deux_asynchrones() { Assert.Equal(5, PluginManifest.Steps.Count); Assert.Equal(2, PluginManifest.Steps.Count(s => s.Mode == 1)); }
[Fact] public void Etape_identique_a_jour_etape_modifiee_mise_a_jour() { var ex = PluginManifest.Steps.Select(Copie).ToList(); Assert.True(StepDiff.Compute(PluginManifest.Steps, ex).All(i => i.Action == PlanAction.UpToDate)); ex[4] = Copie(ex[4], filtering: ""); Assert.Equal(PlanAction.Update, StepDiff.Compute(PluginManifest.Steps, ex)[4].Action); }
[Fact] public void Assembly_absent_different_identique() { Assert.Equal(PlanAction.Create, StepDiff.Assembly(new AssemblyState(false,null,null),"2.0.0.0","abc").Action); Assert.Equal(PlanAction.Update, StepDiff.Assembly(new AssemblyState(true,"2.0.0.0","old"),"2.0.0.0","abc").Action); Assert.Equal(PlanAction.UpToDate, StepDiff.Assembly(new AssemblyState(true,"2.0.0.0","abc"),"2.0.0.0","abc").Action); }
[Fact] public void Noms_de_privileges() { var r = RoleManifest.Build(SchemaManifest.Build()); Assert.Contains(r.Single(x => x.Name == "Enquêtes – Portail").Privileges, p => p.Name == "prvCreateinet_Reponse" && p.Depth == Depth.Organization); Assert.DoesNotContain(r.Single(x => x.Name == "Enquêtes – Portail").Privileges, p => p.Name.StartsWith("prvDelete")); }
[Fact] public void Agent_limite_a_ses_reponses() => Assert.Contains(RoleManifest.Build(SchemaManifest.Build()).Single(x => x.Name == "Enquêtes – Agent").Privileges, p => p.Name == "prvWriteinet_Reponse" && p.Depth == Depth.User);
```

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/test.sh PluginAndRoleTests` → 5 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): étapes de plugins, assembly et rôles"`

---

### Task 4 : Adapter le noyau du plan 1 (préfixe, publication par colonne, démo sans règles)

**Files :**
- Modify : `src/CustomerVoice.Plugins/Crm/Fields.cs` (tout `new_` → `inet_` ; suppression de `ActionPublier` et `SortieVersionId` ; ajout de `Enquete.Code`, `Enquete.DemandePublication`, `Reponse.IgnorerRegles`)
- Modify : `src/CustomerVoice.Plugins/PublishSurveyPlugin.cs`, `Crm/CrmSurveyStore.cs`, `Crm/CrmResponseStore.cs`
- Modify : `src/CustomerVoice.Domain/Ports/IResponseStore.cs` (`ResponseContext` + `bool IgnorerRegles`), `Responses/ResponseCompletedHandler.cs`
- Create : `src/Enquetes.Installer.Core/Schema/SchemaMarkdown.cs` ; regenerate `docs/schema.md` ; Modify `docs/registration.md`, `docs/recette.md`
- Test : `tests/CustomerVoice.Tests/ResponseCompletedHandlerTests.cs` (+1), `tests/Enquetes.Installer.Core.Tests/NamesConsistencyTests.cs`

**Interfaces :**
- Produces :
  - `ResponseContext(..., bool ignorerRegles)` : nouveau dernier paramètre du constructeur, propriété `IgnorerRegles` ;
  - `static string SchemaMarkdown.Render(SchemaManifest m)` : produit le tableau de `docs/schema.md`.

Comportements :
- **Réponse de démo** : `ResponseCompletedHandler.Handle` calcule et enregistre toujours les scores, mais n'évalue aucune règle quand `IgnorerRegles` est vrai.
- **Publication** : `PublishSurveyPlugin` s'exécute en pré-opération (20) sur Update de `inet_enquete`, seulement si la cible contient `inet_demandepublication = true`. Il publie avec `PublishHandler`, puis écrit **dans la cible** : `inet_demandepublication = false`, `inet_versionpubliee` et `inet_statut = Publiée`. `CrmSurveyStore` reçoit la cible en paramètre, et sa méthode `MarkPublished` écrit dans la cible au lieu d'appeler `Update`. Les erreurs de publication remontent comme avant, en `InvalidPluginExecutionException`.

- [ ] **Step 1 : Tests qui échouent**

```csharp
// CustomerVoice.Tests
[Fact] public void Reponse_de_demo_scores_sans_regles() { var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"), ignorerRegles: true); Assert.Equal(-100, r.Store.SavedScores.NpsContribution); Assert.Empty(r.Exec.Calls); Assert.Empty(r.Store.Lignes); }
// Enquetes.Installer.Core.Tests
[Fact] public void Fields_cs_et_manifeste_concordent() { var noms = Regex.Matches(File.ReadAllText(Racine("src/CustomerVoice.Plugins/Crm/Fields.cs")), "\"(inet_[a-z_]+|new_[a-z_]+)\"").Cast<Match>().Select(x => x.Groups[1].Value).Distinct(); var m = SchemaManifest.Build(); var connus = m.Entities.SelectMany(e => new[]{ e.LogicalName, e.LogicalName + "id" }.Concat(e.Attributes.Select(a => a.LogicalName)).Concat(e.Keys.Select(k => k.LogicalName))); Assert.Empty(noms.Except(connus)); }
[Fact] public void Schema_md_genere_depuis_le_manifeste() => Assert.Contains(SchemaMarkdown.Render(SchemaManifest.Build()), File.ReadAllText(Racine("docs/schema.md")));
```
`Run(..., ignorerRegles)` étend l'aide existante. `Racine(chemin)` remonte depuis le répertoire du test jusqu'au dossier qui contient `Enquetes.sln`.

- [ ] **Step 2 : Échec** : `scripts/test.sh "Reponse_de_demo|NamesConsistencyTests"` → échec.
- [ ] **Step 3 : Implémenter** (domaine, `Fields.cs`, plugins, `SchemaMarkdown`, régénération de `docs/schema.md` via un petit test « générateur » ignoré par défaut ou un script `scripts/schema-doc.sh`).
- [ ] **Step 4 : Vérifier** : `scripts/test.sh && scripts/build-plugins-stub.sh` → toute la suite passe, `Build succeeded`. `grep -rn '"new_' src/` → aucun résultat.
- [ ] **Step 5 : Commit** : `git commit -am "refactor: préfixe inet_, publication par colonne, réponses de démo sans règles"`

---

### Task 5 : Connexion, profils et garde-fou de production

**Files :** Create `Connection/ConnectionProfile.cs`, `ConnectionStringFactory.cs`, `ProfileStore.cs`, `ProductionGuard.cs` ; Test `ConnectionTests.cs`

**Interfaces :**
- Produces :
  - `enum AuthMode { AdCurrentUser, AdCredentials, Ifd, OAuth, ClientSecret, Certificate, ConnectionString }`
  - `sealed class ConnectionProfile { string Name; AuthMode Mode; string Url; string Domain; string UserName; string Password; string ClientId; string ClientSecret; string Thumbprint; string RawConnectionString; bool MarkedProduction }` (propriétés modifiables)
  - `static string ConnectionStringFactory.Build(ConnectionProfile p)` ; `static string ConnectionStringFactory.Masked(ConnectionProfile p)`
  - `interface ISecretProtector { string Protect(string clair); string Unprotect(string protege); }`
  - `sealed class ProfileStore { ProfileStore(string dossier, ISecretProtector p); void Save(ConnectionProfile p); IReadOnlyList<ConnectionProfile> LoadAll(); }` : un fichier JSON par profil, secrets protégés.
  - `static bool ProductionGuard.RequiresConfirmation(string orgName, string url, bool marked)` ; `static bool ProductionGuard.IsConfirmed(string saisie, string orgName)`

Chaînes produites, construites avec `System.Data.Common.DbConnectionStringBuilder` (qui gère les guillemets) ; toutes se terminent par `RequireNewInstance=True` :
- **AdCurrentUser** : `AuthType=AD;Url=…`
- **AdCredentials** : `AuthType=AD;Url=…;Domain=…;Username=…;Password=…`
- **Ifd** : `AuthType=IFD;Url=…;Domain=…;Username=…;Password=…`
- **OAuth** : `AuthType=OAuth;Url=…;Username=…;AppId=51f81489-12ee-4a9e-aaae-a2591f45987d;RedirectUri=app://58145B91-0C36-4500-8554-080854F2AC97;LoginPrompt=Auto` (et `Password` s'il est renseigné)
- **ClientSecret** : `AuthType=ClientSecret;Url=…;ClientId=…;ClientSecret=…`
- **Certificate** : `AuthType=Certificate;Url=…;ClientId=…;Thumbprint=…;StoreName=My`
- **ConnectionString** : la chaîne brute, telle quelle.

`Masked` remplace les valeurs de `Password` et `ClientSecret` par `****`. Le garde-fou de production cherche « prod » sans tenir compte de la casse, dans le nom de l'organisation ou dans l'URL. `IsConfirmed` exige que la saisie, une fois débarrassée de ses espaces de début et de fin, soit **identique** au nom de l'organisation, en respectant la casse.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public void Secret_avec_caracteres_speciaux_restitue() { var p = new ConnectionProfile { Mode = AuthMode.AdCredentials, Url = "https://crm.local/ORG", Domain = "CORP", UserName = "admin", Password = "a;b=c' d" }; var b = new DbConnectionStringBuilder { ConnectionString = ConnectionStringFactory.Build(p) }; Assert.Equal("a;b=c' d", b["Password"]); Assert.Equal("AD", b["AuthType"]); }   // Review Focus 1
[Fact] public void Masque_le_secret() { var p = new ConnectionProfile { Mode = AuthMode.ClientSecret, Url = "https://x.crm4.dynamics.com", ClientId = "id", ClientSecret = "S3cr;et" }; var m = ConnectionStringFactory.Masked(p); Assert.DoesNotContain("S3cr", m); Assert.Contains("****", m); }   // Review Focus 1
[Fact] public void OAuth_avec_appid_public() => Assert.Contains("AppId=51f81489-12ee-4a9e-aaae-a2591f45987d", ConnectionStringFactory.Build(new ConnectionProfile { Mode = AuthMode.OAuth, Url = "https://x.crm4.dynamics.com", UserName = "u@x.com" }));
[Fact] public void Profil_enregistre_sans_secret_en_clair() { var dir = TempDir(); var s = new ProfileStore(dir, new FakeProtector()); s.Save(new ConnectionProfile { Name = "Client A", Mode = AuthMode.AdCredentials, Url = "https://crm/ORG", Password = "MotDePasse!" }); Assert.DoesNotContain("MotDePasse!", string.Concat(Directory.GetFiles(dir).Select(File.ReadAllText))); Assert.Equal("MotDePasse!", s.LoadAll().Single().Password); }
[Fact] public void Production_detectee_et_confirmee() { Assert.True(ProductionGuard.RequiresConfirmation("ClientPROD", "https://crm/x", false)); Assert.True(ProductionGuard.RequiresConfirmation("Client", "https://crm-Prod.local/x", false)); Assert.False(ProductionGuard.RequiresConfirmation("ClientDev", "https://crm/x", false)); Assert.True(ProductionGuard.IsConfirmed(" ClientPROD ", "ClientPROD")); Assert.False(ProductionGuard.IsConfirmed("clientprod", "ClientPROD")); }   // Review Focus 4
```
`FakeProtector` inverse la chaîne et la préfixe de `P:`.

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/test.sh ConnectionTests` → 5 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): connexions, profils chiffrés, garde-fou production"`

---

### Task 6 : Jeu de démonstration

**Files :** Create `Demo/DemoMarkers.cs`, `Demo/DemoComments.cs`, `Demo/DemoGenerator.cs` ; Test `DemoTests.cs`

**Interfaces :**
- Consumes : `SurveyDraft`, `QuestionDefinition`, `RuleJson`, `RegleConditions`, `JsonWriter`, `ResponseJson`, `TypeAction` (domaine du plan 1).
- Produces :
  - `static class DemoMarkers { const string SurveyCode = "DEMO"; const string ContactMarker = "[ENQUETES-DEMO]"; static bool IsDemoContact(string description); static IReadOnlyList<string> CleanupOrder; }`
  - `sealed class DemoContact { string FirstName; string LastName; string Email; string Description }`
  - `sealed class DemoRule { string Name; RegleConditions Conditions; TypeAction Action; string TitreModele }`
  - `sealed class DemoResponse { int ContactIndex; DateTime CreatedOnUtc; Canal Canal; int Note; int Nps; IReadOnlyList<string> Motifs; string Commentaire; bool IgnorerRegles; string ToDonneesJson(); }`
  - `sealed class DemoDataSet { SurveyDraft Survey; IReadOnlyList<DemoRule> Rules; IReadOnlyList<DemoContact> Contacts; IReadOnlyList<DemoResponse> Responses }`
  - `static DemoDataSet DemoGenerator.Generate(DateTime todayUtc, int seed = 2026)`

Valeurs fixes :
- **Enquête** « Satisfaction après intervention (démo) », en fr, ar et en.
  - Clés : `sat` (étoiles, CSAT, page 1), `nps` (NPS, page 1), `motifs` (choix multiple, page 2, visible si `q:sat` ≤ 2, options `delai`, `accueil`, `prix`, `qualite`), `commentaire` (texte long, page 2).
- **3 règles** :
  - `q:sat` ≤ 2 → Incident, titre « Client insatisfait — {contact} » ;
  - `score:nps` ≤ 6 → Tâche, titre « Rappeler {contact} » ;
  - `q:motifs` contient `delai` → Notification, titre « Délai signalé — {contact} ».
- **Contacts** : 40, aux prénoms et noms tunisiens tous distincts. E-mail `prenom.nom@exemple.invalid`, translittéré sans accents ni espaces. Description = `[ENQUETES-DEMO] Contact de démonstration`.
- **Réponses** : 300, 25 par mois sur les 12 mois qui finissent aujourd'hui, à des dates ≤ aujourd'hui.
  - Canal : e-mail si l'index n'est pas congru à 2 modulo 3, donc 200 e-mails.
  - NPS du mois *i* (de 0 à 11) ciblé à 18 + 14·i/11, à ±4 près.
  - Note : 1–2 pour un détracteur, 3–4 pour un passif, 4–5 pour un promoteur.
  - Motifs : présents seulement si la note est ≤ 2 (au moins un, `delai` dans au moins la moitié des cas).
  - Commentaire : pris dans `DemoComments` selon le sentiment ; au moins 25 % des commentaires sont en arabe.
- `IgnorerRegles` = faux pour les **30 plus récentes** uniquement.
- `CleanupOrder` = `inet_regleexecution`, `inet_reponsequestion`, `inet_reponse`, `inet_invitation`, `inet_regle`, `inet_optionreponse`, `inet_question`, `inet_enquete` (après avoir vidé `inet_versionpubliee`), `inet_enqueteversion`, `incident`, `task`, `contact`.

- [ ] **Step 1 : Tests qui échouent**

```csharp
static readonly DateTime Today = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
[Fact] public void Deterministe() => Assert.Equal(DemoGenerator.Generate(Today).Responses.Select(r => r.ToDonneesJson()), DemoGenerator.Generate(Today).Responses.Select(r => r.ToDonneesJson()));
[Fact] public void Contacts_marques_sans_email_reel() { var c = DemoGenerator.Generate(Today).Contacts; Assert.Equal(40, c.Count); Assert.Equal(40, c.Select(x => x.FirstName + " " + x.LastName).Distinct().Count()); Assert.True(c.All(x => x.Email.EndsWith("@exemple.invalid") && Regex.IsMatch(x.Email, "^[a-z.]+@exemple\\.invalid$") && DemoMarkers.IsDemoContact(x.Description))); }
[Fact] public void Trois_cents_reponses_sur_douze_mois() { var r = DemoGenerator.Generate(Today).Responses; Assert.Equal(300, r.Count); Assert.True(r.All(x => x.CreatedOnUtc <= Today && x.CreatedOnUtc > Today.AddDays(-366))); Assert.Equal(200, r.Count(x => x.Canal == Canal.Email)); }
[Fact] public void Seules_les_30_plus_recentes_declenchent_les_regles() { var r = DemoGenerator.Generate(Today).Responses; var recentes = r.OrderByDescending(x => x.CreatedOnUtc).Take(30); Assert.True(recentes.All(x => !x.IgnorerRegles)); Assert.Equal(270, r.Count(x => x.IgnorerRegles)); }
[Fact] public void Nps_progresse_de_18_a_32() { var parMois = NpsParMois(DemoGenerator.Generate(Today)); Assert.InRange(parMois.First(), 14, 22); Assert.InRange(parMois.Last(), 28, 36); }
[Fact] public void Motifs_seulement_si_note_basse_et_arabe_present() { var r = DemoGenerator.Generate(Today).Responses; Assert.True(r.All(x => (x.Note <= 2) == (x.Motifs.Count > 0))); Assert.True(r.Count(x => x.Commentaire != null && Regex.IsMatch(x.Commentaire, "\\p{IsArabic}")) >= 0.25 * r.Count(x => x.Commentaire != null)); }
[Fact] public void Donnees_json_lisibles_par_le_plugin() { var x = DemoGenerator.Generate(Today).Responses.First(r => r.Note <= 2); var d = ResponseJson.Parse(x.ToDonneesJson()); Assert.Equal(x.Note, (int)d["sat"].Nombre); Assert.Equal(x.Motifs.ToArray(), d["motifs"].Choix.ToArray()); }
[Fact] public void Marqueur_exact_seulement() { Assert.True(DemoMarkers.IsDemoContact("[ENQUETES-DEMO] Contact de démonstration")); Assert.False(DemoMarkers.IsDemoContact("Vu en démo le 3/12")); Assert.False(DemoMarkers.IsDemoContact("ENQUETES-DEMO")); Assert.False(DemoMarkers.IsDemoContact(null)); }   // Review Focus 5
```
`NpsParMois` regroupe les réponses par mois et calcule le NPS de chaque mois : % de promoteurs moins % de détracteurs.

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter** (`System.Random(seed)` ; composer les jeux de prénoms, noms et commentaires dans `DemoComments.cs`)
- [ ] **Step 4 : Vérifier** : `scripts/test.sh DemoTests` → 8 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): jeu de démonstration déterministe et marqué"`

---

### Task 7 : Plan complet et exécution ordonnée

**Files :** Create `Install/IInstallerBackend.cs`, `Install/InstallPlanner.cs`, `Install/InstallRunner.cs` ; Test `InstallTests.cs` (avec `FakeBackend` en mémoire qui *applique* les éléments exécutés à son instantané)

**Interfaces :**
- Consumes : Tasks 1 à 3 et 6.
- Produces :
  - `sealed class ConnectionInfo { string OrganizationName; string Url; string Version; bool IsOnline; string UserName; Guid UserId; bool HasRequiredRole; string InstalledVersion }`
  - `sealed class InstallOptions { string PortalUrl; Guid? SenderQueueId; string DefaultLanguages; bool LoadDemo }`
  - `sealed class LogLine { DateTime At; string Level; string Text }`
  - `interface IInstallerBackend { Task<ConnectionInfo> ConnectAsync(ConnectionProfile p, CancellationToken ct); Task<bool> SolutionExistsAsync(CancellationToken ct); Task<SchemaSnapshot> ReadSchemaAsync(SchemaManifest m, CancellationToken ct); Task<AssemblyState> ReadAssemblyAsync(CancellationToken ct); Task<IReadOnlyList<ExistingStep>> ReadStepsAsync(CancellationToken ct); Task<IReadOnlyList<string>> ReadRoleNamesAsync(CancellationToken ct); Task<IReadOnlyList<KeyValuePair<Guid,string>>> ListQueuesAsync(CancellationToken ct); Task ExecuteAsync(PlanItem item, InstallOptions o, IProgress<LogLine> log, CancellationToken ct); Task RemoveDemoAsync(IProgress<LogLine> log, CancellationToken ct); }`
  - `static Task<IReadOnlyList<PlanItem>> InstallPlanner.BuildAsync(IInstallerBackend b, InstallOptions o, string assemblyVersion, string assemblySha256, CancellationToken ct)`
  - `sealed class RunResult { bool Succeeded; int Executed; PlanItem FailedItem; string Error }`
  - `static Task<RunResult> InstallRunner.RunAsync(IReadOnlyList<PlanItem> plan, IInstallerBackend b, InstallOptions o, IProgress<LogLine> log, CancellationToken ct)`

Ordre du plan :
1. Solution (éditeur compris) ;
2. schéma (Task 2) ;
3. `Publish`, présent dès que le schéma a au moins un élément `Create` ou `Update` ;
4. assembly, puis étapes (Task 3) ;
5. rôles, chacun en `Create` ou en `Update` : les privilèges sont réappliqués à chaque fois, ce qui est idempotent côté CRM ;
6. `Configuration`, toujours en `Update`, avec les valeurs des options ;
7. `Verification`, toujours ;
8. `Demo`, si `LoadDemo`.

Le runner saute `UpToDate` et `Conflict` (il les journalise), exécute le reste dans l'ordre et **s'arrête à la première exception**, qu'il journalise. Il ne journalise jamais `ConnectionProfile` en clair.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public async Task Crm_vierge_plan_complet_dans_l_ordre() { var p = await InstallPlanner.BuildAsync(new FakeBackend(), Opt(), "2.0.0.0", "h", default); Assert.Equal(PlanCategory.Solution, p.First().Category); Assert.True(Index(p, PlanCategory.Publish) > Index(p, PlanCategory.Key)); Assert.True(Index(p, PlanCategory.Assembly) < Index(p, PlanCategory.Step)); Assert.Equal(PlanCategory.Verification, p.Last().Category); }
[Fact] public async Task Installation_puis_relance_zero_ecriture() { var b = new FakeBackend(); await InstallRunner.RunAsync(await InstallPlanner.BuildAsync(b, Opt(), "2.0.0.0", "h", default), b, Opt(), Log, default); b.Executed.Clear(); var r = await InstallRunner.RunAsync(await InstallPlanner.BuildAsync(b, Opt(), "2.0.0.0", "h", default), b, Opt(), Log, default); Assert.True(r.Succeeded); Assert.True(b.Executed.All(i => i.Category == PlanCategory.Configuration || i.Category == PlanCategory.Verification || i.Category == PlanCategory.Role)); Assert.DoesNotContain(b.Executed, i => i.Category == PlanCategory.Publish); }   // Review Focus 3
[Fact] public async Task Arret_a_la_premiere_erreur_puis_reprise() { var b = new FakeBackend { FailOn = "inet_reponse.inet_donnees" }; var r = await InstallRunner.RunAsync(await InstallPlanner.BuildAsync(b, Opt(), "2.0.0.0", "h", default), b, Opt(), Log, default); Assert.False(r.Succeeded); Assert.Equal("inet_reponse.inet_donnees", r.FailedItem.Target); b.FailOn = null; var r2 = await InstallRunner.RunAsync(await InstallPlanner.BuildAsync(b, Opt(), "2.0.0.0", "h", default), b, Opt(), Log, default); Assert.True(r2.Succeeded); Assert.DoesNotContain(b.Executed.Skip(r.Executed), i => i.Category == PlanCategory.Table && i.Action == PlanAction.Create); }   // Review Focus 2
[Fact] public async Task Conflit_journalise_jamais_execute() { var b = new FakeBackend(); b.Snapshot = ConflitSur(b.Snapshot, "inet_reponse", "inet_npsbrut"); var lines = new List<LogLine>(); await InstallRunner.RunAsync(await InstallPlanner.BuildAsync(b, Opt(), "2.0.0.0", "h", default), b, Opt(), new Progress<LogLine>(lines.Add), default); Assert.DoesNotContain(b.Executed, i => i.Target == "inet_reponse.inet_npsbrut"); }
[Fact] public async Task Demo_en_dernier_si_demandee() { var p = await InstallPlanner.BuildAsync(new FakeBackend(), Opt(demo: true), "2.0.0.0", "h", default); Assert.Equal(PlanCategory.Demo, p.Last().Category); }
```

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/test.sh InstallTests` → 5 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): planification et exécution rejouable"`

---

### Task 8 : Assistant (ViewModels)

**Files :** Create `Wizard/ObservableObject.cs`, `Wizard/RelayCommand.cs` (`AsyncRelayCommand` compris), `Wizard/WizardViewModel.cs`, `Wizard/ConnectionStepViewModel.cs`, `Wizard/ChecksStepViewModel.cs`, `Wizard/OptionsStepViewModel.cs`, `Wizard/PlanStepViewModel.cs`, `Wizard/InstallStepViewModel.cs`, `Wizard/DemoViewModel.cs` ; Test `WizardTests.cs`

**Interfaces :**
- Consumes : Tasks 5 à 7.
- Produces :
  - `WizardViewModel(IInstallerBackend b, ProfileStore profiles, Func<string> assemblyVersion, Func<string> assemblySha256)`, avec `int StepIndex` (0–5), `ICommand Next`, `ICommand Back`, et `ObservableCollection<LogLine> Log`.
  - Une propriété par étape : `ConnectionStepViewModel Connection`, `ChecksStepViewModel Checks`, `OptionsStepViewModel Options`, `PlanStepViewModel Plan`, `InstallStepViewModel Install`.
  - `ConnectionStepViewModel` : `ConnectionProfile Profile`, `ICommand Test`, `bool Connected`, `string Message`, `bool Remember`.
  - `ChecksStepViewModel` : `ConnectionInfo Info`, `bool ProductionConfirmationRequired`, `string ConfirmationText`, `bool CanContinue`.
  - `PlanStepViewModel` : `IReadOnlyList<PlanItem> Items`, avec les compteurs `int ToCreate`, `ToUpdate`, `UpToDate`, `Conflicts`, et `string ExportText()` (une ligne par élément : catégorie, cible, action, détail).
  - `InstallStepViewModel` : `RunResult Result`, `string ExportLog()` (le journal horodaté, sans secret).
  - `DemoViewModel` : `ICommand Load`, `ICommand Remove` (la suppression demande une confirmation par `Func<string,bool> confirm`).

Règles :
- `Next` est désactivé :
  - à l'étape 0 tant que `Connected` est faux ;
  - à l'étape 1 si l'utilisateur n'a pas le rôle requis (`!HasRequiredRole`), ou si la confirmation de production est exigée et n'est pas valide ;
  - à l'étape 4 pendant l'installation.
- Le passage à l'étape 3 construit le plan.
- Le passage à l'étape 4 lance `InstallRunner`.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public void Suivant_bloque_tant_que_non_connecte() { var w = New(); Assert.False(w.Next.CanExecute(null)); w.Connection.Test.Execute(null); Assert.True(w.Next.CanExecute(null)); }
[Fact] public void Production_exige_la_saisie_exacte() { var w = AtChecks(org: "ClientPROD"); Assert.True(w.Checks.ProductionConfirmationRequired); Assert.False(w.Next.CanExecute(null)); w.Checks.ConfirmationText = "clientprod"; Assert.False(w.Next.CanExecute(null)); w.Checks.ConfirmationText = "ClientPROD"; Assert.True(w.Next.CanExecute(null)); }   // Review Focus 4
[Fact] public void Droits_insuffisants_bloquent() => Assert.False(AtChecks(org: "Dev", hasRole: false).Next.CanExecute(null));
[Fact] public void Plan_compte_les_actions_et_s_exporte() { var w = AtPlan(); Assert.Equal(w.Plan.Items.Count(i => i.Action == PlanAction.Create), w.Plan.ToCreate); Assert.Equal(w.Plan.Items.Count, w.Plan.ExportText().Split('\n').Length); }
[Fact] public void Journal_sans_secret() { var w = New(password: "S3cr;et"); w.Connection.Test.Execute(null); Assert.DoesNotContain(w.Log, l => l.Text.Contains("S3cr")); }   // Review Focus 1
```
Les commandes asynchrones sont exécutées de façon synchrone dans les tests, grâce au `FakeBackend` de la Task 7 qui renvoie des tâches déjà terminées.

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/test.sh WizardTests` → 5 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): ViewModels de l'assistant"`

---

### Task 9 : Backend CRM : connexion, schéma, publication

**Files :**
- Create : `src/Enquetes.Installer.Crm/Enquetes.Installer.Crm.csproj` (net48 + `Microsoft.CrmSdk.XrmTooling.CoreAssembly` ; avec `-p:XrmStub=true` : net8.0 + `tools/XrmStub`), `CrmBackend.cs`, `SchemaReader.cs`, `SchemaWriter.cs`
- Modify : `tools/XrmStub/Stub.cs` (ajout des seules signatures utilisées : `Microsoft.Xrm.Sdk.Metadata` (EntityMetadata, AttributeMetadata et sous-types, OptionSetMetadata, OptionMetadata, Label, LocalizedLabel, EntityKeyMetadata, OneToManyRelationshipMetadata, CascadeConfiguration, CascadeType, AttributeRequiredLevelManagedProperty, StringFormat), `Microsoft.Xrm.Sdk.Messages` (RetrieveEntityRequest/Response, CreateEntityRequest, CreateAttributeRequest, UpdateAttributeRequest, UpdateEntityRequest, InsertOptionValueRequest, CreateOneToManyRequest, CreateEntityKeyRequest, RetrieveVersionRequest/Response, WhoAmIRequest/Response), `Microsoft.Crm.Sdk.Messages` (PublishAllXmlRequest, AddPrivilegesRoleRequest, RolePrivilege, PrivilegeDepth, RetrieveUserPrivilegesRequest)) et `CrmServiceClient` (namespace `Microsoft.Xrm.Tooling.Connector` : constructeur `(string)`, `IsReady`, `LastCrmError`, `ConnectedOrgFriendlyName`, `ConnectedOrgVersion`, `CrmConnectOrgUriActual`, `MaxConnectionTimeout` statique, et l'implémentation d'`IOrganizationService`)
- Modify : `scripts/build-plugins-stub.sh` (compile aussi `Enquetes.Installer.Crm`)

**Interfaces :**
- Consumes : `IInstallerBackend` et toutes les définitions des Tasks 1 à 7.
- Produces : `sealed class CrmBackend : IInstallerBackend` avec `CrmBackend(Func<string, IOrganizationService> connect, Func<byte[]> pluginAssembly)` (assembly utilisé à la Task 10) ; dans les tests, `Backend(s)` = `new CrmBackend(_ => s, () => new byte[] { 1, 2, 3 })`. En production, `connect` crée un `CrmServiceClient` (avec `MaxConnectionTimeout = 10 min`) et lève l'erreur `LastCrmError` si le client n'est pas prêt.

Comportements :
- **`ConnectAsync`** : `WhoAmI`, `RetrieveVersion`, nom de l'organisation. `IsOnline` vaut vrai si l'URL se termine par `.dynamics.com`. `HasRequiredRole` vaut vrai si l'utilisateur a le rôle « System Administrator » ou « System Customizer », par une requête sur `systemuserroles`. `InstalledVersion` vient de la version de la solution `EnquetesCRM`, ou vaut null.
- **`SolutionExistsAsync`** ; **exécution de l'élément Solution** : crée l'éditeur et la solution s'ils manquent.
- **`ReadSchemaAsync`** : `RetrieveEntityRequest` (`EntityFilters.Attributes`) sur chaque table du manifeste ; une table absente (`FaultException`) est simplement omise de l'instantané. Les clés viennent de `EntityMetadata.Keys`.
- **Exécution de Table, Column, Key et Publish**, avec `SolutionUniqueName = EnquetesCRM` dans chaque requête de création :
  - **Table** : `CreateEntityRequest` avec la colonne principale `inet_name` et `OwnershipType = UserOwned`, plus `HasActivities` pour l'invitation.
  - **Colonne** : `CreateAttributeRequest`, ou `UpdateAttributeRequest` pour une longueur ou un libellé.
  - **Option** : `InsertOptionValueRequest` pour chaque option manquante.
  - **Recherche** : `CreateOneToManyRequest`, relation nommée `inet_{cible}_{table}_{colonne sans préfixe}`, avec `CascadeConfiguration` `Delete = RemoveLink` et tout le reste à `NoCascade`.
  - **Clé** : `CreateEntityKeyRequest`.
  - **Publication** : `PublishAllXmlRequest`.
- Libellés en français, code de langue 1036. Si la langue de base de l'organisation n'est pas le français, on utilise sa langue de base, lue dans `organization.languagecode`.

- [ ] **Step 1 : Écrire les tests qui échouent** (dans `tests/Enquetes.Installer.Core.Tests`, compilés seulement en mode stub, contre une `IOrganizationService` simulée qui enregistre les requêtes)

```csharp
[Fact] public async Task Creation_table_porte_la_solution_et_la_colonne_principale() { var s = new RecordingService(); await Backend(s).ExecuteAsync(TableItem("inet_reponse"), Opt(), Log, default); var r = s.Requests.OfType<CreateEntityRequest>().Single(); Assert.Equal("EnquetesCRM", r.SolutionUniqueName); Assert.Equal("inet_name", r.PrimaryAttribute.LogicalName); }
[Fact] public async Task Recherche_en_removelink() { var s = new RecordingService(); await Backend(s).ExecuteAsync(ColumnItem("inet_invitation","inet_contact"), Opt(), Log, default); Assert.Equal(CascadeType.RemoveLink, s.Requests.OfType<CreateOneToManyRequest>().Single().OneToManyRelationship.CascadeConfiguration.Delete); }
[Fact] public async Task Options_manquantes_inserees_avec_leur_valeur() { var s = new RecordingService(); await Backend(s).ExecuteAsync(UpdateOptionsItem("inet_regleexecution","inet_resultat", manquantes: new[]{3}), Opt(), Log, default); Assert.Equal(3, s.Requests.OfType<InsertOptionValueRequest>().Single().Value); }
```

- [ ] **Step 2 : Échec** : `scripts/build-plugins-stub.sh && scripts/test.sh CrmBackendSchemaTests` → échec de compilation.
- [ ] **Step 3 : Étendre l'imitation du SDK, puis implémenter**
- [ ] **Step 4 : Vérifier** : la même commande donne `Build succeeded` et 3 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): backend CRM — connexion, schéma, publication"`

---

### Task 10 : Backend CRM : plugins, rôles, configuration, contrôle final

**Files :** Create `PluginRegistrar.cs`, `RoleWriter.cs`, `Verifier.cs` ; Modify `CrmBackend.cs` ; Test `CrmBackendPluginTests.cs` (mode stub)

**Interfaces :**
- Produces : `CrmBackend` complète `ReadAssemblyAsync`, `ReadStepsAsync`, `ReadRoleNamesAsync`, `ListQueuesAsync` et l'exécution des catégories `Assembly`, `Step`, `Role`, `Configuration` et `Verification`. L'assembly à enregistrer vient du paramètre `pluginAssembly` du constructeur (Task 9).

Comportements :
- **Assembly** : `pluginassembly` créé ou mis à jour par son `name`, avec `content` en base64, `isolationmode = 2` (Sandbox), `sourcetype = 0` (Database) et `version` lue dans l'assembly. Un `plugintype` est créé pour chaque `PluginType` des étapes qui n'existe pas encore.
- **Étape** : `sdkmessageprocessingstep` rapprochée par `name`. On résout `sdkmessageid` par le nom du message et `sdkmessagefilterid` par le message et `primaryobjecttypecode`. Champs écrits : `stage`, `mode`, `rank = 1`, `filteringattributes`, `supporteddeployment = 0` (serveur), `asyncautodelete = true` en mode asynchrone. Chaque étape (type de composant 92), l'assembly (91) et chaque rôle (20) sont ajoutés à la solution par `AddSolutionComponentRequest`.
- **Rôle** : `role` rapproché par `name` dans l'unité commerciale racine, puis `AddPrivilegesRoleRequest`. L'`privilegeid` est résolu par le nom ; un privilège introuvable fait échouer l'élément avec son nom.
- **Configuration** : l'unique `inet_configuration`, créée ou mise à jour avec `inet_urlportail`, `inet_fileexpeditrice` et `inet_languepardefaut`.
- **Contrôle final** : relit le schéma et les étapes ; chaque écart devient une `LogLine` de niveau `KO`, et l'élément échoue s'il y a au moins un KO.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public async Task Assembly_en_sandbox_base_de_donnees() { var s = new RecordingService(); await Backend(s).ExecuteAsync(AssemblyItem(PlanAction.Create), Opt(), Log, default); var e = s.Created.Single(x => x.LogicalName == "pluginassembly"); Assert.Equal(2, ((OptionSetValue)e["isolationmode"]).Value); Assert.Equal(0, ((OptionSetValue)e["sourcetype"]).Value); }
[Fact] public async Task Etape_asynchrone_filtree() { var s = new RecordingService(); await Backend(s).ExecuteAsync(StepItem("Enquêtes · réponse terminée (mise à jour)"), Opt(), Log, default); var e = s.Created.Single(x => x.LogicalName == "sdkmessageprocessingstep"); Assert.Equal(1, ((OptionSetValue)e["mode"]).Value); Assert.Equal("inet_statut", e["filteringattributes"]); }
[Fact] public async Task Configuration_unique_mise_a_jour() { var s = new RecordingService(existingConfiguration: true); await Backend(s).ExecuteAsync(ConfigItem(), Opt(portal: "https://avis.client.tn"), Log, default); Assert.Empty(s.Created.Where(x => x.LogicalName == "inet_configuration")); Assert.Equal("https://avis.client.tn", s.Updated.Single(x => x.LogicalName == "inet_configuration")["inet_urlportail"]); }
```

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/build-plugins-stub.sh && scripts/test.sh CrmBackendPluginTests` → `Build succeeded`, 3 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): backend CRM — plugins, rôles, configuration, contrôle"`

---

### Task 11 : Backend CRM : chargement et suppression de la démo

**Files :** Create `DemoWriter.cs` ; Modify `CrmBackend.cs` (implémente `RemoveDemoAsync`, déclarée à la Task 7) ; Test `CrmBackendDemoTests.cs` (mode stub)

**Interfaces :**
- Consumes : `DemoGenerator`, `DemoMarkers` (Task 6) ; l'exécution de la catégorie `Demo` (Task 7).

Comportements :

**Chargement** :
1. Contacts, créés avec la description marquée.
2. Enquête (`inet_code = DEMO`), puis ses questions et options.
3. Publication, en écrivant `inet_demandepublication = true`.
4. Règles : l'action Incident prend la file « Qualité » si elle existe ; le destinataire de la notification est l'utilisateur qui installe.
5. Pour chaque réponse : une invitation au canal de la réponse, puis la réponse elle-même, avec `inet_statut = Terminée`, `inet_donnees`, `inet_ignorerregles` et `overriddencreatedon = CreatedOnUtc`.

**Suppression** : on suit `DemoMarkers.CleanupOrder`, en partant de deux sources seulement :
- l'enquête dont `inet_code = DEMO`, et tout ce qui s'y rattache ;
- les contacts dont la description **commence par** le marqueur, avec leurs incidents (`customerid`) et leurs tâches (`regardingobjectid`).

Chaque contact candidat est revérifié avec `DemoMarkers.IsDemoContact` avant d'être supprimé.

- [ ] **Step 1 : Tests qui échouent**

```csharp
[Fact] public async Task Chargement_complet_et_dates_fixees() { var s = new RecordingService(); await Backend(s).ExecuteAsync(DemoItem(), Opt(demo: true), Log, default); Assert.Equal(40, s.Created.Count(x => x.LogicalName == "contact")); var reps = s.Created.Where(x => x.LogicalName == "inet_reponse").ToList(); Assert.Equal(300, reps.Count); Assert.True(reps.All(x => x.Contains("overriddencreatedon"))); Assert.Equal(30, reps.Count(x => !(bool)x["inet_ignorerregles"])); }
[Fact] public async Task Suppression_ne_touche_que_les_marques() { var s = RecordingService.WithContacts(("Amira", "[ENQUETES-DEMO] Contact de démonstration"), ("Vrai client", "Vu en démo le 3/12"), ("Autre", null)); await Backend(s).RemoveDemoAsync(Log, default); Assert.Equal(new[]{"Amira"}, s.Deleted.Where(d => d.LogicalName == "contact").Select(d => s.NameOf(d.Id)).ToArray()); }   // Review Focus 5
```

- [ ] **Step 2 : Échec**, **Step 3 : Implémenter**, **Step 4 : Vérifier** : `scripts/build-plugins-stub.sh && scripts/test.sh CrmBackendDemoTests` → `Build succeeded`, 2 tests réussis.
- [ ] **Step 5 : Commit** : `git commit -am "feat(installer): chargement et suppression de la démo"`

---

### Task 12 : Application WPF et livraison

**Files :**
- Create : `src/Enquetes.Installer/Enquetes.Installer.csproj` (WPF net48, `UseWPF`, référence Core et Crm ; `EmbeddedResource` = sortie Release de `CustomerVoice.Plugins`, nommée `CustomerVoice.Plugins.dll`, avec dépendance de build sur ce projet), `App.xaml(.cs)`, `MainWindow.xaml`, `Views/ConnectionView.xaml`, `ChecksView.xaml`, `OptionsView.xaml`, `PlanView.xaml`, `InstallView.xaml`, `ResultView.xaml`, `DemoView.xaml`, `DpapiProtector.cs` (`ProtectedData`, portée `CurrentUser`)
- Create : `docs/installateur.md` (prérequis, compilation, utilisation pas à pas, dépannage des erreurs de connexion les plus courantes)
- Modify : `README.md`, `docs/recette.md` (la recette commence par « Installer avec l'installateur »)

Composition :
- `App` crée `CrmBackend` avec `CrmServiceClient` et l'assembly embarqué ;
- `ProfileStore` dans `%LOCALAPPDATA%\EnquetesCRM\Installateur\profils` avec `DpapiProtector` ;
- `MainWindow.DataContext = WizardViewModel`.

Les vues ne contiennent **aucune logique**, seulement des liaisons. Le mot de passe passe par un `PasswordBox` relié par un comportement attaché, et jamais par une liaison en clair vers un fichier. Le bandeau d'étapes reprend le croquis de la conception (§5.1).

- [ ] **Step 1 : Vérifier hors ligne que rien n'a régressé** : `scripts/test.sh && scripts/build-plugins-stub.sh` → toute la suite passe, `Build succeeded`.
- [ ] **Step 2 : Sous Windows, avec accès à NuGet** (à faire par le demandeur) : `dotnet build src/Enquetes.Installer -c Release`, puis lancer `Enquetes.Installer.exe` sur un CRM de dev vierge et dérouler `docs/installateur.md`. Attendu :
  - l'installation passe et le contrôle final est entièrement OK ;
  - une relance affiche « déjà à jour » partout ;
  - la démo se charge, les tableaux de bord se remplissent, puis la suppression ne laisse aucun enregistrement marqué.
- [ ] **Step 3 : Commit** : `git add . && git commit -m "feat(installer): application WPF et documentation"`
