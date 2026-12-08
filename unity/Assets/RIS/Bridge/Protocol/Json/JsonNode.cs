using System;
using System.Collections.Generic;

namespace RIS.Bridge.Protocol.Json
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>Minimal JSON DOM for the bridge.</summary>
    public sealed class JsonNode
    {
        public JsonKind Kind { get; private set; }
        private double num;
        private string str;
        private bool flag;
        private List<JsonNode> items;
        private List<KeyValuePair<string, JsonNode>> members;
        private Dictionary<string, JsonNode> index;

        private JsonNode(JsonKind kind) { Kind = kind; }

        public static JsonNode Null() => new JsonNode(JsonKind.Null);
        public static JsonNode Bool(bool b) => new JsonNode(JsonKind.Bool) { flag = b };
        public static JsonNode String(string s) => s == null ? Null() : new JsonNode(JsonKind.String) { str = s };
        public static JsonNode Array() => new JsonNode(JsonKind.Array) { items = new List<JsonNode>() };
        public static JsonNode Object() => new JsonNode(JsonKind.Object)
        {
            members = new List<KeyValuePair<string, JsonNode>>(), index = new Dictionary<string, JsonNode>(),
        };

        public static JsonNode Number(double d) =>
            double.IsNaN(d) || double.IsInfinity(d) ? Null() : new JsonNode(JsonKind.Number) { num = d };

        public static JsonNode Numbers(IEnumerable<double> values)
        {
            var a = Array();
            foreach (double v in values) a.Add(Number(v));
            return a;
        }

        public static JsonNode Numbers(IEnumerable<float> values)
        {
            var a = Array();
            foreach (float v in values) a.Add(Number(v));
            return a;
        }

        public static JsonNode Integers(IEnumerable<int> values)
        {
            var a = Array();
            foreach (int v in values) a.Add(Number(v));
            return a;
        }

        // ---- building ----
        public JsonNode Add(JsonNode item)
        {
            if (Kind != JsonKind.Array) throw new InvalidOperationException("Add(item) needs an array.");
            items.Add(item ?? Null());
            return this;
        }

        public JsonNode Set(string key, JsonNode value)
        {
            if (Kind != JsonKind.Object) throw new InvalidOperationException("Set(key) needs an object.");
            value = value ?? Null();
            if (index.ContainsKey(key))
            {
                int i = members.FindIndex(m => m.Key == key);
                members[i] = new KeyValuePair<string, JsonNode>(key, value);
            }
            else members.Add(new KeyValuePair<string, JsonNode>(key, value));
            index[key] = value;
            return this;
        }

        public JsonNode Set(string key, double v) => Set(key, Number(v));
        public JsonNode Set(string key, long v) => Set(key, Number(v));
        public JsonNode Set(string key, bool v) => Set(key, Bool(v));
        public JsonNode Set(string key, string v) => Set(key, String(v));

        // ---- reading ----
        public bool IsNull => Kind == JsonKind.Null;
        public int Count => Kind == JsonKind.Array ? items.Count : Kind == JsonKind.Object ? members.Count : 0;
        public IReadOnlyList<JsonNode> Items => Kind == JsonKind.Array ? items : (IReadOnlyList<JsonNode>)System.Array.Empty<JsonNode>();
        public IReadOnlyList<KeyValuePair<string, JsonNode>> Members =>
            Kind == JsonKind.Object ? members : (IReadOnlyList<KeyValuePair<string, JsonNode>>)System.Array.Empty<KeyValuePair<string, JsonNode>>();

        public JsonNode this[int i] => Items[i];

        /// <summary>Member or null when missing (no exception).</summary>
        public JsonNode Opt(string key) => Kind == JsonKind.Object && index.TryGetValue(key, out var v) ? v : null;
        public bool Has(string key) => Opt(key) != null;

        /// <summary>Required member: throws ProtocolException naming the field.</summary>
        public JsonNode Req(string key)
        {
            if (Kind != JsonKind.Object) throw new ProtocolException($"Expected an object to read '{key}'.");
            if (!index.TryGetValue(key, out var v)) throw new ProtocolException($"Missing field '{key}'.");
            return v;
        }

        public double AsDouble()
        {
            if (Kind == JsonKind.Null) return double.NaN;
            if (Kind != JsonKind.Number) throw new ProtocolException($"Expected a number, got {Kind}.");
            return num;
        }

        public long AsLong()
        {
            double d = AsDouble();
            if (double.IsNaN(d) || d != Math.Floor(d) || Math.Abs(d) > 9007199254740992.0)
                throw new ProtocolException($"Expected an integer (|v| <= 2^53), got {d}.");
            return (long)d;
        }

        public int AsInt() => checked((int)AsLong());

        public bool AsBool()
        {
            if (Kind != JsonKind.Bool) throw new ProtocolException($"Expected a bool, got {Kind}.");
            return flag;
        }

        public string AsString()
        {
            if (Kind == JsonKind.Null) return null;
            if (Kind != JsonKind.String) throw new ProtocolException($"Expected a string, got {Kind}.");
            return str;
        }

        /// <summary>Array of numbers (null entries become NaN).</summary>
        public double[] AsDoubles()
        {
            if (Kind == JsonKind.Number || Kind == JsonKind.Null) return new[] { AsDouble() };
            if (Kind != JsonKind.Array) throw new ProtocolException($"Expected an array, got {Kind}.");
            var r = new double[items.Count];
            for (int i = 0; i < r.Length; i++) r[i] = items[i].AsDouble();
            return r;
        }

        public float[] AsFloats()
        {
            var d = AsDoubles();
            var r = new float[d.Length];
            for (int i = 0; i < d.Length; i++) r[i] = (float)d[i];
            return r;
        }

        public int[] AsInts()
        {
            if (Kind == JsonKind.Number) return new[] { AsInt() };
            if (Kind != JsonKind.Array) throw new ProtocolException($"Expected an array, got {Kind}.");
            var r = new int[items.Count];
            for (int i = 0; i < r.Length; i++) r[i] = items[i].AsInt();
            return r;
        }

        // typed shortcuts for required / optional members
        public double D(string key) => Req(key).AsDouble();
        public long L(string key) => Req(key).AsLong();
        public int I(string key) => Req(key).AsInt();
        public bool B(string key) => Req(key).AsBool();
        public string S(string key) => Req(key).AsString();
        public double D(string key, double fallback) => Opt(key) is JsonNode n ? n.AsDouble() : fallback;
        public int I(string key, int fallback) => Opt(key) is JsonNode n && !n.IsNull ? n.AsInt() : fallback;
        public bool B(string key, bool fallback) => Opt(key) is JsonNode n && !n.IsNull ? n.AsBool() : fallback;
        public string S(string key, string fallback) => Opt(key) is JsonNode n && !n.IsNull ? n.AsString() : fallback;

        public override string ToString() => JsonWriter.Write(this);
    }
}
