# Schéma CRM — solution EnquetesCRM

Source de vérité des noms logiques ; les constantes C# sont dans `src/Enquetes.Plugins/Crm/Fields.cs`.

## À créer dans l'organisation de dev **on-prem v9**

1. Créer l'éditeur de solutions (préfixe provisoire `new`) et la solution non gérée `EnquetesCRM`.
2. Créer les tables et colonnes ci-dessous. Chaque table garde sa colonne principale standard `new_name`.
   Les valeurs des groupes d'options doivent être **exactement** celles indiquées : le code s'y réfère.
   `new_jetonhash` porte une clé alternative (unicité, recherche par le portail).
   `new_invitation` doit avoir les **activités activées** : l'e-mail d'invitation y est rattaché (« Concernant »).
3. Créer l'action personnalisée et les rôles.
4. Exporter la solution non gérée vers `out/EnquetesCRM.zip`, puis :
   `pac solution unpack --zipfile out/EnquetesCRM.zip --folder crm/solution --allowDelete`

| Table | Colonnes (nom logique : type) |
|---|---|
| `new_configuration` | `new_name` ; `new_urlportail` : texte 500 ; `new_languepardefaut` : choix fr/ar/en ; `new_fileexpeditrice` : recherche file d'attente (boîte aux lettres approuvée, expéditrice des e-mails d'invitation et de notification ; à défaut, l'utilisateur appelant) |
| `new_enquete` | `new_name` ; `new_description` : texte multiligne ; `new_langues` : texte 20 (`fr,ar,en`) ; `new_statut` : choix Brouillon 1 / Publiée 2 / Archivée 3 ; `new_versionpubliee` : recherche → `new_enqueteversion` ; `new_logo` : texte 500 ; `new_couleur` : texte 7 ; `new_messagefin_fr/_ar/_en` : texte multiligne ; `new_validiteliensjours` : entier (30) ; `new_delaisollicitationjours` : entier (30) ; `new_modeleemail` : texte 100 (ID du modèle e-mail) |
| `new_enqueteversion` | `new_enquete` : recherche ; `new_numero` : entier ; `new_definition` : multiligne 1 048 576 ; `new_instantane` : multiligne 1 048 576 ; `new_publieele` : date-heure |
| `new_question` | `new_enquete` : recherche ; `new_cle` : texte 50 ; `new_page`, `new_ordre` : entier ; `new_libelle_fr/_ar/_en` : texte 1000 ; `new_type` : choix (ordre de `QuestionType`, valeurs 1 à 8) ; `new_obligatoire` : oui/non ; `new_conditionaffichage` : multiligne (JSON `Condition`) ; `new_indicateur` : choix Aucun 1 / NPS 2 / CSAT 3 / CES 4 |
| `new_optionreponse` | `new_question` : recherche ; `new_valeur` : texte 100 ; `new_libelle_fr/_ar/_en` : texte 500 ; `new_ordre` : entier |
| `new_invitation` | `new_enquete`, `new_version` : recherches ; `new_contact` : recherche contact ; `new_objetlie` : recherche incident ; `new_canal` : choix E-mail 1 / Téléphone 2 ; `new_jetonhash` : texte 64 (clé alternative) ; `new_expiration` : date-heure ; `new_statut` : choix Créée 1 / Envoyée 2 / Ouverte 3 / Répondue 4 / Expirée 5 / Ignorée 6 / Injoignable 7 / Refus 8 |
| `new_reponse` | `new_invitation`, `new_version` : recherches ; `new_contact` : recherche contact ; `new_canal` ; `new_agent` : recherche utilisateur ; `new_donnees` : multiligne **1 048 576** (JSON des réponses, format SurveyJS `{cle: valeur}`) ; `new_statut` : choix Partielle 1 / Terminée 2 ; `new_npsbrut`, `new_npscontribution`, `new_csatcontribution` : entiers ; `new_csatnote`, `new_ces` : décimaux |
| `new_reponsequestion` | `new_reponse` ; `new_cle` : texte 50 ; `new_valeurtexte` : multiligne **10 000** ; `new_valeurnombre` : décimal |
| `new_regle` | `new_enquete` ; `new_name` ; `new_conditions` : multiligne (JSON Task 2) ; `new_typeaction` : choix Incident 1 / Tâche 2 / Notification 3 ; `new_titremodele` : texte 300 ; `new_file` : recherche file d'attente ; `new_priorite` : entier ; `new_destinataire` : recherche utilisateur ; `new_active` : oui/non |
| `new_regleexecution` | `new_regle`, `new_reponse` : recherches ; `new_resultat` : choix Succès 1 / Erreur 2 / En cours 3 ; `new_enregistrementcree` : texte 100 ; `new_erreur` : multiligne **4 000** ; **clé alternative obligatoire sur (`new_regle`, `new_reponse`)** : c'est elle qui empêche d'exécuter deux fois une règle |

Action personnalisée `new_PublierEnquete` (liée à `new_enquete`, sortie `VersionId` : texte).

Rôles de sécurité (conception §10) :
- **Enquêtes – Responsable** : CRUD sur enquête, version, question, option et règle ; lecture du reste ; exécution de `new_PublierEnquete`.
- **Enquêtes – Agent** : lecture des enquêtes, versions et questions ; création et mise à jour des invitations, réponses et réponses-questions (niveau utilisateur).
- **Enquêtes – Lecteur** : lecture de toutes les tables.
- **Enquêtes – Portail** : lecture des versions, enquêtes et de la configuration ; lecture et mise à jour des invitations ; création des réponses. Rien d'autre.

Groupes d'options de `new_question.new_type` : Choix unique 1, Choix multiple 2, Étoiles 3, NPS 4, Oui/Non 5, Texte court 6, Texte long 7, Date 8.
`new_canal` (invitation et réponse) : E-mail 1, Téléphone 2.

## Sécurité

- Le lien d'enquête (jeton brut) figure forcément dans le corps de l'e-mail d'invitation envoyé. Restreindre la lecture des
  e-mails « Concernant » une invitation (rôles et unités commerciales) ; le jeton est à usage unique et expire.

## Écarts assumés par rapport à la conception

- `new_configuration` (un seul enregistrement) stocke l'URL du portail du client.
- Une invitation bloquée par l'anti-sollicitation est créée au statut **Ignorée**, sans e-mail, pour garder une trace.
