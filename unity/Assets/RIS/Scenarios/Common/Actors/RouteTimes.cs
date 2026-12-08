using System;
using RIS.Core.Trajectories;

namespace RIS.Scenarios.Actors
{
    /// <summary>When the drone is at the places of the scripted events.</summary>
    public sealed class RouteTimes
    {
        private const double StepS = 0.05, Still = 1e-9;
        private readonly WaypointTrajectory _flown, _own;

        public RouteTimes(WaypointTrajectory flown, WaypointTrajectory own)
        {
            _flown = flown;
            _own = own;
        }

        /// <summary>First time in a phase at which the drone fulfils a condition.</summary>
        public double First(string phase, Func<KinematicState, bool> at)
        {
            double t = Find(_flown, phase, x => at(_flown.StateAt(x)));
            if (double.IsNaN(t)) t = Find(_own, phase, x => at(_own.StateAt(x)));
            return !double.IsNaN(t) ? t : throw new ArgumentException($"The route never gets there in phase {phase}.");
        }

        /// <summary>First stop in a phase.</summary>
        public void Stop(string phase, out double from, out double to)
        {
            if (!Stop(_flown, phase, out from, out to) && !Stop(_own, phase, out from, out to)) throw new ArgumentException($"The route has no stop in phase {phase}.");
        }

        private static bool Stop(WaypointTrajectory tr, string phase, out double from, out double to)
        {
            bool IsStill(double t) => tr.StateAt(t).Velocity.Norm < Still;
            double start = from = Find(tr, phase, t => IsStill(t) && IsStill(t + StepS)); // not the moment between two legs
            to = from;
            if (double.IsNaN(start)) return false;
            while (to < tr.Duration && IsStill(to)) to += StepS;
            return true;
        }

        private static double Find(WaypointTrajectory tr, string phase, Func<double, bool> at)
        {
            for (double t = 0; t < tr.Duration; t += StepS)
                if (tr.LabelAt(t) == phase && at(t)) return t;
            return double.NaN;
        }
    }
}
