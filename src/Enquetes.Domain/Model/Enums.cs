namespace Enquetes.Domain.Model
{
    /// <summary>Type de question. Valeurs CRM de <c>new_type</c> = (int)type + 1.</summary>
    public enum QuestionType { ChoixUnique, ChoixMultiple, Etoiles, Nps, OuiNon, TexteCourt, TexteLong, Date }

    /// <summary>Indicateur porté par une question. Valeurs CRM de <c>new_indicateur</c> = (int)indicateur + 1.</summary>
    public enum Indicateur { Aucun, Nps, Csat, Ces }

    /// <summary>Canal de réponse. Valeurs CRM de <c>new_canal</c> = (int)canal + 1.</summary>
    public enum Canal { Email, Telephone }
}
