using System;
using System.Collections.Generic;
using RIS.Core.Radar;
using RIS.Core.Ris;
using RIS.Core.Sweep;
using RIS.Core.Tracking;
using RIS.Runtime;
using RIS.Runtime.Sensors;
using RIS.UI.Shell;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>Component that fills one panel of the dashboard.</summary>
    public abstract class PanelPart : MonoBehaviour
    {
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private GnssReceiver _receiver;
        private WindowRecord _last;

        public DashboardShell Shell { get; private set; }
        protected RectTransform Content { get; private set; }
        protected abstract DashboardSlot Slot { get; }

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell == null) shell = FindObjectOfType<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell);
        }

        /// <summary>Fill the panel of a dashboard and listen to its sources (also callable from tests).</summary>
        public void Connect(DashboardShell shell)
        {
            Disconnect();
            Shell = shell;
            var s = shell.Sources;
            if (Content == null)
            {
                var frame = shell.Frame(Slot);
                Content = frame.Attach();
                Build(frame);
            }
            OnReset();
            if (s.Clock != null && s.Clock.Bus != null)
            {
                _subscriptions.Add(s.Clock.Bus.Subscribe<WindowRecord>(Add));
                _subscriptions.Add(s.Clock.Bus.Subscribe<ClockStateChanged>(c => { if (c.WasReset) { _last = null; OnReset(); } }));
            }
            _receiver = s.Gnss;
            if (_receiver != null) _receiver.FixUpdated += Add;
        }

        private void Disconnect()
        {
            foreach (var s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
            if (_receiver != null) _receiver.FixUpdated -= Add;
            _receiver = null;
            _last = null;
        }

        public void Add(WindowRecord r)
        {
            if (r == null) return;
            if (_last != null && (r.TStart < _last.TStart || r.K <= _last.K)) OnReset(); // the localization was started again
            _last = r;
            OnWindow(r);
        }

        public void Add(GnssFix f) => OnGnss(f);

        protected abstract void Build(PanelFrame frame);
        protected abstract void OnReset();
        protected abstract void OnWindow(WindowRecord r);
        protected abstract void OnGnss(GnssFix f);
        /// <summary>Show the present state; only called while the panel is seen.</summary>
        protected abstract void Draw();

        private void LateUpdate() => Refresh();

        /// <summary>Called every frame; also callable from tests.</summary>
        public void Refresh()
        {
            if (Content == null) return;
            if (Content.gameObject.activeInHierarchy) Draw(); else OnHidden();
        }

        /// <summary>Called instead of <see cref="Draw"/> while nobody sees the panel.</summary>
        protected virtual void OnHidden() { }

        // ---- what several panels ask the sources for ----
        /// <summary>A panel this wide shows all its parts at once, without tabs.</summary>
        protected const float WideFrom = 1000;

        /// <summary>Panels in the order of <see cref="WindowRecord.Active"/>.</summary>
        protected IReadOnlyList<RisPanel> CorePanels
        {
            get
            {
                var s = Shell.Sources;
                if (s.Localization != null && s.Localization.Pipeline != null) return s.Localization.Pipeline.Panels;
                return s.Network != null ? s.Network.BuildCorePanels() : new List<RisPanel>();
            }
        }

        protected RadarParams Radar => Shell.Sources.Localization != null && Shell.Sources.Localization.Params != null ? Shell.Sources.Localization.Params : RadarParams.DroneModel();

        protected SweepLimits Limits => Shell.Sources.Network != null && Shell.Sources.Network.CoverageLimits != null ? Shell.Sources.Network.CoverageLimits : SweepLimits.ForPanel(Radar.Nel, Radar.MaxUsableDistance);

        /// <summary>Is something between this panel and the drone now?</summary>
        protected bool IsBlocked(int panel)
        {
            var o = Shell.Sources.Oracle;
            return o != null && panel < o.LiveBlocked.Count && o.LiveBlocked[panel];
        }

        protected virtual void OnDestroy() => Disconnect();
    }
}
