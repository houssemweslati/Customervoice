using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Enquetes.Installateur.Core
{
    /// <summary>
    /// JSON minimal sans dépendance (netstandard2.0 n'en a pas) : objets = Dictionary&lt;string, object&gt;,
    /// tableaux = List&lt;object&gt;, nombres = double, plus string, bool et null.
    /// </summary>
    public static class Json
    {
        public static object Lire(string s)
        {
            int i = 0;
            var v = Valeur(s, ref i);
            Espaces(s, ref i);
            if (i != s.Length) throw new FormatException("JSON : caractères en trop à la position " + i);
            return v;
        }

        public static Dictionary<string, object> Objet(string s) { return Lire(s) as Dictionary<string, object> ?? new Dictionary<string, object>(); }

        static void Espaces(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Valeur(string s, ref int i)
        {
            Espaces(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON incomplet");
            char c = s[i];
            if (c == '{')
            {
                var o = new Dictionary<string, object>(); i++;
                Espaces(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true)
                {
                    Espaces(s, ref i);
                    var k = Chaine(s, ref i);
                    Espaces(s, ref i);
                    if (s[i] != ':') throw new FormatException("JSON : « : » attendu");
                    i++;
                    o[k] = Valeur(s, ref i);
                    Espaces(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return o; }
                    throw new FormatException("JSON : « , » ou « } » attendu");
                }
            }
            if (c == '[')
            {
                var a = new List<object>(); i++;
                Espaces(s, ref i);
                if (s[i] == ']') { i++; return a; }
                while (true)
                {
                    a.Add(Valeur(s, ref i));
                    Espaces(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return a; }
                    throw new FormatException("JSON : « , » ou « ] » attendu");
                }
            }
            if (c == '"') return Chaine(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int d = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (d == i) throw new FormatException("JSON : valeur inattendue à la position " + i);
            return double.Parse(s.Substring(d, i - d), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static string Chaine(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON : chaîne attendue");
            i++;
            var sb = new StringBuilder();
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    switch (s[i])
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber)); i += 4; break;
                        default: sb.Append(s[i]); break;
                    }
                    i++;
                }
                else sb.Append(s[i++]);
            }
            i++;
            return sb.ToString();
        }

        public static string Ecrire(object v)
        {
            var sb = new StringBuilder();
            Ecrire(sb, v);
            return sb.ToString();
        }

        static void Ecrire(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string s) { Texte(sb, s); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is Guid g) { Texte(sb, g.ToString()); return; }
            if (v is DateTime dt) { Texte(sb, dt.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)); return; }
            if (v is int || v is long || v is double || v is decimal || v is float)
            { sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return; }
            if (v is IDictionary<string, object> o)
            {
                sb.Append('{'); bool premier = true;
                foreach (var kv in o) { if (!premier) sb.Append(','); premier = false; Texte(sb, kv.Key); sb.Append(':'); Ecrire(sb, kv.Value); }
                sb.Append('}'); return;
            }
            if (v is System.Collections.IEnumerable e)
            {
                sb.Append('['); bool premier = true;
                foreach (var x in e) { if (!premier) sb.Append(','); premier = false; Ecrire(sb, x); }
                sb.Append(']'); return;
            }
            Texte(sb, v.ToString());
        }

        static void Texte(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // Accès pratiques.
        public static string S(this Dictionary<string, object> o, string k) { object v; return o != null && o.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null; }
        public static int? I(this Dictionary<string, object> o, string k) { object v; return o != null && o.TryGetValue(k, out v) && v is double d ? (int?)(int)d : null; }
        public static bool B(this Dictionary<string, object> o, string k) { object v; return o != null && o.TryGetValue(k, out v) && v is bool b && b; }
        public static Guid? G(this Dictionary<string, object> o, string k) { Guid g; var s = S(o, k); return s != null && Guid.TryParse(s, out g) ? (Guid?)g : null; }
        public static Dictionary<string, object> O(this Dictionary<string, object> o, string k) { object v; return o != null && o.TryGetValue(k, out v) ? v as Dictionary<string, object> : null; }
        public static List<object> A(this Dictionary<string, object> o, string k) { object v; return o != null && o.TryGetValue(k, out v) && v is List<object> l ? l : new List<object>(); }
    }
}
