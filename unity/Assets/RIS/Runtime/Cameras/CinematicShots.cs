using RIS.Runtime.Drone;
using UnityEngine;

namespace RIS.Runtime.Cameras
{
    /// <summary>Changing shots around the drone: some turn slowly around it, others stand beside its way and look after it.</summary>
    internal sealed class CinematicShots
    {
        private const float ShotS = 9, MinShotS = 1.5f, HiddenS = 0.4f, TurnDegPerS = 5, LeadS = 2, MinFreeM = 1.5f, GoodShare = 0.7f, MaxFarther = 2.5f;

        private struct Shot
        {
            public readonly float Azimuth, Elevation, DistanceM;
            public readonly bool Stands;

            /// <param name="azimuth">From the nose of the drone, clockwise [deg].</param>
            public Shot(float azimuth, float elevation, float distanceM, bool stands)
            {
                Azimuth = azimuth;
                Elevation = elevation;
                DistanceM = distanceM;
                Stands = stands;
            }
        }

        private static readonly Shot[] Shots =
        {
            new Shot(150, 14, 7, false), new Shot(30, 8, 12, true), new Shot(-110, 35, 11, false),
            new Shot(-40, 25, 16, true), new Shot(75, 6, 6, false), new Shot(-160, 50, 14, false)
        };

        private int _index = -1;
        private float _age, _hidden, _yaw, _distance;
        private Vector3 _place;

        /// <summary>Number of shots so far.</summary>
        public int Count { get; private set; }

        public void Restart() => _index = -1;

        /// <param name="target">Point to look at.</param>
        /// <returns>Place of the camera.</returns>
        public Vector3 Step(DroneController drone, Vector3 target, LayerMask obstacles, float dt)
        {
            _age += dt;
            if (_index < 0 || IsOver(target, obstacles, dt)) Next(drone, target, obstacles);
            var s = Shots[_index];
            if (s.Stands) return _place;
            _yaw += TurnDegPerS * dt;
            var d = CameraSight.Direction(_yaw, s.Elevation);
            _distance = CameraSight.Ease(_distance, CameraSight.Free(target, d, s.DistanceM, obstacles), dt);
            return target + d * _distance;
        }

        private bool IsOver(Vector3 target, LayerMask obstacles, float dt)
        {
            var s = Shots[_index];
            bool hidden = _distance < MinFreeM;
            if (s.Stands)
            {
                var d = _place - target;
                if (d.magnitude > s.DistanceM * MaxFarther) return true;
                hidden = d.magnitude < MinFreeM || Physics.Linecast(target, _place, obstacles, QueryTriggerInteraction.Ignore);
            }
            _hidden = hidden ? _hidden + dt : 0;
            return _age > ShotS || _age > MinShotS && _hidden > HiddenS;
        }

        /// <summary>The next shot with enough room; without one the shot with the most room.</summary>
        private void Next(DroneController drone, Vector3 target, LayerMask obstacles)
        {
            float nose = Frames.YawFromHeadingDeg(drone.HeadingDeg), best = -1;
            int last = _index, chosen = 0;
            for (int i = 1; i <= Shots.Length; i++)
            {
                int k = (last + i + Shots.Length) % Shots.Length;
                var s = Shots[k];
                var d = CameraSight.Direction(nose + s.Azimuth, s.Elevation);
                var from = target;
                if (s.Stands)
                {
                    var way = Frames.ToUnityDir(drone.State.Velocity) * LeadS;
                    from += way.normalized * CameraSight.Free(target, way, way.magnitude, obstacles);
                }
                float free = CameraSight.Free(from, d, s.DistanceM, obstacles), share = free / s.DistanceM;
                var place = from + d * free;
                if (s.Stands && Physics.Linecast(target, place, obstacles, QueryTriggerInteraction.Ignore)) share = 0;
                if (share <= best) continue;
                best = share;
                chosen = k;
                _place = place;
                _distance = free;
                _yaw = nose + s.Azimuth;
                if (share >= GoodShare) break;
            }
            _index = chosen;
            _age = _hidden = 0;
            Count++;
        }
    }
}
