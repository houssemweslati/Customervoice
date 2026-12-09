# Installateur Enquêtes CRM — Conception v1

*Rédigé le 07/12/2026. S'appuie sur la conception « Enquêtes CRM v1 » et sur le noyau CRM (plan 1).*

## 1. Intention

Installer, ou mettre à jour, la solution Enquêtes CRM dans n'importe quel Dynamics 365 CE (on-premise v9.0/9.1 ou online) depuis **une petite application Windows** : on saisit les paramètres de connexion, l'application vérifie, montre ce qu'elle va faire, installe tout, puis peut charger un **jeu de données de démonstration**.

Pourquoi : aucune solution CRM n'a encore pu être exportée (les tables n'existent dans aucun CRM), et le produit sera déployé chez plusieurs clients, on-prem et cloud. Un installateur rejouable remplace la création manuelle (`docs/schema.md`) et l'enregistrement manuel des plugins (`docs/registration.md`).

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs**
- Connexion à tous les modes : AD (compte courant ou identifiants), IFD/ADFS, OAuth (Microsoft Entra ID, avec MFA), secret client, certificat, chaîne de connexion libre.
- Vérifications avant installation : version du CRM, on-prem ou online, droits suffisants, ce qui existe déjà.
- Aperçu de ce qui sera créé, mis à jour ou laissé tel quel, puis installation avec progression et journal.
- **Rejouable** : sur un CRM déjà équipé, l'installateur complète ou met à jour ce qui manque et ne recrée rien.
- Tout ce qu'il crée est rangé dans la solution non gérée « EnquetesCRM » : on peut ensuite exporter une solution gérée.
- **Données de démo** à la demande, clairement marquées, et **supprimables** en un clic.

**Non-objectifs (v1)**
- Déployer le portail public (plan 2) ; les web resources de l'éditeur et du questionnaire agent (plans 3 et 4) seront ajoutées à l'installateur quand elles existeront.
- Désinstaller la solution elle-même (seules les données de démo sont supprimables).

**Anti-objectifs** : ce serait un échec même si ça fonctionne techniquement si…
- l'installateur supprime ou modifie une donnée client, ou un composant qui n'appartient pas à la solution ;
- il s'exécute sur une production sans confirmation explicite ;
- un mot de passe ou un secret est enregistré en clair sur le poste ;
- les données de démo se mélangent aux vraies données sans pouvoir être retirées.

## 3. Contraintes

- **WPF .NET Framework 4.8**, avec `Microsoft.CrmSdk.XrmTooling.CoreAssembly` (`CrmServiceClient`) : c'est la seule bibliothèque qui gère à la fois AD, IFD, OAuth, secret client et certificat. Le client .NET 8 (`Dataverse.Client`) ne gère pas l'AD de l'on-prem.
- Uniquement des API disponibles en on-prem 9.0 **et** en online (pas d'API personnalisée, ni de variables d'environnement, ni de paquets de plugins).
- L'assembly `CustomerVoice.Plugins.dll` (plan 1) est **embarqué** dans l'installateur : une version d'installateur = une version de plugins.
- Les opérations sur les métadonnées sont lentes en on-prem : délai d'attente porté à 10 minutes, et publication groupée à la fin.

## 4. Approches envisagées

| | Approche | Avantages | Inconvénients |
|---|---|---|---|
| **A** ✅ | L'application crée tout par l'API du CRM, à partir d'un schéma décrit dans le code | Rien à préparer, même code on-prem et cloud, rejouable, solution exportable ensuite | Plus de code : le schéma entier est décrit dans l'application |
| B | Import d'une solution .zip prête | Standard, simple | Le schéma doit d'abord être créé à la main dans un CRM de dev ; une solution exportée du cloud ne s'importe pas en on-prem |
| C | Script PowerShell | Rapide | Moins agréable pour les clients, connexions AD et IFD pénibles |

**Choix : A**, retenu par le demandeur.

## 5. Ce que l'installateur fait

### 5.1 Parcours (assistant en 6 étapes)

1. **Connexion** : mode, URL ou serveur, organisation, identifiants (ou secret, ou certificat) ; « Tester la connexion ». Mémorisation facultative du profil, secret chiffré avec DPAPI (utilisateur Windows courant).
2. **Vérifications** : version et type (on-prem ou online), nom de l'organisation, droits de l'utilisateur (Administrateur système ou Personnalisateur), présence d'une installation antérieure et de sa version. Si le nom de l'organisation contient « prod », ou si l'utilisateur coche « production » : confirmation en recopiant le nom de l'organisation.
3. **Options** : URL du portail, file d'attente expéditrice (choisie dans une liste), langues par défaut, données de démo (case à cocher).
4. **Plan** : liste lisible des actions (à créer, à mettre à jour, déjà à jour), exportable.
5. **Installation** : progression par étape, journal en direct ; arrêt propre en cas d'erreur (ce qui est fait reste fait, et une relance reprend).
6. **Résultat** : récapitulatif, lien vers le CRM, journal exportable.

Un second écran, « Données de démo », permet de les charger ou de les supprimer plus tard.

```
┌ Installateur Enquêtes CRM ───────────────────────────────────────────┐
│ ① Connexion  ② Vérifications  ③ Options  ④ Plan  ⑤ Installation ⑥ │
│ Mode : [ AD — identifiants ▾ ]                                        │
│ Serveur : [ https://crm.client.local ]  Organisation : [ CLIENTORG ]   │
│ Domaine : [ CLIENT ]  Utilisateur : [ admin.crm ]  Mot de passe [••••] │
│ [ ] Mémoriser ce profil (mot de passe chiffré)                         │
│                                   [ Tester la connexion ]  [ Suivant ] │
└───────────────────────────────────────────────────────────────────────┘
```

### 5.2 Étapes d'installation, dans l'ordre

1. **Éditeur de solutions et solution** « EnquetesCRM » : créés s'ils n'existent pas.
2. **Schéma** : 10 tables, colonnes, groupes d'options, relations, clés alternatives (`jetonhash` ; `regle`+`reponse`), activités activées sur l'invitation. Chaque élément est comparé à l'existant : créé s'il manque, mis à jour si sa longueur ou son libellé diffère, jamais supprimé.
3. **Publication** des personnalisations.
4. **Plugins** : assembly créé ou mis à jour (isolation Sandbox, stockage Database), types de plugins, puis étapes (message, table, phase, mode, colonnes filtrées) rapprochées de l'existant par nom.
5. **Rôles de sécurité** : Enquêtes – Responsable, Agent, Lecteur et Portail, avec leurs privilèges.
6. **Configuration** : enregistrement `configuration` unique (URL du portail, file expéditrice).
7. **Contrôle final** : relecture des métadonnées et des étapes ; un rapport OK ou KO par élément.
8. *(si coché)* **Données de démo**.

### 5.3 Changement apporté au noyau (plan 1)

L'action personnalisée `PublierEnquete` est **remplacée** par une colonne `demandepublication` (oui/non) sur l'enquête. Le plugin de publication s'exécute en synchrone sur sa mise à jour, publie, puis remet la valeur à « non ». Une publication refusée affiche ses erreurs à l'utilisateur comme avant. Raison : une action ne se crée pas de façon fiable par l'API en on-prem 9.0.

## 6. Données de démonstration

But : un CRM vide montre en 5 minutes tout le parcours, des tableaux de bord remplis jusqu'aux incidents créés par les règles.

- **Enquête** « Satisfaction après intervention » en français, arabe et anglais, publiée : note étoiles (CSAT), NPS, motifs (choix multiple, affichés si note ≤ 2), commentaire.
- **Règles** : note ≤ 2 → incident (file Qualité si elle existe) ; NPS ≤ 6 → tâche de rappel ; motif « délai » → notification à l'utilisateur qui installe.
- **40 contacts fictifs** (prénoms et noms tunisiens), sans e-mail réel : adresses en `@exemple.invalid`, ce qui empêche tout envoi.
- **Environ 300 réponses** réparties sur 12 mois (dates fixées via `overriddencreatedon`), 2/3 e-mail et 1/3 téléphone. Le NPS progresse au fil des mois, de +18 à +32. Les commentaires sont en français et en arabe (dont le dialecte tunisien).
- Les réponses sont créées au statut Terminée : **les vrais plugins** calculent les scores et déclenchent les règles. Seules les 30 réponses les plus récentes déclenchent des actions, pour ne pas inonder le CRM d'incidents ; les plus anciennes sont créées avec leurs scores, sans exécution des règles.
- **Marquage** : l'enquête de démo porte le code `DEMO` ; chaque contact de démo porte le marqueur `[ENQUETES-DEMO]` dans sa description.
- **Suppression** : l'installateur supprime, dans l'ordre, les journaux, réponses, invitations, règles, questions et versions de l'enquête `DEMO`, l'enquête elle-même, puis les incidents et tâches des contacts marqués, puis ces contacts. Il ne supprime **jamais** rien qui ne porte pas ces marqueurs.

## 7. Architecture du code

```
src/Enquetes.Installer/            WPF .NET Framework 4.8 (MVVM)
  Views/        Connexion, Vérifications, Options, Plan, Installation, Résultat, Démo
  ViewModels/
src/Enquetes.Installer.Core/       .NET Framework 4.8, sans interface (testable)
  Connection/   ConnectionProfile → chaîne CrmServiceClient ; stockage DPAPI
  Schema/       SchemaManifest : description déclarative des tables, colonnes, choix, relations, clés
  Provisioning/ Diff (existant ↔ manifeste) → Plan → exécution idempotente, étape par étape
  Plugins/      enregistrement de l'assembly embarqué et des étapes
  Security/     rôles et privilèges
  Demo/         génération déterministe (graine fixe) et suppression par marqueurs
  Reporting/    journal, rapport de contrôle
tests/Enquetes.Installer.Core.Tests/  tests du diff, du plan, de la génération et de la suppression de la démo (service CRM simulé)
```

- Le **manifeste de schéma** devient la source de vérité des noms : `Fields.cs` des plugins et `docs/schema.md` en sont tirés, ou vérifiés contre lui par un test.
- Le préfixe d’éditeur `inet_` est **une constante** du manifeste.

## 8. Critères de réussite

- Sur un CRM on-prem 9.0 vierge comme sur un environnement online vierge, l'installation complète passe sans intervention manuelle, en moins de 15 minutes.
- Relancer l'installateur sur le même CRM annonce « déjà à jour » partout et ne modifie rien.
- Avec la démo : tableaux de bord remplis, incidents de démo visibles, puis suppression complète, sans laisser d'enregistrement marqué.
- La recette du noyau (`docs/recette.md`) passe sur le CRM installé.

## 9. Décidé et laissé au développeur

**Décidé par le demandeur** : petite application qui prend les paramètres de connexion et fait tout ; approche A ; jeu de données de démo ; **préfixe d’éditeur `inet_`** (remplace le provisoire `new_` partout, plugins compris). Conception validée le 07/12/2026.

**Mes choix (à vérifier)** : WPF .NET Framework 4.8 avec `CrmServiceClient` ; action `PublierEnquete` remplacée par une colonne déclencheur ; démo marquée et supprimable, emails en `.invalid`, règles déclenchées sur les 30 réponses les plus récentes seulement ; confirmation renforcée pour les organisations de production ; secrets en DPAPI.

**Laissé au développeur** : bibliothèque MVVM, mise en forme du journal, découpage exact des classes du manifeste.
