# Service Enquêtes — portail public et tâches planifiées

Une seule application ASP.NET Core 8, sans paquet NuGet tiers. Une instance par client.

## Ce qu'il fait

**Portail public** (aucune donnée personnelle dans l'URL, jeton haché, à usage unique) :

| Route | Rôle |
|---|---|
| `GET /r/{jeton}` | Affiche l'enquête (SurveyJS embarqué), enregistre le clic |
| `POST /r/{jeton}` | Enregistre la réponse ; fichiers joints (pdf, jpg, png, 5 Mo) en notes sur la réponse |
| `GET /o/{jeton}.gif` | Pixel d'ouverture de l'e-mail |
| `GET/POST /d/{jeton}` | Désinscription confirmée |
| `GET/POST /q/{code}` | Lien permanent / QR code : réponse anonyme |
| `GET /sante` | Sonde de supervision |

Protections : en-têtes CSP, `Referrer-Policy: no-referrer`, limitation de débit par adresse IP, champ piège anti-robot,
vérification du contenu réel des fichiers, aucun jeton dans les journaux (niveau `Microsoft.AspNetCore` à Warning).

**Tâches planifiées** (toutes les minutes) : rejeu de la file locale, campagnes (lancement, envoi par lots dans la plage
horaire, relances J+n, compteurs, fin), rebonds et expirations, supervision écrite dans la configuration CRM ;
escalade des retours toutes les 5 minutes ; anonymisation une fois par jour.

Si le CRM est injoignable, la réponse du client est gardée dans un répertoire local (un fichier JSON par réponse) et
rejouée sans doublon. Ce répertoire contient des données personnelles : droits limités au compte du service.

## Configuration (`appsettings.json`)

```json
"Crm": { "Url": "https://crm.exemple.tn/Contoso", "Authentification": "Windows", "Utilisateur": "", "ClientId": "", "Autorite": "" },
"Portail": { "DossierFile": "D:\\EnquetesFile", "FuseauHoraire": "W. Central Africa Standard Time", "RequetesParMinute": 60 }
```

| `Authentification` | Usage | Réglages |
|---|---|---|
| `Windows` | On-prem (Negotiate/NTLM) | vide = compte du pool IIS ; sinon `Utilisateur` = `DOMAINE\compte` et mot de passe en variable `Crm__MotDePasse` |
| `ClientSecret` | Online (Entra ID) | `ClientId`, `Autorite` = identifiant du locataire ; secret en variable `Crm__ClientSecret` |
| `Adfs` | On-prem IFD (OAuth ADFS) | `ClientId`, `Autorite` = `https://adfs.exemple.tn` ; secret en variable `Crm__ClientSecret` |

**Aucun secret dans `appsettings.json`.** Sous IIS : variables d'environnement du pool (`applicationHost.config`,
section `environmentVariables`) ; sous Linux : fichier d'environnement du service systemd en `chmod 600`.

Le compte du service (utilisateur AD, ou utilisateur d'application en online) reçoit le rôle **« Enquêtes – Portail »**,
étendu à : lecture des contacts, des vues (`savedquery`), des e-mails ; création des notes (`annotation`) et des e-mails ;
écriture de `inet_campagne`, `inet_retour`, `inet_reponsequestion`. Les e-mails d'invitation et de relance sont créés par
le plugin en SYSTEM : le compte du service n'envoie lui-même que les notifications d'escalade.

## Déploiement

```bash
dotnet publish src/Enquetes.Service -c Release -o publication/service
```

- **IIS (Windows)** : installer le *ASP.NET Core 8 Hosting Bundle*, créer un site HTTPS pointant sur le dossier publié,
  pool « Pas de code managé », démarrage *AlwaysRunning* et *Preload* activé (sinon les tâches s'arrêtent quand le site dort).
- **Linux** : service systemd `ExecStart=/usr/bin/dotnet /opt/enquetes/Enquetes.Service.dll`, derrière nginx en HTTPS.
- Saisir l'URL publique dans *Administration → Configuration* (web resource `admin.html`).

Vérification : `https://enquetes.exemple.tn/sante` répond `ok` ; *Administration → Supervision* affiche « En ligne ».
