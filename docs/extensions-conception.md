# Extensions — conception (architecture A : contrat CRM)

Statut : **proposition à valider**, 16 décembre 2026. Aucune ligne de code n'est écrite avant validation.

Une extension est **une solution Dynamics séparée**, sous l'éditeur de son auteur, qui ajoute à Enquêtes CRM des actions
de règles, des réactions aux événements, des canaux d'envoi, des types de questions ou des pages. Elle ne modifie jamais
le cœur : elle s'appuie sur un **contrat** stable et versionné, fait de trois tables et de documents JSON. Elle survit
donc aux mises à jour du cœur et fonctionne en on-premise comme en online.

## 1. Objectifs, non-objectifs, anti-objectifs

| | |
|---|---|
| **Objectifs** | 4 points d'extension : actions de règles, événements, canaux d'envoi, types de questions et pages. Un projet modèle qui permet à un développeur d'écrire sa première extension en une journée. |
| **Non-objectifs (v1)** | Pas de boutique d'extensions. Pas d'extension synchrone qui modifierait une réponse avant son enregistrement. Pas de code .NET chargé dans le portail. |
| **Anti-objectifs** | Une extension en échec ne doit **jamais** empêcher l'enregistrement d'une réponse, ni l'envoi par e-mail, ni les autres extensions. Une extension ne voit que les données que le contrat lui donne. |

## 2. Vue d'ensemble

```mermaid
flowchart LR
  subgraph Coeur[Enquêtes CRM — cœur]
    R[Réponse reçue / retour clôturé / campagne terminée] --> EV[(inet_evenement)]
    RG[Règle : action « Extension »] --> DE[(inet_demandeextension)]
    CA[Campagne : canal « Extension »] --> DE
    EX[(inet_extension : manifeste)]
  end
  subgraph Ext[Solution de l'extension — éditeur du développeur]
    P1[Plugin d'écoute] -.Create.-> EV
    P2[Plugin d'action / d'envoi] -.Create / Update statut.-> DE
    W[Web resources : questions, pages]
  end
  P2 -->|statut Traitée / Erreur| DE
  EX -->|déclare| W
  EX -->|abonnements| EV
```

Le cœur **écrit** des enregistrements. L'extension **réagit** avec ses propres plugins, enregistrés en asynchrone, ou
avec Power Automate en online, puis met à jour le statut. Les tables ne servent qu'au dialogue : rien n'appelle
directement le code de l'extension.

## 3. Le contrat

### 3.1 `inet_extension` — le manifeste

Un enregistrement par extension installée, créé depuis **Administration › Extensions** (import du fichier
`manifeste.json` de l'extension). Désactiver l'enregistrement coupe l'extension : plus d'événements, plus de demandes,
plus de scripts chargés.

| Colonne | Type | Rôle |
|---|---|---|
| `inet_code` | Texte 50, unique | Préfixe des codes de l'extension, par exemple `teams` |
| `inet_name`, `inet_version`, `inet_auteur` | Texte | Affichage |
| `inet_active` | Oui/Non | Interrupteur |
| `inet_manifeste` | Multiligne 100 000 | Le manifeste JSON complet (ci-dessous), validé à l'import |

```json
{
  "contrat": 1,
  "code": "teams",
  "nom": { "fr": "Notifications Teams", "ar": "إشعارات Teams", "en": "Teams notifications" },
  "version": "1.0.0",
  "evenements": ["reponse.recue", "retour.cloture"],
  "actions": [{
    "code": "teams.notifier",
    "libelle": { "fr": "Notifier un canal Teams", "ar": "…", "en": "Notify a Teams channel" },
    "parametres": [
      { "nom": "webhook", "libelle": { "fr": "Adresse du webhook" }, "type": "texte", "obligatoire": true, "secret": true },
      { "nom": "mention", "libelle": { "fr": "Mentionner" }, "type": "texte" }
    ]
  }],
  "canaux": [{ "code": "teams.sms", "libelle": { "fr": "SMS" }, "champContact": "mobilephone" }],
  "questions": [{ "type": "smileys", "script": "teams_/questions/smileys.js" }],
  "pages": [{ "titre": { "fr": "Tableau Teams" }, "webresource": "teams_/pages/tableau.html", "icone": "chart", "roles": ["Responsable"] }]
}
```

Règles de validation à l'import : codes en minuscules préfixés par `code.` ; web resources sous le préfixe de l'éditeur
de l'extension et présentes dans le CRM ; `contrat` connu du cœur ; types de paramètres `texte`, `nombre`, `choix`,
`booleen`. Un paramètre `secret` n'est jamais réaffiché ni journalisé (voir 6).

### 3.2 `inet_evenement` — ce qui s'est passé

Écrit par le cœur **seulement pour les types auxquels au moins une extension active est abonnée**. Il n'y a donc aucun
coût sans extension.

| Type (`inet_type`) | Écrit par | Lien principal |
|---|---|---|
| `reponse.recue` | Plugin de réponse | `inet_reponse` |
| `retour.cree`, `retour.cloture` | Plugin des retours | `inet_retour` |
| `campagne.terminee` | Planificateur (portail) | `inet_campagne` |
| `invitation.desinscription` | Portail | `inet_contact` |

Colonnes : `inet_type`, `inet_contrat` (1), `inet_donnees` (JSON ci-dessous), recherches vers l'enquête, la réponse, le
contact, le retour, la campagne, `inet_dateevenement`. L'extension s'abonne par un plugin **asynchrone** sur la
création de `inet_evenement`, filtré sur `inet_type` dans le code (la classe de base s'en charge).

```json
{ "contrat": 1, "type": "reponse.recue", "date": "2026-12-16T09:12:00Z",
  "enquete": { "id": "…", "code": "SAT-INTERV", "nom": "Satisfaction intervention" },
  "reponse": { "id": "…", "langue": "fr", "canal": "email", "nps": 3, "csat": null, "ces": null,
               "valeurs": { "q:nps": 3, "q:commentaire": "Technicien en retard" } },
  "contact": { "id": "…" } }
```

Le contact n'est donné que par son identifiant : l'extension lit ce dont elle a besoin avec ses propres droits.
Conservation : 30 jours, puis suppression par la tâche d'anonymisation existante.

### 3.3 `inet_demandeextension` — ce que le cœur demande

| Colonne | Rôle |
|---|---|
| `inet_code` | Code de l'action ou du canal, par exemple `teams.notifier` |
| `inet_type` | 1 Action de règle, 2 Envoi d'invitation |
| `inet_parametres` | JSON des paramètres saisis dans la règle (les secrets sont chiffrés, voir 6) |
| `inet_contexte` | JSON : comme un événement, plus pour un envoi `lien`, `lienDesinscription`, `langue`, `destinataire` (la valeur du `champContact`), `objet`, `texte` |
| `inet_statut` | 1 À traiter, 2 Traitée, 3 Erreur, 4 Abandonnée |
| `inet_message`, `inet_tentatives`, `inet_resultat` | Retour de l'extension (message d'erreur, nombre d'essais, identifiant externe) |
| Recherches | Règle, réponse, contact, invitation, extension |

Cycle : le cœur crée la demande « À traiter » → le plugin de l'extension (asynchrone, sur la création **et** sur la
mise à jour de `inet_statut`) la traite → il passe la demande à « Traitée » ou « Erreur ». Le bouton **Relancer**
d'Administration › Extensions repasse une demande en erreur à « À traiter ». Au bout de 3 erreurs, la demande passe à
« Abandonnée ».

Pour un envoi, la classe de base met aussi l'invitation à jour : « Envoyée » ou « Échec d'envoi ». Ainsi, les
compteurs de campagne, les relances et l'anti-sollicitation fonctionnent comme pour l'e-mail.

## 4. Les quatre points d'extension

| Besoin | Côté cœur (à construire) | Côté extension |
|---|---|---|
| **Actions de règles** | Type d'action 5 « Extension » sur `inet_regle`, avec `inet_codeextension` et `inet_parametresextension`. L'écran des règles construit le formulaire à partir des `parametres` du manifeste. Le moteur crée une demande au lieu d'exécuter l'action. | Plugin sur `inet_demandeextension`, type 1 |
| **Événements** | Écriture des `inet_evenement` aux 5 moments du tableau 3.2, si un abonné existe | Plugin ou flux sur la création de `inet_evenement` |
| **Canaux d'envoi** | Canal 3 « Extension » + `inet_codecanal` sur la campagne et l'invitation. Le planificateur prépare le jeton et le lien comme pour l'e-mail, puis crée une demande de type 2 au lieu de l'e-mail. Les relances utilisent le même canal. | Plugin sur `inet_demandeextension`, type 2 : appel de la passerelle SMS ou WhatsApp |
| **Types de questions** | L'éditeur, l'aperçu, le questionnaire agent et le **portail** chargent les scripts déclarés, qui enregistrent leur type de question SurveyJS. Le portail sert ces scripts à `/survey/ext/{nom}`, lus dans le CRM par le SDK, uniquement s'ils sont déclarés par une extension active. | Web resource JS, avec `ComponentCollection` ou un rendu personnalisé de SurveyJS |
| **Pages** | Le menu de l'application ajoute les pages déclarées, filtrées par rôle. Elles s'ouvrent dans le cadre commun (barre, thème, langue). | Web resource HTML qui utilise `ui.js` publié par le cœur |

## 5. Le projet modèle

Une solution Visual Studio séparée, `extensions/CustomerVoice.Extensions.sln`, que le développeur copie :

| Projet | Contenu |
|---|---|
| `CustomerVoice.Extensions.Sdk` (projet partagé, sources) | Classes de base `ExtensionActionPlugin`, `ExtensionCanalPlugin` et `EcouteurEvenementPlugin` : lecture et validation du JSON, filtrage par code et type, statuts, tentatives, journal, déchiffrement des secrets. Ce sont des sources partagées : une seule DLL signée, comme l'exige le bac à sable des plugins. |
| `Modele.Plugins` (net462, signé) | 3 exemples : action `modele.teams` (webhook Teams), canal `modele.sms` (passerelle simulée qui écrit dans le journal), écouteur `retour.cloture` (ajoute une note au contact) |
| `Modele.WebResources` | Question `smileys` (5 visages) et une page d'exemple |
| `Modele.Tests` | Tests des exemples avec un faux service CRM, sur le même modèle que les tests du cœur |
| `manifeste.json`, `LISEZMOI.md` | Le manifeste d'exemple et le guide « Écrire une extension » : contrat, enregistrement des étapes (asynchrone, utilisateur d'exécution), export de la solution, import du manifeste |

## 6. Sécurité et RGPD

- **Activation** : seul un administrateur (rôle Responsable) importe et active une extension. Un script de question
  s'exécute sur le portail public : l'écran d'import le dit en clair.
- **Secrets** : un paramètre `secret` (clé d'API, webhook) est chiffré dans la règle (AES, clé propre à
  l'organisation dans `inet_configuration`) et n'est jamais réaffiché. Seule la classe de base le déchiffre, dans le
  plugin. Limite : la clé est lisible par qui lit la configuration ; cela protège de l'affichage et des journaux, pas
  d'un administrateur du CRM.
- **Droits** : nouveau privilège de lecture des tables du contrat pour les rôles d'exécution des extensions ; le rôle
  Portail n'y a pas accès, sauf la création d'événements.
- **RGPD** : événements et demandes sont supprimés après 30 jours, et anonymisés tout de suite à l'effacement d'un
  contact. Ils entrent dans l'export du droit d'accès.
- **Supervision** : Administration › Supervision affiche le nombre de demandes en erreur ou abandonnées, par extension.

## 7. Versionnement du contrat

Chaque document porte `"contrat": 1`. On peut ajouter un champ sans changer de version. Retirer ou changer le sens
d'un champ crée la version 2. Le cœur écrit alors les deux versions pendant au moins une version majeure, et le
manifeste dit quelle version l'extension lit. Le contrat est décrit dans `docs/extensions-contrat.md` et testé : les
JSON produits par le cœur sont comparés à des exemples de référence.

## 8. Découpage proposé

| Lot | Contenu | Livrable vérifiable |
|---|---|---|
| 1 | Tables du contrat, manifeste, Administration › Extensions, actions de règles, événements, supervision | Une règle « Extension » crée une demande ; un plugin d'essai la passe à « Traitée » |
| 2 | Canaux d'envoi (campagne, invitation, relances) | Une campagne « SMS simulé » envoie, compte et relance |
| 3 | Types de questions (éditeur, aperçu, agent, portail) et pages du menu | La question « smileys » marche partout, y compris sur le portail en arabe |
| 4 | Projet modèle, guide, tests | Un développeur suit le guide et installe l'extension modèle sur dev |

## 9. Choix faits par défaut (à confirmer ou corriger)

1. **Installation d'une extension** : la solution s'importe comme toute solution Dynamics, puis le manifeste s'importe dans
   Administration › Extensions. L'installateur ne gère pas encore les extensions (possible en lot 5).
2. **Conservation** des événements et des demandes : 30 jours.
3. **Asynchrone uniquement** : pas de plugin d'extension synchrone sur les tables du cœur.
4. **Préfixe des codes** = `inet_code` du manifeste, unique dans l'organisation.
