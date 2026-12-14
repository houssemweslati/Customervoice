# Enquêtes CRM — tous les scénarios

Chaque diagramme décrit un scénario de bout en bout : qui agit, dans quelle page ou quel composant, et ce qui est écrit dans le CRM.

## 1. Vue d'ensemble : le cycle d'une enquête

```mermaid
flowchart LR
  I["Installer et configurer<br/>(installateur, Administration)"] --> C["Concevoir et publier<br/>(Éditeur, Règles)"]
  C --> D{"Diffuser"}
  D -->|campagne e-mail| E["Invitations personnelles<br/>(portail, toutes les minutes)"]
  D -->|lien permanent / QR| Q["Réponses anonymes<br/>(agence, affiche)"]
  D -->|téléphone| A["Questionnaire agent<br/>(fiche Incident ou Contact)"]
  E --> R["Réponse"]
  Q --> R
  A --> R
  R --> S["Scores NPS, CSAT, CES<br/>et règles"]
  S -->|note basse| T["Retour à traiter<br/>(délai, escalade, cause racine)"]
  T -->|clôture| F["Enquête de suivi"]
  F --> R
  S --> P["Tableau de bord"]
  T --> P
  R -.->|conservation dépassée| G["Anonymisation RGPD"]
```

## 2. Installation et configuration

```mermaid
flowchart TD
  A["Construire la solution<br/>(scripts\\construire.cmd)"] --> B["Installateur — 1. Connexion<br/>AD : DOMAINE\\compte"]
  B --> C["2. Options<br/>URL du portail, file expéditrice, démo"]
  C --> D["3. Plan<br/>ce qui sera créé, rien n'est écrit"]
  D --> X{"Organisation de production ?"}
  X -->|oui| Y["Recopier le nom exact"] --> E
  X -->|non| E["4. Installation<br/>tables, rôles, plugins, workflows,<br/>web resources, application"]
  E --> F["Générer installer-portail.ps1"]
  F --> G["Serveur IIS : site HTTPS, pool,<br/>chaîne de connexion chiffrée"]
  G --> H["Administration › Configuration<br/>URL du portail, langue, consentement"]
  H --> I["Approuver la boîte aux lettres<br/>de la file expéditrice"]
  I --> J["Attribuer les rôles<br/>Responsable, Agent, Lecteur, Portail"]
  J --> K["Supervision : « En ligne »"]
```

## 3. Concevoir et publier une enquête

```mermaid
sequenceDiagram
  actor Resp as Responsable
  participant Ed as Éditeur (web resource)
  participant CRM as CRM (tables inet_*)
  participant Pub as PublishSurveyPlugin
  Resp->>Ed: Nouvelle enquête (ou modèle, ou duplication)
  Ed->>CRM: Create inet_enquete (Brouillon)
  Resp->>Ed: Questions, logique, thème, traductions fr/ar/en
  Ed->>CRM: Create/Update inet_question, inet_optionreponse
  Resp->>Ed: Règles (SI note ≤ … ALORS …)
  Ed->>CRM: Create inet_regle
  Resp->>Ed: Publier
  Ed->>CRM: inet_demandepublication = oui (ou inet_PublierEnquete en ligne)
  CRM->>Pub: Update inet_enquete (pré-opération)
  Pub->>Pub: Contrôles (libellés de chaque langue, clés, conditions)
  Pub->>CRM: Create inet_enqueteversion (définition SurveyJS figée)
  Pub-->>Ed: Enquête « Publiée · version n »
```

## 4. Campagne par e-mail

```mermaid
sequenceDiagram
  actor Resp as Responsable
  participant Pg as Page Campagnes
  participant CRM as CRM
  participant Port as Portail (minuteur 1 min)
  participant Inv as InvitationPlugin
  participant Mail as Boîte aux lettres
  actor Cli as Client
  Resp->>Pg: Nouvelle campagne : enquête, vue, canaux, date, plage, relances
  Pg->>Pg: Vue « Mes … » figée sur l'utilisateur, contacts actifs comptés
  alt la vue ne renvoie aucun contact
    Pg-->>Resp: Planification refusée
  else
    Pg->>CRM: inet_campagne Planifiée (FetchXML figé)
  end
  loop toutes les minutes
    Port->>CRM: Campagnes Planifiées / En cours échues
    Port->>CRM: Contacts de la vue (dans la plage horaire)
    Port->>CRM: Create inet_invitation (lot de 50)
    CRM->>Inv: Pré-opération : jeton haché, expiration, variables
    alt désinscrit, sans consentement ou sollicité récemment
      Inv->>CRM: Invitation « Ignorée » + motif, pas d'e-mail
    else
      CRM->>Inv: Post-opération : e-mail depuis le modèle avec le lien
      Inv->>Mail: SendEmail
      Mail-->>Cli: E-mail « Votre avis compte »
    end
    Port->>CRM: Relances J+n (nouveau jeton), compteurs, fin de campagne
  end
  Note over Port,CRM: Erreur (vue vide, droits, CRM injoignable) → Administration › Supervision
```

## 5. Réponse du client par lien personnel

```mermaid
sequenceDiagram
  actor Cli as Client
  participant Port as Portail /survey/{jeton}
  participant CRM as CRM
  participant Rc as ResponseCompletedPlugin
  Cli->>Port: Ouvre le lien (e-mail)
  Port->>CRM: Invitation par hash du jeton
  alt jeton inconnu, expiré ou déjà répondu
    Port-->>Cli: Page d'état (lien invalide, expiré, déjà répondu)
  else lien valide
    Port->>CRM: Invitation « Ouverte »
    Port-->>Cli: Version publiée dans sa langue (arabe de droite à gauche)
    Cli->>Port: Pages suivantes
    Port->>CRM: inet_reponse Partielle
    Cli->>Port: Terminer
    Port->>CRM: inet_reponse Terminée + inet_reponsequestion
    CRM->>Rc: Post-opération asynchrone
    Rc->>CRM: Scores NPS / CSAT / CES, invitation « Répondue »
    Rc->>CRM: Règles vraies → actions (une seule fois par réponse)
    Port-->>Cli: Message de fin (selon la note)
  end
  Note over Port: CRM injoignable → réponse gardée dans la file locale, rejouée plus tard
```

## 6. Lien permanent et QR code (réponses anonymes)

```mermaid
sequenceDiagram
  actor Resp as Responsable
  participant Pg as Page Campagnes
  actor Cli as Client en agence
  participant Port as Portail /survey/q/{code}
  participant CRM as CRM
  Resp->>Pg: Lien permanent et QR code
  Pg-->>Resp: URL + QR (SVG à imprimer)
  Cli->>Port: Scanne le QR code
  Port->>CRM: Enquête par code, version publiée
  Port-->>Cli: Questionnaire
  Cli->>Port: Terminer (anti-robot, limite de débit par IP)
  Port->>CRM: inet_reponse sans contact
  Note over CRM: Compte dans les indicateurs, ne crée pas de retour à traiter
```

## 7. Questionnaire agent au téléphone

```mermaid
sequenceDiagram
  actor Ag as Agent
  participant Q as Questionnaire agent
  participant CRM as CRM
  actor Cli as Client
  Ag->>Q: Ouvre depuis une fiche Incident ou Contact (ou recherche le client)
  Q->>CRM: Contact, incident, enquêtes publiées
  Q-->>Ag: Avertissement si désinscrit ou déjà sollicité
  Ag->>Cli: Appelle le client
  alt client injoignable ou refuse
    Ag->>Q: « Client injoignable » / « Le client refuse »
    Q->>CRM: Invitation Téléphone « Injoignable » / « Refus »
  else le client répond
    Ag->>Q: Choisit l'enquête et la langue, saisit les réponses
    Q->>CRM: Invitation Téléphone + inet_reponse Terminée (agent = utilisateur)
    Note over CRM: Mêmes scores et mêmes règles que par le portail
  end
```

## 8. Règles et retours à traiter

```mermaid
stateDiagram-v2
  [*] --> Nouveau: règle « Retour à traiter »<br/>(attribution, échéance)
  Nouveau --> EnCours: l'agent prend en charge
  EnCours --> ClientRappele: client rappelé
  Nouveau --> ClientRappele
  ClientRappele --> Cloture: cause racine obligatoire
  EnCours --> Cloture: cause racine obligatoire
  Nouveau --> Escalade: échéance dépassée<br/>(portail, chaque minute)
  EnCours --> Escalade: échéance dépassée
  Escalade --> EnCours: superviseur réattribue
  Cloture --> [*]
  Cloture --> Suivi: « Envoyer l'enquête de suivi »
  Suivi --> [*]: note de suivi enregistrée
  state "En cours" as EnCours
  state "Client rappelé" as ClientRappele
  state "Clôturé" as Cloture
  state "Escaladé" as Escalade
  state "Enquête de suivi" as Suivi
```

Les autres actions de règle créent un incident, une tâche ou une notification, au lieu d'un retour à traiter.

## 9. Cycle de vie d'une invitation

```mermaid
stateDiagram-v2
  [*] --> Creee: campagne, agent ou API
  Creee --> Ignoree: désinscrit, sans consentement,<br/>sollicité récemment
  Creee --> Envoyee: e-mail envoyé
  Envoyee --> Rebond: adresse en échec
  Envoyee --> Ouverte: lien ouvert
  Envoyee --> Envoyee: relance J+n (nouveau jeton)
  Ouverte --> Repondue: réponse terminée
  Envoyee --> Expiree: validité dépassée
  Ouverte --> Expiree: validité dépassée
  Creee --> Injoignable: appel sans réponse
  Creee --> Refus: le client refuse
  state "Créée" as Creee
  state "Ignorée" as Ignoree
  state "Envoyée" as Envoyee
  state "Répondue" as Repondue
  state "Expirée" as Expiree
```

## 10. Pilotage

```mermaid
flowchart LR
  U["Utilisateur<br/>(droits CRM)"] --> T["Tableau de bord<br/>période, enquête, canal, agence"]
  T --> K["Indicateurs<br/>NPS, CSAT, CES, taux de réponse,<br/>retours ouverts, traités dans le délai"]
  T --> M["NPS par mois"]
  T --> N["Répartition promoteurs / passifs / détracteurs"]
  T --> A["Tableau par agence"]
  K -.-> X["Seul le périmètre de sécurité<br/>de l'utilisateur est compté"]
```

## 11. RGPD, désinscription et anonymisation

```mermaid
flowchart TD
  C1["Client : lien « Se désinscrire »"] --> D1["Portail : confirmation"] --> D2["Contact désinscrit<br/>→ futures invitations « Ignorées »"]
  C2["Demande d'accès ou d'effacement"] --> A1["Administration › Demandes RGPD"]
  A1 -->|accès| A2["Export des données du contact"]
  A1 -->|effacement| A3["Réponses anonymisées + désinscription<br/>(les notes restent dans les statistiques)"]
  P["Portail, chaque minute"] --> A4["Anonymisation automatique<br/>après la durée de conservation"]
  A3 --> J["Journal d'audit"]
  A4 --> J
```

## 12. Supervision et incidents

```mermaid
sequenceDiagram
  participant Port as Portail (minuteur 1 min)
  participant File as File locale (App_Data)
  participant CRM as CRM
  actor Adm as Administrateur
  loop toutes les minutes
    Port->>File: Rejouer les réponses en attente
    File->>CRM: Envoi des réponses gardées
    Port->>CRM: Campagnes, relances, expirations, escalades, anonymisation
    Port->>CRM: Supervision : dernier passage, version, file, dernière erreur
  end
  Adm->>CRM: Administration › Supervision
  alt dernier passage < 5 min et aucune erreur
    CRM-->>Adm: « En ligne »
  else
    CRM-->>Adm: « Hors ligne » ou texte de la dernière erreur (diagnostic)
  end
```
