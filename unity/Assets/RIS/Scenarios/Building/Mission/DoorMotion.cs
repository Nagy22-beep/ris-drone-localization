using System;

namespace RIS.Scenarios.Building
{
    /// <summary>One opening of a roller door that is closed before and after it.</summary>
    public sealed class DoorMotion
    {
        public readonly DoorSpec Door;
        public readonly double OpensAt, ClosesAt;
        /// <summary>Time of a full movement [s].</summary>
        public readonly double TravelS;

        public DoorMotion(DoorSpec door, double opensAt, double closesAt, double speed)
        {
            Door = door ?? throw new ArgumentNullException(nameof(door));
            if (!(speed > 0)) throw new ArgumentOutOfRangeException(nameof(speed));
            TravelS = door.Leaf.Size.z / speed;
            if (closesAt < opensAt + TravelS) throw new ArgumentException("The door closes before it is open.", nameof(closesAt));
            OpensAt = opensAt;
            ClosesAt = closesAt;
        }

        public double OpenAt => OpensAt + TravelS;
        public double ClosedAt => ClosesAt + TravelS;

        /// <summary>0 closed, 1 open.</summary>
        public double Open01(double t) => Math.Max(0, Math.Min(1, Math.Min((t - OpensAt) / TravelS, (ClosedAt - t) / TravelS)));
    }
}
