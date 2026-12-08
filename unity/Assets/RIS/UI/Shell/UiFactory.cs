using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RIS.UI.Shell
{
    /// <summary>Creates the parts of the dashboard in code.</summary>
    public static class UiFactory
    {
        private const int CornerTexels = 24; // sharp up to 4 times the reference size
        private static Sprite _fill, _outline;

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            go.layer = LayerMask.NameToLayer("UI");
            var t = (RectTransform)go.transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>Fill the parent up to the given margins.</summary>
        public static RectTransform Fill(this RectTransform t, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = new Vector2(left, bottom);
            t.offsetMax = new Vector2(-right, -top);
            return t;
        }

        /// <summary>Place by a rectangle measured from the lower left corner of the parent.</summary>
        public static RectTransform Place(this RectTransform t, Rect r)
        {
            t.anchorMin = t.anchorMax = t.pivot = Vector2.zero;
            t.anchoredPosition = r.position;
            t.sizeDelta = r.size;
            return t;
        }

        /// <summary>Fixed size at a point of the parent that is also the pivot: (0, 0.5) = middle of the left edge.</summary>
        public static RectTransform Pin(this RectTransform t, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            t.anchorMin = t.anchorMax = t.pivot = anchor;
            t.anchoredPosition = offset;
            t.sizeDelta = size;
            return t;
        }

        /// <summary>Plain box; without corners it needs no texture.</summary>
        public static Image Box(string name, Transform parent, Color color, bool rounded = false, bool raycast = false)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (rounded) Round(img, FillSprite);
            return img;
        }

        /// <summary>One pixel line around the parent.</summary>
        public static Image Outline(Transform parent, Color color)
        {
            var img = Rect("Outline", parent).Fill().gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            Round(img, OutlineSprite);
            img.fillCenter = false;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        public static IconGraphic Icon(string name, Transform parent, UiIcon icon, Color color, float size)
        {
            var g = Rect(name, parent).gameObject.AddComponent<IconGraphic>();
            g.Icon = icon;
            g.color = color;
            g.raycastTarget = false;
            g.rectTransform.Pin(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            return g;
        }

        /// <summary>Flat button.</summary>
        public static Button Button(string name, Transform parent, Action onClick, bool quiet = false)
        {
            var img = Box(name, parent, Color.white, true, true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var normal = UiTheme.Control;
            if (quiet) normal.a = 0;
            b.colors = new ColorBlock
            {
                normalColor = normal, highlightedColor = UiTheme.ControlHover, pressedColor = UiTheme.ControlPressed, selectedColor = normal,
                disabledColor = new Color(normal.r, normal.g, normal.b, normal.a * 0.4f), colorMultiplier = 1, fadeDuration = 0.08f
            };
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static Button IconButton(string name, Transform parent, UiIcon icon, Action onClick, out IconGraphic graphic, float iconSize = 14, bool quiet = false)
        {
            var b = Button(name, parent, onClick, quiet);
            graphic = Icon("Icon", b.transform, icon, UiTheme.Ink, iconSize);
            return b;
        }

        /// <summary>Own canvas for a part that changes often: the others are not rebuilt with it.</summary>
        public static void Isolate(RectTransform t)
        {
            t.gameObject.AddComponent<Canvas>();
            t.gameObject.AddComponent<GraphicRaycaster>();
        }

        public static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }

        private static void Round(Image img, Sprite s)
        {
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = CornerTexels / UiTheme.Corner;
        }

        private static Sprite FillSprite => _fill != null ? _fill : _fill = MakeSprite(false);
        private static Sprite OutlineSprite => _outline != null ? _outline : _outline = MakeSprite(true);

        private static Sprite MakeSprite(bool ring)
        {
            const int n = 2 * CornerTexels + 2;
            float line = CornerTexels / UiTheme.Corner; // one reference pixel
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + 0.5f - n / 2f) - 1), dy = Mathf.Max(0, Mathf.Abs(y + 0.5f - n / 2f) - 1);
                    float d = CornerTexels - (dx > 0 && dy > 0 ? Mathf.Sqrt(dx * dx + dy * dy) : Mathf.Max(dx, dy)); // from the edge inwards
                    float a = Mathf.Clamp01(d / 2 + 0.5f);
                    if (ring) a = Mathf.Min(a, Mathf.Clamp01((line - d) / 2 + 0.5f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Rounded box", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var b = Vector4.one * CornerTexels;
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, b);
            s.hideFlags = HideFlags.DontSave;
            return s;
        }
    }
}
