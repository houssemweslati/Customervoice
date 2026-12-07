using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Enquetes.Domain.Model;

namespace Enquetes.Domain.Json
{
    /// <summary>
    /// Lit <c>inet_reponse.inet_donnees</c> (format SurveyJS <c>{cle: valeur}</c>) sans dépendance externe.
    /// Nombres → Nombre, tableaux → Choix, booléens → Booleen, chaînes → Texte ; null et objets imbriqués ignorés.
    /// </summary>
    public static class ResponseJson
    {
        public static Dictionary<string, AnswerValue> Parse(string json)
        {
            var result = new Dictionary<string, AnswerValue>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            var r = new Reader(json);
            r.Expect('{');
            if (!r.TryConsume('}'))
            {
                do
                {
                    var cle = r.ReadString();
                    r.Expect(':');
                    var v = ToAnswer(r.ReadValue());
                    if (v != null) result[cle] = v;
                } while (r.TryConsume(','));
                r.Expect('}');
            }
            r.ExpectEnd();
            return result;
        }

        static AnswerValue ToAnswer(object v)
        {
            if (v is decimal) return AnswerValue.FromNombre((decimal)v);
            if (v is bool) return AnswerValue.FromBooleen((bool)v);
            if (v is string) return AnswerValue.FromTexte((string)v);
            var list = v as List<object>;
            if (list != null)
            {
                var choix = new List<string>();
                foreach (var x in list)
                    if (x is string) choix.Add((string)x);
                    else if (x is decimal) choix.Add(((decimal)x).ToString(CultureInfo.InvariantCulture));
                return AnswerValue.FromChoix(choix);
            }
            return null; // null ou objet imbriqué
        }

        sealed class Reader
        {
            readonly string _s; int _i;
            public Reader(string s) { _s = s; }

            void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }
            FormatException Err(string m) { return new FormatException("JSON des réponses invalide (position " + _i + ") : " + m); }

            public void Expect(char c) { Ws(); if (_i >= _s.Length || _s[_i] != c) throw Err("« " + c + " » attendu"); _i++; }
            public bool TryConsume(char c) { Ws(); if (_i < _s.Length && _s[_i] == c) { _i++; return true; } return false; }
            public void ExpectEnd() { Ws(); if (_i != _s.Length) throw Err("contenu après la fin"); }

            public object ReadValue()
            {
                Ws();
                if (_i >= _s.Length) throw Err("valeur attendue");
                var c = _s[_i];
                if (c == '"') return ReadString();
                if (c == '{') { SkipObject(); return new object(); }
                if (c == '[')
                {
                    _i++;
                    var l = new List<object>();
                    if (TryConsume(']')) return l;
                    do l.Add(ReadValue()); while (TryConsume(','));
                    Expect(']');
                    return l;
                }
                if (Lit("true")) return true;
                if (Lit("false")) return false;
                if (Lit("null")) return null;
                return ReadNumber();
            }

            void SkipObject()
            {
                Expect('{');
                if (TryConsume('}')) return;
                do { ReadString(); Expect(':'); ReadValue(); } while (TryConsume(','));
                Expect('}');
            }

            bool Lit(string w)
            {
                if (string.CompareOrdinal(_s, _i, w, 0, w.Length) != 0) return false;
                _i += w.Length; return true;
            }

            decimal ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                decimal d;
                if (_i == start || !decimal.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    throw Err("nombre invalide");
                return d;
            }

            public string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (_i >= _s.Length) throw Err("chaîne non terminée");
                    var c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) throw Err("échappement incomplet");
                    var e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            int code;
                            if (_i + 4 > _s.Length || !int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                throw Err("\\u invalide");
                            sb.Append((char)code); _i += 4; break;
                        default: throw Err("échappement inconnu");
                    }
                }
            }
        }
    }
}
