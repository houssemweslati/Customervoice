# Enquêtes CRM 2.0 — paquet d'installation

Équivalent de Dynamics 365 Customer Voice pour Dynamics 365 CE **on-premise 9.x** et **online**. Préfixe `inet_`.

## Contenu

| Dossier | Contenu |
|---|---|
| `crm/webresources/` | Les 8 web resources (`inet_/enquetes/*.html` et `*.js`), prêtes à déposer |
| `crm/plugins/` | `CustomerVoice.Plugins.dll` après compilation (voir ci-dessous) |
| `installateur/` | `EnquetesCRM.Installateur.exe` après compilation |
| `service/` | Service Enquêtes publié (portail public + tâches planifiées), ASP.NET Core 8 |
| `sources/` | Toutes les sources, tests et scripts |
| `docs/` | Schéma, enregistrement des plugins, recette, conception |

## 1. Compiler (une fois, sous Windows)

Deux éléments dépendent de Windows et du SDK CRM depuis NuGet : la DLL des plugins (.NET Framework 4.6.2, signée) et
l'installateur WPF (.NET Framework 4.7.1). Sur un poste Windows avec le SDK .NET 8, le pack de ciblage .NET Framework 4.7.1
et l'accès à nuget.org :

```
sources\scripts\construire.cmd
```

La DLL est copiée dans `crm\plugins\` et l'installateur dans `installateur\`.

## 2. Installer dans le CRM

Lancer `installateur\EnquetesCRM.Installateur.exe` avec un compte **Administrateur système** du CRM :

1. **Connexion** : on-prem (compte Windows, domaine/utilisateur, IFD/ADFS) ou online (connexion interactive MFA,
   secret client, certificat). Une organisation dont le nom ou l'URL contient « prod » exige de recopier son nom.
2. **Options** : URL publique du portail, file expéditrice des e-mails, compte du Service Enquêtes, onglet sur les
   formulaires Contact et Incident, jeu de démonstration.
3. **Plan** : tout ce qui sera créé ou mis à jour. Rien n'est jamais supprimé ni rétréci ; un conflit est signalé et laissé tel quel.
4. **Installation** : solution et éditeur `inet`, 14 tables et les colonnes de contact, plugins et 9 étapes, 4 rôles,
   web resources, onglets de formulaire, application « Enquêtes CRM » et son plan de site, audit, causes racines, configuration.
   En cas d'erreur, relancer : l'installateur reprend sans rien refaire.
5. **Terminé** : enregistrer l'`appsettings.json` du service (sans aucun secret) ; supprimer la démo si besoin
   (seuls les enregistrements marqués sont supprimés).

## 3. Déployer le Service Enquêtes

Voir `service/LISEZMOI.md` : IIS (Hosting Bundle ASP.NET Core 8) ou Linux, HTTPS obligatoire, secret en variable
d'environnement, puis *Administration → Supervision* doit afficher « En ligne ».

## Sans l'installateur

`docs/schema.md` (tables), `docs/registration.md` (étapes de plugins) et `crm/webresources/LISEZMOI.md` décrivent
l'installation manuelle.
