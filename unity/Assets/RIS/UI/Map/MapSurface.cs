using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RIS.UI.Map
{
    /// <summary>Pointer on the map: the wheel zooms, dragging moves the map, dragging with the right button turns the 3D view.</summary>
    public sealed class MapSurface : MonoBehaviour, IScrollHandler, IDragHandler, IBeginDragHandler, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const float ZoomStep = 1.2f;
        private bool _inside, _held;
        private Camera _camera;

        /// <summary>Factor and point below the pointer, from the middle of the map [canvas units].</summary>
        public event Action<float, Vector2> Zoomed;
        /// <summary>Movement [canvas units].</summary>
        public event Action<Vector2> Dragged, Turned;
        /// <summary>Asked when the left button goes down: true if there is something to hold.</summary>
        public Func<Vector2, bool> Grab { get; set; }
        /// <summary>Pointer while something is held, from the middle of the map.</summary>
        public event Action<Vector2> Held;
        public event Action Released;

        private RectTransform Area => (RectTransform)transform;

        public void OnScroll(PointerEventData e)
        {
            if (Mathf.Abs(e.scrollDelta.y) > 0) Zoomed?.Invoke(Mathf.Pow(ZoomStep, Mathf.Clamp(e.scrollDelta.y, -3, 3)), Local(e.position, e.enterEventCamera));
        }

        public void OnBeginDrag(PointerEventData e) { } // without it a drag would not arrive

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) _held = Grab != null && Grab(Local(e.position, e.pressEventCamera));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Release();
        }

        private void Release()
        {
            if (!_held) return;
            _held = false;
            Released?.Invoke();
        }

        public void OnDrag(PointerEventData e)
        {
            if (_held && e.button == PointerEventData.InputButton.Left) { Held?.Invoke(Local(e.position, e.pressEventCamera)); return; }
            var d = Local(e.position, e.pressEventCamera) - Local(e.position - e.delta, e.pressEventCamera);
            if (e.button == PointerEventData.InputButton.Right) Turned?.Invoke(d); else Dragged?.Invoke(d);
        }

        public void OnPointerEnter(PointerEventData e) { _inside = true; _camera = e.enterEventCamera; }
        public void OnPointerExit(PointerEventData e) => _inside = false;

        private void OnDisable()
        {
            _inside = false;
            Release();
        }

        /// <summary>Pointer from the middle of the map, null beside it.</summary>
        public Vector2? Pointer => _inside && !Input.GetMouseButton(0) && !Input.GetMouseButton(1) ? Local(Input.mousePosition, _camera) : (Vector2?)null;

        private Vector2 Local(Vector2 screen, Camera cam)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Area, screen, cam, out var p);
            return p - Area.rect.center;
        }
    }
}
