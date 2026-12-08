using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Charts
{
    /// <summary>Part of a chart that draws its own mesh.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class ChartGraphic : MaskableGraphic
    {
        private static readonly MeshBuffer Buffer = new MeshBuffer(); // the canvas updates one graphic after the other

        /// <summary>Size of the last mesh.</summary>
        public int DrawnCorners { get; private set; }

        /// <summary>One screen pixel in canvas units.</summary>
        public float Soft => canvas == null ? 1 : 1 / Mathf.Max(0.1f, canvas.rootCanvas.scaleFactor);

        protected abstract void Fill(MeshBuffer m, Rect r);

        protected override void UpdateGeometry()
        {
            Buffer.Clear();
            var r = rectTransform.rect;
            if (r.width > 1 && r.height > 1) Fill(Buffer, r);
            DrawnCorners = Buffer.Corners;
            Buffer.CopyTo(workerMesh);
            canvasRenderer.SetMesh(workerMesh);
        }
    }
}
