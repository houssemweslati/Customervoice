using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Enquetes.Domain.Json;
using Enquetes.Domain.Model;
using Enquetes.Domain.Rules;

namespace Enquetes.Domain.Publishing
{
    /// <summary>Transforme un brouillon en définition SurveyJS (rendue à l'identique par le portail et le questionnaire agent).</summary>
    public static class SurveyJsCompiler
    {
        static readonly string[] OrdreLangues = { "fr", "ar", "en" };

        public static string Compile(SurveyDraft draft)
        {
            var langues = OrdreLangues.Where(l => draft.Langues.Contains(l)).ToList();
            if (langues.Count == 0) langues.Add("fr");

            var w = new JsonWriter().BeginObject();
            w.Name("title").Value(draft.Nom);
            if (draft.MessageFin != null) { w.Name("completedHtml"); Localized(w, draft.MessageFin, langues); }

            w.Name("pages").BeginArray();
            foreach (var page in draft.Questions.GroupBy(q => q.Page).OrderBy(g => g.Key))
            {
                w.BeginObject().Name("name").Value("page" + page.Key.ToString(CultureInfo.InvariantCulture));
                w.Name("elements").BeginArray();
                foreach (var q in page.OrderBy(x => x.Ordre)) Question(w, q, langues, draft.Questions);
                w.EndArray().EndObject();
            }
            w.EndArray();

            return w.EndObject().ToString();
        }

        static void Question(JsonWriter w, QuestionDefinition q, List<string> langues, IReadOnlyList<QuestionDefinition> all)
        {
            w.BeginObject();
            switch (q.Type)
            {
                case QuestionType.ChoixUnique: w.Name("type").Value("radiogroup"); break;
                case QuestionType.ChoixMultiple: w.Name("type").Value("checkbox"); break;
                case QuestionType.Etoiles:
                    w.Name("type").Value("rating").Name("rateMin").Value(1).Name("rateMax").Value(5).Name("rateType").Value("stars");
                    break;
                case QuestionType.Nps: w.Name("type").Value("rating").Name("rateMin").Value(0).Name("rateMax").Value(10); break;
                case QuestionType.OuiNon: w.Name("type").Value("boolean"); break;
                case QuestionType.TexteCourt: w.Name("type").Value("text"); break;
                case QuestionType.TexteLong: w.Name("type").Value("comment"); break;
                case QuestionType.Date: w.Name("type").Value("text").Name("inputType").Value("date"); break;
                case QuestionType.Matrice: w.Name("type").Value("matrix"); break;
                case QuestionType.Classement: w.Name("type").Value("ranking"); break;
                case QuestionType.Emoticones:
                    w.Name("type").Value("rating").Name("rateMin").Value(1).Name("rateMax").Value(5).Name("rateType").Value("smileys");
                    break;
                case QuestionType.Liste: w.Name("type").Value("dropdown"); break;
                case QuestionType.Fichier:
                    w.Name("type").Value("file").Name("maxSize").Value(5242880).Name("acceptedTypes").Value(".pdf,.jpg,.jpeg,.png")
                     .Name("storeDataAsText").Value(false);
                    break;
            }
            w.Name("name").Value(q.Cle);
            w.Name("title"); Localized(w, q.Libelle, langues);
            w.Name("isRequired").Value(q.Obligatoire);

            if (q.Type == QuestionType.Matrice)
            {
                w.Name("columns"); Options(w, q.Options, langues);
                w.Name("rows"); Options(w, q.Lignes, langues);
            }
            else if (q.Type == QuestionType.ChoixUnique || q.Type == QuestionType.ChoixMultiple
                || q.Type == QuestionType.Classement || q.Type == QuestionType.Liste)
            {
                w.Name("choices").BeginArray();
                foreach (var o in q.Options.OrderBy(x => x.Ordre))
                {
                    w.BeginObject().Name("value").Value(o.Valeur).Name("text");
                    Localized(w, o.Libelle, langues);
                    w.EndObject();
                }
                w.EndArray();
            }

            var visibleIf = VisibleIf(q.ConditionAffichage, all);
            if (visibleIf != null) w.Name("visibleIf").Value(visibleIf);
            w.EndObject();
        }

        static void Options(JsonWriter w, IReadOnlyList<OptionDefinition> options, List<string> langues)
        {
            w.BeginArray();
            foreach (var o in options.OrderBy(x => x.Ordre))
            {
                w.BeginObject().Name("value").Value(o.Valeur).Name("text");
                Localized(w, o.Libelle, langues);
                w.EndObject();
            }
            w.EndArray();
        }

        static void Localized(JsonWriter w, Libelle l, List<string> langues)
        {
            w.BeginObject();
            w.Name("default").Value(l.Get(langues[0]) ?? "");
            foreach (var lang in langues.Skip(1)) w.Name(lang).Value(l.Get(lang) ?? "");
            w.EndObject();
        }

        /// <summary>Expression SurveyJS, ou <c>null</c> (pas de condition, ou condition non exprimable).</summary>
        public static string VisibleIf(Condition c, IReadOnlyList<QuestionDefinition> all)
        {
            if (c == null || c.Champ == null || !c.Champ.StartsWith("q:")) return null;
            var cle = c.Champ.Substring(2);
            var cible = all.FirstOrDefault(x => x.Cle == cle);
            var gauche = "{" + cle + "}";

            string valeur;
            decimal n;
            if (cible != null && cible.Type == QuestionType.OuiNon && (c.Valeur == "oui" || c.Valeur == "non"))
                valeur = c.Valeur == "oui" ? "true" : "false";
            else if (Nombres.TryParse(c.Valeur, out n))
                valeur = n.ToString(CultureInfo.InvariantCulture);
            else
                valeur = "'" + (c.Valeur ?? "").Replace("\\", "\\\\").Replace("'", "\\'") + "'";

            switch (c.Op)
            {
                case Operateur.Egal: return gauche + " = " + valeur;
                case Operateur.Different: return gauche + " != " + valeur;
                case Operateur.Inferieur: return gauche + " < " + valeur;
                case Operateur.InferieurOuEgal: return gauche + " <= " + valeur;
                case Operateur.Superieur: return gauche + " > " + valeur;
                case Operateur.SuperieurOuEgal: return gauche + " >= " + valeur;
                case Operateur.Contient: return gauche + " contains " + valeur;
                default: return null;
            }
        }
    }
}
