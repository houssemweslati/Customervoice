namespace CustomerVoice.Domain.Model
{
    /// <summary>Type de question. Valeurs CRM de <c>inet_type</c> = (int)type + 1.</summary>
    public enum QuestionType { ChoixUnique, ChoixMultiple, Etoiles, Nps, OuiNon, TexteCourt, TexteLong, Date, Matrice, Classement, Emoticones, Liste, Fichier }

    /// <summary>Indicateur porté par une question. Valeurs CRM de <c>inet_indicateur</c> = (int)indicateur + 1.</summary>
    public enum Indicateur { Aucun, Nps, Csat, Ces }

    /// <summary>Canal de réponse. Valeurs CRM de <c>inet_canal</c> = (int)canal + 1.</summary>
    public enum Canal { Email, Telephone }
}
