using RIS.Runtime.Sensors;
using UnityEngine;

namespace RIS.Scenarios.City
{
    /// <summary>Falling rain around the main camera while the weather controller shows a rain preset.</summary>
    [DisallowMultipleComponent]
    public sealed class RainView : MonoBehaviour
    {
        private const float LightRate = 1500, HeavyRate = 6000, FallSpeed = 9, AreaM = 40, AboveM = 12, LifeS = 3;

        [SerializeField] private WeatherController weather;

        private ParticleSystem _drops;
        private Material _material;

        public WeatherController Weather { get => weather; set => weather = value; }
        public bool IsRaining => _drops != null && _drops.isEmitting;

        private void LateUpdate()
        {
            float rate = weather == null ? 0 : weather.Preset == WeatherPreset.LightRain ? LightRate : weather.Preset == WeatherPreset.HeavyRain ? HeavyRate : 0;
            if (rate <= 0)
            {
                if (IsRaining) _drops.Stop();
                return;
            }
            if (_drops == null) _drops = Create();
            var emission = _drops.emission;
            emission.rateOverTime = rate;
            if (!_drops.isEmitting) _drops.Play();
            var cam = Camera.main;
            if (cam != null) _drops.transform.position = cam.transform.position + Vector3.up * AboveM;
        }

        private ParticleSystem Create()
        {
            var go = new GameObject("Rain") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startLifetime = LifeS;
            main.startSpeed = 0;
            main.startSize = 0.02f;
            main.startColor = new Color(0.75f, 0.80f, 0.88f, 0.45f);
            main.maxParticles = (int)(HeavyRate * LifeS);
            main.simulationSpace = ParticleSystemSimulationSpace.World; // drops stay behind a moving camera
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(AreaM, 1, AreaM);
            var fall = ps.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = fall.z = 0.6f;
            fall.y = -FallSpeed;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            r.sharedMaterial = _material;
            return ps;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
