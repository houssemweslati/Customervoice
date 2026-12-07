# Enquêtes CRM (on-premise et cloud) — Conception v1

*Équivalent de Dynamics 365 Customer Voice pour Dynamics 365 CE on-premise (v9) et Dynamics 365 / Dataverse online. Rédigé le 28/11/2026, révisé et validé le même jour.*

## 1. Intention

Customer Voice n'existe qu'en cloud (et n'est plus vendu depuis fin 2023). On veut la même chose, sous forme de **produit installable chez plusieurs clients** :
- les clients **on-premise**, pour qui Customer Voice n'existe pas ;
- les clients **cloud** qui ne veulent pas acheter de licences Customer Voice.

Un responsable métier crée des enquêtes, les clients y répondent, les réponses arrivent dans le CRM, et le CRM réagit tout seul aux mauvaises réponses.

Deux canaux de réponse pour la même enquête :

1. **E-mail** : le client externe, sans accès au CRM, reçoit un lien et répond sur une page web publique.
2. **Téléphone** : un agent du call center appelle le client, lui pose les questions et saisit ses réponses directement dans le CRM.

Ce qu'on fait des réponses :

- suivre la satisfaction dans le temps (NPS, CSAT, CES), par enquête, par période, par agent ;
- repérer les clients mécontents ;
- alimenter des tableaux de bord pour la direction ;
- **déclencher des actions automatiques selon les réponses** (exemple : note ≤ 2 → création d'un incident).

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs (v1)**
- Un responsable métier crée, prévisualise et publie une enquête **sans aide technique**, via un éditeur visuel.
- Il définit aussi lui-même les **règles automatiques** (condition → action).
- Le client répond confortablement sur mobile, sans compte.
- Le même questionnaire et les mêmes règles s'appliquent aux deux canaux.
- Toutes les données (enquêtes, envois, réponses, règles) vivent dans le CRM.

**Non-objectifs (v1)**
- Envoi par SMS ou WhatsApp.
- Analyse de sentiment des commentaires libres (candidat pour une v2).
- Application mobile dédiée, mode hors ligne.

**Anti-objectifs** : ce serait un échec même si ça fonctionne techniquement si...
- un client externe peut, d'une façon ou d'une autre, atteindre le CRM ou les données d'un autre client ;
- un client est sollicité en boucle (plusieurs enquêtes la même semaine) ;
- le responsable métier doit appeler l'équipe technique pour modifier une question ;
- modifier une enquête publiée fausse les réponses ou les statistiques déjà collectées.

## 3. Contraintes

- **Une seule solution CRM et un seul portail** pour toutes les cibles : Dynamics 365 CE **on-premise v9** et **Dynamics 365 / Dataverse online**. Pas de branche de code par cible : seule la configuration change.
- **Tous les modes d'authentification** au CRM sont supportés (§8.1).
- **Deux modes d'hébergement** du portail : serveur en DMZ chez le client, ou hébergeur externe (§8.2).
- Côté CRM, tout doit fonctionner dans le **bac à sable (sandbox) des plugins** et via les API communes aux deux cibles (Web API OData v9, `Xrm.WebApi`). Rien qui n'existe qu'en on-prem (accès disque, appels réseau non autorisés, rapports SQL).
- En on-prem, le CRM n'est pas forcément exposé sur Internet ; la page publique l'est toujours.
- Réponses et actions doivent rester natives CRM (tables, sécurité, tableaux de bord, incidents standards `incident`).
- Contexte tunisien : interface et enquêtes en **français, arabe (RTL) et anglais** (validé par le demandeur).

## 4. Approches envisagées

| | Approche | Avantages | Inconvénients |
|---|---|---|---|
| **A** ✅ | **Tout dans le CRM + petit portail public** | Une source de données ; sécurité, tableaux de bord et incidents natifs ; même logique pour les deux canaux | Le portail dépend de la disponibilité du CRM → file d'attente nécessaire |
| B | Application autonome avec sa propre base SQL, synchronisée vers le CRM | Indépendante, réutilisable avec d'autres CRM | Deux sources de vérité, synchro à maintenir, rapports éclatés — contraire au besoin « tout dans le CRM » |
| C | Outil open source (LimeSurvey…) branché au CRM | Éditeur et page de réponse existants | Intégration fragile, canal agent difficile, règles → incidents bricolées |

**Choix : A**, retenu par le demandeur.

## 5. Architecture

```
 Responsable métier ──► Éditeur (web resource CRM) ──┐
                                                       ▼
 Agent call center ──► Questionnaire (web resource) ──► CRM (on-prem/cloud) ◄── Plugin règles
                                                       ▲      │        (incident, tâche,
                                                       │      │         notification)
 Client externe ──► Portail public (HTTPS) ────────────┘      │
        ▲              compte de service + file d'attente      │
        └──────────── e-mail avec lien à jeton ◄───────────────┘
```

### 5.1 Composants

1. **Solution CRM** (gérée) : tables, formulaires, vues, tableaux de bord, rôles de sécurité, plugins, web resources.
2. **Éditeur d'enquêtes** : web resource HTML/JS ouverte depuis l'enquête.
3. **Questionnaire agent** : web resource sur les fiches contact et incident, bouton « Enquête téléphonique ».
4. **Portail public** : application ASP.NET Core (DMZ du client ou hébergeur externe), sans état métier propre hormis une file d'attente locale.
5. **Plugin de règles** : exécuté à la complétion d'une réponse, quel que soit le canal.

### 5.2 Rendu commun

Le portail et la web resource agent affichent l'enquête avec **le même moteur de rendu** : la bibliothèque **SurveyJS Form Library (licence MIT)**, qui gère RTL, logique conditionnelle et mobile. À la publication, l'enquête est « compilée » en définition JSON SurveyJS, stockée sur la version publiée. *(Mon choix.)*

**Éditeur : développé en interne** *(mon choix : pas de coût de licence, contrôle total, interface en français/arabe/anglais)* plutôt que l'éditeur SurveyJS Creator, qui est sous licence commerciale. Si le délai devient critique, la licence Creator reste une option de repli.

## 6. Modèle de données

Préfixe éditeur `new_` en attendant le préfixe réel.

| Table | Rôle | Champs clés |
|---|---|---|
| `new_enquete` | Enquête | nom, description, langues, statut (brouillon / publiée / archivée), version publiée, thème (logo, couleurs), message de fin, durée de validité des liens, délai minimal entre deux sollicitations d'un même client |
| `new_enqueteversion` | Version figée publiée | enquête, n° de version, définition JSON, date de publication |
| `new_question` | Question (brouillon) | enquête, page, ordre, libellé FR / AR / EN, type, obligatoire, condition d'affichage, indicateur (NPS / CSAT / CES / aucun) |
| `new_optionreponse` | Choix proposé | question, libellé FR / AR / EN, valeur, ordre |
| `new_invitation` | Un envoi à un client | enquête, version, contact / compte, objet lié (incident…), canal (e-mail / téléphone), **hash** du jeton, expiration, statut (créée, envoyée, ouverte, répondue, expirée) |
| `new_reponse` | Une réponse complète | invitation, version, contact, canal, agent (si téléphone), date, NPS / CSAT / CES calculés, statut (partielle / terminée) |
| `new_reponsequestion` | Réponse à une question | réponse, question, valeur texte, valeur numérique, option(s) |
| `new_regle` | Règle automatique | enquête, conditions, action, paramètres de l'action, active |
| `new_regleexecution` | Journal | règle, réponse, résultat, enregistrement créé, erreur |

**Types de questions v1** : choix unique, choix multiple, note (étoiles 1–5), NPS (0–10), oui/non, texte court, texte long, date. Logique conditionnelle simple (afficher la question Y si la réponse à X vaut…).

**Versionnage** : on modifie toujours un brouillon ; publier fige une nouvelle `new_enqueteversion`. Les invitations et réponses pointent vers la version. Les questions d'une version publiée ne sont jamais modifiées en place, ce qui garantit des statistiques justes.

## 7. Parcours

### 7.1 Créer et publier (responsable métier)
1. Crée une enquête, ouvre l'éditeur.
2. Ajoute pages et questions, réordonne par glisser-déposer, saisit les libellés FR/AR/EN.
3. Aperçu en direct, rendu mobile, bascule FR ↔ AR ↔ EN.
4. Définit les règles (§7.4).
5. Publie → nouvelle version figée.

```
┌ Éditeur — « Satisfaction après intervention »  [Brouillon] [Aperçu] [Publier] ┐
│ Questions                     │ Aperçu (mobile) FR|ع|EN                   │
│ ≡ 1. Note globale (étoiles)   │  Êtes-vous satisfait de l'intervention ?      │
│ ≡ 2. Recommanderiez-vous… NPS │  ☆ ☆ ☆ ☆ ☆                                    │
│ ≡ 3. Commentaire (si note≤2)  │                                               │
│ [+ Question]                  │                                               │
│ Règles : 1 active  [Gérer]    │                                               │
└───────────────────────────────┴───────────────────────────────────────────────┘
```

### 7.2 Canal e-mail
1. Une invitation est créée : manuellement (fiche contact ou incident, ou en masse depuis une vue) ou automatiquement (workflow, par exemple à la résolution d'un incident).
2. Contrôle anti-sollicitation : si le client a déjà été sollicité dans le délai minimal, l'invitation n'est pas créée (journalisé).
3. Le CRM génère un jeton aléatoire, stocke uniquement son hash (le lien figure toutefois dans le corps de l'e-mail envoyé : risque accepté, lecture de ces e-mails à restreindre) et crée une activité e-mail à partir d'un modèle contenant le lien `https://<portail>/r/<jeton>`. L'envoi passe par la messagerie déjà configurée du CRM (synchronisation côté serveur / Exchange).
4. Le client ouvre le lien → le portail valide le jeton (existe, non expiré, non utilisé), affiche l'enquête dans la langue choisie.
5. Le client soumet → le portail écrit la réponse dans le CRM ; l'invitation passe à « répondue » ; le lien devient inutilisable.

### 7.3 Canal téléphone
1. Sur la fiche contact ou incident, l'agent clique « Enquête téléphonique », choisit l'enquête.
2. Une invitation canal « téléphone » est créée, le questionnaire s'ouvre dans le CRM.
3. L'agent lit les questions et saisit les réponses ; la réponse est enregistrée avec l'agent comme auteur.
4. Possibilité d'enregistrer « injoignable » ou « refus » sur l'invitation.

### 7.4 Règles automatiques
Éditeur de règles en langage naturel :

> **Si** [Note globale] [≤] [2] **et** [Canal] [=] [E-mail] **alors** [Créer un incident] — file : Qualité, priorité : Haute, titre : « Client insatisfait — {contact} »

- Conditions combinables en ET / OU sur une ou plusieurs questions, ou sur un score calculé (NPS, CSAT).
- Actions v1 : créer un incident, créer une tâche, envoyer une notification e-mail à un utilisateur ou une équipe.
- L'enregistrement créé est rattaché au client et à la réponse ; la description reprend les réponses.
- Exécution : **plugin asynchrone** sur passage de `new_reponse` à « terminée », identique pour les deux canaux. Chaque exécution est journalisée dans `new_regleexecution`.

## 8. Portail public

### 8.1 Connexion au CRM — tous modes

Le portail parle au CRM **uniquement via la Web API (OData v9)**, commune à l'on-prem et au cloud. L'authentification est une brique interchangeable, choisie par configuration :

| Cible | Mode | Identité utilisée |
|---|---|---|
| On-prem | Windows intégré (AD : NTLM / Kerberos) | compte de service du domaine |
| On-prem | IFD / ADFS (OAuth) | compte de service ou client ADFS |
| Online | Microsoft Entra ID, serveur à serveur | utilisateur d'application (secret ou certificat) |

Un écran ou fichier de configuration du portail permet de choisir le mode, de saisir les paramètres et de **tester la connexion**. Les secrets ne sont jamais en clair dans les fichiers (stockage protégé de l'hébergeur ou du système).

### 8.2 Hébergement — deux modes

- **Chez le client** : IIS en DMZ (cas typique on-prem). Le portail joint le CRM par le réseau interne.
- **Chez un hébergeur externe** : le portail joint le CRM par Internet. En on-prem, cela suppose un CRM joignable de l'extérieur (IFD) ou un relais réseau ; en cloud, rien de particulier.

Même binaire dans les deux cas ; seule la configuration change.

**Une instance du portail par client** (décision du demandeur), y compris quand c'est nous qui l'hébergeons : configuration, secrets, domaine et file d'attente propres à chaque client. Le code évite tout ce qui empêcherait un futur mode mutualisé (pas de configuration globale codée en dur), mais ce mode n'est pas construit en v1.

### 8.3 Fonctionnement

- ASP.NET Core, HTTPS obligatoire.
- Accès au CRM via un **compte de service dédié** à rôle minimal : lecture des versions publiées et des invitations, création des réponses, mise à jour du statut des invitations. Rien d'autre.
- Aucune donnée personnelle dans l'URL ; le jeton seul ne révèle rien.
- **File d'attente locale** : si le CRM est injoignable à la soumission, la réponse est conservée localement et renvoyée par un service en arrière-plan, avec rejeu sans doublon (clé = invitation).
- Protection : limitation de débit par IP, jeton à usage unique, expiration, champ piège anti-robot.
- Pages d'erreur claires : lien expiré, déjà répondu, enquête archivée.
- Personnalisation visuelle par enquête (logo, couleurs) ; FR/AR/EN avec bascule RTL pour l’arabe.

## 9. Rapports et tableaux de bord

- Scores NPS / CSAT / CES calculés et stockés sur chaque `new_reponse` (facilite graphiques et vues).
- Tableaux de bord CRM : évolution du NPS par mois, taux de réponse par enquête et par canal, répartition des notes, réponses négatives récentes, incidents générés.
- Rapports SSRS **FetchXML uniquement** (seul format accepté en cloud) pour la direction si besoin d'exports mis en page ; Power BI possible en option dans les deux cibles.
- Sous-grilles « Enquêtes et réponses » sur les fiches contact, compte et incident.

## 10. Sécurité CRM

Rôles :
- **Responsable enquêtes** : crée, modifie, publie les enquêtes et les règles.
- **Agent** : lance une enquête téléphonique, saisit les réponses, consulte celles de ses clients.
- **Lecteur / direction** : tableaux de bord et réponses en lecture.
- **Compte de service portail** : décrit au §8.

## 11. Critères de réussite

- Un responsable métier crée et publie une enquête de 5 questions en moins de 15 minutes, sans aide.
- Un client répond sur mobile en moins de 2 minutes.
- Une réponse négative crée l'incident correspondant en moins d'une minute, quel que soit le canal.
- Aucune réponse perdue si le CRM est indisponible pendant la soumission.
- Le NPS mensuel est visible dans un tableau de bord sans export.

## 12. Décidé vs laissé au développeur

**Décidé par le demandeur** : canaux e-mail + téléphone ; réponses dans le CRM ; suivi de la satisfaction, détection des mécontents, rapports, actions automatiques (incidents) ; création par un responsable métier via éditeur visuel ; approche A ; **produit valable en on-prem et en cloud** ; **tous les modes d'authentification** ; **hébergement du portail chez le client ou chez un hébergeur externe** ; **une instance du portail par client** ; **langues français, arabe et anglais**. Conception validée le 28/11/2026.

**À vérifier avant de vendre en cloud** : les conditions de licence Microsoft pour des utilisateurs externes qui écrivent dans Dataverse via un portail maison et un utilisateur d'application, ainsi que les limites de requêtes API de Power Platform.

**Mes choix (à vérifier)** : SurveyJS Form Library pour le rendu ; éditeur maison ; plugin asynchrone pour les règles ; jeton haché à usage unique ; délai anti-sollicitation configurable par enquête ; file d'attente locale sur le portail.

**Laissé au développeur** : framework de l'éditeur, structure exacte de la définition JSON, technique de stockage de la file d'attente, conventions de nommage définitives, détails des modèles d'e-mail.
