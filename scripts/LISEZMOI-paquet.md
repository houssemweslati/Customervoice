# CustomerVoice (Enquêtes CRM) 2.0 — paquet d'installation

Équivalent de Dynamics 365 Customer Voice pour Dynamics 365 CE **on-premise 9.x** et **online**. Préfixe `inet_`.

## Contenu

| Dossier | Contenu |
|---|---|
| `crm/webresources/` | Les 8 web resources (`inet_/enquetes/*.html` et `*.js`), prêtes à déposer |
| `crm/plugins/` | `CustomerVoice.Plugins.dll` et `CustomerVoice.Workflows.dll` après compilation |
| `portail/` | Portail public ASP.NET MVC 5 (.NET Framework 4.8) publié, après compilation |
| `installateur/` | `CustomerVoice.Installer.exe` après compilation |
| `sources/` | `CustomerVoice.sln` : Shared (.shproj), Plugins, Workflows, WebResources, Portal, Installer, tests |
| `docs/` | Schéma, enregistrement des plugins, recette, conception |

## 1. Compiler (une fois, sous Windows)

Sur un poste avec Visual Studio 2022 ou les Build Tools 2022 (charge « .NET desktop »,
packs de ciblage 4.6.2, 4.7.1 et 4.8) et l'accès à nuget.org :

```
sources\scripts\construire.cmd
```

Les DLL vont dans `crm\plugins\`, le portail publié dans `portail\`, l'installateur dans `installateur\`.
Le code commun (domaine, accès CRM) est un **projet partagé** compilé dans chaque DLL : aucun ILMerge, une seule DLL
par assembly enregistrée dans le CRM.

## 2. Installer dans le CRM

Lancer `installateur\CustomerVoice.Installer.exe` avec un compte **Administrateur système** du CRM — **en tant
qu'administrateur Windows** sur le serveur web si l'on installe aussi le portail :

1. **Connexion** : on-prem en authentification AD (compte Windows courant, ou domaine/utilisateur/mot de passe) ou online (connexion interactive MFA,
   secret client, certificat). Une organisation dont le nom ou l'URL contient « prod » exige de recopier son nom.
2. **Options** : URL publique du portail, file expéditrice des e-mails, compte de service du portail, onglet sur les
   formulaires Contact et Incident, jeu de démonstration.
3. **Plan** : tout ce qui sera créé ou mis à jour. Rien n'est jamais supprimé ni rétréci ; un conflit est signalé et laissé tel quel.
4. **Installation** : solution et éditeur `inet`, tables et colonnes, plugins et étapes, Custom APIs (online),
   activités de workflow (groupe « Enquêtes CRM »), rôles, web resources, formulaires, application et plan de site,
   audit, configuration. En cas d'erreur, relancer : l'installateur reprend sans rien refaire. Mise à jour de version :
   relancer la nouvelle version, seuls les éléments changés (version ou empreinte) sont mis à jour.
5. **Terminé** :
   - **Portail IIS** : dossier, nom d'hôte, empreinte du certificat TLS, chaîne de connexion du compte de service.
     L'installateur copie les fichiers (sans écraser `App_Data` ni un `Web.config` existant), crée le pool
     (.NET 4.0 intégré, toujours démarré), le site HTTPS (SNI), lie le certificat, donne au pool l'accès à
     `App_Data` et **chiffre** la chaîne de connexion (`aspnet_regiis -pef`). Vérifier ensuite `https://<hôte>/sante`.
   - **Solution gérée** : exporter la solution `EnquetesCRM` gérée pour l'importer en recette/production
     (« Importer une solution… » ; les personnalisations non gérées existantes ne sont pas écrasées).
   - Supprimer la démo si besoin (seuls les enregistrements marqués sont supprimés).

## 3. Planification

Créer dans le CRM un workflow système récurrent « Enquêtes · planificateur » (toutes les 15 minutes, par exemple via un
workflow enfant qui se relance avec un délai) appelant les activités **Traiter les campagnes**, **Expirer les invitations**,
**Escalader les retours** et **Anonymiser les réponses**. Les activités **Envoyer une enquête**, **Relancer une invitation**
et **Clôturer une campagne** s'utilisent dans vos propres processus.

## Sans l'installateur

`docs/schema.md` (tables), `docs/registration.md` (étapes de plugins et activités) et `crm/webresources/LISEZMOI.md`
décrivent l'installation manuelle.
