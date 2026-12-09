using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Publishing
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
            ValidateLogic(draft, langues, erreurs);
            return erreurs;
        }

        static void ValidateLogic(SurveyDraft draft, List<string> langues, List<string> erreurs)
        {
            var pagesExistantes = new HashSet<int>(draft.Questions.Select(q => q.Page));
            foreach (var p in draft.Logic.Pages)
            {
                var nom = "Page " + p.Numero + " : ";
                if (!pagesExistantes.Contains(p.Numero)) { erreurs.Add(nom + "aucune question sur cette page."); continue; }
                if (p.Condition != null)
                {
                    var cible = Cible(draft, p.Condition);
                    if (cible == null || cible.Page >= p.Numero)
                        erreurs.Add(nom + "la condition doit porter sur une question d'une page précédente.");
                }
            }
            for (int i = 0; i < draft.Logic.Disqualifications.Count; i++)
                ValidateMessage("Disqualification n°" + (i + 1) + " : ", draft, draft.Logic.Disqualifications[i].Condition,
                    draft.Logic.Disqualifications[i].Message, langues, erreurs);
            for (int i = 0; i < draft.Logic.Fins.Count; i++)
                ValidateMessage("Fin conditionnelle n°" + (i + 1) + " : ", draft, draft.Logic.Fins[i].Condition,
                    draft.Logic.Fins[i].Message, langues, erreurs);
        }

        static void ValidateMessage(string nom, SurveyDraft draft, Condition c, Libelle message, List<string> langues, List<string> erreurs)
        {
            if (c == null) erreurs.Add(nom + "condition manquante.");
            else if (Cible(draft, c) == null)
                erreurs.Add(nom + "question « " + Cle(c) + " » inconnue.");
            foreach (var lang in langues)
                if (string.IsNullOrWhiteSpace(message == null ? null : message.Get(lang)))
                    erreurs.Add(nom + "message " + NomsLangues[lang] + " manquant.");
        }

        /// <summary>Clé de question visée (<c>q:cle</c> ou <c>q:cle.ligne</c>) ; le champ brut sinon.</summary>
        static string Cle(Condition c)
        {
            if (c.Champ == null || !c.Champ.StartsWith("q:")) return c.Champ;
            var cle = c.Champ.Substring(2);
            var point = cle.IndexOf('.');
            return point < 0 ? cle : cle.Substring(0, point);
        }

        static QuestionDefinition Cible(SurveyDraft draft, Condition c)
        {
            if (c.Champ == null || !c.Champ.StartsWith("q:")) return null;
            var cle = Cle(c);
            return draft.Questions.FirstOrDefault(q => q.Cle == cle);
        }
    }
}
