using System;
using RIS.Runtime;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Map
{
    /// <summary>
    /// Picture of the scene below the map: the scene in dark greys, cut open a little above the drone so that no roof hides
    /// anything.
    /// </summary>
    public sealed class MapCamera : IDisposable
    {
        private const float Distance = 600, HeightRange = 25;
        private const int Samples = 4, MaxPixels = 4096, HiddenLayers = 1 << 2 | 1 << 5; // Ignore Raycast, UI
        private static readonly Color Low = new Color32(0x2b, 0x31, 0x3a, 255), High = new Color32(0x4e, 0x58, 0x66, 255), Cut = new Color32(0x48, 0x50, 0x5c, 255);

        private readonly Camera _camera;
        private readonly Shader _section;
        private readonly Material _cut;

        public MapCamera(Transform parent)
        {
            var go = new GameObject("Map camera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            _camera = go.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.nearClipPlane = 1;
            _camera.farClipPlane = 2 * Distance;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = UiTheme.Page;
            _camera.cullingMask = ~HiddenLayers;
            _camera.renderingPath = RenderingPath.VertexLit; // no lights and no shadows
            _camera.useOcclusionCulling = false;
            _camera.allowHDR = false;
            _section = Resources.Load<Shader>("RIS/MapSection");
            _cut = new Material(Resources.Load<Shader>("RIS/MapCut")) { color = Cut, hideFlags = HideFlags.DontSave };
        }

        /// <summary>The last picture; null before the first.</summary>
        public RenderTexture Picture { get; private set; }

        /// <param name="size">Size of the map [canvas units], drawn with <paramref name="pixelsPerUnit"/>.</param>
        /// <param name="cutHeight">Everything above this height is left out [m].</param>
        public void Render(MapView view, Vector2 size, float pixelsPerUnit, double cutHeight)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(size.x * pixelsPerUnit), 1, MaxPixels), h = Mathf.Clamp(Mathf.RoundToInt(size.y * pixelsPerUnit), 1, MaxPixels);
            if (Picture == null || Picture.width != w || Picture.height != h)
            {
                Release();
                Picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Map", antiAliasing = Samples, hideFlags = HideFlags.DontSave };
                Picture.Create();
            }
            _camera.targetTexture = Picture;
            _camera.aspect = size.x / size.y;
            _camera.orthographicSize = (float)(size.y / 2 / view.Scale);
            _camera.transform.SetPositionAndRotation(Frames.ToUnity(view.Focus - view.Forward * Distance), Frames.ToUnityRotation(view.Forward, view.Up));
            Shader.SetGlobalFloat("_RisMapCut", (float)cutHeight);
            Shader.SetGlobalFloat("_RisMapRange", HeightRange);
            Shader.SetGlobalColor("_RisMapLow", Low.linear);
            Shader.SetGlobalColor("_RisMapHigh", High.linear);
            _camera.RenderWithShader(_section, "RenderType");

            var before = RenderTexture.active;
            Graphics.SetRenderTarget(Picture);
            GL.PushMatrix();
            GL.LoadOrtho();
            _cut.SetPass(0);
            GL.Begin(GL.QUADS);
            GL.Vertex3(0, 0, 0); GL.Vertex3(0, 1, 0); GL.Vertex3(1, 1, 0); GL.Vertex3(1, 0, 0);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = before;
        }

        private void Release()
        {
            if (Picture == null) return;
            _camera.targetTexture = null;
            Picture.Release();
            UiFactory.Kill(Picture);
            Picture = null;
        }

        public void Dispose()
        {
            if (_camera != null) { Release(); UiFactory.Kill(_camera.gameObject); }
            UiFactory.Kill(_cut);
        }
    }
}
