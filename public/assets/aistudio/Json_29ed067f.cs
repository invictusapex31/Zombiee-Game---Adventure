using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wildbrush.World
{
    /// <summary>
    /// Just enough JSON for a recipe, without reflection (which a small web build strips). Objects,
    /// lists, texts, numbers, true, false and null; mistakes name their line.
    /// </summary>
    internal sealed class Json
    {
        private const int Deepest = 6;
        private readonly string text;
        private int at, depth;

        private Json(string text) => this.text = text;

        /// <summary>Throws <see cref="FormatException"/> with a message for a person.</summary>
        public static object Read(string text)
        {
            var reader = new Json(text);
            object value = reader.Value();
            reader.Space();
            if (reader.at < text.Length) throw reader.Wrong("there is more after the end");
            return value;
        }

        private FormatException Wrong(string what)
        {
            int line = 1;
            for (int i = 0; i < at && i < text.Length; i++)
                if (text[i] == '\n')
                    line++;
            return new FormatException($"line {line}: {what}");
        }

        private void Space()
        {
            while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
        }

        private bool Take(char c)
        {
            Space();
            if (at >= text.Length || text[at] != c) return false;
            at++;
            return true;
        }

        private object Value()
        {
            Space();
            if (at >= text.Length) throw Wrong("the file ends too early");
            if (Take('{')) return Object();
            if (Take('[')) return List();
            if (Take('"')) return Text();
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("null")) return null;
            int from = at;
            while (at < text.Length && "+-.eE0123456789".IndexOf(text[at]) >= 0) at++;
            if (at > from && double.TryParse(text.Substring(from, at - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
                && !double.IsInfinity(n))
                return n;
            at = from;
            throw Wrong("expected a value");
        }

        private bool Word(string word)
        {
            if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0) return false;
            at += word.Length;
            return true;
        }

        private Dictionary<string, object> Object()
        {
            if (++depth > Deepest) throw Wrong("too many { inside each other");
            var result = new Dictionary<string, object>();
            if (!Take('}'))
            {
                do
                {
                    if (!Take('"')) throw Wrong("expected a field name in \" \"");
                    string key = Text();
                    if (!Take(':')) throw Wrong($"expected : after \"{key}\"");
                    if (result.ContainsKey(key)) throw Wrong($"\"{key}\" is there twice");
                    result[key] = Value();
                } while (Take(','));
                if (!Take('}')) throw Wrong("expected , or }");
            }
            depth--;
            return result;
        }

        private List<object> List()
        {
            if (++depth > Deepest) throw Wrong("too many [ inside each other");
            var result = new List<object>();
            if (!Take(']'))
            {
                do result.Add(Value());
                while (Take(','));
                if (!Take(']')) throw Wrong("expected , or ]");
            }
            depth--;
            return result;
        }

        private string Text()
        {
            var result = new StringBuilder();
            while (at < text.Length && text[at] != '\n')
            {
                char c = text[at++];
                if (c == '"') return result.ToString();
                if (c != '\\')
                {
                    result.Append(c);
                    continue;
                }
                if (at >= text.Length) break;
                c = text[at++];
                if (c == '"' || c == '\\' || c == '/') result.Append(c);
                else if (c == 'n') result.Append('\n');
                else if (c == 't') result.Append('\t');
                else if (c == 'u' && at + 4 <= text.Length
                         && int.TryParse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                {
                    result.Append((char)code);
                    at += 4;
                }
                else throw Wrong($"\\{c} is not understood");
            }
            throw Wrong("a text has no closing \"");
        }
    }
}
