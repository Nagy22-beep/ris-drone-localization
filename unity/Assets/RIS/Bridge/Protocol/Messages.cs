using System.Collections.Generic;
using RIS.Bridge.Protocol.Json;
using RIS.Core.Measurement;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Tracking;
using RIS.Core.Trajectories;

namespace RIS.Bridge.Protocol
{
    /// <summary>Message type names and the schema version (docs/bridge-protocol.md).</summary>
    public static class MessageTypes
    {
        public const int SchemaVersion = 2;
        public const string Hello = "hello";
        public const string HelloAck = "hello_ack";
        public const string MeasureRequest = "measure_request";
        public const string MeasureResult = "measure_result";
        public const string Error = "error";
        public const string Scenario = "scenario";
        public const string DroneStep = "drone_step";
        public const string Shutdown = "shutdown";
    }

    /// <summary>Base of every bridge message.</summary>
    public abstract class BridgeMessage
    {
        public abstract string Type { get; }
        public long Id;
    }

    /// <summary>Unity -> MATLAB, first message on a connection.</summary>
    public sealed class HelloMessage : BridgeMessage
    {
        public override string Type => MessageTypes.Hello;
        public string Client = "RIS_Drone_Unity";
        public string[] Capabilities = { MessageTypes.MeasureRequest };
    }

    /// <summary>MATLAB -> Unity answer to hello.</summary>
    public sealed class HelloAckMessage : BridgeMessage
    {
        public override string Type => MessageTypes.HelloAck;
        public string Server;
        public string ServerVersion;
        public string[] Engines = System.Array.Empty<string>();
    }

    /// <summary>Unity -> MATLAB: compute one sweep / beam window (tcSweep).</summary>
    public sealed class MeasureRequestMessage : BridgeMessage
    {
        public override string Type => MessageTypes.MeasureRequest;
        public string RunId;
        public int WindowK;           // 0 = acquisition
        public SweepRequest Request;  // decoded: Truth is a SampledTruth, IsLinkBlocked a per-frame lookup
    }

    /// <summary>MATLAB -> Unity: estimates of one sweep.</summary>
    public sealed class MeasureResultMessage : BridgeMessage
    {
        public override string Type => MessageTypes.MeasureResult;
        public string RunId;
        public int WindowK;
        public double ComputeTimeS;
        public SweepResult Result;
    }

    /// <summary>Either side: a request failed (Id = the request's id).</summary>
    public sealed class ErrorMessage : BridgeMessage
    {
        public override string Type => MessageTypes.Error;
        public string Code;
        public string Message;
    }

    /// <summary>Record / replay header: world, panels, loop settings, route.</summary>
    public sealed class ScenarioMessage : BridgeMessage
    {
        public override string Type => MessageTypes.Scenario;
        public string Name;
        public string RunId;
        public long Seed;
        public string Engine;
        public RadarParams Params;
        public List<RisPanel> Panels = new List<RisPanel>();
        public TrackerConfig Config;
        public List<Waypoint> Waypoints = new List<Waypoint>();
        public double? RampTimeS;     // optional: WaypointTrajectory.RampTime of the route
        public double[] RoomSizeM;    // optional bounding box [x, y, z]
    }

    /// <summary>Record / replay: one window of the localization loop.</summary>
    public sealed class DroneStepMessage : BridgeMessage
    {
        public override string Type => MessageTypes.DroneStep;
        public string RunId;
        public WindowRecord Record;   // Record.Sweep carried when present (signal panel in replay)
    }

    /// <summary>Unity -> MATLAB: close the connection / stop the server loop.</summary>
    public sealed class ShutdownMessage : BridgeMessage
    {
        public override string Type => MessageTypes.Shutdown;
    }

    /// <summary>Any other message (schema 1 run_result / mc_summary, future types): kept as raw JSON.</summary>
    public sealed class UnknownMessage : BridgeMessage
    {
        public string RawType;
        public int RawSchemaVersion;
        public JsonNode Raw;
        public override string Type => RawType;
    }
}
