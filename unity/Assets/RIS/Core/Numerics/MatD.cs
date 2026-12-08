using System;

namespace RIS.Core.Numerics
{
    /// <summary>Small dense double matrix (Kalman filter: 6 x 6, 3 x 3).</summary>
    [Serializable]
    public sealed class MatD
    {
        public readonly int Rows, Cols;
        public readonly double[] Data;

        public MatD(int rows, int cols)
        {
            Rows = rows; Cols = cols; Data = new double[rows * cols];
        }

        public double this[int r, int c]
        {
            get => Data[r * Cols + c];
            set => Data[r * Cols + c] = value;
        }

        public static MatD Identity(int n)
        {
            var m = new MatD(n, n);
            for (int i = 0; i < n; i++) m[i, i] = 1;
            return m;
        }

        public static MatD Diag(params double[] d)
        {
            var m = new MatD(d.Length, d.Length);
            for (int i = 0; i < d.Length; i++) m[i, i] = d[i];
            return m;
        }

        public static MatD Column(params double[] v)
        {
            var m = new MatD(v.Length, 1);
            Array.Copy(v, m.Data, v.Length);
            return m;
        }

        public MatD Clone()
        {
            var m = new MatD(Rows, Cols);
            Array.Copy(Data, m.Data, Data.Length);
            return m;
        }

        public MatD Transpose()
        {
            var t = new MatD(Cols, Rows);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++) t[c, r] = this[r, c];
            return t;
        }

        public static MatD operator +(MatD a, MatD b)
        {
            Check(a.Rows == b.Rows && a.Cols == b.Cols);
            var m = new MatD(a.Rows, a.Cols);
            for (int i = 0; i < a.Data.Length; i++) m.Data[i] = a.Data[i] + b.Data[i];
            return m;
        }

        public static MatD operator -(MatD a, MatD b)
        {
            Check(a.Rows == b.Rows && a.Cols == b.Cols);
            var m = new MatD(a.Rows, a.Cols);
            for (int i = 0; i < a.Data.Length; i++) m.Data[i] = a.Data[i] - b.Data[i];
            return m;
        }

        public static MatD operator *(MatD a, double s)
        {
            var m = new MatD(a.Rows, a.Cols);
            for (int i = 0; i < a.Data.Length; i++) m.Data[i] = a.Data[i] * s;
            return m;
        }

        public static MatD operator *(MatD a, MatD b)
        {
            Check(a.Cols == b.Rows);
            var m = new MatD(a.Rows, b.Cols);
            for (int r = 0; r < a.Rows; r++)
                for (int k = 0; k < a.Cols; k++)
                {
                    double v = a[r, k];
                    if (v == 0) continue;
                    for (int c = 0; c < b.Cols; c++) m.Data[r * b.Cols + c] += v * b[k, c];
                }
            return m;
        }

        /// <summary>Inverse by Gauss-Jordan elimination with partial pivoting.</summary>
        public MatD Inverse()
        {
            Check(Rows == Cols);
            int n = Rows;
            var a = Clone();
            var inv = Identity(n);
            for (int col = 0; col < n; col++)
            {
                int piv = col;
                double best = Math.Abs(a[col, col]);
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(a[r, col]) > best) { best = Math.Abs(a[r, col]); piv = r; }
                if (best < 1e-300) throw new InvalidOperationException("Matrix is singular.");
                if (piv != col) { a.SwapRows(col, piv); inv.SwapRows(col, piv); }
                double d = a[col, col];
                for (int c = 0; c < n; c++) { a[col, c] /= d; inv[col, c] /= d; }
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double f = a[r, col];
                    if (f == 0) continue;
                    for (int c = 0; c < n; c++) { a[r, c] -= f * a[col, c]; inv[r, c] -= f * inv[col, c]; }
                }
            }
            return inv;
        }

        /// <summary>Symmetrize in place: (A + A^T) / 2 (keeps covariances symmetric).</summary>
        public MatD Symmetrize()
        {
            Check(Rows == Cols);
            for (int r = 0; r < Rows; r++)
                for (int c = r + 1; c < Cols; c++)
                {
                    double v = 0.5 * (this[r, c] + this[c, r]);
                    this[r, c] = v; this[c, r] = v;
                }
            return this;
        }

        public MatD Block(int r0, int c0, int rows, int cols)
        {
            var m = new MatD(rows, cols);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) m[r, c] = this[r0 + r, c0 + c];
            return m;
        }

        public void SetBlock(int r0, int c0, MatD b)
        {
            for (int r = 0; r < b.Rows; r++)
                for (int c = 0; c < b.Cols; c++) this[r0 + r, c0 + c] = b[r, c];
        }

        public double Trace()
        {
            double s = 0;
            for (int i = 0; i < Math.Min(Rows, Cols); i++) s += this[i, i];
            return s;
        }

        /// <summary>x^T A x for a column vector x.</summary>
        public static double Quadratic(MatD a, double[] x)
        {
            double s = 0;
            for (int r = 0; r < a.Rows; r++)
            {
                double row = 0;
                for (int c = 0; c < a.Cols; c++) row += a[r, c] * x[c];
                s += x[r] * row;
            }
            return s;
        }

        private void SwapRows(int i, int j)
        {
            for (int c = 0; c < Cols; c++)
            {
                double t = this[i, c]; this[i, c] = this[j, c]; this[j, c] = t;
            }
        }

        private static void Check(bool ok)
        {
            if (!ok) throw new ArgumentException("Matrix dimensions do not agree.");
        }
    }
}
