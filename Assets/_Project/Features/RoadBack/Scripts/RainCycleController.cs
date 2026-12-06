using UnityEngine;

namespace FWF.RoadBack
{
    public enum RainPhase
    {
        Drizzle,
        Rising,
        Heavy,
        Taper
    }

    /// <summary>
    /// Repeatable 22-second rain cycle:
    /// Drizzle 10s -> Rising 2s -> Heavy 8s (0.45x noise multiplier) -> Taper 2s.
    /// </summary>
    public class RainCycleController : MonoBehaviour
    {
        [SerializeField] private float drizzleDuration = 10f;
        [SerializeField] private float risingDuration = 2f;
        [SerializeField] private float heavyDuration = 8f;
        [SerializeField] private float taperDuration = 2f;
        [SerializeField] private float heavyNoiseMultiplier = 0.45f;
        [SerializeField] private AudioSource ambientDrizzleSource;
        [SerializeField] private AudioSource tinRoofHeavySource;
        [SerializeField] private ParticleSystem rainParticles;

        private float cycleTimer;
        private RainPhase lastPhase = RainPhase.Drizzle;
        private bool lookoutCuePlayed;
        private bool audioInitialized;

        public RainPhase CurrentPhase { get; private set; } = RainPhase.Drizzle;
        public float PhaseProgress { get; private set; }
        public float NoiseMultiplier => IsHeavyRainActive ? heavyNoiseMultiplier : 1f;
        public bool IsHeavyRainActive =>
            (RoadBackState.Instance != null && RoadBackState.Instance.PermanentHeavyRain)
            || CurrentPhase == RainPhase.Heavy;

        public float CycleDuration => drizzleDuration + risingDuration + heavyDuration + taperDuration;

        public void Configure(AudioSource drizzleSrc, AudioSource roofSrc, ParticleSystem particles)
        {
            ambientDrizzleSource = drizzleSrc;
            tinRoofHeavySource = roofSrc;
            rainParticles = particles;
        }

        private void Start()
        {
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.SetRainController(this);
            }
            TryInitializeAudio();
        }

        private void Update()
        {
            if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) return;
            if (!audioInitialized) TryInitializeAudio();

            bool permanentHeavy = RoadBackState.Instance != null && RoadBackState.Instance.PermanentHeavyRain;
            if (permanentHeavy)
            {
                CurrentPhase = RainPhase.Heavy;
                PhaseProgress = 0.5f;
                ApplyVisualAndAudio(1f);
                return;
            }

            float total = Mathf.Max(1f, CycleDuration);
            cycleTimer = (cycleTimer + Time.deltaTime) % total;

            float t = cycleTimer;
            float intensity;
            if (t < drizzleDuration)
            {
                CurrentPhase = RainPhase.Drizzle;
                PhaseProgress = t / Mathf.Max(0.01f, drizzleDuration);
                intensity = 0.2f;
            }
            else if (t < drizzleDuration + risingDuration)
            {
                CurrentPhase = RainPhase.Rising;
                PhaseProgress = (t - drizzleDuration) / Mathf.Max(0.01f, risingDuration);
                intensity = Mathf.Lerp(0.2f, 1f, PhaseProgress);
            }
            else if (t < drizzleDuration + risingDuration + heavyDuration)
            {
                CurrentPhase = RainPhase.Heavy;
                PhaseProgress = (t - drizzleDuration - risingDuration) / Mathf.Max(0.01f, heavyDuration);
                intensity = 1f;
            }
            else
            {
                CurrentPhase = RainPhase.Taper;
                PhaseProgress = (t - drizzleDuration - risingDuration - heavyDuration) / Mathf.Max(0.01f, taperDuration);
                intensity = Mathf.Lerp(1f, 0.2f, PhaseProgress);
            }

            if (CurrentPhase != lastPhase)
            {
                OnPhaseChanged(CurrentPhase);
                lastPhase = CurrentPhase;
            }

            ApplyVisualAndAudio(intensity);
        }

        /// <summary>
        /// On first arrival at the lookout, give a short 3s drizzle before ramping up so players witness the contrast.
        /// </summary>
        public void TriggerLookoutFirstArrival()
        {
            if (lookoutCuePlayed) return;
            lookoutCuePlayed = true;
            cycleTimer = Mathf.Max(0f, drizzleDuration - 3f);
            CurrentPhase = RainPhase.Drizzle;
            lastPhase = RainPhase.Drizzle;
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Drizzle on tin roof — listen for heavy rain]");
            }
        }

        public void SetPhaseForTest(RainPhase phase)
        {
            switch (phase)
            {
                case RainPhase.Drizzle:
                    cycleTimer = 0.5f;
                    break;
                case RainPhase.Rising:
                    cycleTimer = drizzleDuration + 0.5f;
                    break;
                case RainPhase.Heavy:
                    cycleTimer = drizzleDuration + risingDuration + 0.5f;
                    break;
                case RainPhase.Taper:
                    cycleTimer = drizzleDuration + risingDuration + heavyDuration + 0.5f;
                    break;
            }
            CurrentPhase = phase;
            lastPhase = phase;
        }

        private void OnPhaseChanged(RainPhase phase)
        {
            if (RoadBackState.Instance == null) return;
            var player = FindAnyObjectByType<RoadBackPlayerController>();
            bool nearRavine = player != null && player.transform.position.x >= 56f && player.transform.position.x <= 116f;
            if (!nearRavine) return;

            switch (phase)
            {
                case RainPhase.Rising:
                    RoadBackState.Instance.AddCaption("[Tin roof: rain building]");
                    break;
                case RainPhase.Heavy:
                    RoadBackState.Instance.AddCaption("[Heavy rain: footsteps masked]");
                    break;
                case RainPhase.Taper:
                    RoadBackState.Instance.AddCaption("[Tin roof: rain easing]");
                    break;
            }
        }

        private void TryInitializeAudio()
        {
            if (RoadBackAudio.Instance == null) return;
            audioInitialized = true;

            if (ambientDrizzleSource != null && ambientDrizzleSource.clip == null)
            {
                ambientDrizzleSource.clip = RoadBackAudio.Instance.RainDrizzleLoop;
                ambientDrizzleSource.loop = true;
                ambientDrizzleSource.Play();
            }

            if (tinRoofHeavySource != null && tinRoofHeavySource.clip == null)
            {
                tinRoofHeavySource.clip = RoadBackAudio.Instance.RainHeavyLoop;
                tinRoofHeavySource.loop = true;
                tinRoofHeavySource.Play();
            }
        }

        private void ApplyVisualAndAudio(float intensity)
        {
            Shader.SetGlobalFloat("_RoadRainIntensity", intensity);
            if (ambientDrizzleSource != null)
            {
                ambientDrizzleSource.volume = Mathf.Lerp(0.14f, 0.42f, intensity);
            }

            if (tinRoofHeavySource != null)
            {
                tinRoofHeavySource.volume = Mathf.Lerp(0.05f, 0.85f, intensity);
            }

            if (rainParticles != null)
            {
                var emission = rainParticles.emission;
                emission.rateOverTime = Mathf.Lerp(90f, 520f, intensity);
            }
        }
    }
}
