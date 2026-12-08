using RIS.Runtime.Cameras;
using RIS.UI.Map;
using RIS.UI.Shell;
using TMPro;
using UnityEngine;

namespace RIS.UI.Panels
{
    /// <summary>Camera modes of the 3D view: buttons in its header and the keys 1 to 5.</summary>
    [DisallowMultipleComponent]
    public sealed class ViewPanel : MonoBehaviour
    {
        public static readonly string[] Names = { "Follow", "First person", "Top", "Panel", "Cinematic" };
        private const float DegPerUnit = 0.3f;

        private CameraRig _rig;
        private PanelTabs _tabs;
        private TextMeshProUGUI _note;
        private RectTransform _noteBox;

        /// <summary>Name of the panel whose view is shown.</summary>
        public string Note => _note != null && _noteBox.gameObject.activeSelf ? _note.text : "";

        private void Start()
        {
            var shell = GetComponent<DashboardShell>();
            if (shell == null) shell = FindObjectOfType<DashboardShell>();
            if (shell != null && shell.IsBuilt) Connect(shell, FindObjectOfType<CameraRig>());
        }

        /// <summary>Fill the header of the 3D view (once; also callable from tests).</summary>
        public void Connect(DashboardShell shell, CameraRig rig)
        {
            _rig = rig;
            if (rig == null || _tabs != null) return;
            var frame = shell.Frame(DashboardSlot.View);
            var area = frame.Attach();
            var pointer = UiFactory.Box("Pointer", area, Color.clear, false, true);
            pointer.rectTransform.Fill();
            var surface = pointer.gameObject.AddComponent<MapSurface>();
            surface.Dragged += Turn;
            surface.Turned += Turn;
            surface.Zoomed += (f, _) => _rig.ZoomBy(f);
            _noteBox = UiFactory.Box("Note", area, UiTheme.Surface, true).rectTransform;
            _note = UiFactory.Text("Name", _noteBox, "", UiTheme.FontSmall, UiTheme.Ink, TextAlignmentOptions.Center);
            _note.rectTransform.Fill();
            _tabs = new PanelTabs(frame);
            for (int i = 0; i < Names.Length; i++)
            {
                var m = (CameraMode)i;
                _tabs.Add(Names[i], () => _rig.Mode == m, () => Choose(m));
            }
            Refresh();
        }

        private void Turn(Vector2 d) => _rig.Turn(d.x * DegPerUnit, -d.y * DegPerUnit);

        public void Choose(CameraMode m)
        {
            if (_rig == null) return;
            _rig.Mode = m;
            Refresh();
        }

        private void Update()
        {
            if (_rig == null || DashboardShell.IsTyping) return;
            for (int i = 0; i < Names.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) Choose((CameraMode)i);
        }

        private void LateUpdate() => Refresh();

        /// <summary>Show the present mode (every frame; also callable from tests).</summary>
        public void Refresh()
        {
            if (_tabs == null || _rig == null) return;
            _tabs.Refresh();
            var p = _rig.ShownPanel;
            if (_noteBox.gameObject.activeSelf != (p != null)) _noteBox.gameObject.SetActive(p != null);
            if (p == null || _note.text == p.DisplayName) return;
            _note.text = p.DisplayName;
            _noteBox.Pin(Vector2.zero, new Vector2(8, 8), new Vector2(_note.GetPreferredValues(p.DisplayName).x + 16, 22));
        }
    }
}
