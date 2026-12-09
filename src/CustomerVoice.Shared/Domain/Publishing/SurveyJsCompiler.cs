using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CustomerVoice.Domain.Json;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Publishing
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
                var pl = draft.Logic.Pages.FirstOrDefault(p => p.Numero == page.Key);
                if (pl != null && pl.Titre != null) { w.Name("title"); Localized(w, pl.Titre, langues); }
                var pageIf = pl == null ? null : SurveyJsExpression.From(pl.Condition, draft.Questions);
                if (pageIf != null) w.Name("visibleIf").Value(pageIf);
                w.Name("elements").BeginArray();
                foreach (var q in page.OrderBy(x => x.Ordre)) Question(w, q, langues, draft.Questions);
                w.EndArray().EndObject();
            }
            w.EndArray();

            // Disqualifications : fin immédiate (trigger « complete ») et message ; puis fins conditionnelles.
            var disq = draft.Logic.Disqualifications.Select(d => new { Expr = SurveyJsExpression.From(d.Condition, draft.Questions), d.Message })
                .Where(x => x.Expr != null).ToList();
            if (disq.Count > 0)
            {
                w.Name("triggers").BeginArray();
                foreach (var d in disq) w.BeginObject().Name("type").Value("complete").Name("expression").Value(d.Expr).EndObject();
                w.EndArray();
            }
            var fins = disq.Select(d => new { d.Expr, d.Message })
                .Concat(draft.Logic.Fins.Select(f => new { Expr = SurveyJsExpression.From(f.Condition, draft.Questions), f.Message }).Where(x => x.Expr != null))
                .ToList();
            if (fins.Count > 0)
            {
                w.Name("completedHtmlOnCondition").BeginArray();
                foreach (var f in fins)
                {
                    w.BeginObject().Name("expression").Value(f.Expr).Name("html");
                    Localized(w, f.Message ?? new Libelle("", "", ""), langues);
                    w.EndObject();
                }
                w.EndArray();
            }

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
            return SurveyJsExpression.From(c, all);
        }
    }
}
