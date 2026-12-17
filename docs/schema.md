# Schéma CRM — solution EnquetesCRM

Source de vérité des noms logiques ; les constantes C# sont dans `src/CustomerVoice.Plugins/Crm/Fields.cs`.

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
| `inet_configuration` | `inet_name` ; `inet_urlportail` : texte 500 ; `inet_languepardefaut` : choix Français 1 / Arabe 2 / Anglais 3 ; `inet_fileexpeditrice` : recherche file d'attente (boîte aux lettres approuvée, expéditrice des e-mails d'invitation et de notification ; à défaut, l'utilisateur appelant) ; `inet_consentementrequis` : oui/non (non) ; `inet_conservationmois` : entier (24) ; `inet_anonymisationauto` : oui/non (oui) ; `inet_heuredebut`, `inet_heurefin` : entiers 0–23 (9 / 19) ; supervision : `inet_servicevu` : date-heure, `inet_serviceversion` : texte 50, `inet_fileattente` : entier, `inet_derniereerreur` : multiligne 4 000 ; thème : `inet_couleur` : texte 7 (#rrggbb, couleur principale de l'organisation), logo de l'organisation en note `inet_logo` (pièce jointe PNG, JPEG ou GIF) |
| `inet_enquete` | `inet_name` ; `inet_description` : texte multiligne ; `inet_langues` : texte 20 (`fr,ar,en`) ; `inet_statut` : choix Brouillon 1 / Publiée 2 / Archivée 3 ; `inet_versionpubliee` : recherche → `inet_enqueteversion` ; `inet_logo` : texte 500 (ancienne adresse https du logo, lue tant qu'aucune note `inet_logo` n'est jointe) ; `inet_couleur` : texte 7 (vide = couleur de l'organisation) ; logo : note `inet_logo` (pièce jointe PNG, JPEG ou GIF, 512 Ko) ; `inet_messagefin_fr`, `inet_messagefin_ar`, `inet_messagefin_en` : texte multiligne ; `inet_code` : texte 20 (`DEMO` pour l'enquête de démonstration) ; `inet_demandepublication` : oui/non (déclencheur de publication) ; `inet_validiteliensjours` : entier (30) ; `inet_delaisollicitationjours` : entier (30) ; `inet_modeleemail` : texte 100 (ID du modèle e-mail) ; `inet_logique` : multiligne 100 000 (JSON : pages conditionnelles, disqualifications, fins) ; `inet_estmodele` : oui/non ; `inet_categorie` : texte 100 ; `inet_enquetesuivi` : recherche → `inet_enquete` (enquête de suivi à la clôture d'un retour) |
| `inet_enqueteversion` | `inet_enquete` : recherche ; `inet_numero` : entier ; `inet_definition` : multiligne 1 048 576 ; `inet_instantane` : multiligne 1 048 576 ; `inet_publieele` : date-heure |
| `inet_question` | `inet_enquete` : recherche ; `inet_cle` : texte 50 ; `inet_page`, `inet_ordre` : entier ; `inet_libelle_fr`, `inet_libelle_ar`, `inet_libelle_en` : texte 1000 ; `inet_type` : choix (ordre de `QuestionType`, valeurs 1 à 13) ; `inet_obligatoire` : oui/non ; `inet_conditionaffichage` : multiligne (JSON `Condition`) ; `inet_indicateur` : choix Aucun 1 / NPS 2 / CSAT 3 / CES 4 ; `inet_lignes` : multiligne 100 000 (JSON `[{"valeur","fr","ar","en"}]` : lignes d'une matrice) ; `inet_bibliotheque` : oui/non (question réutilisable) |
| `inet_optionreponse` | `inet_question` : recherche ; `inet_valeur` : texte 100 ; `inet_libelle_fr`, `inet_libelle_ar`, `inet_libelle_en` : texte 500 ; `inet_ordre` : entier |
| `inet_campagne` | `inet_name` ; `inet_enquete` : recherche ; `inet_vue` : texte 100 (ID de la vue système ou personnelle) ; `inet_fetchxml` : multiligne 100 000 (copie figée au lancement) ; `inet_canaux` : texte 50 (`email,lien,telephone`) ; `inet_envoile` : date-heure ; `inet_heuredebut`, `inet_heurefin` : entiers 0–23 ; `inet_relance1jours`, `inet_relance2jours` : entiers ; `inet_statut` : choix Brouillon 1 / Planifiée 2 / En cours 3 / Terminée 4 / Annulée 5 ; compteurs entiers `inet_nbcibles`, `inet_nbexclus`, `inet_nbenvoyes`, `inet_nbouverts`, `inet_nbcommences`, `inet_nbtermines`, `inet_nbrebonds`, `inet_nbdesinscrits` |
| `inet_invitation` | `inet_enquete`, `inet_version` : recherches ; `inet_contact` : recherche contact ; `inet_compte` : recherche compte (account) ; `inet_objetlie` : recherche incident ; `inet_canal` : choix E-mail 1 / Téléphone 2 ; `inet_jetonhash` : texte 64 (clé alternative) ; `inet_expiration` : date-heure ; `inet_statut` : choix Créée 1 / Envoyée 2 / Ouverte 3 / Répondue 4 / Expirée 5 / Ignorée 6 / Injoignable 7 / Refus 8 / Rebond 9 ; `inet_motifignore` : choix Désinscrit 1 / Sans consentement 2 / Sollicitation récente 3 ; `inet_campagne` : recherche ; `inet_variables` : multiligne 10 000 (JSON plat figé à la création) ; `inet_ouvertle`, `inet_cliquele` : date-heure ; `inet_nbrelances` : entier ; `inet_derniererelance` : date-heure ; `inet_demanderelance` : oui/non (déclencheur de relance) ; `inet_retour` : recherche → `inet_retour` (invitation de suivi) |
| `inet_reponse` | `inet_invitation`, `inet_version` : recherches ; `inet_contact` : recherche contact ; `inet_compte` : recherche compte (account) ; `inet_canal` ; `inet_agent` : recherche utilisateur ; `inet_donnees` : multiligne **1 048 576** (JSON des réponses, format SurveyJS `{cle: valeur}`) ; `inet_statut` : choix Partielle 1 / Terminée 2 ; `inet_ignorerregles` : oui/non (réponses de démo ou historiques : scores sans règles) ; `inet_npsbrut`, `inet_npscontribution`, `inet_csatcontribution` : entiers ; `inet_csatnote`, `inet_ces` : décimaux |
| `inet_reponsequestion` | `inet_reponse` ; `inet_cle` : texte 50 ; `inet_valeurtexte` : multiligne **10 000** ; `inet_valeurnombre` : décimal |
| `inet_regle` | `inet_enquete` ; `inet_name` ; `inet_conditions` : multiligne (JSON) ; `inet_typeaction` : choix Incident 1 / Tâche 2 / Notification 3 / Retour à traiter 4 ; `inet_titremodele` : texte 300 ; `inet_file` : recherche file d'attente ; `inet_priorite` : entier ; `inet_destinataire` : recherche utilisateur ; `inet_active` : oui/non ; retour à traiter : `inet_delaiheures` : entier (SLA, 24 par défaut) ; `inet_attribution` : choix Propriétaire du contact 1 / Utilisateur 2 / Équipe 3 ; `inet_attribueutilisateur` : recherche utilisateur ; `inet_attribueequipe` : recherche équipe ; `inet_escaladeheures` : entier ; `inet_escaladeutilisateur` : recherche utilisateur |
| `inet_regleexecution` | `inet_regle`, `inet_reponse` : recherches ; `inet_resultat` : choix Succès 1 / Erreur 2 / En cours 3 ; `inet_enregistrementcree` : texte 100 ; `inet_erreur` : multiligne **4 000** ; **clé alternative obligatoire sur (`inet_regle`, `inet_reponse`)** : c'est elle qui empêche d'exécuter deux fois une règle |
| `inet_retour` | « Retour à traiter », propriété utilisateur ou équipe, **activités activées** (notification « Concernant ») ; `inet_name` : texte 200 ; `inet_reponse`, `inet_contact`, `inet_compte` (account), `inet_enquete` : recherches ; `inet_statut` : choix Nouveau 1 / En cours 2 / Client rappelé 3 / Clôturé 4 ; `inet_echeance` : date-heure ; `inet_escalade` : oui/non ; `inet_causeracine` : recherche → `inet_causeracine` ; `inet_compterendu` : multiligne 4 000 ; `inet_rappelele`, `inet_cloturele` : date-heure ; `inet_envoyersuivi` : oui/non (envoyer l'enquête de suivi à la clôture) ; `inet_suivienvoye` : oui/non ; `inet_notesuivi` : entier |
| `inet_causeracine` | Référentiel ; `inet_name` ; `inet_active` : oui/non |
| `inet_demandergpd` | `inet_contact` : recherche contact ; `inet_type` : choix Accès 1 / Effacement 2 ; `inet_statut` : choix Ouverte 1 / Traitée 2 ; `inet_traiteele` : date-heure |
| `contact` (colonnes ajoutées) | `inet_consentementenquete` : oui/non ; `inet_desinscrit` : oui/non ; `inet_desinscritle` : date-heure ; `inet_langue` : choix fr/ar/en ; `inet_dernieresollicitation` : date-heure (tenue par le plugin d'invitation) |

Publication : passer `inet_demandepublication` à « oui » sur l'enquête (plus d'action personnalisée).

Rôles de sécurité (conception §10) :
- **Enquêtes – Responsable** : CRUD sur enquête, version, question, option et règle ; lecture du reste ; écriture de `inet_demandepublication` (publication).
- **Enquêtes – Agent** : lecture des enquêtes, versions et questions ; création et mise à jour des invitations, réponses et réponses-questions (niveau utilisateur).
- **Enquêtes – Lecteur** : lecture de toutes les tables.
- **Enquêtes – Portail** : lecture des versions, enquêtes et de la configuration ; lecture et mise à jour des invitations ; création des réponses. Rien d'autre.

Groupes d'options de `inet_question.inet_type` : Choix unique 1, Choix multiple 2, Étoiles 3, NPS 4, Oui/Non 5, Texte court 6, Texte long 7, Date 8, Matrice 9, Classement 10, Émoticônes 11, Liste 12, Fichier 13.
`inet_canal` (invitation et réponse) : E-mail 1, Téléphone 2.

## Sécurité

- Le lien d'enquête (jeton brut) figure forcément dans le corps de l'e-mail d'invitation envoyé. Restreindre la lecture des
  e-mails « Concernant » une invitation (rôles et unités commerciales) ; le jeton est à usage unique et expire.

## Écarts assumés par rapport à la conception

- `inet_configuration` (un seul enregistrement) stocke l'URL du portail du client.
- Une invitation bloquée (désinscription, consentement, anti-sollicitation) est créée au statut **Ignorée**, sans e-mail, avec son motif dans `inet_motifignore`.
- Une invitation de suivi d'un retour (`inet_retour` renseigné) n'est pas soumise au délai anti-sollicitation ; la désinscription et le consentement s'appliquent.
- Les compteurs de campagne portent les noms `inet_nb…` (la conception les décrit sans nom logique).
