// Noms logiques de la solution EnquetesCRM (préfixe provisoire new_). Source de vérité : docs/schema.md.
namespace Enquetes.Plugins.Crm
{
    public static class Configuration
    {
        public const string Entity = "new_configuration";
        public const string Id = "new_configurationid";
        public const string Name = "new_name";
        public const string UrlPortail = "new_urlportail";
        public const string LangueParDefaut = "new_languepardefaut";
        /// <summary>File d'attente (avec boîte aux lettres approuvée) expéditrice des e-mails d'invitation et de notification.</summary>
        public const string FileExpeditrice = "new_fileexpeditrice";
    }

    public static class Enquete
    {
        public const string Entity = "new_enquete";
        public const string Id = "new_enqueteid";
        public const string Name = "new_name";
        public const string Description = "new_description";
        public const string Langues = "new_langues";
        public const string Statut = "new_statut";
        public const string VersionPubliee = "new_versionpubliee";
        public const string Logo = "new_logo";
        public const string Couleur = "new_couleur";
        public const string MessageFinFr = "new_messagefin_fr";
        public const string MessageFinAr = "new_messagefin_ar";
        public const string MessageFinEn = "new_messagefin_en";
        public const string ValiditeLiensJours = "new_validiteliensjours";
        public const string DelaiSollicitationJours = "new_delaisollicitationjours";
        public const string ModeleEmail = "new_modeleemail";

        public const int StatutBrouillon = 1, StatutPubliee = 2, StatutArchivee = 3;
        public const string ActionPublier = "new_PublierEnquete";
        public const string SortieVersionId = "VersionId";
    }

    public static class EnqueteVersion
    {
        public const string Entity = "new_enqueteversion";
        public const string Id = "new_enqueteversionid";
        public const string Name = "new_name";
        public const string Enquete = "new_enquete";
        public const string Numero = "new_numero";
        public const string Definition = "new_definition";
        public const string Instantane = "new_instantane";
        public const string PublieeLe = "new_publieele";
    }

    public static class Question
    {
        public const string Entity = "new_question";
        public const string Id = "new_questionid";
        public const string Enquete = "new_enquete";
        public const string Cle = "new_cle";
        public const string Page = "new_page";
        public const string Ordre = "new_ordre";
        public const string LibelleFr = "new_libelle_fr";
        public const string LibelleAr = "new_libelle_ar";
        public const string LibelleEn = "new_libelle_en";
        public const string Type = "new_type";
        public const string Obligatoire = "new_obligatoire";
        public const string ConditionAffichage = "new_conditionaffichage";
        public const string Indicateur = "new_indicateur";
    }

    public static class OptionReponse
    {
        public const string Entity = "new_optionreponse";
        public const string Id = "new_optionreponseid";
        public const string Question = "new_question";
        public const string Valeur = "new_valeur";
        public const string LibelleFr = "new_libelle_fr";
        public const string LibelleAr = "new_libelle_ar";
        public const string LibelleEn = "new_libelle_en";
        public const string Ordre = "new_ordre";
    }

    public static class Invitation
    {
        public const string Entity = "new_invitation";
        public const string Id = "new_invitationid";
        public const string Enquete = "new_enquete";
        public const string Version = "new_version";
        public const string Contact = "new_contact";
        public const string ObjetLie = "new_objetlie";
        public const string Canal = "new_canal";
        public const string JetonHash = "new_jetonhash";
        public const string Expiration = "new_expiration";
        public const string Statut = "new_statut";

        public const int CanalEmail = 1, CanalTelephone = 2;
    }

    /// <summary>Longueurs maximales (colonnes du schéma et colonnes standard par défaut).</summary>
    public static class Limites
    {
        public const int ValeurTexte = 10000;      // new_reponsequestion.new_valeurtexte
        public const int TitreIncident = 200;      // incident.title
        public const int SujetActivite = 200;      // task.subject, email.subject
        public const int DescriptionIncident = 2000; // incident.description, task.description
        public const int Erreur = 4000;            // new_regleexecution.new_erreur
        public const int EnregistrementCree = 100; // new_regleexecution.new_enregistrementcree
    }

    public static class Reponse
    {
        public const string Entity = "new_reponse";
        public const string Id = "new_reponseid";
        public const string Invitation = "new_invitation";
        public const string Version = "new_version";
        public const string Contact = "new_contact";
        public const string Canal = "new_canal";
        public const string Agent = "new_agent";
        public const string Donnees = "new_donnees";
        public const string Statut = "new_statut";
        public const string NpsBrut = "new_npsbrut";
        public const string NpsContribution = "new_npscontribution";
        public const string CsatNote = "new_csatnote";
        public const string CsatContribution = "new_csatcontribution";
        public const string Ces = "new_ces";

        public const int StatutPartielle = 1, StatutTerminee = 2;
    }

    public static class ReponseQuestion
    {
        public const string Entity = "new_reponsequestion";
        public const string Id = "new_reponsequestionid";
        public const string Name = "new_name";
        public const string Reponse = "new_reponse";
        public const string Cle = "new_cle";
        public const string ValeurTexte = "new_valeurtexte";
        public const string ValeurNombre = "new_valeurnombre";
    }

    public static class Regle
    {
        public const string Entity = "new_regle";
        public const string Id = "new_regleid";
        public const string Enquete = "new_enquete";
        public const string Name = "new_name";
        public const string Conditions = "new_conditions";
        public const string TypeAction = "new_typeaction";
        public const string TitreModele = "new_titremodele";
        public const string File = "new_file";
        public const string Priorite = "new_priorite";
        public const string Destinataire = "new_destinataire";
        public const string Active = "new_active";
    }

    public static class RegleExecution
    {
        public const string Entity = "new_regleexecution";
        public const string Name = "new_name";
        public const string Regle = "new_regle";
        public const string Reponse = "new_reponse";
        public const string Resultat = "new_resultat";
        public const string EnregistrementCree = "new_enregistrementcree";
        public const string Erreur = "new_erreur";

        public const int ResultatSucces = 1, ResultatErreur = 2, ResultatEnCours = 3;
    }
}
