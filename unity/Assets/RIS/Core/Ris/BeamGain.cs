using System;
using System.Numerics;
using RIS.Core.Numerics;
using RIS.Core.Radar;

namespace RIS.Core.Ris
{
    /// <summary>RIS beam gain a^T Omega_m a (MATLAB tcBeamGain.m / risBeamGain.m) with 2D steering.</summary>
    public sealed class BeamGain
    {
        private readonly double[] ex, ez;
        private readonly double k;          // 2 pi / lambda
        private readonly BeamModel model;
        public int Count => ex.Length;

        public BeamGain(RadarParams p)
        {
            int naz = p.Naz, nel = p.Nel, n = naz * nel;
            double d = p.ElementSpacing;
            ex = new double[n]; ez = new double[n];
            int idx = 0;
            for (int ia = 0; ia < naz; ia++)
                for (int ie = 0; ie < nel; ie++)
                {
                    ex[idx] = (ia - (naz - 1) / 2.0) * d;
                    ez[idx] = (ie - (nel - 1) / 2.0) * d;
                    idx++;
                }
            k = 2 * Math.PI / p.Lambda;
            model = p.Beam;
        }

        /// <summary>tcWaveVector without the 2 pi / lambda factor: [cos az sin el, sin az sin el, cos el].</summary>
        public static Vec3d Direction(double psiDeg, double epsDeg)
        {
            double az = (-90 + psiDeg) * Math.PI / 180;
            double el = Math.PI / 2 - epsDeg * Math.PI / 180;
            return new Vec3d(Math.Cos(az) * Math.Sin(el), Math.Sin(az) * Math.Sin(el), Math.Cos(el));
        }

        /// <summary>Complex gain for the true direction and the steering direction; elemPhase [rad] may be null.</summary>
        public Complex Gain(double psiTrue, double epsTrue, double psiSteer, double epsSteer, double[] elemPhase = null)
        {
            Vec3d gt = Direction(psiTrue, epsTrue), gs = Direction(psiSteer, epsSteer);
            double ax = k * (gt.x - gs.x), az = k * (gt.z - gs.z);
            double mult = model == BeamModel.OneWayFootnote2 ? 1 : 2;
            double re = 0, im = 0;
            for (int i = 0; i < ex.Length; i++)
            {
                double ph = mult * (ex[i] * ax + ez[i] * az);
                if (elemPhase != null) ph += elemPhase[i];
                re += Math.Cos(ph); im += Math.Sin(ph);
            }
            return new Complex(re, im);
        }

        /// <summary>Normalized power pattern |G|^2 / Count^2 in dB.</summary>
        public double PatternDb(double psiTrue, double epsTrue, double psiSteer, double epsSteer)
        {
            double g = Gain(psiTrue, epsTrue, psiSteer, epsSteer).Magnitude / Count;
            return 20 * Math.Log10(Math.Max(g, 1e-12));
        }

        /// <summary>Full 3-dB width [deg] of the azimuth (axis 0) or elevation (axis 1) cut at broadside.</summary>
        public double ThreeDbWidth(int axis)
        {
            double lo = 0, hi = 60;
            for (int it = 0; it < 60; it++)
            {
                double mid = 0.5 * (lo + hi);
                double db = axis == 0 ? PatternDb(0, 0, mid, 0) : PatternDb(0, 0, 0, mid);
                if (db > -3.0103) lo = mid; else hi = mid;
            }
            return 2 * lo;
        }
    }
}
