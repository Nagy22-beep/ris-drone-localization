using UnityEngine;

namespace RIS.UI.Shell
{
    /// <summary>
    /// Shows the main camera inside a panel of the dashboard: its viewport follows the content area of the panel, a second
    /// camera that draws nothing clears the rest of the screen.
    /// </summary>
    public sealed class SceneViewport
    {
        private static readonly Rect Full = new Rect(0, 0, 1, 1);
        private static readonly Vector3[] Corners = new Vector3[4];
        private readonly Camera _background;
        private Camera _camera;
        private Rect _original;

        public SceneViewport(Transform parent)
        {
            var go = new GameObject("Dashboard background") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            _background = go.AddComponent<Camera>();
            _background.cullingMask = 0;
            _background.clearFlags = CameraClearFlags.SolidColor;
            _background.backgroundColor = UiTheme.Page;
            _background.renderingPath = RenderingPath.Forward;
            _background.useOcclusionCulling = _background.allowHDR = _background.allowMSAA = false;
            _background.enabled = false;
        }

        /// <summary>Part of the screen that shows the scene (0 to 1).</summary>
        public Rect Rect { get; private set; } = Full;
        public Camera Camera => _camera;

        /// <summary>Is a screen point (pixels) in the 3D view? For camera controls.</summary>
        public bool Contains(Vector2 screenPoint) =>
            _camera != null && Rect.Contains(new Vector2(screenPoint.x / Mathf.Max(1, Screen.width), screenPoint.y / Mathf.Max(1, Screen.height)));

        /// <summary>Call every frame.</summary>
        public void Fit(Camera camera, RectTransform area, Canvas canvas, bool hidden = false)
        {
            if (camera != _camera)
            {
                Release();
                _camera = camera;
                if (camera != null) _original = camera.rect;
            }
            Rect = area == null ? Full : Normalized(area, canvas);
            _background.enabled = area != null;
            if (_camera == null) return;
            _background.depth = _camera.depth - 1;
            _background.targetTexture = _camera.targetTexture;
            // a hidden view keeps the camera (others may need it) but draws a single pixel
            var r = hidden ? new Rect(0, 0, 1f / Mathf.Max(1, Screen.width), 1f / Mathf.Max(1, Screen.height)) : Rect;
            if (_camera.rect != r) _camera.rect = r;
        }

        /// <summary>Give the camera its own viewport back.</summary>
        public void Release()
        {
            if (_camera != null) _camera.rect = _original;
            _camera = null;
            if (_background != null) _background.enabled = false;
        }

        /// <summary>Part of the screen an area takes (0 to 1).</summary>
        internal static Rect Normalized(RectTransform area, Canvas canvas)
        {
            var root = (RectTransform)canvas.transform;
            area.GetWorldCorners(Corners);
            Vector2 a = root.InverseTransformPoint(Corners[0]), b = root.InverseTransformPoint(Corners[2]);
            var r = root.rect;
            if (!(r.width > 0) || !(r.height > 0)) return Full;
            return Rect.MinMaxRect(Mathf.Clamp01((a.x - r.xMin) / r.width), Mathf.Clamp01((a.y - r.yMin) / r.height),
                Mathf.Clamp01((b.x - r.xMin) / r.width), Mathf.Clamp01((b.y - r.yMin) / r.height));
        }
    }
}
