using RIS.Core.Numerics;
using RIS.Core.Ris;

namespace RIS.Core.Tracking
{
    /// <summary>tcMeasCov.m: covariance of the Eq. (7) position, J diag(sd^2) J^T with a central-difference Jacobian.</summary>
    public static class MeasCov
    {
        public static MatD Compute(RisPanel panel, double d, double psi, double eps, MeasurementStd sd)
        {
            var q = new[] { d, psi, eps };
            var h = new[] { 1e-4, 1e-3, 1e-3 };
            var j = new MatD(3, 3);
            for (int i = 0; i < 3; i++)
            {
                var a = (double[])q.Clone();
                var b = (double[])q.Clone();
                a[i] += h[i]; b[i] -= h[i];
                Vec3d da = panel.Localize(a[0], a[1], a[2]);
                Vec3d db = panel.Localize(b[0], b[1], b[2]);
                Vec3d col = (da - db) / (2 * h[i]);
                j[0, i] = col.x; j[1, i] = col.y; j[2, i] = col.z;
            }
            var s = MatD.Diag(sd.D * sd.D, sd.Psi * sd.Psi, sd.Eps * sd.Eps);
            return (j * s * j.Transpose()).Symmetrize();
        }
    }
}
