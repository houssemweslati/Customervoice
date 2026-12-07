# Web resources — Enquêtes CRM

Huit pages HTML + JavaScript, une par fonction. Chaque page est un seul fichier `.js` autonome (SurveyJS Form Library
embarquée, aucune ressource externe) et son `.html`. Les fichiers prêts à déposer sont dans `crm/webresources/inet_/enquetes/`.

| Web resource (nom dans le CRM) | Rôle |
|---|---|
| `inet_/enquetes/accueil.html` | Enquêtes et modèles : création, duplication, archivage |
| `inet_/enquetes/editeur.html` | Éditeur : questions (13 types), logique, réglages et thème, traductions, indicateurs, versions, publication et aperçu |
| `inet_/enquetes/regles.html` | Règles : conditions, actions (incident, tâche, notification, retour à traiter), journal d'exécution |
| `inet_/enquetes/campagnes.html` | Campagnes : assistant, suivi des compteurs, lien permanent et QR code |
| `inet_/enquetes/retours.html` | Retours à traiter : tableau en colonnes, fiche, clôture avec cause racine et enquête de suivi |
| `inet_/enquetes/questionnaire.html` | Questionnaire agent (centre d'appels), aussi sur les formulaires Contact et Incident |
| `inet_/enquetes/tableau.html` | Tableau de bord : NPS, CSAT, CES, taux de réponse, NPS par mois, agences, retours |
| `inet_/enquetes/admin.html` | Administration : configuration, supervision du service, causes racines, demandes RGPD, audit |

Chaque `.html` a son `.js` du même nom (`inet_/enquetes/accueil.js`…) : déposer les deux, avec exactement ces noms.

## Installation manuelle (en attendant l'installateur)

1. Créer les tables (`docs/schema.md`) et enregistrer les plugins (`docs/registration.md`).
2. Dans la solution `EnquetesCRM`, ajouter chaque fichier comme web resource : type **Page Web (HTML)** pour `.html`,
   **Script (JScript)** pour `.js`, nom = chemin ci-dessus. Publier.
3. Application « Enquêtes CRM » : une zone, un groupe, une entrée de plan de site par page (type Web Resource).
4. Formulaires Contact et Incident : onglet « Enquêtes », web resource `inet_/enquetes/questionnaire.html`, cocher
   « Transmettre le code de type d'objet et l'identificateur unique de l'enregistrement en tant que paramètres ».
5. Administration → Configuration : saisir l'URL du portail.

## Fonctionnement

- Accès au CRM par la Web API v9.0 avec la session de l'utilisateur : ses rôles s'appliquent partout (tableau de bord compris).
- Les noms d'ensembles d'entités et de propriétés de navigation sont lus dans les métadonnées : aucune dépendance à la casse des noms de schéma.
- Langue : paramètre `?lang=fr|ar|en`, sinon langue de l'utilisateur CRM ; l'arabe s'affiche de droite à gauche.
- Variables CRM (`{contact.prenom}`…) : remplacées à l'affichage, encodées en HTML dans les messages de fin.

## Développement

```bash
cd webresources
npm install
npm test        # tests unitaires (node --test)
npm run build   # régénère crm/webresources/inet_/enquetes/
```
