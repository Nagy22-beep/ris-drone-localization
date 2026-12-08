using System;
using RIS.Runtime;
using UnityEngine;

namespace RIS.Scenarios.Building
{
    /// <summary>Roller door of the generated building: the leaf rolls up from the floor.</summary>
    [DisallowMultipleComponent]
    public sealed class RollerDoor : MonoBehaviour
    {
        private BoxCollider _collider;
        private Transform _leaf;
        private float _announced; // Open01 without probes

        public DoorSpec Spec { get; private set; }
        /// <summary>0 closed, 1 open.</summary>
        public float Open01 { get; private set; }

        public event Action<RollerDoor> Moved;

        internal void Configure(DoorSpec spec, Material material, HideFlags flags)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            _collider = gameObject.AddComponent<BoxCollider>();
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(leaf.GetComponent<Collider>());
            leaf.name = "Leaf";
            leaf.hideFlags = flags;
            leaf.GetComponent<MeshRenderer>().sharedMaterial = material;
            _leaf = leaf.transform;
            _leaf.SetParent(transform, false);
            Place(_announced = spec.InitiallyOpen ? 1 : 0);
        }

        public void SetOpen(float open01)
        {
            open01 = Mathf.Clamp01(open01);
            Probe(open01);
            if (open01 == _announced) return;
            _announced = open01;
            Moved?.Invoke(this);
        }

        /// <summary>
        /// Place the leaf for ray casts at another time, without <see cref="Moved"/>; the caller puts it back with <see
        /// cref="SetOpen"/>.
        /// </summary>
        internal void Probe(float open01)
        {
            if (open01 != Open01) Place(open01);
        }

        private void Place(float open01)
        {
            Open01 = open01;
            var box = Spec.LeafAt(open01);
            bool any = open01 < 1;
            _collider.enabled = any;
            _leaf.gameObject.SetActive(any);
            if (!any) return;
            _collider.center = _leaf.localPosition = Frames.ToUnity(box.Centre);
            _collider.size = _leaf.localScale = Frames.ToUnity(box.Size);
        }
    }
}
