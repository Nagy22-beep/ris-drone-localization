using System;
using System.Collections.Generic;
using System.Linq;

namespace RIS.Scenarios.Traffic
{
    /// <summary>One vehicle: it drives its path, leaves, and comes back after a pause.</summary>
    public sealed class TrafficVehicle
    {
        public string Name;
        public TrafficPath Path;
        /// <summary>[m]</summary>
        public double Length = 4.4, WheelBase = 2.7;
        /// <summary>Free speed [m/s].</summary>
        public double Speed = 8;
        /// <summary>Time at which it first wants to enter, and the pause before it comes back [s].</summary>
        public double FirstEntry, Pause = 5;
    }

    /// <summary>
    /// Street traffic computed once in advance with a fixed step: car following (intelligent driver model), slower in turns,
    /// stop at red and amber, and nobody enters a crossing while traffic of the other street is still in it or without room
    /// behind it.
    /// </summary>
    public sealed class TrafficSimulation
    {
        public const double StepS = 0.1;
        private const double Accel = 1.5, Brake = 2, HardBrake = 3.5, MaxBrake = 8, Queue = 2, Gap = 2, HeadwayS = 1.2, LineGap = 0.5, EntryGap = 4;

        private sealed class Car
        {
            public TrafficVehicle V;
            public double S = double.NaN, Speed, ReadyAt, Acceleration;
            public TrafficStop Committed; // too late to brake: drives on
            public float[] Track;
            public bool OnStreet => !double.IsNaN(S);
            public double Front => S + V.Length / 2;
            public double Rear => S - V.Length / 2;
        }

        private readonly IReadOnlyList<SignalPlan> _signals;
        private readonly List<Car> _cars;
        private readonly List<List<Car>> _paths;

        private TrafficSimulation(IReadOnlyList<TrafficVehicle> vehicles, IReadOnlyList<SignalPlan> signals)
        {
            _signals = signals;
            _cars = vehicles.Select(v => new Car { V = v, ReadyAt = v.FirstEntry }).ToList();
            _paths = _cars.GroupBy(c => c.V.Path).Select(g => g.ToList()).ToList();
        }

        /// <summary>Motions in the order of the vehicles, valid from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static List<PathMotion> Run(IReadOnlyList<TrafficVehicle> vehicles, IReadOnlyList<SignalPlan> signals, double from, double to)
        {
            if (vehicles == null) throw new ArgumentNullException(nameof(vehicles));
            if (signals == null) throw new ArgumentNullException(nameof(signals));
            if (!(to > from)) throw new ArgumentOutOfRangeException(nameof(to));
            var sim = new TrafficSimulation(vehicles, signals);
            int n = (int)Math.Ceiling((to - from) / StepS) + 1;
            foreach (var c in sim._cars) c.Track = new float[n];
            for (int k = 0; k < n; k++)
            {
                double t = from + k * StepS;
                foreach (var p in sim._paths) Enter(p, t);
                foreach (var c in sim._cars) c.Track[k] = (float)c.S;
                sim.Step(t);
            }
            return sim._cars.Select(c => new PathMotion(c.V.Path, from, StepS, c.Track, c.V.WheelBase)).ToList();
        }

        private static void Enter(List<Car> path, double t)
        {
            var next = path.Where(c => !c.OnStreet && c.ReadyAt <= t).OrderBy(c => c.ReadyAt).FirstOrDefault();
            if (next == null) return;
            double speed = Math.Min(next.V.Speed, next.V.Path.SpeedLimit(0));
            var last = path.Where(c => c.OnStreet).OrderBy(c => c.S).FirstOrDefault();
            if (last != null)
            {
                if (last.Rear < EntryGap + HeadwayS * Math.Max(0, speed - last.Speed + 1)) return;
                speed = Math.Min(speed, Math.Max(last.Speed, 1));
            }
            next.S = -next.V.Length / 2;
            next.Speed = speed;
        }

        private void Step(double t)
        {
            foreach (var p in _paths)
                foreach (var c in p)
                    if (c.OnStreet) c.Acceleration = Drive(c, p, t);
            foreach (var c in _cars)
            {
                if (!c.OnStreet) continue;
                c.Speed = Math.Max(0, c.Speed + c.Acceleration * StepS);
                c.S += c.Speed * StepS;
                if (c.Committed != null && c.Rear > c.Committed.Clear) c.Committed = null;
                if (c.Rear <= c.V.Path.Length) continue;
                c.S = double.NaN;
                c.ReadyAt = t + c.V.Pause;
            }
        }

        private double Drive(Car c, List<Car> path, double t)
        {
            double wish = Math.Min(c.V.Speed, c.V.Path.SpeedLimit(c.S));
            double a = Follow(c.Speed, wish, double.PositiveInfinity, 0);
            foreach (var o in path)
                if (o != c && o.OnStreet && o.S > c.S) a = Math.Min(a, Follow(c.Speed, wish, o.Rear - c.Front, o.Speed));
            foreach (var s in c.V.Path.Stops)
            {
                double d = s.Line - c.Front;
                if (d < -LineGap || c.Committed == s || MayGo(c, path, s, d, t)) continue;
                a = Math.Min(a, Follow(c.Speed, wish, d + Gap - LineGap, 0));
            }
            return a;
        }

        private bool MayGo(Car c, List<Car> path, TrafficStop s, double d, double t)
        {
            var state = _signals[s.Crossing].StateAt(s.MainStreet, t);
            if (state == SignalState.Green) return !Occupied(s) && HasRoom(c, path, s);
            // decided once, when the light changes
            bool changed = state == SignalState.Amber && _signals[s.Crossing].StateAt(s.MainStreet, t - StepS) == SignalState.Green;
            if (changed && c.Speed * c.Speed > 2 * HardBrake * Math.Max(d, 0.01)) c.Committed = s;
            return c.Committed == s;
        }

        /// <summary>Is there room behind the crossing for this vehicle and those before it, if the queue there does not move?</summary>
        private static bool HasRoom(Car c, List<Car> path, TrafficStop s)
        {
            Car tail = null;
            foreach (var o in path)
                if (o.OnStreet && o.Front > s.Line && o.S > c.S && o.Speed < Queue && (tail == null || o.S < tail.S)) tail = o;
            if (tail == null) return true;
            double need = c.V.Length + Gap;
            foreach (var o in path)
                if (o.OnStreet && o.S > c.S && o.S < tail.S) need += o.V.Length + Gap;
            return tail.Rear - s.Clear >= need;
        }

        /// <summary>Is there traffic of the other street in the crossing?</summary>
        private bool Occupied(TrafficStop stop)
        {
            foreach (var o in _cars)
            {
                if (!o.OnStreet) continue;
                foreach (var s in o.V.Path.Stops)
                    if (s.Crossing == stop.Crossing && s.MainStreet != stop.MainStreet && o.Front > s.Line + LineGap && o.Rear < s.Clear) return true;
            }
            return false;
        }

        /// <summary>Intelligent driver model.</summary>
        private static double Follow(double v, double wish, double gap, double leader)
        {
            double free = v <= wish ? 1 - Math.Pow(v / wish, 4) : -Math.Min(Brake / Accel, (v - wish) / wish * 4);
            if (double.IsPositiveInfinity(gap)) return Accel * free;
            double want = Gap + Math.Max(0, v * HeadwayS + v * (v - leader) / (2 * Math.Sqrt(Accel * Brake)));
            double r = want / Math.Max(gap, 0.05);
            return Math.Max(-MaxBrake, Accel * (free - r * r));
        }
    }
}
