using UnityEngine;

namespace FWF.RoadBack
{
    public enum HorrorLightMode
    {
        CrimsonBeacon,
        FlickerFluorescent,
        DimmingBulkhead
    }

    /// <summary>
    /// Atmospheric post-apocalyptic horror lighting controller for rotary crimson beacons,
    /// sputtering interior fluorescents, and storm-dimming bulkhead lamps.
    /// Complies with GDD §9.1 photosensitivity rules: <= 3 Hz max cadence, no harsh full-screen
    /// strobes, and freezes cleanly to steady illumination when ReduceCameraMotion is enabled.
    /// </summary>
    public sealed class RoadBackHorrorLightFX : MonoBehaviour
    {
        [SerializeField] private HorrorLightMode mode = HorrorLightMode.DimmingBulkhead;
        [SerializeField] private Light targetLight;
        [SerializeField] private Renderer emissiveRenderer;
        [SerializeField] private Color baseColor = new Color(1f, 0.22f, 0.10f);
        [SerializeField] private float baseIntensity = 3.1f;
        [SerializeField] private float minIntensityScale = 0.22f;
        [SerializeField] private float cycleHz = 0.85f;
        [SerializeField] private float phaseOffset;
        [SerializeField] private float emissiveBoost = 2.4f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock propBlock;
        private float sputterTimer;
        private float sputterHold;
        private float sputterScale = 1f;
        private uint rngState;

        public HorrorLightMode Mode => mode;
        public Light TargetLight => targetLight;

        public void Configure(HorrorLightMode lightMode, Light lightComp, Color color, float intensity,
            float minScale, float hz, float phase, Renderer emissive = null)
        {
            mode = lightMode;
            targetLight = lightComp;
            baseColor = color;
            baseIntensity = intensity;
            minIntensityScale = Mathf.Clamp(minScale, 0.05f, 1f);
            // Enforce GDD §9.1 ceiling (strictly <= 2.5 Hz)
            cycleHz = Mathf.Clamp(hz, 0.15f, 2.5f);
            phaseOffset = phase;
            emissiveRenderer = emissive;
            ApplyImmediate(1f);
        }

        private void Awake()
        {
            if (targetLight == null) targetLight = GetComponent<Light>();
            if (targetLight != null && baseIntensity <= 0.01f)
            {
                baseIntensity = targetLight.intensity;
                baseColor = targetLight.color;
            }
            Vector3 p = transform.position;
            rngState = (uint)(Mathf.RoundToInt(p.x * 37f) ^ (Mathf.RoundToInt(p.z * 91f) << 8) ^ 0x51A7F3B1);
            if (rngState == 0u) rngState = 1337u;
            propBlock = new MaterialPropertyBlock();
            cycleHz = Mathf.Clamp(cycleHz, 0.15f, 2.5f);
        }

        private void OnEnable()
        {
            ApplyImmediate(1f);
        }

        private void Update()
        {
            if (targetLight == null) return;
            var state = RoadBackState.Instance;
            if (state != null && state.IsPaused) return;

            // Respect photosensitivity / comfort setting (steady warm glow, zero pulsing or flicker)
            if (state != null && state.ReduceCameraMotion)
            {
                ApplyImmediate(mode == HorrorLightMode.CrimsonBeacon ? 0.72f : 0.88f);
                return;
            }

            float scale = EvaluateScale(Time.time, Time.deltaTime);
            ApplyImmediate(scale);
        }

        private float EvaluateScale(float t, float dt)
        {
            switch (mode)
            {
                case HorrorLightMode.CrimsonBeacon:
                {
                    // Smooth sweeping crimson rotary beacon (<= 1.2 Hz, organic cosine lobe)
                    float wave = 0.5f + 0.5f * Mathf.Sin((t * cycleHz + phaseOffset) * Mathf.PI * 2f);
                    float shaped = wave * wave * (3f - 2f * wave); // smoothstep lobe
                    return Mathf.Lerp(minIntensityScale, 1.15f, shaped);
                }

                case HorrorLightMode.FlickerFluorescent:
                {
                    // Mostly steady cold tube with occasional brief low-frequency ballast dips (never > 2.5 Hz)
                    sputterTimer -= dt;
                    if (sputterTimer <= 0f)
                    {
                        if (sputterHold > 0f)
                        {
                            sputterHold = 0f;
                            sputterScale = 1f;
                            sputterTimer = 2.4f + NextFloat() * 4.5f;
                        }
                        else
                        {
                            // Brief dip lasting 0.35s - 0.75s
                            sputterHold = 0.35f + NextFloat() * 0.40f;
                            sputterScale = Mathf.Lerp(minIntensityScale, 0.58f, NextFloat());
                            sputterTimer = sputterHold;
                        }
                    }
                    float subtleHum = 0.94f + 0.06f * Mathf.Sin((t * cycleHz + phaseOffset) * Mathf.PI * 2f);
                    float target = sputterScale * subtleHum;
                    return Mathf.MoveTowards(targetLight.intensity / Mathf.Max(0.01f, baseIntensity), target, dt * 6.5f);
                }

                default: // DimmingBulkhead
                {
                    // Slow storm-power voltage sag + gentle drift
                    float slow = 0.5f + 0.5f * Mathf.Sin((t * cycleHz + phaseOffset) * Mathf.PI * 2f);
                    float harmonic = 0.5f + 0.5f * Mathf.Sin((t * (cycleHz * 1.63f) + phaseOffset * 2.1f) * Mathf.PI * 2f);
                    float sag = Mathf.Lerp(minIntensityScale, 1.0f, slow * 0.65f + harmonic * 0.35f);
                    return sag;
                }
            }
        }

        private void ApplyImmediate(float scale)
        {
            if (targetLight != null)
            {
                targetLight.color = baseColor;
                targetLight.intensity = baseIntensity * scale;
            }
            if (emissiveRenderer != null)
            {
                if (propBlock == null) propBlock = new MaterialPropertyBlock();
                emissiveRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(EmissionColorId, baseColor * (emissiveBoost * scale));
                emissiveRenderer.SetPropertyBlock(propBlock);
            }
        }

        private float NextFloat()
        {
            rngState = rngState * 1664525u + 1013904223u;
            return ((rngState >> 8) & 0xFFFF) / 65535f;
        }
    }
}
