using System;
using RIS.Core.Numerics;

namespace RIS.Core.Tracking
{
    /// <summary>Constant-velocity Kalman filter, state [p; v] (tcKfInit / tcKfPredict / tcKfUpdatePos / tcKfUpdateVr).</summary>
    public sealed class KalmanCv
    {
        public double[] X = new double[6];
        public MatD P = new MatD(6, 6);
        public double T;

        public Vec3d Position => new Vec3d(X[0], X[1], X[2]);
        public Vec3d Velocity => new Vec3d(X[3], X[4], X[5]);
        public MatD PositionCov => P.Block(0, 0, 3, 3);

        public static KalmanCv Init(Vec3d x0, double t0, MatD pPos, double velStd)
        {
            var kf = new KalmanCv { T = t0 };
            kf.X[0] = x0.x; kf.X[1] = x0.y; kf.X[2] = x0.z;
            kf.P.SetBlock(0, 0, pPos);
            for (int i = 3; i < 6; i++) kf.P[i, i] = velStd * velStd;
            return kf;
        }

        public KalmanCv Clone()
        {
            return new KalmanCv { X = (double[])X.Clone(), P = P.Clone(), T = T };
        }

        public void Predict(double t, double accelStd)
        {
            double dt = t - T;
            if (dt <= 0) return;
            var f = MatD.Identity(6);
            for (int i = 0; i < 3; i++) f[i, i + 3] = dt;
            double q = accelStd * accelStd;
            var qm = new MatD(6, 6);
            for (int i = 0; i < 3; i++)
            {
                qm[i, i] = q * dt * dt * dt / 3;
                qm[i, i + 3] = qm[i + 3, i] = q * dt * dt / 2;
                qm[i + 3, i + 3] = q * dt;
            }
            var xn = new double[6];
            for (int r = 0; r < 6; r++)
            {
                double s = 0;
                for (int c = 0; c < 6; c++) s += f[r, c] * X[c];
                xn[r] = s;
            }
            X = xn;
            P = (f * P * f.Transpose() + qm).Symmetrize();
            T = t;
        }

        /// <summary>Gated position update.</summary>
        public bool UpdatePosition(Vec3d z, MatD r, double gate, out double d2)
        {
            var h = new MatD(3, 6);
            for (int i = 0; i < 3; i++) h[i, i] = 1;
            var innov = new[] { z.x - X[0], z.y - X[1], z.z - X[2] };
            var s = (h * P * h.Transpose() + r).Symmetrize();
            var sInv = s.Inverse();
            d2 = MatD.Quadratic(sInv, innov);
            if (!(d2 <= gate)) return false;
            var k = P * h.Transpose() * sInv;
            for (int i = 0; i < 6; i++)
                X[i] += k[i, 0] * innov[0] + k[i, 1] * innov[1] + k[i, 2] * innov[2];
            var ikh = MatD.Identity(6) - k * h;
            P = (ikh * P * ikh.Transpose() + k * r * k.Transpose()).Symmetrize();
            return true;
        }

        /// <summary>EKF update with the radial velocity vr along the line panel -> drone, h(x) = u^T v.</summary>
        public void UpdateRadialVelocity(Vec3d panelPos, double vr, double sigma)
        {
            Vec3d p = Position, v = Velocity;
            Vec3d rr = p - panelPos;
            double rn = rr.Norm;
            if (rn < 1e-6) return;
            Vec3d u = rr / rn;
            double hx = Vec3d.Dot(u, v);
            Vec3d dp = (v - Vec3d.Dot(u, v) * u) / rn;
            var hm = new MatD(1, 6);
            hm[0, 0] = dp.x; hm[0, 1] = dp.y; hm[0, 2] = dp.z;
            hm[0, 3] = u.x; hm[0, 4] = u.y; hm[0, 5] = u.z;
            double s = (hm * P * hm.Transpose())[0, 0] + sigma * sigma;
            var k = P * hm.Transpose() * (1.0 / s);
            double innov = vr - hx;
            for (int i = 0; i < 6; i++) X[i] += k[i, 0] * innov;
            var ikh = MatD.Identity(6) - k * hm;
            P = (ikh * P * ikh.Transpose() + k * k.Transpose() * (sigma * sigma)).Symmetrize();
        }

        /// <summary>Normalized estimation error squared of the position (3 dof) against the truth.</summary>
        public double PositionNees(Vec3d truth)
        {
            var e = new[] { X[0] - truth.x, X[1] - truth.y, X[2] - truth.z };
            try { return MatD.Quadratic(PositionCov.Inverse(), e); }
            catch (InvalidOperationException) { return double.NaN; }
        }
    }
}
