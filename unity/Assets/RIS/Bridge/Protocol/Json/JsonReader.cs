using System.Globalization;
using System.Text;

namespace RIS.Bridge.Protocol.Json
{
    /// <summary>Strict RFC 8259 parser into <see cref="JsonNode"/>.</summary>
    public sealed class JsonReader
    {
        private readonly string s;
        private int pos;
        private const int MaxDepth = 64;

        private JsonReader(string text) { s = text; }

        public static JsonNode Parse(string text)
        {
            if (text == null) throw new ProtocolException("JSON text is null.");
            var r = new JsonReader(text);
            r.SkipWs();
            var node = r.Value(0);
            r.SkipWs();
            if (r.pos != text.Length) throw r.Error("Unexpected text after the JSON value");
            return node;
        }

        private JsonNode Value(int depth)
        {
            if (depth > MaxDepth) throw Error("Nesting too deep");
            if (pos >= s.Length) throw Error("Unexpected end of input");
            char c = s[pos];
            switch (c)
            {
                case '{': return Obj(depth);
                case '[': return Arr(depth);
                case '"': return JsonNode.String(Str());
                case 't': Expect("true"); return JsonNode.Bool(true);
                case 'f': Expect("false"); return JsonNode.Bool(false);
                case 'n': Expect("null"); return JsonNode.Null();
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return Num();
                    throw Error($"Unexpected character '{c}'");
            }
        }

        private JsonNode Obj(int depth)
        {
            pos++;
            var o = JsonNode.Object();
            SkipWs();
            if (Peek() == '}') { pos++; return o; }
            while (true)
            {
                SkipWs();
                if (Peek() != '"') throw Error("Expected a key string");
                string key = Str();
                SkipWs();
                if (Peek() != ':') throw Error("Expected ':'");
                pos++;
                SkipWs();
                o.Set(key, Value(depth + 1));
                SkipWs();
                char c = Peek();
                pos++;
                if (c == '}') return o;
                if (c != ',') throw Error("Expected ',' or '}'");
            }
        }

        private JsonNode Arr(int depth)
        {
            pos++;
            var a = JsonNode.Array();
            SkipWs();
            if (Peek() == ']') { pos++; return a; }
            while (true)
            {
                SkipWs();
                a.Add(Value(depth + 1));
                SkipWs();
                char c = Peek();
                pos++;
                if (c == ']') return a;
                if (c != ',') throw Error("Expected ',' or ']'");
            }
        }

        private string Str()
        {
            pos++;
            var sb = new StringBuilder();
            while (true)
            {
                if (pos >= s.Length) throw Error("Unterminated string");
                char c = s[pos++];
                if (c == '"') return sb.ToString();
                if (c < 0x20) throw Error("Control character in string");
                if (c != '\\') { sb.Append(c); continue; }
                if (pos >= s.Length) throw Error("Unterminated escape");
                char e = s[pos++];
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
                        if (pos + 4 > s.Length) throw Error("Bad \\u escape");
                        if (!int.TryParse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            throw Error("Bad \\u escape");
                        sb.Append((char)code);
                        pos += 4;
                        break;
                    default: throw Error($"Bad escape '\\{e}'");
                }
            }
        }

        private JsonNode Num()
        {
            int start = pos;
            if (Peek() == '-') pos++;
            if (Peek() == '0') pos++;
            else if (IsDigit(Peek())) while (IsDigit(Peek())) pos++;
            else throw Error("Bad number");
            if (Peek() == '.')
            {
                pos++;
                if (!IsDigit(Peek())) throw Error("Bad number fraction");
                while (IsDigit(Peek())) pos++;
            }
            if (Peek() == 'e' || Peek() == 'E')
            {
                pos++;
                if (Peek() == '+' || Peek() == '-') pos++;
                if (!IsDigit(Peek())) throw Error("Bad number exponent");
                while (IsDigit(Peek())) pos++;
            }
            string t = s.Substring(start, pos - start);
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                throw Error($"Bad number '{t}'");
            return JsonNode.Number(d);
        }

        private void Expect(string word)
        {
            if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) throw Error($"Expected '{word}'");
            pos += word.Length;
        }

        private char Peek() => pos < s.Length ? s[pos] : '\0';
        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private void SkipWs()
        {
            while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\n' || s[pos] == '\r')) pos++;
        }

        private ProtocolException Error(string msg) => new ProtocolException($"JSON: {msg} at position {pos}.");
    }
}
