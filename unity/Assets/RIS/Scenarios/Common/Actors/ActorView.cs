using System;
using System.Collections.Generic;
using RIS.Core.Numerics;
using RIS.Runtime;
using UnityEngine;

namespace RIS.Scenarios.Actors
{
    /// <summary>
    /// An <see cref="Actor"/> in the scene: one cube per part, the colliders on the root object so that a blocked link names
    /// the actor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActorView : MonoBehaviour
    {
        private readonly List<Material> _materials = new List<Material>();

        public Actor Actor { get; private set; }

        public static ActorView Create(Actor actor, Transform parent)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            var go = new GameObject(actor.Name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var body = go.AddComponent<Rigidbody>(); // moved every frame: kinematic, not a static collider
            body.isKinematic = true;
            body.useGravity = false;
            var view = go.AddComponent<ActorView>();
            view.Build(actor);
            view.PlaceAt(0);
            return view;
        }

        private void Build(Actor actor)
        {
            Actor = actor;
            var byColor = new Dictionary<Color, Material>();
            foreach (var p in actor.Parts)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(cube.GetComponent<Collider>());
                cube.name = "Part";
                cube.hideFlags = HideFlags.DontSave;
                cube.transform.SetParent(transform, false);
                cube.transform.localPosition = Local(p.Box.Centre);
                cube.transform.localScale = Size(p.Box.Size);
                var r = cube.GetComponent<MeshRenderer>();
                if (!byColor.TryGetValue(p.Color, out var mat))
                {
                    byColor[p.Color] = mat = new Material(r.sharedMaterial) { hideFlags = HideFlags.DontSave, color = p.Color };
                    _materials.Add(mat);
                }
                r.sharedMaterial = mat;
                if (!p.Collides) continue;
                var c = gameObject.AddComponent<BoxCollider>();
                c.center = Local(p.Box.Centre);
                c.size = Size(p.Box.Size);
            }
        }

        public void PlaceAt(double t)
        {
            var pose = Actor.Motion.PoseAt(t);
            transform.SetPositionAndRotation(Frames.ToUnity(pose.Position), Frames.ToUnityRotation(pose.Forward, pose.Up));
        }

        // actor axes (forward, left, up) -> Unity local axes (right, up, forward)
        private static Vector3 Local(Vec3d v) => new Vector3((float)-v.y, (float)v.z, (float)v.x);
        private static Vector3 Size(Vec3d v) => new Vector3((float)v.y, (float)v.z, (float)v.x);

        private void OnDestroy()
        {
            foreach (var m in _materials)
                if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
        }
    }
}
