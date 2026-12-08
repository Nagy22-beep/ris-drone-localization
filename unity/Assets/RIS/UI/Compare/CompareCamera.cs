using System.Collections.Generic;
using RIS.Core.Ris;
using RIS.Runtime.Cameras;
using RIS.Runtime.Localization;
using RIS.Runtime.Panels;
using RIS.Runtime.Visuals;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Compare
{
    /// <summary>
    /// Picture of the second run: same place and moment as the main camera, but with the track, the beams and the active panel
    /// of the second run instead of those of the first one.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1000)] // after the main camera was placed and all visuals were updated
    [DisallowMultipleComponent]
    public sealed class CompareCamera : MonoBehaviour
    {
        private readonly List<Renderer> _parts = new List<Renderer>(), _hidden = new List<Renderer>(), _drawn = new List<Renderer>();
        private readonly List<RisPanelComponent> _painted = new List<RisPanelComponent>();
        private DashboardShell _shell;
        private Camera _camera;
        private CameraRig _rig;
        private SecondRun _run;
        private GameObject _visuals;
        private TrackVisualizer _first;

        public Camera Camera => _camera;
        /// <summary>Place of the picture on the dashboard.</summary>
        public RectTransform Area { get; set; }
        public TrackVisualizer Track { get; private set; }

        public static CompareCamera Create(DashboardShell shell, SecondRun run)
        {
            var go = new GameObject("Camera of run B") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(shell.transform, false);
            var c = go.AddComponent<CompareCamera>();
            c._camera = go.GetComponent<Camera>();
            c._camera.enabled = false;
            c._shell = shell;
            c._run = run;
            c._first = FindObjectOfType<TrackVisualizer>(); // of the scene: what is not saved is not found
            c._visuals = new GameObject("Visuals of run B") { hideFlags = HideFlags.DontSave };
            c._visuals.transform.SetParent(shell.transform, false);
            c.Track = c._visuals.AddComponent<TrackVisualizer>();
            c.Track.Run = run;
            c.Track.Drone = shell.Sources.Drone;
            c.Track.SetColor(TrackPalette.SecondTrack);
            var w = c._visuals.AddComponent<WindowVisuals>();
            w.Run = run;
            w.TrackColor = TrackPalette.SecondTrack;
            return c;
        }

        private void LateUpdate() => Follow(Camera.main);

        /// <summary>Take over the place of the main camera (every frame; also callable from tests).</summary>
        public void Follow(Camera main)
        {
            Switch(_visuals, true, null); // parts that were made just now
            bool on = main != null && Area != null && _shell.IsVisible;
            if (_camera.enabled != on) _camera.enabled = on;
            if (!on) return;
            if (_rig == null) _rig = main.GetComponent<CameraRig>();
            _camera.CopyFrom(main);
            _camera.rect = SceneViewport.Normalized(Area, _shell.Canvas);
        }

        private void Switch(GameObject root, bool off, List<Renderer> changed)
        {
            if (root == null) return;
            root.GetComponentsInChildren(true, _parts);
            foreach (var r in _parts)
            {
                if (r.forceRenderingOff == off) continue;
                r.forceRenderingOff = off;
                changed?.Add(r);
            }
        }

        private void OnPreCull()
        {
            if (_first != null) Switch(_first.gameObject, true, _hidden);
            var s = _shell.Sources;
            if (_rig != null && _rig.Mode == CameraMode.FirstPerson) // what lies around the camera is not drawn
            {
                if (s.Drone != null) Switch(s.Drone.gameObject, true, _hidden);
                if (s.Oracle != null) Switch(s.Oracle.gameObject, true, _hidden);
            }
            else Switch(_visuals, false, _drawn);

            if (s.Network == null) return;
            var last = _run.Pipeline?.Latest;
            int active = last != null && last.Available ? last.Active : -1;
            for (int i = 0; i < s.Network.Panels.Count; i++)
            {
                var p = s.Network.Panels[i];
                if (p.Status == PanelStatus.Faulty || p.Status == PanelStatus.Active == (i == active)) continue;
                bool blocked = s.Oracle != null && i < s.Oracle.LiveBlocked.Count && s.Oracle.LiveBlocked[i];
                p.ShowAs(i == active ? PanelStatus.Active : blocked ? PanelStatus.Blocked : PanelStatus.Idle);
                _painted.Add(p);
            }
        }

        private void OnPostRender()
        {
            foreach (var r in _hidden) if (r != null) r.forceRenderingOff = false;
            foreach (var r in _drawn) if (r != null) r.forceRenderingOff = true;
            foreach (var p in _painted) if (p != null) p.ShowAs(p.Status);
            _hidden.Clear();
            _drawn.Clear();
            _painted.Clear();
        }

        private void OnDisable() => OnPostRender();
        private void OnDestroy() => UiFactory.Kill(_visuals);
    }
}
