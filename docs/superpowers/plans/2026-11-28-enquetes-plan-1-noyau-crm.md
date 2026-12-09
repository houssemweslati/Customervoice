# Enquêtes CRM — Plan 1 : Noyau CRM — Plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** Livrer la solution CRM (tables + plugins) qui publie une enquête en version figée, crée des invitations avec lien sécurisé et e-mail, calcule les scores d'une réponse terminée et exécute les règles automatiques (incident, tâche, notification).

**Architecture :** Toute la logique métier vit dans une bibliothèque `CustomerVoice.Domain` (netstandard2.0, sans dépendance CRM), testée en .NET 8. Les plugins (`CustomerVoice.Plugins`, net462) compilent les sources du domaine en lien (un seul assembly, pas de fusion d'assemblies, compatible on-prem et cloud) et ne font qu'adapter le SDK CRM aux interfaces (ports) du domaine.

**Tech Stack :** C# ; netstandard2.0 (domaine) ; .NET Framework 4.6.2 + `Microsoft.CrmSdk.CoreAssemblies` 9.x (plugins) ; xUnit + .NET 8 (tests) ; `pac` CLI (hors ligne) pour dépacker la solution exportée.

**Spec :** `enquetes-crm-onprem/conception-v1.md` (projet INNOVATION).

**Découpage global :** Plan 1 Noyau CRM (ce document) → Plan 2 Portail public → Plan 3 Questionnaire agent → Plan 4 Éditeur visuel (enquêtes + règles) → Plan 5 Tableaux de bord, rapports et packaging. Les plans 2 à 5 consomment les tables et le format JSON définis ici.

## Global Constraints

- Une seule solution CRM pour on-prem v9 et online : aucune branche de code par cible.
- Plugins en **mode bac à sable (sandbox)** ; aucun accès disque, aucun appel réseau, aucune dépendance hors `Microsoft.Xrm.Sdk` et la BCL .NET 4.6.2.
- Aucun package NuGet dans `CustomerVoice.Domain` (il est compilé dans l'assembly du plugin). JSON écrit avec `JsonWriter` maison, lu avec `DataContractJsonSerializer`.
- La solution est **toujours développée et exportée depuis l'organisation de dev on-prem v9** (version la plus basse) : une solution exportée du cloud ne s'importe pas en on-prem.
- Préfixe éditeur provisoire `new_` (remplacé par le préfixe définitif avant le plan 5).
- Langues : `fr` (par défaut), `ar`, `en`. Le français est la langue `default` de SurveyJS.
- Indicateurs : NPS sur question NPS 0–10 ; CSAT sur question étoiles 1–5 ; CES sur question étoiles 1–5.
- Jeton : 32 octets aléatoires, base64url sans remplissage (43 caractères) ; seul le SHA-256 hexadécimal minuscule (64 caractères) est stocké.
- Une version publiée n'est jamais modifiée.

## Review Focus

1. **Question facultative laissée vide** (dont la question NPS) : scores `null`, conditions portant dessus évaluées à `false`, aucune exception.
2. **Relance du plugin asynchrone** par la plateforme après une erreur transitoire : aucune action exécutée deux fois pour le même couple (règle, réponse).
3. **Libellés avec guillemets, retours à la ligne, barres obliques inverses ou texte arabe** : le JSON compilé reste valide et restitue le texte à l'identique.
4. **Publication incomplète** (libellé arabe manquant alors que l'enquête est en `ar`, question à choix sans option, clé en double) : publication refusée avec un message qui nomme la question.
5. **Valeur de règle non numérique** comparée avec `<`, `≤`, `>`, `≥` : condition `false`, pas d'exception, les autres règles continuent.

---

## Structure des fichiers

```
enquetes-crm/
  Enquetes.sln
  src/CustomerVoice.Domain/                 netstandard2.0
    Model/        Libelle.cs, QuestionDefinition.cs, SurveyDraft.cs, ResponseData.cs, Enums.cs
    Json/         JsonWriter.cs, SnapshotJson.cs
    Scoring/      Scores.cs, ScoreCalculator.cs
    Rules/        RuleModel.cs, RuleJson.cs, RuleEvaluator.cs
    Publishing/   SurveyJsCompiler.cs, PublicationValidator.cs, PublishHandler.cs
    Invitations/  TokenService.cs, SolicitationPolicy.cs, InvitationHandler.cs, EmailLink.cs
    Responses/    ResponseCompletedHandler.cs, ResponseSummary.cs
    Ports/        ISurveyStore.cs, IInvitationStore.cs, IResponseStore.cs, IActionExecutor.cs
  src/CustomerVoice.Plugins/                net462, lie src/CustomerVoice.Domain/**/*.cs
    PublishSurveyPlugin.cs, InvitationPlugin.cs, ResponseCompletedPlugin.cs
    Crm/  CrmSurveyStore.cs, CrmInvitationStore.cs, CrmResponseStore.cs, CrmActionExecutor.cs, Fields.cs
  tests/CustomerVoice.Tests/         net8.0, xUnit
  crm/solution/                        solution dépackée (pac solution unpack)
  docs/registration.md                 étapes d'enregistrement des plugins
```

---

### Task 1 : Modèle du domaine et calcul des scores

**Files :**
- Create : `Enquetes.sln`, `src/CustomerVoice.Domain/CustomerVoice.Domain.csproj`, `src/CustomerVoice.Domain/Model/*.cs`, `src/CustomerVoice.Domain/Scoring/*.cs`
- Test : `tests/CustomerVoice.Tests/CustomerVoice.Tests.csproj`, `tests/CustomerVoice.Tests/ScoreCalculatorTests.cs`

**Interfaces :**
- Produces :
  - `enum QuestionType { ChoixUnique, ChoixMultiple, Etoiles, Nps, OuiNon, TexteCourt, TexteLong, Date }`
  - `enum Indicateur { Aucun, Nps, Csat, Ces }` ; `enum Canal { Email, Telephone }`
  - `sealed class Libelle { string Fr; string Ar; string En; string Get(string langue) }`
  - `sealed class OptionDefinition { string Valeur; Libelle Libelle; int Ordre }`
  - `sealed class QuestionDefinition { string Cle; int Page; int Ordre; Libelle Libelle; QuestionType Type; bool Obligatoire; Condition ConditionAffichage /*null possible*/; Indicateur Indicateur; IReadOnlyList<OptionDefinition> Options }`
  - `sealed class SurveyDraft { Guid Id; string Nom; IReadOnlyList<string> Langues; Libelle MessageFin; IReadOnlyList<QuestionDefinition> Questions }`
  - `sealed class AnswerValue { decimal? Nombre; string Texte; IReadOnlyList<string> Choix; bool? Booleen }`
  - `sealed class ResponseData { Canal Canal; IReadOnlyDictionary<string, AnswerValue> Reponses /*clé de question → valeur*/ }`
  - `sealed class Scores { int? NpsBrut; int? NpsContribution; decimal? CsatNote; int? CsatContribution; decimal? Ces }`
  - `static Scores ScoreCalculator.Compute(IReadOnlyList<QuestionDefinition> questions, ResponseData data)`

Règles de calcul (mes choix, pensés pour les graphiques CRM, qui savent faire une moyenne mais pas un NPS) :
- `NpsContribution` = +100 si note ≥ 9, 0 si 7–8, −100 si ≤ 6. **Moyenne des contributions = NPS.**
- `CsatContribution` = 100 si note ≥ 4, sinon 0. **Moyenne = % de satisfaits.**
- `Ces` = note brute. Si plusieurs questions portent le même indicateur, on prend la première par (`Page`, `Ordre`).

- [ ] **Step 1 : Créer la solution, les deux projets et écrire les tests qui échouent**

```csharp
[Fact] public void Nps_promoteur_passif_detracteur()
{
    Assert.Equal(100, Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 9).NpsContribution);
    Assert.Equal(0,   Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 8).NpsContribution);
    Assert.Equal(-100,Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 6).NpsContribution);
    Assert.Equal(9,   Calc(Q("nps", QuestionType.Nps, Indicateur.Nps), "nps", 9).NpsBrut);
}
[Fact] public void Csat_satisfait_a_partir_de_4()
{
    var s = Calc(Q("sat", QuestionType.Etoiles, Indicateur.Csat), "sat", 4);
    Assert.Equal(4m, s.CsatNote); Assert.Equal(100, s.CsatContribution);
    Assert.Equal(0, Calc(Q("sat", QuestionType.Etoiles, Indicateur.Csat), "sat", 3).CsatContribution);
}
[Fact] public void Ces_note_brute() =>
    Assert.Equal(2m, Calc(Q("effort", QuestionType.Etoiles, Indicateur.Ces), "effort", 2).Ces);
[Fact] public void Question_vide_donne_scores_null()   // Review Focus 1
{
    var s = ScoreCalculator.Compute(new[] { Q("nps", QuestionType.Nps, Indicateur.Nps) },
        new ResponseData(Canal.Email, new Dictionary<string, AnswerValue>()));
    Assert.Null(s.NpsBrut); Assert.Null(s.NpsContribution);
}
[Fact] public void Premiere_question_par_page_puis_ordre_gagne()
{
    var q1 = Q("a", QuestionType.Nps, Indicateur.Nps, page: 2, ordre: 1);
    var q2 = Q("b", QuestionType.Nps, Indicateur.Nps, page: 1, ordre: 5);
    var s = ScoreCalculator.Compute(new[] { q1, q2 }, Data(("a", 10), ("b", 3)));
    Assert.Equal(3, s.NpsBrut);
}
```
`Q(...)`, `Data(...)` et `Calc(...)` sont des aides de test locales à `ScoreCalculatorTests`.

- [ ] **Step 2 : Lancer et vérifier l'échec**

Run : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~ScoreCalculatorTests`
Expected : échec de compilation, `ScoreCalculator` introuvable.

- [ ] **Step 3 : Implémenter le modèle et `ScoreCalculator.Compute` dans `src/CustomerVoice.Domain/Scoring/ScoreCalculator.cs`**

Les classes du modèle sont immuables (constructeur + propriétés en lecture seule) ; `Libelle.Get` renvoie `Fr` pour une langue inconnue.

- [ ] **Step 4 : Lancer et vérifier le succès**

Run : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~ScoreCalculatorTests`
Expected : 5 tests réussis.

- [ ] **Step 5 : Commit**

```bash
git add . && git commit -m "feat(domain): modèle d'enquête et calcul NPS/CSAT/CES"
```

---

### Task 2 : Règles : format JSON et évaluation

**Files :**
- Create : `src/CustomerVoice.Domain/Rules/RuleModel.cs`, `RuleJson.cs`, `RuleEvaluator.cs`
- Test : `tests/CustomerVoice.Tests/RuleEvaluatorTests.cs`, `RuleJsonTests.cs`

**Interfaces :**
- Consumes : `ResponseData`, `AnswerValue`, `Scores`, `Canal` (Task 1).
- Produces :
  - `enum Operateur { Egal, Different, Inferieur, InferieurOuEgal, Superieur, SuperieurOuEgal, Contient }` ; `enum Logique { Et, Ou }`
  - `sealed class Condition { string Champ; Operateur Op; string Valeur }`. `Champ` vaut `q:<cle>`, `canal`, `score:nps`, `score:csat` ou `score:ces`.
  - `sealed class RegleConditions { Logique Logique; IReadOnlyList<Condition> Conditions }`
  - `static RegleConditions RuleJson.Parse(string json)` ; `static string RuleJson.Serialize(RegleConditions c)`
  - `static bool RuleEvaluator.Evaluate(RegleConditions c, ResponseData data, Scores scores)`

Format stocké dans `new_regle.new_conditions` (consommé par l'éditeur du plan 4) :
```json
{"logique":"et","conditions":[{"champ":"q:sat","op":"inferieurOuEgal","valeur":"2"},{"champ":"canal","op":"egal","valeur":"email"}]}
```
Sémantique : comparaisons numériques sur `Nombre` (ou score), culture invariante ; `Egal`/`Different` sur texte insensibles à la casse ; `Contient` = la valeur fait partie de `Choix` (choix multiple) ou du `Texte` ; `OuiNon` comparé à `"oui"`/`"non"` ; `score:nps` porte sur `NpsBrut`, `score:csat` sur `CsatNote`. Liste de conditions vide → `false`.

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Et_toutes_vraies() => Assert.True(Eval("et", ("q:sat","inferieurOuEgal","2"), ("canal","egal","email")));
[Fact] public void Ou_une_vraie() => Assert.True(Eval("ou", ("q:sat","superieur","4"), ("canal","egal","email")));
[Fact] public void Contient_choix_multiple() => Assert.True(Eval("et", ("q:motifs","contient","delai")));
[Fact] public void Score_nps() => Assert.True(Eval("et", ("score:nps","inferieurOuEgal","6")));
[Fact] public void Reponse_absente_faux() => Assert.False(Eval("et", ("q:inconnue","egal","1")));      // Review Focus 1
[Fact] public void Valeur_non_numerique_faux() => Assert.False(Eval("et", ("q:sat","inferieur","abc"))); // Review Focus 5
[Fact] public void Liste_vide_faux() => Assert.False(Eval("et"));
[Fact] public void Json_aller_retour()
{
    var c = RuleJson.Parse("{\"logique\":\"ou\",\"conditions\":[{\"champ\":\"q:sat\",\"op\":\"inferieurOuEgal\",\"valeur\":\"2\"}]}");
    Assert.Equal(Logique.Ou, c.Logique); Assert.Equal(Operateur.InferieurOuEgal, c.Conditions[0].Op);
    Assert.Equal(RuleJson.Serialize(c), RuleJson.Serialize(RuleJson.Parse(RuleJson.Serialize(c))));
}
```
`Eval` construit une réponse de test fixe : `sat` = 2, `motifs` = ["delai","prix"], canal e-mail, `NpsBrut` = 5.

- [ ] **Step 2 : Lancer et vérifier l'échec**

Run : `dotnet test tests/CustomerVoice.Tests --filter "FullyQualifiedName~RuleEvaluatorTests|FullyQualifiedName~RuleJsonTests"`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter `RuleJson` (DTO `[DataContract]` + `DataContractJsonSerializer`, opérateurs en camelCase) et `RuleEvaluator.Evaluate`**

- [ ] **Step 4 : Lancer et vérifier le succès** (même commande) : 8 tests réussis.

- [ ] **Step 5 : Commit** : `git commit -am "feat(domain): règles automatiques, format JSON et évaluation"`

---

### Task 3 : Compilation SurveyJS, instantané et validation de publication

**Files :**
- Create : `src/CustomerVoice.Domain/Json/JsonWriter.cs`, `Json/SnapshotJson.cs`, `Publishing/SurveyJsCompiler.cs`, `Publishing/PublicationValidator.cs`
- Test : `tests/CustomerVoice.Tests/SurveyJsCompilerTests.cs`, `PublicationValidatorTests.cs`, `SnapshotJsonTests.cs`

**Interfaces :**
- Consumes : modèle (Task 1), `Condition` (Task 2).
- Produces :
  - `static string SurveyJsCompiler.Compile(SurveyDraft draft)` : JSON SurveyJS (consommé par les plans 2 et 3).
  - `static string SnapshotJson.Serialize(IReadOnlyList<QuestionDefinition> q)` ; `static IReadOnlyList<QuestionDefinition> SnapshotJson.Parse(string json)` : instantané interne des questions, stocké sur la version, relu pour les scores et les règles.
  - `static IReadOnlyList<string> PublicationValidator.Validate(SurveyDraft draft)` : liste de messages d'erreur en français, vide si valide.
  - `sealed class JsonWriter` : `BeginObject/EndObject/BeginArray/EndArray/Name(string)/Value(string|decimal|bool|int)/ToString()`, échappement JSON complet (`"`, `\`, contrôles en `\uXXXX`).

Correspondance des types (fixe) :

| QuestionType | SurveyJS |
|---|---|
| ChoixUnique | `radiogroup` + `choices` |
| ChoixMultiple | `checkbox` + `choices` |
| Etoiles | `rating`, `rateMin` 1, `rateMax` 5, `rateType` `"stars"` |
| Nps | `rating`, `rateMin` 0, `rateMax` 10 |
| OuiNon | `boolean` |
| TexteCourt | `text` |
| TexteLong | `comment` |
| Date | `text`, `inputType` `"date"` |

Chaque texte s'écrit sous la forme `{"default": fr, "ar": ar, "en": en}`, en n'incluant que les langues de l'enquête. `name` = `Cle`, `isRequired` = `Obligatoire`. Les questions sont regroupées en `pages` par `Page`, triées par `Ordre`. `ConditionAffichage` → `visibleIf` (`{cle} <= 2`, `{cle} contains 'x'`, `{cle} = 'x'`). `completedHtml` = `MessageFin`.

Règles de validation : au moins une question ; `Cle` non vide, unique, au format `^[a-z][a-z0-9_]{0,49}$` ; libellé non vide pour chaque langue de l'enquête (question et options) ; au moins 2 options pour un choix unique ou multiple ; `Indicateur.Nps` seulement sur `Nps`, `Csat` et `Ces` seulement sur `Etoiles` ; une `ConditionAffichage` ne référence qu'une question de page ou d'ordre antérieurs. Chaque message cite la clé, par exemple : `Question « sat » : libellé arabe manquant.`

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Types_et_pages()
{
    using var doc = JsonDocument.Parse(SurveyJsCompiler.Compile(DraftExemple()));
    var p1 = doc.RootElement.GetProperty("pages")[0].GetProperty("elements");
    Assert.Equal("rating", p1[0].GetProperty("type").GetString());
    Assert.Equal("stars",  p1[0].GetProperty("rateType").GetString());
    Assert.Equal(10, p1[1].GetProperty("rateMax").GetInt32());
    Assert.Equal("{sat} <= 2", doc.RootElement.GetProperty("pages")[1].GetProperty("elements")[0].GetProperty("visibleIf").GetString());
}
[Fact] public void Libelles_multilingues()
{
    var t = Parse(DraftExemple()).GetProperty("pages")[0].GetProperty("elements")[0].GetProperty("title");
    Assert.Equal("Êtes-vous satisfait ?", t.GetProperty("default").GetString());
    Assert.Equal("هل أنت راضٍ؟", t.GetProperty("ar").GetString());
    Assert.Equal("Are you satisfied?", t.GetProperty("en").GetString());
}
[Fact] public void Echappement_caracteres_speciaux()   // Review Focus 3
{
    var texte = "Il a dit \"non\"\nC:\\chemin\t\u0001 — رأيك";
    var t = Parse(DraftAvecLibelleFr(texte)).GetProperty("pages")[0].GetProperty("elements")[0].GetProperty("title");
    Assert.Equal(texte, t.GetProperty("default").GetString());
}
[Fact] public void Validation_libelle_arabe_manquant()  // Review Focus 4
    => Assert.Contains("Question « sat » : libellé arabe manquant.", PublicationValidator.Validate(DraftSansArabe("sat")));
[Fact] public void Validation_choix_sans_options()
    => Assert.Contains(PublicationValidator.Validate(DraftChoixAvecUneOption("motif")), m => m.StartsWith("Question « motif »"));
[Fact] public void Validation_cle_en_double()
    => Assert.Contains(PublicationValidator.Validate(DraftCleDoublee("sat")), m => m.Contains("« sat »") && m.Contains("double"));
[Fact] public void Validation_ok() => Assert.Empty(PublicationValidator.Validate(DraftExemple()));
[Fact] public void Snapshot_aller_retour()
{
    var q = DraftExemple().Questions;
    var r = SnapshotJson.Parse(SnapshotJson.Serialize(q));
    Assert.Equal(q.Count, r.Count); Assert.Equal(q[0].Libelle.Ar, r[0].Libelle.Ar);
    Assert.Equal(q[2].ConditionAffichage.Champ, r[2].ConditionAffichage.Champ);
}
```
`DraftExemple()` (aide de test) : langues fr/ar/en ; page 1 : `sat` (Etoiles, Csat), `nps` (Nps, Nps) ; page 2 : `commentaire` (TexteLong, visible si `q:sat` ≤ 2).

- [ ] **Step 2 : Lancer et vérifier l'échec**

Run : `dotnet test tests/CustomerVoice.Tests --filter "FullyQualifiedName~SurveyJsCompilerTests|FullyQualifiedName~PublicationValidatorTests|FullyQualifiedName~SnapshotJsonTests"`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter `JsonWriter`, `SurveyJsCompiler.Compile`, `SnapshotJson` (DataContract) et `PublicationValidator.Validate`**

- [ ] **Step 4 : Lancer et vérifier le succès** (même commande) : 8 tests réussis.

- [ ] **Step 5 : Commit** : `git commit -am "feat(domain): compilation SurveyJS, instantané et validation de publication"`

---

### Task 4 : Jetons, anti-sollicitation et lien d'e-mail

**Files :**
- Create : `src/CustomerVoice.Domain/Invitations/TokenService.cs`, `SolicitationPolicy.cs`, `EmailLink.cs`
- Test : `tests/CustomerVoice.Tests/InvitationPrimitivesTests.cs`

**Interfaces :**
- Produces :
  - `static string TokenService.NewToken()` ; `static string TokenService.Hash(string token)` (les plans 2 et 3 hachent le jeton reçu de la même façon).
  - `static bool SolicitationPolicy.PeutSolliciter(DateTime? derniereSollicitationUtc, int delaiJours, DateTime maintenantUtc)` : `delaiJours` ≤ 0 → toujours `true`.
  - `static string EmailLink.Build(string urlPortail, string token)` → `urlPortail` sans `/` final + `/r/` + jeton.
  - `static string EmailLink.Insert(string corpsHtml, string lien)` : remplace chaque `{{lien}}` par `<a href="lien">lien</a>` ; s'il n'y en a aucun, ajoute `<p><a href="lien">lien</a></p>` à la fin.

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Jeton_43_caracteres_base64url()
{
    var t = TokenService.NewToken();
    Assert.Matches("^[A-Za-z0-9_-]{43}$", t); Assert.NotEqual(t, TokenService.NewToken());
}
[Fact] public void Hash_sha256_hex() =>
    Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", TokenService.Hash("hello"));
[Fact] public void Delai_respecte()
{
    var now = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    Assert.False(SolicitationPolicy.PeutSolliciter(now.AddDays(-29), 30, now));
    Assert.True (SolicitationPolicy.PeutSolliciter(now.AddDays(-30), 30, now));
    Assert.True (SolicitationPolicy.PeutSolliciter(null, 30, now));
    Assert.True (SolicitationPolicy.PeutSolliciter(now, 0, now));
}
[Fact] public void Lien_construit() => Assert.Equal("https://enq.exemple.tn/r/abc", EmailLink.Build("https://enq.exemple.tn/", "abc"));
[Fact] public void Lien_insere_ou_ajoute()
{
    Assert.Equal("<p>Merci <a href=\"u\">u</a></p>", EmailLink.Insert("<p>Merci {{lien}}</p>", "u"));
    Assert.Equal("<p>Merci</p><p><a href=\"u\">u</a></p>", EmailLink.Insert("<p>Merci</p>", "u"));
}
```

- [ ] **Step 2 : Lancer et vérifier l'échec**

Run : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~InvitationPrimitivesTests`
Expected : échec de compilation.

- [ ] **Step 3 : Implémenter avec `RandomNumberGenerator.Create()` et `SHA256.Create()` (disponibles dans le bac à sable)**

- [ ] **Step 4 : Lancer et vérifier le succès** (même commande) : 5 tests réussis.

- [ ] **Step 5 : Commit** : `git commit -am "feat(domain): jetons, anti-sollicitation, lien d'e-mail"`

---

### Task 5 : Schéma CRM et projet de plugins

**Files :**
- Create : `crm/solution/**` (export dépacké), `src/CustomerVoice.Plugins/CustomerVoice.Plugins.csproj`, `src/CustomerVoice.Plugins/Crm/Fields.cs`, `docs/registration.md`

**Interfaces :**
- Produces : les noms logiques ci-dessous, en constantes dans `Fields.cs` (consommés par toutes les tâches suivantes et les plans 2 à 5).

Dans l'organisation de dev on-prem, créer la solution non gérée `EnquetesCRM` contenant :

| Table | Colonnes (nom logique : type) |
|---|---|
| `new_configuration` | `new_name` ; `new_urlportail` : texte 500 ; `new_languepardefaut` : choix fr/ar/en |
| `new_enquete` | `new_name` ; `new_description` : texte multiligne ; `new_langues` : texte 20 (`fr,ar,en`) ; `new_statut` : choix Brouillon 1 / Publiée 2 / Archivée 3 ; `new_versionpubliee` : recherche → `new_enqueteversion` ; `new_logo` : texte 500 ; `new_couleur` : texte 7 ; `new_messagefin_fr/_ar/_en` : texte multiligne ; `new_validiteliensjours` : entier (30) ; `new_delaisollicitationjours` : entier (30) ; `new_modeleemail` : texte 100 (ID du modèle e-mail) |
| `new_enqueteversion` | `new_enquete` : recherche ; `new_numero` : entier ; `new_definition` : multiligne 1 048 576 ; `new_instantane` : multiligne 1 048 576 ; `new_publieele` : date-heure |
| `new_question` | `new_enquete` : recherche ; `new_cle` : texte 50 ; `new_page`, `new_ordre` : entier ; `new_libelle_fr/_ar/_en` : texte 1000 ; `new_type` : choix (ordre de `QuestionType`, valeurs 1 à 8) ; `new_obligatoire` : oui/non ; `new_conditionaffichage` : multiligne (JSON `Condition`) ; `new_indicateur` : choix Aucun 1 / NPS 2 / CSAT 3 / CES 4 |
| `new_optionreponse` | `new_question` : recherche ; `new_valeur` : texte 100 ; `new_libelle_fr/_ar/_en` : texte 500 ; `new_ordre` : entier |
| `new_invitation` | `new_enquete`, `new_version` : recherches ; `new_contact` : recherche contact ; `new_objetlie` : recherche incident ; `new_canal` : choix E-mail 1 / Téléphone 2 ; `new_jetonhash` : texte 64 (clé alternative) ; `new_expiration` : date-heure ; `new_statut` : choix Créée 1 / Envoyée 2 / Ouverte 3 / Répondue 4 / Expirée 5 / Ignorée 6 / Injoignable 7 / Refus 8 |
| `new_reponse` | `new_invitation`, `new_version` : recherches ; `new_contact` : recherche contact ; `new_canal` ; `new_agent` : recherche utilisateur ; `new_donnees` : multiligne (JSON des réponses, format SurveyJS `{cle: valeur}`) ; `new_statut` : choix Partielle 1 / Terminée 2 ; `new_npsbrut`, `new_npscontribution`, `new_csatcontribution` : entiers ; `new_csatnote`, `new_ces` : décimaux |
| `new_reponsequestion` | `new_reponse` ; `new_cle` : texte 50 ; `new_valeurtexte` : multiligne ; `new_valeurnombre` : décimal |
| `new_regle` | `new_enquete` ; `new_name` ; `new_conditions` : multiligne (JSON Task 2) ; `new_typeaction` : choix Incident 1 / Tâche 2 / Notification 3 ; `new_titremodele` : texte 300 ; `new_file` : recherche file d'attente ; `new_priorite` : entier ; `new_destinataire` : recherche utilisateur ; `new_active` : oui/non |
| `new_regleexecution` | `new_regle`, `new_reponse` : recherches ; `new_resultat` : choix Succès 1 / Erreur 2 ; `new_enregistrementcree` : texte 100 ; `new_erreur` : multiligne |

Action personnalisée `new_PublierEnquete` (liée à `new_enquete`, sortie `VersionId` : texte).

Rôles de sécurité (conception §10) :
- **Enquêtes – Responsable** : CRUD sur enquête, version, question, option et règle ; lecture du reste ; exécution de `new_PublierEnquete`.
- **Enquêtes – Agent** : lecture des enquêtes, versions et questions ; création et mise à jour des invitations, réponses et réponses-questions (niveau utilisateur).
- **Enquêtes – Lecteur** : lecture de toutes les tables.
- **Enquêtes – Portail** : lecture des versions, enquêtes et de la configuration ; lecture et mise à jour des invitations ; création des réponses. Rien d'autre.

*Écart assumé par rapport à la conception :* `new_configuration` stocke l'URL du portail par client, et une invitation refusée par l'anti-sollicitation est créée au statut **Ignorée** sans e-mail, pour garder une trace.

- [ ] **Step 1 : Créer les tables et l'action dans l'organisation de dev, exporter la solution non gérée depuis l'interface CRM vers `out/EnquetesCRM.zip`, puis dépacker** (`pac` ne se connecte pas à l'on-prem, mais il dépacke hors ligne n'importe quel zip)

Run : `pac solution unpack --zipfile out/EnquetesCRM.zip --folder crm/solution --allowDelete`
Expected : `crm/solution/Other/Solution.xml` présent ; les 10 tables figurent sous `crm/solution/Entities/`.

- [ ] **Step 2 : Créer `CustomerVoice.Plugins.csproj`** : SDK-style, `net462`, `Microsoft.CrmSdk.CoreAssemblies` 9.0.2.x, `Microsoft.NETFramework.ReferenceAssemblies`, signature par `Enquetes.snk`, `<Compile Include="..\CustomerVoice.Domain\**\*.cs" Exclude="..\CustomerVoice.Domain\obj\**;..\CustomerVoice.Domain\bin\**" />`. `Fields.cs` reprend chaque nom logique du tableau.

- [ ] **Step 3 : Vérifier la compilation**

Run : `dotnet build src/CustomerVoice.Plugins -c Release`
Expected : `Build succeeded`, `CustomerVoice.Plugins.dll` signé, aucune référence à un assembly hors SDK CRM et BCL.

- [ ] **Step 4 : Commit** : `git add crm src/CustomerVoice.Plugins docs && git commit -m "feat(crm): schéma de la solution et projet de plugins"`

---

### Task 6 : Publication d'une enquête

**Files :**
- Create : `src/CustomerVoice.Domain/Ports/ISurveyStore.cs`, `Publishing/PublishHandler.cs`, `src/CustomerVoice.Plugins/PublishSurveyPlugin.cs`, `Crm/CrmSurveyStore.cs`
- Test : `tests/CustomerVoice.Tests/PublishHandlerTests.cs`

**Interfaces :**
- Consumes : `SurveyJsCompiler.Compile`, `SnapshotJson.Serialize`, `PublicationValidator.Validate` (Task 3).
- Produces :
  - `interface ISurveyStore { SurveyDraft LoadDraft(Guid enqueteId); int LastVersionNumber(Guid enqueteId) /*0 si aucune*/; Guid CreateVersion(Guid enqueteId, int numero, string definition, string instantane, DateTime publieLeUtc); void MarkPublished(Guid enqueteId, Guid versionId); }`
  - `sealed class PublicationException : Exception { IReadOnlyList<string> Erreurs }` : le plugin la convertit en `InvalidPluginExecutionException` avec les erreurs séparées par des retours à la ligne (affichées à l'éditeur du plan 4).
  - `PublishHandler(ISurveyStore store, Func<DateTime> utcNow)` ; `Guid Publish(Guid enqueteId)`

- [ ] **Step 1 : Écrire les tests qui échouent** (avec `FakeSurveyStore` en mémoire dans le projet de test)

```csharp
[Fact] public void Publie_version_suivante()
{
    var store = new FakeSurveyStore(DraftExemple(), lastVersion: 2);
    var id = new PublishHandler(store, () => T0).Publish(store.EnqueteId);
    var v = store.Versions.Single();
    Assert.Equal(3, v.Numero); Assert.Equal(T0, v.PublieLe);
    Assert.Equal(SurveyJsCompiler.Compile(DraftExemple()), v.Definition);
    Assert.Equal(id, store.PublishedVersionId);
}
[Fact] public void Brouillon_invalide_refuse_sans_rien_creer()
{
    var store = new FakeSurveyStore(DraftSansArabe("sat"), lastVersion: 0);
    var ex = Assert.Throws<PublicationException>(() => new PublishHandler(store, () => T0).Publish(store.EnqueteId));
    Assert.Contains("Question « sat » : libellé arabe manquant.", ex.Erreurs);
    Assert.Empty(store.Versions); Assert.Null(store.PublishedVersionId);
}
```

- [ ] **Step 2 : Lancer et vérifier l'échec** : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~PublishHandlerTests` → échec de compilation.

- [ ] **Step 3 : Implémenter `PublishHandler.Publish`, puis `CrmSurveyStore` (requêtes `QueryExpression` sur `new_question` et `new_optionreponse` de l'enquête) et `PublishSurveyPlugin`** : message `new_PublierEnquete`, post-opération synchrone, renseigne `OutputParameters["VersionId"]`.

- [ ] **Step 4 : Vérifier**

Run : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~PublishHandlerTests && dotnet build src/CustomerVoice.Plugins -c Release`
Expected : 2 tests réussis, `Build succeeded`.

- [ ] **Step 5 : Commit** : `git commit -am "feat: publication d'enquête en version figée"`

---

### Task 7 : Création d'invitation et envoi de l'e-mail

**Files :**
- Create : `src/CustomerVoice.Domain/Ports/IInvitationStore.cs`, `Invitations/InvitationHandler.cs`, `src/CustomerVoice.Plugins/InvitationPlugin.cs`, `Crm/CrmInvitationStore.cs`
- Test : `tests/CustomerVoice.Tests/InvitationHandlerTests.cs`

**Interfaces :**
- Consumes : `TokenService`, `SolicitationPolicy`, `EmailLink` (Task 4).
- Produces :
  - `sealed class EnqueteSettings { Guid? VersionPublieeId; int ValiditeLiensJours; int DelaiSollicitationJours; string UrlPortail; string ModeleEmailId }`
  - `interface IInvitationStore { EnqueteSettings LoadSettings(Guid enqueteId); DateTime? LastSolicitationUtc(Guid contactId) /*dernière invitation non Ignorée, toutes enquêtes*/; }`
  - `enum StatutInvitation { Creee = 1, Envoyee = 2, Ouverte = 3, Repondue = 4, Expiree = 5, Ignoree = 6, Injoignable = 7, Refus = 8 }`
  - `sealed class InvitationPreparation { StatutInvitation Statut; Guid VersionId; string JetonHash; DateTime? ExpirationUtc; string JetonBrut; string Lien }`
  - `InvitationHandler(IInvitationStore store, Func<DateTime> utcNow)` ; `InvitationPreparation Prepare(Guid enqueteId, Guid contactId, Canal canal)` ; lève `InvalidOperationException("L'enquête n'est pas publiée.")` si `VersionPublieeId` est nul.

Comportement : canal téléphone → `Creee`, pas de jeton, pas d'anti-sollicitation (l'agent décide). Canal e-mail → si l'anti-sollicitation refuse : `Ignoree`, sans jeton ; sinon `Envoyee`, avec jeton, hash, `ExpirationUtc = maintenant + ValiditeLiensJours` et `Lien = EmailLink.Build(UrlPortail, jeton)`.

Plugin : pré-opération synchrone sur création de `new_invitation` → `Prepare`, écrit statut, version, hash et expiration dans la cible, place `JetonBrut` et `Lien` dans `SharedVariables` (jamais en base). Post-opération synchrone, même assembly, si `Envoyee` : `InstantiateTemplateRequest` (modèle `ModeleEmailId`, contact), `EmailLink.Insert` sur le corps, création de l'e-mail rattaché à l'invitation, puis `SendEmailRequest { IssueSend = true }`.

- [ ] **Step 1 : Écrire les tests qui échouent**

```csharp
[Fact] public void Email_envoye_avec_jeton_et_expiration()
{
    var p = Handler(lastSolicitation: null).Prepare(E, C, Canal.Email);
    Assert.Equal(StatutInvitation.Envoyee, p.Statut);
    Assert.Equal(TokenService.Hash(p.JetonBrut), p.JetonHash);
    Assert.Equal(T0.AddDays(30), p.ExpirationUtc);
    Assert.Equal("https://enq.exemple.tn/r/" + p.JetonBrut, p.Lien);
}
[Fact] public void Email_ignore_si_sollicite_recemment()
{
    var p = Handler(lastSolicitation: T0.AddDays(-3)).Prepare(E, C, Canal.Email);
    Assert.Equal(StatutInvitation.Ignoree, p.Statut); Assert.Null(p.JetonBrut); Assert.Null(p.JetonHash);
}
[Fact] public void Telephone_sans_jeton_ni_controle()
{
    var p = Handler(lastSolicitation: T0.AddDays(-1)).Prepare(E, C, Canal.Telephone);
    Assert.Equal(StatutInvitation.Creee, p.Statut); Assert.Null(p.JetonHash);
}
[Fact] public void Enquete_non_publiee_refusee() =>
    Assert.Throws<InvalidOperationException>(() => Handler(null, publiee: false).Prepare(E, C, Canal.Email));
```
`Handler(...)` : réglages fictifs avec validité 30 jours, délai 30 jours, URL `https://enq.exemple.tn`.

- [ ] **Step 2 : Lancer et vérifier l'échec** : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~InvitationHandlerTests` → échec de compilation.

- [ ] **Step 3 : Implémenter `InvitationHandler.Prepare`, `CrmInvitationStore` (URL lue dans l'unique `new_configuration`) et `InvitationPlugin` (pré- et post-opération comme décrit ci-dessus)**

- [ ] **Step 4 : Vérifier** : la même commande donne 4 tests réussis, puis `dotnet build src/CustomerVoice.Plugins -c Release` affiche `Build succeeded`.

- [ ] **Step 5 : Commit** : `git commit -am "feat: invitations avec jeton sécurisé, anti-sollicitation et e-mail"`

---

### Task 8 : Réponse terminée : scores et règles

**Files :**
- Create : `src/CustomerVoice.Domain/Ports/IResponseStore.cs`, `Ports/IActionExecutor.cs`, `Responses/ResponseSummary.cs`, `Responses/ResponseCompletedHandler.cs`, `src/CustomerVoice.Plugins/ResponseCompletedPlugin.cs`, `Crm/CrmResponseStore.cs`, `Crm/CrmActionExecutor.cs`
- Test : `tests/CustomerVoice.Tests/ResponseCompletedHandlerTests.cs`

**Interfaces :**
- Consumes : `ScoreCalculator.Compute` (Task 1), `RuleEvaluator.Evaluate` et `RegleConditions` (Task 2), `SnapshotJson.Parse` (Task 3).
- Produces :
  - `enum TypeAction { Incident = 1, Tache = 2, Notification = 3 }`
  - `sealed class ActionRegle { TypeAction Type; string TitreModele; Guid? FileId; int? Priorite; Guid? DestinataireId }`
  - `sealed class RegleActive { Guid Id; string Nom; RegleConditions Conditions; ActionRegle Action }`
  - `sealed class ResponseContext { Guid ReponseId; Guid ContactId; string NomContact; string NomEnquete; IReadOnlyList<QuestionDefinition> Questions; ResponseData Data; Guid EnqueteId }`
  - `interface IResponseStore { ResponseContext Load(Guid reponseId); void SaveScores(Guid reponseId, Scores s); IReadOnlyList<RegleActive> ActiveRules(Guid enqueteId); bool AlreadySucceeded(Guid regleId, Guid reponseId); void LogExecution(Guid regleId, Guid reponseId, bool succes, string enregistrementCree, string erreur); }`
  - `interface IActionExecutor { string Execute(ActionRegle action, Guid contactId, Guid reponseId, string titre, string description); }` : renvoie l'ID de l'enregistrement créé, ou celui de l'e-mail envoyé.
  - `static string ResponseSummary.Format(IReadOnlyList<QuestionDefinition> q, ResponseData d)` : une ligne `libellé FR : valeur` par question répondue, dans l'ordre (`Page`, `Ordre`) ; choix affichés par libellé FR, séparés par `, ` ; oui/non affiché `Oui`/`Non`.
  - `ResponseCompletedHandler(IResponseStore store, IActionExecutor exec)` ; `void Handle(Guid reponseId)`

Comportement : charge le contexte, calcule et enregistre les scores, puis pour chaque règle active : saute si `AlreadySucceeded` ; évalue ; si vraie, remplace `{contact}` et `{enquete}` dans `TitreModele`, exécute, puis journalise un succès. Une exception d'action est journalisée en erreur et les règles suivantes continuent.

Plugin : post-opération **asynchrone** sur mise à jour de `new_reponse`, attribut filtré `new_statut`, exécuté seulement si la valeur vaut Terminée (2). Il est aussi enregistré sur la création, pour les réponses créées directement au statut Terminée (cas du portail). `CrmResponseStore.Load` lit `new_donnees` : chiffres → `Nombre`, tableaux → `Choix`, booléens → `Booleen`, le reste → `Texte`. Il lit l'instantané de la version, puis crée les lignes `new_reponsequestion` si elles n'existent pas encore. `CrmActionExecutor` : `incident` (customerid = contact, title, description, prioritycode, puis `AddToQueueRequest` si une file est définie) ; `task` (regardingobjectid = contact) ; e-mail de notification au destinataire, envoyé.

- [ ] **Step 1 : Écrire les tests qui échouent** (`FakeResponseStore`, `FakeExecutor` en mémoire)

```csharp
[Fact] public void Scores_enregistres() =>
    Assert.Equal(-100, Run(sat: 2, nps: 3).Store.SavedScores.NpsContribution);
[Fact] public void Regle_vraie_cree_incident_avec_titre_et_resume()
{
    var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat", "inferieurOuEgal", "2", "Client insatisfait — {contact}"));
    var a = r.Exec.Calls.Single();
    Assert.Equal("Client insatisfait — Amira Ben Salah", a.Titre);
    Assert.Contains("Êtes-vous satisfait ? : 2", a.Description);
    Assert.True(r.Store.Logs.Single().Succes);
}
[Fact] public void Regle_fausse_rien() => Assert.Empty(Run(sat: 5, nps: 10, regles: RegleIncident("q:sat","inferieurOuEgal","2","x")).Exec.Calls);
[Fact] public void Relance_ne_duplique_pas()   // Review Focus 2
{
    var r = Run(sat: 2, nps: 3, regles: RegleIncident("q:sat","inferieurOuEgal","2","x"));
    r.Handler.Handle(r.ReponseId);
    Assert.Single(r.Exec.Calls);
}
[Fact] public void Erreur_journalisee_et_regles_suivantes_executees()
{
    var r = Run(sat: 2, nps: 3, executorThrowsOnFirst: true,
                regles: new[] { RegleIncident("q:sat","inferieurOuEgal","2","a")[0], RegleTache("score:nps","inferieurOuEgal","6","b") });
    Assert.False(r.Store.Logs[0].Succes); Assert.False(string.IsNullOrEmpty(r.Store.Logs[0].Erreur));
    Assert.True(r.Store.Logs[1].Succes);
}
[Fact] public void Regle_valeur_non_numerique_ne_bloque_pas()  // Review Focus 5
{
    var r = Run(sat: 2, nps: 3, regles: new[] { RegleIncident("q:sat","inferieur","abc","a")[0], RegleTache("q:sat","inferieurOuEgal","2","b") });
    Assert.Single(r.Exec.Calls);
}
```
`Run(...)` : questionnaire `DraftExemple()`, contact « Amira Ben Salah », appel de `Handle` une fois.

- [ ] **Step 2 : Lancer et vérifier l'échec** : `dotnet test tests/CustomerVoice.Tests --filter FullyQualifiedName~ResponseCompletedHandlerTests` → échec de compilation.

- [ ] **Step 3 : Implémenter `ResponseSummary.Format`, `ResponseCompletedHandler.Handle`, puis `CrmResponseStore`, `CrmActionExecutor` et `ResponseCompletedPlugin`**

- [ ] **Step 4 : Vérifier**

Run : `dotnet test tests/CustomerVoice.Tests && dotnet build src/CustomerVoice.Plugins -c Release`
Expected : toute la suite passe (38 tests), puis `Build succeeded`.

- [ ] **Step 5 : Commit** : `git commit -am "feat: scores et règles automatiques sur réponse terminée"`

---

### Task 9 : Enregistrement et recette dans l'organisation de dev

**Files :**
- Modify : `docs/registration.md`, `crm/solution/**` (ré-export avec les étapes de plugins)

- [ ] **Step 1 : Enregistrer l'assembly (Plugin Registration Tool, isolation Sandbox, stockage Database) et ses étapes, et les décrire dans `docs/registration.md`**

| Plugin | Message / table | Étape | Mode | Filtre |
|---|---|---|---|---|
| PublishSurveyPlugin | `new_PublierEnquete` / `new_enquete` | Post | Sync | — |
| InvitationPlugin | Create / `new_invitation` | Pré **et** Post | Sync | — |
| ResponseCompletedPlugin | Update / `new_reponse` | Post | **Async** | `new_statut` |
| ResponseCompletedPlugin | Create / `new_reponse` | Post | **Async** | — |

- [ ] **Step 2 : Dérouler le scénario de recette et cocher chaque résultat**
  1. Créer une enquête fr/ar/en avec `sat` (étoiles, CSAT), `nps` (NPS) et `commentaire` (visible si `sat` ≤ 2), puis appeler `new_PublierEnquete` → une version n°1 est créée, `new_definition` est un JSON valide.
  2. Retirer le libellé arabe de `sat` et republier → message « Question « sat » : libellé arabe manquant. », aucune nouvelle version.
  3. Créer une règle « Si `q:sat` ≤ 2 → Incident, titre `Client insatisfait — {contact}` ».
  4. Créer une invitation e-mail pour un contact de test → statut Envoyée, hash de 64 caractères, e-mail envoyé contenant `/r/` suivi de 43 caractères. Une seconde invitation pour le même contact → statut Ignorée, aucun e-mail.
  5. Créer une `new_reponse` Terminée avec `new_donnees` = `{"sat":2,"nps":3}` → en moins d'une minute : `new_npscontribution` = −100, `new_csatcontribution` = 0, un incident « Client insatisfait — <contact> », une ligne de journal Succès.
  6. Relancer la tâche système de cette réponse → aucun second incident.

- [ ] **Step 3 : Ré-exporter la solution depuis l'interface CRM vers `out/EnquetesCRM.zip` (non gérée) et `out/EnquetesCRM_managed.zip` (gérée), puis dépacker**

Run : `pac solution unpack --zipfile out/EnquetesCRM.zip --folder crm/solution --allowDelete`
Expected : `crm/solution/PluginAssemblies/` et `SdkMessageProcessingSteps/` présents.

- [ ] **Step 4 : Importer la solution gérée dans une organisation online de test et rejouer les étapes 1, 4 et 5 du scénario** → mêmes résultats (preuve de compatibilité cloud).

- [ ] **Step 5 : Commit** : `git add . && git commit -m "chore(crm): enregistrement des plugins et recette du noyau"`
