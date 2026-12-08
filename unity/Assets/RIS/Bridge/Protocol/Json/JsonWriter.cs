using System.Globalization;
using System.Text;

namespace RIS.Bridge.Protocol.Json
{
    /// <summary>Compact single-line JSON (one message per line, NDJSON).</summary>
    public static class JsonWriter
    {
        public static string Write(JsonNode node)
        {
            var sb = new StringBuilder(256);
            Write(sb, node);
            return sb.ToString();
        }

        private static void Write(StringBuilder sb, JsonNode n)
        {
            switch (n.Kind)
            {
                case JsonKind.Null: sb.Append("null"); break;
                case JsonKind.Bool: sb.Append(n.AsBool() ? "true" : "false"); break;
                case JsonKind.Number: WriteNumber(sb, n.AsDouble()); break;
                case JsonKind.String: WriteString(sb, n.AsString()); break;
                case JsonKind.Array:
                    sb.Append('[');
                    for (int i = 0; i < n.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, n[i]);
                    }
                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    sb.Append('{');
                    bool first = true;
                    foreach (var m in n.Members)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteString(sb, m.Key);
                        sb.Append(':');
                        Write(sb, m.Value);
                    }
                    sb.Append('}');
                    break;
            }
        }

        private static void WriteNumber(StringBuilder sb, double d)
        {
            if (d == System.Math.Floor(d) && System.Math.Abs(d) < 1e15)
                sb.Append(((long)d).ToString(CultureInfo.InvariantCulture));
            else
            {
                // "R" is not always round-trip on .NET Framework / Mono: verify, else use G17 (always exact)
                string r = d.ToString("R", CultureInfo.InvariantCulture);
                if (double.Parse(r, CultureInfo.InvariantCulture) != d) r = d.ToString("G17", CultureInfo.InvariantCulture);
                sb.Append(r);
            }
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
