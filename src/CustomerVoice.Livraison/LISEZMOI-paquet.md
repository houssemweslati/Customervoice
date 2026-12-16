# CustomerVoice (Enquêtes CRM) 2.0 — paquet d'installation

Équivalent de Dynamics 365 Customer Voice pour Dynamics 365 CE **on-premise 9.x** et **online**. Préfixe `inet_`.
Ce paquet est produit par le projet `CustomerVoice.Livraison` de la solution (voir « Produire le paquet » à la fin).

## Contenu

| Dossier | Contenu |
|---|---|
| `installateur\` | Installateur web ASP.NET MVC 5 (.NET Framework 4.8) publié, **paquet inclus** dans `App_Data\paquet` (plugins et web resources) |
| `portail\` | Portail public ASP.NET MVC 5 (.NET Framework 4.8) publié, sans mot de passe (installé par `installer-portail.ps1`) |
| `crm\plugins\` | `CustomerVoice.Plugins.dll` (net462, signée) |
| `crm\webresources\` | Les web resources `inet_/enquetes/*.html` et `*.js` |
| `docs\` | Schéma, enregistrement des plugins, recette, scénarios |

Prérequis du serveur : Windows Server avec IIS, .NET Framework 4.8, accès HTTPS au CRM. Visual Studio n'est pas nécessaire.

## 1. Installer la solution dans le CRM (installateur web)

1. Dézipper le paquet sur le serveur (par exemple `C:\CustomerVoice\`).
2. Créer dans IIS un site ou une application pointant sur `installateur\` : pool .NET 4.0 intégré, authentification
   anonyme (pas d'authentification Windows). Le pool doit pouvoir lire `installateur\App_Data\paquet`. Par défaut
   l'installateur ne répond qu'au serveur lui-même : l'ouvrir dans un navigateur sur ce serveur, ou mettre
   `CustomerVoice:AccesDistant` à `true` dans son `Web.config` (réseau interne, le temps de l'installation).
3. Ouvrir le site dans le navigateur, avec un compte **Administrateur système** du CRM :
   1. **Connexion** par le SDK CRM (`CrmServiceClient`) : on-prem AD (domaine, `DOMAINE\compte`, mot de passe) ou compte
      du pool IIS ; online : utilisateur et mot de passe, secret client ou certificat. Le mot de passe n'est ni enregistré
      ni journalisé. Un certificat HTTPS interne non reconnu est affiché et peut être approuvé par son empreinte.
   2. **Options** : URL publique du portail, file expéditrice, éditeur de la solution (choisi parmi les éditeurs du CRM ;
      les noms techniques gardent le préfixe `inet_`), onglets, démo. Une organisation de production exige de
      recopier son nom.
   3. **Plan** : tout ce qui sera créé ou mis à jour. Les données et composants du client ne sont jamais supprimés ;
      seuls d'anciens composants de cette solution devenus inutiles sont retirés (indiqué « Retirer » dans le plan).
   4. **Installation** (suivie en direct) : solution et éditeur `inet`, tables, colonnes, plugins et étapes, rôles,
      web resources, formulaires, application, audit, configuration. En cas d'erreur, relancer : l'installation reprend
      sans rien refaire. Mise à jour de version : relancer avec le nouveau paquet.
   5. **Terminé** : télécharger `installer-portail.ps1` (étape 2 ci-dessous), exporter la solution gérée si besoin,
      supprimer la démo si besoin (seuls les enregistrements marqués sont supprimés).

## 2. Installer le portail (IIS)

Placer `installer-portail.ps1` **à côté du dossier `portail\`** et le lancer **en administrateur** sur le serveur web.
Il copie le site (sans écraser `App_Data` ni un `Web.config` existant), demande le mot de passe de l'utilisateur CRM du
portail, l'écrit puis **chiffre** la chaîne de connexion (`aspnet_regiis`, sur ce serveur), crée le pool (toujours
démarré), le site HTTPS, lie le certificat et donne au pool l'accès à `App_Data`.
Vérifier ensuite `https://<hôte>/sante`, qui démarre aussi le planificateur.

Installation manuelle possible : copier `portail\` dans le dossier du site, renseigner la chaîne `CustomerVoice.Crm`
du `Web.config` (avec une seule barre oblique inverse : `DOMAINE\compte`), puis la chiffrer :
`%windir%\Microsoft.NET\Framework64\v4.0.30319\aspnet_regiis.exe -pef "connectionStrings" "<dossier du site>"`.

## 3. Planification

Le portail exécute lui-même, chaque minute, les campagnes (envois et relances), les expirations, les escalades et
l'anonymisation. **Un seul portail** doit tourner. Son compte CRM doit lire les contacts au niveau Organisation.

## Sans l'installateur

`docs\schema.md` (tables), `docs\registration.md` (étapes de plugins) et `crm\webresources\LISEZMOI.md` décrivent
l'installation manuelle.

## Produire le paquet (poste de développement)

Dans Visual Studio 2022+ (charges « Développement web et ASP.NET » et « .NET desktop », packs 4.6.2 et 4.8, Node.js) :
choisir la configuration **Release**, puis clic droit sur **CustomerVoice.Livraison** › **Générer**. Le zip est créé dans
`livraison\CustomerVoice-2.0-<date>.zip` à la racine de la solution. Sans Visual Studio ouvert : `scripts\construire.cmd`.
La génération échoue si le `Web.config` du portail contient un mot de passe ou une chaîne chiffrée.
