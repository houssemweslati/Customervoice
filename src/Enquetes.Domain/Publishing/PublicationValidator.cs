using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Enquetes.Domain.Model;

namespace Enquetes.Domain.Publishing
{
    /// <summary>Vérifie qu'un brouillon peut être publié. Chaque message nomme la question concernée.</summary>
    public static class PublicationValidator
    {
        static readonly Regex CleValide = new Regex("^[a-z][a-z0-9_]{0,49}$");
        static readonly Dictionary<string, string> NomsLangues = new Dictionary<string, string>
        {
            { "fr", "français" }, { "ar", "arabe" }, { "en", "anglais" },
        };

        public static IReadOnlyList<string> Validate(SurveyDraft draft)
        {
            var erreurs = new List<string>();
            if (draft.Questions.Count == 0) { erreurs.Add("L'enquête ne contient aucune question."); return erreurs; }

            var langues = draft.Langues.Where(NomsLangues.ContainsKey).ToList();
            var doublons = new HashSet<string>(draft.Questions.GroupBy(q => q.Cle).Where(g => g.Count() > 1).Select(g => g.Key));
            var signalees = new HashSet<string>();

            for (int i = 0; i < draft.Questions.Count; i++)
            {
                var q = draft.Questions[i];
                if (string.IsNullOrWhiteSpace(q.Cle)) { erreurs.Add("Question n°" + (i + 1) + " : clé vide."); continue; }
                var nom = "Question « " + q.Cle + " » : ";

                if (!CleValide.IsMatch(q.Cle))
                    erreurs.Add(nom + "clé invalide (lettres minuscules, chiffres et _ uniquement, 50 caractères au plus, commence par une lettre).");
                if (doublons.Contains(q.Cle) && signalees.Add(q.Cle))
                    erreurs.Add(nom + "clé en double.");

                if (!System.Enum.IsDefined(typeof(QuestionType), q.Type)) erreurs.Add(nom + "type de question inconnu.");
                if (!System.Enum.IsDefined(typeof(Indicateur), q.Indicateur)) erreurs.Add(nom + "indicateur inconnu.");

                foreach (var lang in langues)
                    if (string.IsNullOrWhiteSpace(q.Libelle == null ? null : q.Libelle.Get(lang)))
                        erreurs.Add(nom + "libellé " + NomsLangues[lang] + " manquant.");

                if (q.Type == QuestionType.Matrice)
                {
                    if (q.Lignes.Count < 1) erreurs.Add(nom + "la matrice doit avoir au moins une ligne.");
                    if (q.Options.Count < 2) erreurs.Add(nom + "la matrice doit avoir au moins 2 colonnes.");
                    foreach (var o in q.Lignes.Concat(q.Options))
                        foreach (var lang in langues)
                            if (string.IsNullOrWhiteSpace(o.Libelle == null ? null : o.Libelle.Get(lang)))
                                erreurs.Add(nom + "libellé " + NomsLangues[lang] + " manquant pour « " + o.Valeur + " ».");
                }
                else if (q.Type == QuestionType.ChoixUnique || q.Type == QuestionType.ChoixMultiple
                    || q.Type == QuestionType.Classement || q.Type == QuestionType.Liste)
                {
                    if (q.Options.Count < 2) erreurs.Add(nom + "au moins 2 options sont nécessaires.");
                    foreach (var o in q.Options)
                        foreach (var lang in langues)
                            if (string.IsNullOrWhiteSpace(o.Libelle == null ? null : o.Libelle.Get(lang)))
                                erreurs.Add(nom + "libellé " + NomsLangues[lang] + " manquant pour l'option « " + o.Valeur + " ».");
                    if (q.Options.Any(o => string.IsNullOrWhiteSpace(o.Valeur)))
                        erreurs.Add(nom + "une option n'a pas de valeur.");
                }

                if (q.Indicateur == Indicateur.Nps && q.Type != QuestionType.Nps)
                    erreurs.Add(nom + "l'indicateur NPS exige une question de type NPS (0 à 10).");
                if ((q.Indicateur == Indicateur.Csat || q.Indicateur == Indicateur.Ces) && q.Type != QuestionType.Etoiles && q.Type != QuestionType.Emoticones)
                    erreurs.Add(nom + "les indicateurs CSAT et CES exigent une question de type étoiles ou émoticônes (1 à 5).");

                var c = q.ConditionAffichage;
                if (c != null)
                {
                    var cible = c.Champ != null && c.Champ.StartsWith("q:")
                        ? draft.Questions.FirstOrDefault(x => x.Cle == c.Champ.Substring(2)) : null;
                    bool anterieure = cible != null && (cible.Page < q.Page || (cible.Page == q.Page && cible.Ordre < q.Ordre));
                    if (!anterieure)
                        erreurs.Add(nom + "la condition d'affichage doit porter sur une question précédente.");
                }
            }
            return erreurs;
        }
    }
}
