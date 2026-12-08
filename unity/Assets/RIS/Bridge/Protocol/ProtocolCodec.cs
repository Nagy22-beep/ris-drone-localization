using System;
using System.Collections.Generic;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Numerics;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Protocol
{
    /// <summary>
    /// Bridge schema 2 codec: one message = one JSON object on one line (NDJSON), envelope fields "type", "schema_version",
    /// "id" followed by the body.
    /// </summary>
    public static class ProtocolCodec
    {
        private const double MaxExactInteger = 9007199254740992.0;   // 2^53

        // ================= encode =================
        public static string Encode(BridgeMessage msg) => JsonWriter.Write(ToJson(msg));

        public static JsonNode ToJson(BridgeMessage msg)
        {
            if (msg == null) throw new ArgumentNullException(nameof(msg));
            if (msg is UnknownMessage u) return u.Raw;
            var o = JsonNode.Object()
                .Set("type", msg.Type)
                .Set("schema_version", MessageTypes.SchemaVersion)
                .Set("id", msg.Id);
            switch (msg)
            {
                case HelloMessage h:
                    o.Set("client", h.Client).Set("capabilities", Strings(h.Capabilities));
                    break;
                case HelloAckMessage a:
                    o.Set("server", a.Server).Set("server_version", a.ServerVersion).Set("engines", Strings(a.Engines));
                    break;
                case MeasureRequestMessage r:
                    WriteRequest(o, r);
                    break;
                case MeasureResultMessage r:
                    o.Set("run_id", r.RunId).Set("window_k", r.WindowK).Set("compute_time_s", r.ComputeTimeS);
                    CoreJson.WriteSweepResult(o, r.Result ?? throw new ProtocolException("measure_result without result."));
                    break;
                case ErrorMessage e:
                    o.Set("code", e.Code).Set("message", e.Message);
                    break;
                case ScenarioMessage s:
                    o.Set("name", s.Name).Set("run_id", s.RunId).Set("seed", CheckSeed(s.Seed)).Set("engine", s.Engine)
                     .Set("params", CoreJson.Params(s.Params)).Set("panels", CoreJson.Panels(s.Panels))
                     .Set("config", CoreJson.Config(s.Config));
                    var w = JsonNode.Array();
                    foreach (var wp in s.Waypoints) w.Add(CoreJson.Waypoint(wp));
                    o.Set("waypoints", w);
                    if (s.RampTimeS.HasValue) o.Set("ramp_time_s", s.RampTimeS.Value);
                    if (s.RoomSizeM != null) o.Set("room_size_m", JsonNode.Numbers(s.RoomSizeM));
                    break;
                case DroneStepMessage d:
                    o.Set("run_id", d.RunId);
                    CoreJson.WriteRecord(o, d.Record ?? throw new ProtocolException("drone_step without record."));
                    break;
                case ShutdownMessage _:
                    break;
                default:
                    throw new ProtocolException($"No encoder for {msg.GetType().Name}.");
            }
            return o;
        }

        private static void WriteRequest(JsonNode o, MeasureRequestMessage m)
        {
            var r = m.Request ?? throw new ProtocolException("measure_request without request.");
            r.Validate();
            int frames = r.Grid.Length;
            var truth = r.Truth as SampledTruth ?? SampledTruth.FromSource(r.Truth, r.T0, r.FrameTime, frames);

            o.Set("run_id", m.RunId).Set("window_k", m.WindowK)
             .Set("seed", CheckSeed(r.Seed)).Set("t0_s", r.T0).Set("frame_time_s", r.FrameTime)
             .Set("params", CoreJson.Params(r.Params)).Set("panels", CoreJson.Panels(r.Panels))
             .Set("active_index", r.Active).Set("active_panel_id", r.Panels[r.Active].Id)
             .Set("grid", CoreJson.Grid(r.Grid))
             .Set("truth", JsonNode.Object()
                .Set("t_s", JsonNode.Numbers(truth.T))
                .Set("position_m", CoreJson.Vecs(truth.Position))
                .Set("velocity_mps", CoreJson.Vecs(truth.Velocity)))
             .Set("capture_diagnostics", r.CaptureDiagnostics);

            if (r.IsLinkBlocked != null)
            {
                // per frame: 0-based indices of the panels whose link is blocked
                var perFrame = JsonNode.Array();
                for (int f = 0; f < frames; f++)
                {
                    double t = r.T0 + f * r.FrameTime;
                    var list = new List<int>();
                    for (int i = 0; i < r.Panels.Count; i++) if (r.IsLinkBlocked(i, t)) list.Add(i);
                    perFrame.Add(JsonNode.Integers(list));
                }
                o.Set("blocked", perFrame);
            }
        }

        // ================= decode =================
        /// <summary>Decode one line.</summary>
        public static BridgeMessage Decode(string line)
        {
            var o = JsonReader.Parse(line);
            if (o.Kind != JsonKind.Object) throw new ProtocolException("A message must be a JSON object.");
            string type = o.S("type");
            int version = o.I("schema_version", 1);
            if (version > MessageTypes.SchemaVersion)
                throw new ProtocolException($"schema_version {version} is newer than supported ({MessageTypes.SchemaVersion}).");
            long id = o.Opt("id") is JsonNode idn && !idn.IsNull ? idn.AsLong() : 0;

            BridgeMessage msg;
            if (version < MessageTypes.SchemaVersion)
                msg = new UnknownMessage { RawType = type, RawSchemaVersion = version, Raw = o };
            else
                switch (type)
                {
                    case MessageTypes.Hello:
                        msg = new HelloMessage { Client = o.S("client", ""), Capabilities = ToStrings(o.Opt("capabilities")) };
                        break;
                    case MessageTypes.HelloAck:
                        msg = new HelloAckMessage
                        {
                            Server = o.S("server", ""), ServerVersion = o.S("server_version", ""), Engines = ToStrings(o.Opt("engines")),
                        };
                        break;
                    case MessageTypes.MeasureRequest:
                        msg = ReadRequest(o);
                        break;
                    case MessageTypes.MeasureResult:
                        msg = new MeasureResultMessage
                        {
                            RunId = o.S("run_id", null), WindowK = o.I("window_k", 0), ComputeTimeS = o.D("compute_time_s", double.NaN),
                            Result = CoreJson.ToSweepResult(o),
                        };
                        break;
                    case MessageTypes.Error:
                        msg = new ErrorMessage { Code = o.S("code", "error"), Message = o.S("message", "") };
                        break;
                    case MessageTypes.Scenario:
                        var s = new ScenarioMessage
                        {
                            Name = o.S("name", ""), RunId = o.S("run_id", null), Seed = o.L("seed"), Engine = o.S("engine", null),
                            Params = CoreJson.ToParams(o.Req("params")), Panels = CoreJson.ToPanels(o.Req("panels")),
                            Config = CoreJson.ToConfig(o.Req("config")),
                        };
                        foreach (var w in o.Req("waypoints").Items) s.Waypoints.Add(CoreJson.ToWaypoint(w));
                        if (o.Opt("ramp_time_s") is JsonNode ramp && !ramp.IsNull) s.RampTimeS = ramp.AsDouble();
                        if (o.Opt("room_size_m") is JsonNode room && !room.IsNull) s.RoomSizeM = room.AsDoubles();
                        msg = s;
                        break;
                    case MessageTypes.DroneStep:
                        msg = new DroneStepMessage { RunId = o.S("run_id", null), Record = CoreJson.ToRecord(o) };
                        break;
                    case MessageTypes.Shutdown:
                        msg = new ShutdownMessage();
                        break;
                    default:
                        msg = new UnknownMessage { RawType = type, RawSchemaVersion = version, Raw = o };
                        break;
                }
            msg.Id = id;
            return msg;
        }

        private static MeasureRequestMessage ReadRequest(JsonNode o)
        {
            var panels = CoreJson.ToPanels(o.Req("panels"));
            int active = o.I("active_index");
            if (active < 0 || active >= panels.Count) throw new ProtocolException($"active_index {active} outside 0..{panels.Count - 1}.");
            if (o.Opt("active_panel_id") is JsonNode pid && !pid.IsNull && pid.AsInt() != panels[active].Id)
                throw new ProtocolException("active_panel_id does not match panels[active_index].id.");

            var t = o.Req("truth");
            var truth = new SampledTruth(t.Req("t_s").AsDoubles(), CoreJson.ToVecs(t.Req("position_m")), CoreJson.ToVecs(t.Req("velocity_mps")));
            var req = new SweepRequest
            {
                Params = CoreJson.ToParams(o.Req("params")), Panels = panels, Active = active,
                Grid = CoreJson.ToGrid(o.Req("grid")), T0 = o.D("t0_s"), FrameTime = o.D("frame_time_s"),
                Truth = truth, Seed = o.L("seed"), CaptureDiagnostics = o.B("capture_diagnostics", false),
            };
            if (truth.T.Length != req.Grid.Length)
                throw new ProtocolException($"truth has {truth.T.Length} samples, grid has {req.Grid.Length} beams (one per frame).");

            if (o.Opt("blocked") is JsonNode b && !b.IsNull)
            {
                if (b.Count != req.Grid.Length) throw new ProtocolException("blocked must have one entry per frame.");
                var sets = new HashSet<int>[b.Count];
                for (int f = 0; f < b.Count; f++) sets[f] = new HashSet<int>(b[f].AsInts());
                req.IsLinkBlocked = (panel, time) =>
                {
                    int f = truth.IndexOf(time);
                    return f >= 0 && sets[f].Contains(panel);
                };
            }
            return new MeasureRequestMessage { RunId = o.S("run_id", null), WindowK = o.I("window_k", 0), Request = req };
        }

        // ================= helpers =================
        private static long CheckSeed(long seed)
        {
            if (Math.Abs((double)seed) > MaxExactInteger) throw new ProtocolException("seed must satisfy |seed| <= 2^53 (JSON number).");
            return seed;
        }

        private static JsonNode Strings(IEnumerable<string> s)
        {
            var a = JsonNode.Array();
            if (s != null) foreach (var x in s) a.Add(JsonNode.String(x));
            return a;
        }

        private static string[] ToStrings(JsonNode n)
        {
            if (n == null || n.IsNull) return Array.Empty<string>();
            if (n.Kind == JsonKind.String) return new[] { n.AsString() };   // MATLAB encodes a 1-element cell as a string
            var r = new string[n.Count];
            for (int i = 0; i < r.Length; i++) r[i] = n[i].AsString();
            return r;
        }
    }
}
