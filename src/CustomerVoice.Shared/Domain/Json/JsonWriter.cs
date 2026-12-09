using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CustomerVoice.Domain.Json
{
    /// <summary>Écrivain JSON minimal (aucune dépendance), avec gestion automatique des virgules et échappement complet.</summary>
    public sealed class JsonWriter
    {
        readonly StringBuilder _sb = new StringBuilder();
        readonly Stack<bool> _first = new Stack<bool>();
        bool _afterName;

        public JsonWriter BeginObject() { Separator(); _sb.Append('{'); _first.Push(true); return this; }
        public JsonWriter EndObject() { _first.Pop(); _sb.Append('}'); return this; }
        public JsonWriter BeginArray() { Separator(); _sb.Append('['); _first.Push(true); return this; }
        public JsonWriter EndArray() { _first.Pop(); _sb.Append(']'); return this; }

        public JsonWriter Name(string name)
        {
            Separator();
            WriteString(name);
            _sb.Append(':');
            _afterName = true;
            return this;
        }

        public JsonWriter Value(string v) { Separator(); if (v == null) _sb.Append("null"); else WriteString(v); return this; }
        public JsonWriter Value(decimal v) { Separator(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(int v) { Separator(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(bool v) { Separator(); _sb.Append(v ? "true" : "false"); return this; }

        public override string ToString() { return _sb.ToString(); }

        void Separator()
        {
            if (_afterName) { _afterName = false; return; }
            if (_first.Count == 0) return;
            if (_first.Peek()) { _first.Pop(); _first.Push(false); }
            else _sb.Append(',');
        }

        /// <summary>Contenu échappé d'une chaîne JSON, sans les guillemets qui l'entourent.</summary>
        public static string Escape(string s)
        {
            var w = new JsonWriter();
            w.WriteString(s ?? "");
            var t = w._sb.ToString();
            return t.Substring(1, t.Length - 2);
        }

        void WriteString(string s)
        {
            _sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    case '\b': _sb.Append("\\b"); break;
                    case '\f': _sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029)
                            _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }
}
