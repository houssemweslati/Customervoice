using System.Globalization;

namespace CustomerVoice.Domain.Rules
{
    public static class Nombres
    {
        /// <summary>
        /// Lit un nombre saisi par un utilisateur : « 2,5 » et « 2.5 » valent 2,5 (la virgule est toujours décimale,
        /// jamais un séparateur de milliers). Refuse tout ce qui n'est pas un nombre simple.
        /// </summary>
        public static bool TryParse(string s, out decimal valeur)
        {
            valeur = 0;
            if (s == null) return false;
            var t = s.Trim();
            if (t.IndexOf(',') >= 0)
            {
                if (t.IndexOf('.') >= 0 || t.IndexOf(',') != t.LastIndexOf(',')) return false;
                t = t.Replace(',', '.');
            }
            return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valeur);
        }
    }
}
