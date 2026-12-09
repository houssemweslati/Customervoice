# CustomerVoice (Enquêtes CRM) 2.0 — paquet d'installation

Équivalent de Dynamics 365 Customer Voice pour Dynamics 365 CE **on-premise 9.x** et **online**. Préfixe `inet_`.

## Contenu

| Dossier | Contenu |
|---|---|
| `crm/webresources/` | Les 8 web resources (`inet_/enquetes/*.html` et `*.js`), prêtes à déposer |
| `crm/plugins/` | `CustomerVoice.Plugins.dll` et `CustomerVoice.Workflows.dll` après compilation |
| `portail/` | Portail public ASP.NET MVC 5 (.NET Framework 4.8) publié, après compilation |
| `installateur/` | Installateur web ASP.NET MVC 5 publié (paquet inclus dans `App_Data\paquet`), après compilation |
| `sources/` | `CustomerVoice.sln` : Shared (.shproj), Plugins, Workflows, WebResources, Portal, Installer, tests |
| `docs/` | Schéma, enregistrement des plugins, recette, conception |

## 1. Compiler (une fois, sous Windows)

Sur un poste avec Visual Studio 2022+ ou les Build Tools (charges « Développement web et ASP.NET » et « .NET desktop »,
packs de ciblage 4.6.2 et 4.8), Node.js et l'accès à nuget.org :

```
sources\scripts\construire.cmd
```

Les DLL vont dans `crm\plugins\`, le portail publié dans `portail\`, l'installateur web dans `installateur\` (avec le paquet).
Le code commun (domaine, accès CRM) est un **projet partagé** compilé dans chaque DLL : aucun ILMerge.

## 2. Installer dans le CRM (installateur web)

1. Créer dans IIS un site ou une application pointant sur `installateur\` : pool .NET 4.0 intégré, authentification
   anonyme (pas d'authentification Windows). Par défaut l'installateur ne répond qu'au serveur lui-même : l'ouvrir dans un
   navigateur sur ce serveur, ou mettre `CustomerVoice:AccesDistant` à `true` dans le `Web.config` (réseau interne, le temps
   de l'installation).
2. Ouvrir le site dans le navigateur, avec un compte **Administrateur système** du CRM :
   1. **Connexion** par le SDK CRM (`CrmServiceClient`, comme les autres applications .NET) : on-prem AD (domaine,
      utilisateur, mot de passe — l'URL peut ne pas nommer l'organisation) ou compte du pool IIS ; online : utilisateur et
      mot de passe, secret client ou certificat. Le mot de passe n'est ni enregistré ni journalisé. Un certificat HTTPS
      interne non reconnu est affiché et peut être approuvé par son empreinte.
   2. **Options** : URL publique du portail, file expéditrice, onglets, démo. Une organisation
      dont le nom ou l'URL contient « prod » exige de recopier son nom.
   3. **Plan** : tout ce qui sera créé ou mis à jour. Rien n'est jamais supprimé ni rétréci ; un conflit est signalé et laissé tel quel.
   4. **Installation** (suivie en direct) : solution et éditeur `inet`, tables, colonnes, plugins et étapes, Custom APIs (online),
      activités de workflow, rôles, web resources, formulaires, application, audit, configuration. En cas d'erreur, relancer :
      l'installation reprend sans rien refaire. Mise à jour de version : relancer avec le nouveau paquet.
   5. **Terminé** :
      - **Portail IIS** : télécharger `installer-portail.ps1`, le placer à côté du dossier `portail\` et le lancer **en
        administrateur** sur le serveur web. Il copie le site (sans écraser `App_Data` ni un `Web.config` existant), demande
        le mot de passe de l'utilisateur CRM du portail (par défaut celui de l'installateur), l'écrit puis **chiffre** la chaîne de connexion, crée le pool (toujours démarré),
        le site HTTPS (SNI), lie le certificat et donne au pool l'accès à `App_Data`. Vérifier ensuite `https://<hôte>/sante`.
      - **Solution gérée** : exporter la solution `EnquetesCRM` gérée, l'importer en recette/production.
      - Supprimer la démo si besoin (seuls les enregistrements marqués sont supprimés).

## 3. Planification

Créer dans le CRM un workflow système récurrent « Enquêtes · planificateur » (toutes les 15 minutes, par exemple via un
workflow enfant qui se relance avec un délai) appelant les activités **Traiter les campagnes**, **Expirer les invitations**,
**Escalader les retours** et **Anonymiser les réponses**. Les activités **Envoyer une enquête**, **Relancer une invitation**
et **Clôturer une campagne** s'utilisent dans vos propres processus.

## Sans l'installateur

`docs/schema.md` (tables), `docs/registration.md` (étapes de plugins et activités) et `crm/webresources/LISEZMOI.md`
décrivent l'installation manuelle.
