# Schéma CRM — solution EnquetesCRM

Source de vérité des noms logiques ; les constantes C# sont dans `src/Enquetes.Plugins/Crm/Fields.cs`.

## À créer dans l'organisation de dev **on-prem v9**

1. Créer l'éditeur de solutions (préfixe `inet`) et la solution non gérée `EnquetesCRM`.
2. Créer les tables et colonnes ci-dessous. Chaque table garde sa colonne principale standard `inet_name`.
   Les valeurs des groupes d'options doivent être **exactement** celles indiquées : le code s'y réfère.
   `inet_jetonhash` porte une clé alternative (unicité, recherche par le portail).
   `inet_invitation` doit avoir les **activités activées** : l'e-mail d'invitation y est rattaché (« Concernant »).
3. Créer les rôles.
4. Exporter la solution non gérée vers `out/EnquetesCRM.zip`, puis :
   `pac solution unpack --zipfile out/EnquetesCRM.zip --folder crm/solution --allowDelete`

| Table | Colonnes (nom logique : type) |
|---|---|
| `inet_configuration` | `inet_name` ; `inet_urlportail` : texte 500 ; `inet_languepardefaut` : choix fr/ar/en ; `inet_fileexpeditrice` : recherche file d'attente (boîte aux lettres approuvée, expéditrice des e-mails d'invitation et de notification ; à défaut, l'utilisateur appelant) |
| `inet_enquete` | `inet_name` ; `inet_description` : texte multiligne ; `inet_langues` : texte 20 (`fr,ar,en`) ; `inet_statut` : choix Brouillon 1 / Publiée 2 / Archivée 3 ; `inet_versionpubliee` : recherche → `inet_enqueteversion` ; `inet_logo` : texte 500 ; `inet_couleur` : texte 7 ; `inet_messagefin_fr/_ar/_en` : texte multiligne ; `inet_code` : texte 20 (`DEMO` pour l'enquête de démonstration) ; `inet_demandepublication` : oui/non (déclencheur de publication) ; `inet_validiteliensjours` : entier (30) ; `inet_delaisollicitationjours` : entier (30) ; `inet_modeleemail` : texte 100 (ID du modèle e-mail) |
| `inet_enqueteversion` | `inet_enquete` : recherche ; `inet_numero` : entier ; `inet_definition` : multiligne 1 048 576 ; `inet_instantane` : multiligne 1 048 576 ; `inet_publieele` : date-heure |
| `inet_question` | `inet_enquete` : recherche ; `inet_cle` : texte 50 ; `inet_page`, `inet_ordre` : entier ; `inet_libelle_fr/_ar/_en` : texte 1000 ; `inet_type` : choix (ordre de `QuestionType`, valeurs 1 à 8) ; `inet_obligatoire` : oui/non ; `inet_conditionaffichage` : multiligne (JSON `Condition`) ; `inet_indicateur` : choix Aucun 1 / NPS 2 / CSAT 3 / CES 4 |
| `inet_optionreponse` | `inet_question` : recherche ; `inet_valeur` : texte 100 ; `inet_libelle_fr/_ar/_en` : texte 500 ; `inet_ordre` : entier |
| `inet_invitation` | `inet_enquete`, `inet_version` : recherches ; `inet_contact` : recherche contact ; `inet_objetlie` : recherche incident ; `inet_canal` : choix E-mail 1 / Téléphone 2 ; `inet_jetonhash` : texte 64 (clé alternative) ; `inet_expiration` : date-heure ; `inet_statut` : choix Créée 1 / Envoyée 2 / Ouverte 3 / Répondue 4 / Expirée 5 / Ignorée 6 / Injoignable 7 / Refus 8 |
| `inet_reponse` | `inet_invitation`, `inet_version` : recherches ; `inet_contact` : recherche contact ; `inet_canal` ; `inet_agent` : recherche utilisateur ; `inet_donnees` : multiligne **1 048 576** (JSON des réponses, format SurveyJS `{cle: valeur}`) ; `inet_statut` : choix Partielle 1 / Terminée 2 ; `inet_ignorerregles` : oui/non (réponses de démo ou historiques : scores sans règles) ; `inet_npsbrut`, `inet_npscontribution`, `inet_csatcontribution` : entiers ; `inet_csatnote`, `inet_ces` : décimaux |
| `inet_reponsequestion` | `inet_reponse` ; `inet_cle` : texte 50 ; `inet_valeurtexte` : multiligne **10 000** ; `inet_valeurnombre` : décimal |
| `inet_regle` | `inet_enquete` ; `inet_name` ; `inet_conditions` : multiligne (JSON Task 2) ; `inet_typeaction` : choix Incident 1 / Tâche 2 / Notification 3 ; `inet_titremodele` : texte 300 ; `inet_file` : recherche file d'attente ; `inet_priorite` : entier ; `inet_destinataire` : recherche utilisateur ; `inet_active` : oui/non |
| `inet_regleexecution` | `inet_regle`, `inet_reponse` : recherches ; `inet_resultat` : choix Succès 1 / Erreur 2 / En cours 3 ; `inet_enregistrementcree` : texte 100 ; `inet_erreur` : multiligne **4 000** ; **clé alternative obligatoire sur (`inet_regle`, `inet_reponse`)** : c'est elle qui empêche d'exécuter deux fois une règle |

Publication : passer `inet_demandepublication` à « oui » sur l'enquête (plus d'action personnalisée).

Rôles de sécurité (conception §10) :
- **Enquêtes – Responsable** : CRUD sur enquête, version, question, option et règle ; lecture du reste ; écriture de `inet_demandepublication` (publication).
- **Enquêtes – Agent** : lecture des enquêtes, versions et questions ; création et mise à jour des invitations, réponses et réponses-questions (niveau utilisateur).
- **Enquêtes – Lecteur** : lecture de toutes les tables.
- **Enquêtes – Portail** : lecture des versions, enquêtes et de la configuration ; lecture et mise à jour des invitations ; création des réponses. Rien d'autre.

Groupes d'options de `inet_question.inet_type` : Choix unique 1, Choix multiple 2, Étoiles 3, NPS 4, Oui/Non 5, Texte court 6, Texte long 7, Date 8.
`inet_canal` (invitation et réponse) : E-mail 1, Téléphone 2.

## Sécurité

- Le lien d'enquête (jeton brut) figure forcément dans le corps de l'e-mail d'invitation envoyé. Restreindre la lecture des
  e-mails « Concernant » une invitation (rôles et unités commerciales) ; le jeton est à usage unique et expire.

## Écarts assumés par rapport à la conception

- `inet_configuration` (un seul enregistrement) stocke l'URL du portail du client.
- Une invitation bloquée par l'anti-sollicitation est créée au statut **Ignorée**, sans e-mail, pour garder une trace.
