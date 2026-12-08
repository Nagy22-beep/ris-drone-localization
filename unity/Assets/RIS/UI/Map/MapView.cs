using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>Where the map looks: a point of the world in the middle, a scale and a direction, always without perspective.</summary>
    public sealed class MapView
    {
        public const double MinScale = 0.5, MaxScale = 120, MinPitch = 15, MaxPitch = 85;
        private const double Rad = Math.PI / 180;
        private bool _tilted;
        private double _pitch = 40, _scale = 7, _turn = 30;
        private Vec3d _focus;

        /// <summary>Grows with every change.</summary>
        public int Version { get; private set; }

        /// <summary>World point in the middle of the map.</summary>
        public Vec3d Focus
        {
            get => _focus;
            set { if (_focus.Equals(value)) return; _focus = value; Version++; }
        }

        /// <summary>Canvas units per metre.</summary>
        public double Scale
        {
            get => _scale;
            set { double s = Math.Max(MinScale, Math.Min(MaxScale, value)); if (s == _scale) return; _scale = s; Version++; }
        }

        /// <summary>3D view instead of the top view.</summary>
        public bool Tilted
        {
            get => _tilted;
            set { if (_tilted == value) return; _tilted = value; Turned(); }
        }

        /// <summary>Direction that points up on the map, clockwise from north [deg].</summary>
        public double Heading => _tilted ? _turn : 0;
        /// <summary>Angle of the view below the horizon [deg], 90 = from above.</summary>
        public double Pitch => _tilted ? _pitch : 90;

        /// <summary>World direction to the right and upwards on the map, and the direction of view.</summary>
        public Vec3d Right { get; private set; }
        public Vec3d Up { get; private set; }
        public Vec3d Forward { get; private set; }
        private Vec3d _ground;

        public MapView() => Turned();

        private void Turned()
        {
            double h = Heading * Rad, sin = _tilted ? Math.Sin(_pitch * Rad) : 1, cos = _tilted ? Math.Cos(_pitch * Rad) : 0;
            Right = new Vec3d(Math.Cos(h), -Math.Sin(h), 0);
            _ground = new Vec3d(Math.Sin(h), Math.Cos(h), 0);
            Up = _ground * sin + Vec3d.UnitZ * cos;
            Forward = _ground * cos - Vec3d.UnitZ * sin;
            TurnVersion++;
            Version++;
        }

        /// <summary>Grows only when the direction of view changes.</summary>
        public int TurnVersion { get; private set; }

        public Vector2 ToMap(Vec3d x)
        {
            double px = x.x - _focus.x, py = x.y - _focus.y, pz = x.z - _focus.z;
            return new Vector2((float)((px * Right.x + py * Right.y) * _scale), (float)((px * Up.x + py * Up.y + pz * Up.z) * _scale));
        }

        /// <summary>World point at the height of the focus below a point of the map.</summary>
        public Vec3d ToWorld(Vector2 p) => _focus + Right * (p.x / _scale) + _ground * (p.y / (_scale * Math.Sin(Pitch * Rad)));

        /// <summary>Move what is below the pointer by some pixels.</summary>
        public void Pan(Vector2 delta) => Focus = ToWorld(-delta);

        /// <summary>Change the scale; the world point below <paramref name="fix"/> stays there.</summary>
        public void Zoom(double factor, Vector2 fix)
        {
            var before = ToWorld(fix);
            Scale = _scale * factor;
            Focus = _focus + (before - ToWorld(fix));
        }

        /// <summary>Turn and tilt the 3D view [deg].</summary>
        public void Orbit(double turn, double tilt)
        {
            if (!_tilted) return;
            _turn = (_turn + turn) % 360;
            _pitch = Math.Max(MinPitch, Math.Min(MaxPitch, _pitch + tilt));
            Turned();
        }

        public void NorthUp()
        {
            _turn = 0;
            Turned();
        }

        /// <summary>Show all points with a margin [canvas units].</summary>
        public void Fit(IEnumerable<Vec3d> points, Vector2 size, float margin = 24)
        {
            double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y0 = x0, y1 = x1;
            Vec3d r = Right, u = Up, first = Vec3d.Zero;
            foreach (var p in points)
            {
                if (double.IsInfinity(x0)) first = p;
                double x = Vec3d.Dot(p - first, r), y = Vec3d.Dot(p - first, u);
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
            }
            if (double.IsInfinity(x0)) return;
            Focus = first + r * ((x0 + x1) / 2) + u * ((y0 + y1) / 2);
            Scale = Math.Min(Math.Max(10, size.x - 2 * margin) / Math.Max(1, x1 - x0), Math.Max(10, size.y - 2 * margin) / Math.Max(1, y1 - y0));
        }

        /// <summary>Round length for the scale bar [m], at most this many canvas units long.</summary>
        public double BarLength(float maxPixels)
        {
            double most = maxPixels / _scale, ten = Math.Pow(10, Math.Floor(Math.Log10(most)));
            return most >= 5 * ten ? 5 * ten : most >= 2 * ten ? 2 * ten : ten;
        }
    }
}
