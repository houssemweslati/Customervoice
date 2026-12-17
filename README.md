# Enquêtes CRM (CustomerVoice)

Équivalent de Dynamics 365 Customer Voice pour **Dynamics 365 CE on-premise 9.x et online** : concevoir des enquêtes de
satisfaction, les diffuser (e-mail, lien permanent, QR code, téléphone), recueillir les réponses en français, arabe et
anglais, déclencher des actions sur les réponses (retours à traiter, tâches, incidents, notifications) et piloter
les indicateurs (NPS, CSAT, CES). Toutes les données restent dans le CRM. Préfixe d'éditeur : `inet_`.

---

## 1. Vue d'ensemble

```mermaid
flowchart LR
  subgraph CRM["Dynamics 365 CE (on-prem 9.x ou online)"]
    WR["8 web resources<br/>(pages Enquêtes CRM)"]
    T[("Tables inet_*")]
    P["Plugins<br/>(CustomerVoice.Plugins)"]
    WR -- "Web API OData v9.0" --> T
    T -- "événements Create / Update" --> P
    P -- "e-mails d'invitation" --> MAIL["Boîte aux lettres<br/>expéditrice"]
  end
  CLIENT["Client<br/>(navigateur, mobile)"] -- "lien / QR code" --> PORTAIL
  PORTAIL["Portail public<br/>ASP.NET MVC 5"] -- "SDK CRM<br/>(CrmServiceClient)" --> T
  PORTAIL -- "minuteur 1 min :<br/>campagnes, relances,<br/>expirations, escalades" --> T
  INST["Installateur web<br/>ASP.NET MVC 5"] -- "SDK CRM" --> CRM
  AGENT["Agent CRM"] --> WR
```

| Brique | Rôle | Où elle tourne |
|---|---|---|
| **Web resources** | Toute l'interface interne : catalogue d'enquêtes, éditeur, règles, campagnes, questionnaire agent, retours à traiter, tableau de bord, administration | Dans le CRM (pages HTML/JS) |
| **Plugins** | Logique serveur déclenchée par les tables : publication d'une version, préparation et envoi des invitations, exécution des règles, cycle de vie des retours | Bac à sable du CRM |
| **Portail** | Pages publiques de réponse (`/survey/...`) et **planificateur** des tâches de fond | IIS, hors du CRM |
| **Installateur** | Assistant web qui déploie tout dans une organisation | Poste d'administration |

---

## 2. Solution Visual Studio (`CustomerVoice.sln`)

| Projet | Rôle | Cible |
|---|---|---|
| `src/CustomerVoice.Shared` (.shproj) | Code commun **compilé dans chaque projet** : domaine, accès CRM, tâches de fond, JSON | projet partagé |
| `src/CustomerVoice.Plugins` | Plugins CRM | .NET Framework 4.6.2, signé (`CustomerVoice.snk`) |
| `src/CustomerVoice.WebResources` | Les 8 web resources, construites par npm (esbuild) | Node.js 18+ |
| `src/CustomerVoice.Portal` | Portail public + planificateur | ASP.NET MVC 5, .NET Framework 4.8 |
| `src/CustomerVoice.Installer` | Installateur web | ASP.NET MVC 5, .NET Framework 4.8 |
| `tests/CustomerVoice.Tests` | Tests du domaine, du portail, des tâches et de l'installateur | net8.0 |

**Pourquoi un projet partagé (.shproj) et pas des projets Core / Business / Data :** chaque DLL enregistrée dans le CRM
doit être autonome dans le bac à sable (pas d'ILMerge, pas de conflit d'assemblies). Le code commun est donc compilé
dans chaque projet au lieu d'être référencé.

### Arborescence

```text
CustomerVoice.sln
├── src/
│   ├── CustomerVoice.Shared/            code commun (compilé dans chaque projet)
│   │   ├── Domain/
│   │   │   ├── Model/                   enquête, questions (13 types), options, langues
│   │   │   ├── Publishing/              publication : définition SurveyJS figée par version
│   │   │   ├── Logic/                   logique d'enquête : pages conditionnelles, disqualifications, fins
│   │   │   ├── Variables/               variables CRM ({contact.prenom}…) figées à la création de l'invitation
│   │   │   ├── Invitations/             jetons (hash SHA-256), expiration, anti-sollicitation, consentement
│   │   │   ├── Responses/               enregistrement des réponses partielles / terminées
│   │   │   ├── Scoring/                 NPS, CSAT, CES
│   │   │   ├── Rules/                   règles : conditions JSON → actions
│   │   │   ├── Retours/                 retours à traiter : délais, escalade, clôture, suivi
│   │   │   ├── Json/  Ports/            JSON sans dépendance, interfaces du domaine
│   │   ├── Crm/                         IEnquetesStore + SdkStore (FetchXML), CampagneInfo, ContactCible…
│   │   ├── Taches/                      CampagneRunner, SuiviInvitations, EscaladeRunner, AnonymisationRunner
│   │   └── JsonLibre.cs
│   ├── CustomerVoice.Plugins/           PublishSurvey, Invitation, ResponseCompleted, Retour
│   ├── CustomerVoice.WebResources/
│   │   ├── src/pages/                   accueil, editeur, regles, campagnes, questionnaire, retours, tableau, admin
│   │   ├── src/lib/                     api (Web API), i18n, survey, conditions, campagnes, retours, tableau, rgpd, ui…
│   │   └── test/                        tests node:test
│   ├── CustomerVoice.Portal/
│   │   ├── Controllers/SurveyController.cs
│   │   └── Logique/                     PortailService, PoolCrm, FileAttente, PlanificateurPortail, Pages
│   ├── CustomerVoice.Installer/
│   │   ├── Controllers/                 Accueil, Installation
│   │   └── Logique/                     Connexion(AD), BackendSdk, Plan, Travail, Schema, Manifestes, PortailIis, Demo
│   └── CustomerVoice.Livraison/         paquet zip de livraison (Release › Générer), LISEZMOI du paquet
├── tests/CustomerVoice.Tests/           xUnit (exécutable hors ligne avec scripts/test.sh)
├── tools/XrmStub/                       imitation du SDK CRM pour compiler et tester sans NuGet
├── docs/                                schema.md, registration.md, recette.md, conceptions et plans
└── scripts/                             construire.cmd, test.sh, package.sh…
```

---

## 3. Modèle de données (tables `inet_*`)

Détail complet des colonnes : [`docs/schema.md`](docs/schema.md).

```mermaid
erDiagram
  inet_enquete ||--o{ inet_enqueteversion : "publie"
  inet_enquete ||--o{ inet_question : "contient"
  inet_question ||--o{ inet_optionreponse : "propose"
  inet_enquete ||--o{ inet_regle : "déclenche"
  inet_enquete ||--o{ inet_campagne : "diffusée par"
  inet_campagne ||--o{ inet_invitation : "crée"
  contact ||--o{ inet_invitation : "reçoit"
  incident |o--o{ inet_invitation : "objet lié"
  inet_invitation ||--o{ inet_reponse : "donne"
  inet_reponse ||--o{ inet_reponsequestion : "détaille"
  inet_regle ||--o{ inet_regleexecution : "trace"
  inet_reponse ||--o{ inet_regleexecution : ""
  inet_reponse ||--o| inet_retour : "peut créer"
  inet_causeracine ||--o{ inet_retour : "qualifie"
  contact ||--o{ inet_demandergpd : "demande"
```

| Table | Contenu |
|---|---|
| `inet_configuration` | Un seul enregistrement : URL du portail, langue par défaut, file expéditrice, consentement, conservation, plage horaire, **supervision** (dernier passage du portail, version, file d'attente, dernière erreur) |
| `inet_enquete` | L'enquête : statut (Brouillon / Publiée / Archivée), langues, thème, logique, modèle d'e-mail, validité des liens, délai anti-sollicitation, code (lien permanent) |
| `inet_enqueteversion` | Version publiée et **figée** (définition SurveyJS) : les réponses restent liées à leur version |
| `inet_question`, `inet_optionreponse` | Questions (13 types, libellés fr/ar/en, indicateur NPS/CSAT/CES) et leurs choix |
| `inet_campagne` | Diffusion : vue CRM ciblée (FetchXML figé au lancement), canaux, date d'envoi, plage horaire, relances J+n, statut et compteurs |
| `inet_invitation` | Une invitation par contact : jeton haché, expiration, statut (Créée → Envoyée → Ouverte → Répondue, ou Ignorée / Expirée / Rebond…), variables figées |
| `inet_reponse`, `inet_reponsequestion` | Réponse (JSON SurveyJS, partielle ou terminée, scores) et valeurs par question |
| `inet_regle`, `inet_regleexecution` | Règles (conditions JSON → incident, tâche, notification, retour à traiter) et trace d'exécution (clé alternative = une seule exécution par règle et par réponse) |
| `inet_retour` | Retour à traiter : échéance, escalade, rappel du client, cause racine, compte rendu, enquête de suivi |
| `inet_causeracine` | Référentiel des causes racines |
| `inet_demandergpd` | Demandes RGPD d'accès et d'effacement |

---

## 4. Les flux principaux

### 4.1 Concevoir et publier

1. Dans la page **Enquêtes**, on crée une enquête (ou on part d'un modèle) et on l'édite dans l'**éditeur** : questions par
   page, logique, thème, traductions, indicateurs.
2. **Publier** met le champ déclencheur `inet_demandepublication` à oui.
3. `PublishSurveyPlugin` construit la définition SurveyJS, crée une `inet_enqueteversion` figée et la référence comme
   version publiée.

### 4.2 Diffuser par campagne

```mermaid
sequenceDiagram
  participant U as Utilisateur (page Campagnes)
  participant CRM as CRM
  participant PT as Portail (minuteur 1 min)
  participant PL as InvitationPlugin
  U->>CRM: Planifier : vue figée (« Mes … » → utilisateur), contacts comptés
  loop chaque minute
    PT->>CRM: campagnes Planifiées / En cours
    PT->>CRM: contacts de la vue (FetchXML, contacts actifs)
    PT->>CRM: Create inet_invitation (lot de 50, dans la plage horaire)
    CRM->>PL: Pré-op : statut, jeton, expiration, variables, exclusions
    CRM->>PL: Post-op : e-mail depuis le modèle, avec le lien, puis envoi
    PT->>CRM: relances J+n, compteurs, fin de campagne
  end
```

- Les contacts **désinscrits**, **sans consentement** (si requis) ou **sollicités récemment** reçoivent une invitation
  au statut *Ignorée*, avec son motif, et aucun e-mail.
- Une vue vide n'est pas une campagne finie : l'erreur et le diagnostic (compte du portail, contacts visibles)
  remontent dans **Administration › Supervision**.
- Le **lien permanent** et le **QR code** (`/survey/q/{code}`) servent aux réponses anonymes, par exemple en agence.

### 4.3 Répondre

- **Client** : il ouvre `/survey/{jeton}` (e-mail) ou `/survey/q/{code}` (QR code). Le portail retrouve l'invitation
  par le hash du jeton, affiche la version publiée dans la langue du client (arabe de droite à gauche), enregistre les
  réponses partielles puis la réponse terminée.
- **Agent** : la page **Questionnaire agent**, ouverte depuis une fiche Incident ou Contact, remplit la même enquête au
  téléphone et trace les appels sans réponse (« Client injoignable », « Le client refuse »).
- Si le CRM est injoignable, le portail garde les réponses dans une **file locale** et les rejoue au passage suivant.

### 4.4 Agir sur les réponses

`ResponseCompletedPlugin` (asynchrone) calcule les scores (NPS, CSAT, CES), évalue les **règles** actives de l'enquête
et exécute leurs actions : incident, tâche, notification, ou **retour à traiter** attribué (propriétaire du contact,
utilisateur ou équipe) avec un délai. `inet_regleexecution` garantit qu'une règle ne s'exécute qu'une fois par réponse.

### 4.5 Traiter, piloter, administrer

- **Retours à traiter** : tableau par statut (Nouveau, En cours, Client rappelé, Clôturé), délais, escalade automatique,
  cause racine, compte rendu ; à la clôture, `RetourPlugin` peut envoyer une enquête de suivi.
- **Tableau de bord** : NPS, CSAT, CES, taux de réponse, NPS par mois et par agence (unité commerciale), filtres par
  période, enquête, canal et agence ; chacun ne voit que son périmètre de sécurité CRM.
- **Administration** : configuration, thème de l'organisation, supervision du portail, causes racines, demandes RGPD,
  journal d'audit.
- **Réponses** : toutes les réponses du périmètre, filtrées par période, enquête, campagne, canal, agence, agent, client,
  statut, catégorie NPS (promoteur, passif, détracteur), CSAT, CES et « avec retour à traiter » ; tri, pagination côté
  serveur, détail question par question (avec retours et règles exécutées), export CSV (5 000 lignes au plus).
- **Invitations** : entonnoir (envoyées, ouvertes, répondues, ignorées) et liste filtrée (statut, motif d'exclusion,
  relances…), détail, relance d'une invitation envoyée ou ouverte, export CSV.
- **Clients** : recherche par nom, e-mail ou téléphone ; fiche 360 (consentement, désinscription, dernière note, moyennes,
  chronologie des invitations, réponses et retours).
- **Activité** : les résultats d'un agent (scores comparés à l'ensemble, répartition NPS, retours ouverts, dernières
  réponses) ; par défaut l'utilisateur connecté, un responsable peut choisir un autre agent.

### 4.5 quater Comptes

- **Questionnaire agent sur un compte** : l'agent choisit l'interlocuteur (contact principal du compte par défaut, autre
  contact du compte) ou répond **au nom du compte** (sans contact : pas d'invitation, ni consentement ni anti-sollicitation,
  qui sont par personne). Variable `{compte.nom}`.
- **Colonne `inet_compte`** sur les invitations, réponses et retours ; renseignée automatiquement à partir du compte
  parent du contact. Les actions des règles visent le compte quand la réponse n'a pas de contact.
- **Filtres et scores par compte** : filtre et colonne Compte (Réponses, Invitations), classement « Par compte » au
  tableau de bord, **fiche compte 360** (Clients › Comptes : scores, contacts du compte et leur dernière note, chronologie).
- **Campagnes vers des comptes** : une vue de comptes envoie l'enquête au contact principal actif de chaque compte, et
  rattache l'invitation au compte.

### 4.5 ter Style

Style Dynamics / Fluent commun à toutes les pages et au portail : police Segoe UI, cartes blanches à bordure fine,
boutons rectangulaires, barre de navigation à pastilles. Les indicateurs sont des **tuiles** (`tuile()` dans
`lib/ui.js`) en trois styles : **plein** (dégradé), **teinté** (fond pastel et barre de couleur) et **standard**, avec
une couleur qui suit la valeur (NPS négatif en rouge, par exemple). Fiche client : avatar, coordonnées avec icônes,
note en étoiles, chronologie en frise. La couleur de l'organisation (Administration › Thème) reste la couleur principale.

### 4.5 bis Navigation

L'application CRM « Enquêtes CRM » n'a qu'**une entrée**, qui ouvre la coque des web resources ; leur barre de
navigation donne accès à toutes les pages. Aucune vue ni aucun formulaire CRM n'est nécessaire : réponses, invitations,
clients et retours se consultent dans les web resources. CRM 9.x ne permet pas de masquer la barre de l'application ;
pour travailler **sans aucun bandeau CRM**, ouvrir directement
`https://<adresse-du-crm>/WebResources/inet_/enquetes/tableau.html` (sur site sans IFD :
`http://<serveur>/<organisation>/WebResources/inet_/enquetes/tableau.html`) et l'ajouter aux favoris.

### 4.6 Thème et logo

- **Thème de l'organisation** (Administration › Thème) : une couleur principale (`inet_configuration.inet_couleur`) et un
  logo. Il s'applique aux pages de la solution dans le CRM, au portail (enquêtes et pages d'état) et aux e-mails.
- **Thème d'une enquête** (Éditeur › Réglages et thème) : « De l'organisation », une des huit palettes, ou une couleur
  libre. Une couleur trop claire pour le texte blanc des boutons (contraste < 4,5) est refusée. Un aperçu du portail
  se met à jour pendant le réglage.
- **Logo dans le CRM** : fichier PNG, JPEG ou GIF (512 Ko au plus) enregistré en **note** `inet_logo` sur l'enquête ou sur
  la configuration. Priorité : logo de l'enquête, ancienne adresse https (`inet_logo`, encore lue), logo de l'organisation.
  Le portail le lit par le SDK, vérifie le type réel du fichier (le SVG est refusé) et le sert à `/survey/logo/{id}`.
- **Droits** : le rôle Responsable ne reçoit les droits sur les notes qu'au niveau Utilisateur (le privilège Note couvre
  toutes les notes du CRM). Pour voir ou remplacer le logo déposé par un collègue, et pour que les agents voient le logo
  dans la barre des pages, leurs rôles métier habituels doivent donner la lecture (et l'écriture pour les responsables)
  des notes. Sans ce droit, la couleur s'applique quand même ; seul le logo manque dans les pages du CRM.
- **E-mails** : le corps par défaut commence par le logo ; dans un modèle d'e-mail, `{{logo}}` marque son emplacement.

---

## 5. Les composants en détail

### 5.1 Web resources (`inet_/enquetes/*`)

| Page | Fonction |
|---|---|
| `accueil.html` | Catalogue des enquêtes et des modèles |
| `editeur.html?data={id}` | Questions, logique, réglages et thème, traductions, indicateurs, versions et aperçu |
| `regles.html?data={id}` | Règles de l'enquête |
| `campagnes.html` | Campagnes, assistant de création, lien permanent et QR code, suivi |
| `questionnaire.html` | Questionnaire agent (depuis Contact, Compte ou Incident) |
| `retours.html` | Retours à traiter |
| `tableau.html` | Tableau de bord |
| `reponses.html` | Explorateur de réponses (`data={"reponse":id}` ouvre une réponse ; `contact`, `agent`, `enquete`, `campagne`, `nps` préfiltrent) |
| `invitations.html` | Explorateur d'invitations et entonnoir (`data={"invitation":id}`, `contact`, `campagne`, `statut`) |
| `clients.html` | Fiche client 360 (`data={"contact":id}`) |
| `activite.html` | Activité d'un agent (`data={"agent":id}`) |
| `admin.html` | Administration (configuration, thème de l'organisation, supervision, référentiels, RGPD, audit) |

Elles appellent la **Web API OData v9.0** du CRM avec les droits de l'utilisateur connecté, et déclenchent les traitements
serveur par des champs déclencheurs (`inet_demandepublication`, `inet_demanderelance`). Langue : sélecteur fr / ar / en.

### 5.2 Plugins (`CustomerVoice.Plugins.dll`)

Enregistrement détaillé : [`docs/registration.md`](docs/registration.md).

| Plugin | Déclencheur | Rôle |
|---|---|---|
| `PublishSurveyPlugin` | Update `inet_enquete` (`inet_demandepublication`), pré-op | Crée la version publiée figée |
| `InvitationPlugin` | Create `inet_invitation` pré-op + post-op ; Update (`inet_demanderelance`) | Statut, jeton, expiration, variables, exclusions ; e-mail d'invitation et de relance |
| `ResponseCompletedPlugin` | Create / Update `inet_reponse`, post-op **asynchrone** | Scores et règles |
| `RetourPlugin` | Update `inet_retour` (`inet_statut`) | Cycle de vie du retour, enquête de suivi |

Le jeton brut n'est **jamais** stocké : seul son hash l'est ; le lien ne passe que par les variables partagées du
pipeline, jusqu'à l'e-mail.

Il n'y a ni Custom API ni activité de workflow : tout passe par les champs déclencheurs et par le portail. L'installateur
retire ceux qu'une version précédente avait installés (`inet_PublierEnquete`, `inet_EnvoyerEnquete`,
`inet_RelancerInvitation`, `CustomerVoice.Workflows.dll`) ; un composant encore utilisé par un processus est signalé, pas supprimé.

### 5.3 Portail (`CustomerVoice.Portal`)

| Route | Rôle |
|---|---|
| `/` et `/survey` | Page d'accueil (« ouvrez le lien complet reçu ») |
| `/survey/{jeton}` | Enquête personnelle (lien de l'e-mail) |
| `/survey/q/{code}` | Lien permanent / QR code |
| `/survey/desinscription/{jeton}` | Désinscription |
| `/survey/o/{fichier}` | Pixel de suivi d'ouverture |
| Intégration dans un formulaire CRM | Le portail peut s'afficher dans un iframe d'un formulaire si l'adresse du CRM est listée dans `CustomerVoice:IntegrationCrm` (Web.config, adresses séparées par des espaces) ; sinon aucun cadre n'est autorisé (CSP `frame-ancestors`, X-Frame-Options). Présentation compacte sur ordinateur et dans un cadre, cibles tactiles de 48 px sur téléphone |
| `/admin` | **Supervision du portail** : compte CRM avec le rôle Administrateur système ou Enquêtes – Responsable (vérifié par une connexion CRM, puis WhoAmI et les rôles directs ou d'équipe). État technique (CRM, planificateur, file, connexions, cache), activité du jour et des 7 jours, campagnes en cours, journal par jour et niveau, actions (planificateur, file, cache). HTTPS obligatoire hors du serveur ; session de 30 min ; 5 échecs en 15 min bloquent l'adresse et le compte |
| `/sante?verifier=1` | Depuis le serveur seulement : teste la connexion au CRM et affiche les 30 dernières lignes du journal `App_Data\journal\portail-AAAAMMJJ.log` (7 jours, secrets masqués) |
| `/survey/logo/{enquête\|organisation}` | Logo lu dans le CRM (note `inet_logo`), gardé 5 minutes en mémoire ; pixel transparent s'il n'y en a pas |
| `/sante` | Contrôle de vie (`ok`) |

- **Connexion au CRM** : `CrmServiceClient` (chaîne `CustomerVoice.Crm` du Web.config, **chiffrée** par `aspnet_regiis`),
  avec un pool de connexions (`PoolCrm`). Pas de compte de service dédié : un utilisateur CRM, par défaut celui de
  l'installateur. Ce compte doit pouvoir **lire les contacts au niveau Organisation** (cible des campagnes).
- **Planificateur** (`PlanificateurPortail`, minuteur d'une minute) : campagnes (lancement, envoi par lots dans la plage
  horaire, relances, fin), rebonds et expirations, escalades, anonymisation ; puis écriture de la supervision dans
  `inet_configuration`. Fuseau des plages : `CustomerVoice:Fuseau` (défaut `W. Central Africa Standard Time`).
  **Un seul portail** doit tourner (pas de ferme web), sinon des invitations peuvent être créées en double.
- **File locale** (`FileAttente`) : réponses gardées sur disque si le CRM est injoignable, rejouées ensuite.

### 5.4 Installateur (`CustomerVoice.Installer`)

Assistant en quatre étapes, inspiré de Synchro2CRM (barre latérale sombre, thème clair / sombre) :

1. **Connexion** : authentification **AD** uniquement (`DOMAINE\compte` complet), URL de l'organisation ; certificat
   serveur validé, ou épinglé par empreinte si l'utilisateur l'approuve (jamais « accepter tous les certificats »).
   Connexion AD avec identifiants : un CRM en authentification Windows attend le compte seul et le domaine à part, un
   CRM avec ADFS (revendications) attend `DOMAINE\compte` ; certains acceptent les deux. L'installateur lit le type
   annoncé par le CRM (WSDL de `Organization.svc`) et n'essaie que cette forme (les deux si le CRM n'annonce rien :
   chaque refus compte pour le verrouillage du compte), puis garde celle qui a marché pour
   la chaîne de connexion du portail. Les **connexions réussies sont mémorisées dans le navigateur** (adresse, type,
   domaine, compte, ClientId ou empreinte ; jamais le mot de passe ni le secret) et se réutilisent depuis une liste.
2. **Options** : URL du portail, file expéditrice, **éditeur de la solution** (liste des éditeurs modifiables du CRM),
   **formulaires principaux qui reçoivent l'onglet « Enquêtes »** (contact, compte, incident ; cochés par défaut : le
   formulaire par défaut et ceux qui l'ont déjà ; l'onglet n'est jamais retiré), données de démonstration (marquées
   `[ENQUETES-DEMO]`, code `DEMO`, supprimables). L'éditeur choisi devient propriétaire
   de la solution ; les noms techniques gardent le préfixe `inet_`. Comme le CRM exige que le préfixe d'un composant
   créé corresponde à l'éditeur de sa solution, l'installation travaille sous l'éditeur `inet`, puis attribue la solution
   à l'éditeur choisi en dernière étape (une relance la repasse d'abord sous `inet`).
3. **Plan** : ce qui sera créé ou mis à jour, avant toute action. Une organisation détectée comme **production** exige
   de taper son nom exact.
4. **Installation** (en tâche de fond, suivie en direct) : schéma, rôles et privilèges, assemblies et étapes de plugins,
   web resources, configuration (et retrait des Custom APIs et workflows d'une version précédente) ; puis génération de
   `installer-portail.ps1` qui installe le portail sur IIS et chiffre sa chaîne de connexion (mot de passe demandé à
   l'exécution).

Garanties : l'installateur **ne supprime ni ne modifie rien en dehors de la solution** ; seules les données de démo
peuvent être supprimées. Accès local uniquement, sauf `CustomerVoice:AccesDistant=true`. Export / import de solution
gérée disponibles.

---

## 6. Sécurité

- Secrets jamais en clair ni dans les journaux : chaîne du portail chiffrée (`aspnet_regiis -pef "connectionStrings"`),
  mot de passe demandé à l'exécution du script IIS. Ne jamais committer un Web.config contenant un mot de passe.
- Jetons d'enquête : aléatoires, stockés hachés (SHA-256), avec expiration ; relance = nouveau jeton.
- Le lien figure forcément dans l'e-mail envoyé : restreindre la lecture des e-mails « Concernant » une invitation.
- Les pages internes utilisent les droits CRM de l'utilisateur ; le tableau de bord respecte son périmètre.
- Rôles (Responsable, Agent, Lecteur, Portail) : chacun contient aussi la **lecture de base pour ouvrir le CRM**
  (métadonnées, application, formulaires, vues, graphiques, ressources web, utilisateurs, équipes, unités, organisation ;
  vues, graphiques et paramètres personnels au niveau Utilisateur). Un utilisateur n'a besoin d'aucun autre rôle pour
  accéder aux pages de la solution. Un privilège absent de la version du CRM est ignoré.
- Dans l'onglet « Enquêtes » d'un formulaire (questionnaire agent), la barre de navigation de la solution est masquée.
- RGPD : consentement facultatif, désinscription, demandes d'accès et d'effacement, anonymisation automatique après la
  durée de conservation.

---

## 7. Construire, tester, installer

### Construire (Windows)

Prérequis : Visual Studio 2022 / Build Tools (charges « Développement web et ASP.NET » et « Développement .NET
Desktop », packs de ciblage 4.6.2 et 4.8), Node.js et accès à nuget.org.

**Paquet de livraison depuis Visual Studio** : configuration **Release**, clic droit sur **CustomerVoice.Livraison** ›
**Générer**. Le projet compile tout en Release, publie le portail et l'installateur, et produit
`livraison\CustomerVoice-2.0-<date>.zip` : `installateur\` (avec `App_Data\paquet` : plugins et web resources),
`portail\`, `crm\plugins\`, `crm\webresources\`, `docs\`, `LISEZMOI.md`. En Debug, ce projet est ignoré.
La génération **échoue** si le `Web.config` du portail contient un mot de passe ou une chaîne chiffrée.
Sans ouvrir Visual Studio : `scripts\construire.cmd` (même résultat).

Versions SDK : `Microsoft.CrmSdk.XrmTooling.CoreAssembly` 9.1.1.65, `Microsoft.CrmSdk.CoreAssemblies` 9.0.2.60.

### Tester sans accès à NuGet

```bash
scripts/test.sh [filtre]                      # tests xUnit (net8) via un mini-exécuteur compatible
(cd src/CustomerVoice.WebResources && npm test)   # tests des web resources
scripts/build-plugins-stub.sh                 # compile les plugins contre tools/XrmStub (non déployable)
scripts/package.sh                            # paquet zip (web resources, sources, documentation)
```

### Installer

1. Lancer l'installateur (`installateur\`, ou F5 sur `CustomerVoice.Installer`) et suivre les quatre étapes.
2. Exécuter `installer-portail.ps1` en administrateur sur le serveur IIS du portail.
3. Dans **Administration**, renseigner l'URL du portail et la file expéditrice (boîte aux lettres approuvée pour l'envoi).
4. Vérifier `/sante` puis **Administration › Supervision** : le portail doit apparaître « En ligne ».

Recette : [`docs/recette.md`](docs/recette.md).

---

## 8. Documentation

- Conception v1 : `docs/superpowers/specs/2026-11-28-enquetes-conception-v1.md`
- Plan 1 (noyau CRM) : `docs/superpowers/plans/2026-11-28-enquetes-plan-1-noyau-crm.md`
- V2 lot 1 : `docs/superpowers/specs/2026-12-07-v2-lot1-design.md`, plan `docs/superpowers/plans/2026-12-07-noyau-v2.md`
- Installateur : `docs/superpowers/specs/2026-12-07-installateur-design.md`, plan `docs/superpowers/plans/2026-12-07-installateur.md`
- Tous les scénarios en diagrammes : `docs/scenarios.md`
- Schéma : `docs/schema.md` · Enregistrement : `docs/registration.md` · Recette : `docs/recette.md`
