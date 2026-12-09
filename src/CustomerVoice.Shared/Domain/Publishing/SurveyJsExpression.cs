using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CustomerVoice.Domain.Model;
using CustomerVoice.Domain.Rules;

namespace CustomerVoice.Domain.Publishing
{
    public static class SurveyJsExpression
    {
        /// <summary>
        /// Expression SurveyJS d'une condition sur une question (<c>q:cle</c>) ou une ligne de matrice (<c>q:cle.ligne</c>),
        /// ou <c>null</c> si la condition est absente ou ne porte pas sur une question.
        /// </summary>
        public static string From(Condition c, IReadOnlyList<QuestionDefinition> all)
        {
            if (c == null || c.Champ == null || !c.Champ.StartsWith("q:")) return null;
            var cle = c.Champ.Substring(2);
            var point = cle.IndexOf('.');
            var cleQuestion = point < 0 ? cle : cle.Substring(0, point);
            var cible = all.FirstOrDefault(x => x.Cle == cleQuestion);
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
