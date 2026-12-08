using System;
using RIS.Runtime;
using RIS.Scenarios.Traffic;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>The three lamps of a traffic light of the generated city.</summary>
    [DisallowMultipleComponent]
    public sealed class TrafficLight : MonoBehaviour
    {
        private static readonly CityMaterial[] On = { CityMaterial.SignalRed, CityMaterial.SignalAmber, CityMaterial.SignalGreen };

        private readonly MeshRenderer[] _lamps = new MeshRenderer[3];
        private CityPalette _palette;

        public TrafficLightSpec Spec { get; private set; }
        public SignalState State { get; private set; }

        internal void Configure(TrafficLightSpec spec, CityPalette palette, HideFlags flags)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            _palette = palette;
            for (int i = 0; i < 3; i++) // red on top, on the side of the waiting traffic
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = ((SignalState)i).ToString();
                lamp.hideFlags = flags;
                lamp.transform.SetParent(transform, false);
                lamp.transform.position = Frames.ToUnity(spec.Head - spec.Travel * 0.12 + RIS.Core.Numerics.Vec3d.UnitZ * (0.34 * (1 - i)));
                lamp.transform.localScale = Vector3.one * 0.26f;
                _lamps[i] = lamp.GetComponent<MeshRenderer>();
            }
            SetState(spec.MainStreet ? SignalState.Green : SignalState.Red);
        }

        public void SetState(SignalState state)
        {
            State = state;
            for (int i = 0; i < 3; i++) _lamps[i].sharedMaterial = _palette.Get(i == (int)state ? On[i] : CityMaterial.SignalOff);
        }
    }
}
