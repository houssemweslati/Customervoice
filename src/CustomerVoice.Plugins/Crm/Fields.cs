// Noms logiques de la solution EnquetesCRM (préfixe d'éditeur inet_). Source de vérité : docs/schema.md.
namespace CustomerVoice.Plugins.Crm
{
    public static class Configuration
    {
        public const string Entity = "inet_configuration";
        public const string Id = "inet_configurationid";
        public const string Name = "inet_name";
        public const string UrlPortail = "inet_urlportail";
        public const string LangueParDefaut = "inet_languepardefaut";
        /// <summary>Couleur principale de l'organisation (#rrggbb) ; le logo est une note « inet_logo ».</summary>
        public const string Couleur = "inet_couleur";
        /// <summary>File d'attente (avec boîte aux lettres approuvée) expéditrice des e-mails d'invitation et de notification.</summary>
        public const string FileExpeditrice = "inet_fileexpeditrice";
        public const string ConsentementRequis = "inet_consentementrequis";
    }

    /// <summary>Colonnes ajoutées à la table standard contact.</summary>
    public static class ContactCols
    {
        public const string Entity = "contact";
        public const string Consentement = "inet_consentementenquete";
        public const string Desinscrit = "inet_desinscrit";
        public const string DesinscritLe = "inet_desinscritle";
        public const string Langue = "inet_langue";
        public const string DerniereSollicitation = "inet_dernieresollicitation";
    }

    public static class Enquete
    {
        public const string Entity = "inet_enquete";
        public const string Id = "inet_enqueteid";
        public const string Name = "inet_name";
        public const string Description = "inet_description";
        public const string Langues = "inet_langues";
        public const string Statut = "inet_statut";
        public const string VersionPubliee = "inet_versionpubliee";
        /// <summary>Enquête de suivi envoyée à la clôture d'un retour.</summary>
        public const string EnqueteSuivi = "inet_enquetesuivi";
        public const string Logo = "inet_logo";
        public const string Couleur = "inet_couleur";
        public const string MessageFinFr = "inet_messagefin_fr";
        public const string MessageFinAr = "inet_messagefin_ar";
        public const string MessageFinEn = "inet_messagefin_en";
        public const string ValiditeLiensJours = "inet_validiteliensjours";
        public const string DelaiSollicitationJours = "inet_delaisollicitationjours";
        public const string ModeleEmail = "inet_modeleemail";

        public const string Code = "inet_code";
        public const string DemandePublication = "inet_demandepublication";
        public const string Logique = "inet_logique";

        public const int StatutBrouillon = 1, StatutPubliee = 2, StatutArchivee = 3;
    }

    public static class EnqueteVersion
    {
        public const string Entity = "inet_enqueteversion";
        public const string Id = "inet_enqueteversionid";
        public const string Name = "inet_name";
        public const string Enquete = "inet_enquete";
        public const string Numero = "inet_numero";
        public const string Definition = "inet_definition";
        public const string Instantane = "inet_instantane";
        public const string PublieeLe = "inet_publieele";
    }

    public static class Question
    {
        public const string Entity = "inet_question";
        public const string Id = "inet_questionid";
        public const string Enquete = "inet_enquete";
        public const string Cle = "inet_cle";
        public const string Page = "inet_page";
        public const string Ordre = "inet_ordre";
        public const string LibelleFr = "inet_libelle_fr";
        public const string LibelleAr = "inet_libelle_ar";
        public const string LibelleEn = "inet_libelle_en";
        public const string Type = "inet_type";
        public const string Obligatoire = "inet_obligatoire";
        public const string ConditionAffichage = "inet_conditionaffichage";
        public const string Indicateur = "inet_indicateur";
        public const string Lignes = "inet_lignes";
        public const string Bibliotheque = "inet_bibliotheque";
    }

    public static class OptionReponse
    {
        public const string Entity = "inet_optionreponse";
        public const string Id = "inet_optionreponseid";
        public const string Question = "inet_question";
        public const string Valeur = "inet_valeur";
        public const string LibelleFr = "inet_libelle_fr";
        public const string LibelleAr = "inet_libelle_ar";
        public const string LibelleEn = "inet_libelle_en";
        public const string Ordre = "inet_ordre";
    }

    public static class Invitation
    {
        public const string Entity = "inet_invitation";
        public const string Id = "inet_invitationid";
        public const string Enquete = "inet_enquete";
        public const string Version = "inet_version";
        public const string Contact = "inet_contact";
        public const string Compte = "inet_compte";
        public const string ObjetLie = "inet_objetlie";
        public const string Canal = "inet_canal";
        public const string JetonHash = "inet_jetonhash";
        public const string Expiration = "inet_expiration";
        public const string Statut = "inet_statut";
        public const string Variables = "inet_variables";
        public const string NbRelances = "inet_nbrelances";
        public const string DerniereRelance = "inet_derniererelance";
        public const string DemandeRelance = "inet_demanderelance";
        /// <summary>Choix : 1 Désinscrit, 2 Sans consentement, 3 Sollicitation récente (vide = aucun).</summary>
        public const string MotifIgnore = "inet_motifignore";
        /// <summary>Retour à traiter dont cette invitation est l'enquête de suivi.</summary>
        public const string Retour = "inet_retour";

        public const int CanalEmail = 1, CanalTelephone = 2;
    }

    /// <summary>Longueurs maximales (colonnes du schéma et colonnes standard par défaut).</summary>
    public static class Limites
    {
        public const int ValeurTexte = 10000;      // inet_reponsequestion.inet_valeurtexte
        public const int TitreIncident = 200;      // incident.title
        public const int SujetActivite = 200;      // task.subject, email.subject
        public const int DescriptionIncident = 2000; // incident.description, task.description
        public const int Erreur = 4000;            // inet_regleexecution.inet_erreur
        public const int EnregistrementCree = 100; // inet_regleexecution.inet_enregistrementcree
    }

    public static class Reponse
    {
        public const string Entity = "inet_reponse";
        public const string Id = "inet_reponseid";
        public const string Invitation = "inet_invitation";
        public const string Version = "inet_version";
        public const string Contact = "inet_contact";
        public const string Compte = "inet_compte";
        public const string Canal = "inet_canal";
        public const string Agent = "inet_agent";
        public const string Donnees = "inet_donnees";
        public const string Statut = "inet_statut";
        public const string NpsBrut = "inet_npsbrut";
        public const string NpsContribution = "inet_npscontribution";
        public const string CsatNote = "inet_csatnote";
        public const string CsatContribution = "inet_csatcontribution";
        public const string Ces = "inet_ces";
        public const string IgnorerRegles = "inet_ignorerregles";

        public const int StatutPartielle = 1, StatutTerminee = 2;
    }

    public static class ReponseQuestion
    {
        public const string Entity = "inet_reponsequestion";
        public const string Id = "inet_reponsequestionid";
        public const string Name = "inet_name";
        public const string Reponse = "inet_reponse";
        public const string Cle = "inet_cle";
        public const string ValeurTexte = "inet_valeurtexte";
        public const string ValeurNombre = "inet_valeurnombre";
    }

    public static class Regle
    {
        public const string Entity = "inet_regle";
        public const string Id = "inet_regleid";
        public const string Enquete = "inet_enquete";
        public const string Name = "inet_name";
        public const string Conditions = "inet_conditions";
        public const string TypeAction = "inet_typeaction";
        public const string TitreModele = "inet_titremodele";
        public const string File = "inet_file";
        public const string Priorite = "inet_priorite";
        public const string Destinataire = "inet_destinataire";
        public const string Active = "inet_active";
        public const string DelaiHeures = "inet_delaiheures";
        public const string Attribution = "inet_attribution";
        public const string AttribueUtilisateur = "inet_attribueutilisateur";
        public const string AttribueEquipe = "inet_attribueequipe";
        public const string EscaladeHeures = "inet_escaladeheures";
        public const string EscaladeUtilisateur = "inet_escaladeutilisateur";
    }

    /// <summary>Retour à traiter (boucle fermée).</summary>
    public static class Retour
    {
        public const string Entity = "inet_retour";
        public const string Id = "inet_retourid";
        public const string Name = "inet_name";
        public const string Reponse = "inet_reponse";
        public const string Contact = "inet_contact";
        public const string Compte = "inet_compte";
        public const string Enquete = "inet_enquete";
        public const string Statut = "inet_statut";
        public const string Echeance = "inet_echeance";
        public const string Escalade = "inet_escalade";
        public const string CauseRacine = "inet_causeracine";
        public const string CompteRendu = "inet_compterendu";
        public const string RappeleLe = "inet_rappelele";
        public const string ClotureLe = "inet_cloturele";
        public const string EnvoyerSuivi = "inet_envoyersuivi";
        public const string SuiviEnvoye = "inet_suivienvoye";
        public const string NoteSuivi = "inet_notesuivi";
    }

    /// <summary>Référentiel des causes racines.</summary>
    public static class CauseRacine
    {
        public const string Entity = "inet_causeracine";
        public const string Id = "inet_causeracineid";
        public const string Name = "inet_name";
        public const string Active = "inet_active";
    }

    public static class RegleExecution
    {
        public const string Entity = "inet_regleexecution";
        public const string Name = "inet_name";
        public const string Regle = "inet_regle";
        public const string Reponse = "inet_reponse";
        public const string Resultat = "inet_resultat";
        public const string EnregistrementCree = "inet_enregistrementcree";
        public const string Erreur = "inet_erreur";

        public const int ResultatSucces = 1, ResultatErreur = 2, ResultatEnCours = 3;
    }
}
