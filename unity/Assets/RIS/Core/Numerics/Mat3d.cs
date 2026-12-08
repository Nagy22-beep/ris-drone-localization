using System;

namespace RIS.Core.Numerics
{
    /// <summary>3 x 3 double matrix, row-major.</summary>
    [Serializable]
    public struct Mat3d
    {
        public double m00, m01, m02, m10, m11, m12, m20, m21, m22;

        public static Mat3d Identity => FromColumns(Vec3d.UnitX, Vec3d.UnitY, Vec3d.UnitZ);

        public static Mat3d FromColumns(Vec3d c0, Vec3d c1, Vec3d c2) => new Mat3d
        {
            m00 = c0.x, m01 = c1.x, m02 = c2.x,
            m10 = c0.y, m11 = c1.y, m12 = c2.y,
            m20 = c0.z, m21 = c1.z, m22 = c2.z,
        };

        public Vec3d Column(int j) =>
            j == 0 ? new Vec3d(m00, m10, m20) : j == 1 ? new Vec3d(m01, m11, m21) : j == 2 ? new Vec3d(m02, m12, m22)
            : throw new IndexOutOfRangeException();

        /// <summary>R * v.</summary>
        public Vec3d Mul(Vec3d v) => new Vec3d(
            m00 * v.x + m01 * v.y + m02 * v.z,
            m10 * v.x + m11 * v.y + m12 * v.z,
            m20 * v.x + m21 * v.y + m22 * v.z);

        /// <summary>R^T * v (world to local for a rotation).</summary>
        public Vec3d MulTransposed(Vec3d v) => new Vec3d(
            m00 * v.x + m10 * v.y + m20 * v.z,
            m01 * v.x + m11 * v.y + m21 * v.z,
            m02 * v.x + m12 * v.y + m22 * v.z);

        public double Determinant =>
            m00 * (m11 * m22 - m12 * m21) - m01 * (m10 * m22 - m12 * m20) + m02 * (m10 * m21 - m11 * m20);

        public MatD ToMatD()
        {
            var r = new MatD(3, 3);
            r[0, 0] = m00; r[0, 1] = m01; r[0, 2] = m02;
            r[1, 0] = m10; r[1, 1] = m11; r[1, 2] = m12;
            r[2, 0] = m20; r[2, 1] = m21; r[2, 2] = m22;
            return r;
        }
    }
}
