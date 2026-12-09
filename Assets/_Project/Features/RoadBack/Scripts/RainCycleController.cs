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
        private RoadBackPlayerController cachedPlayer;
        private bool playerSearched;
        private float shelterBlend;
        private float tinRoofBlend;
        private Renderer[] rainTiles;
        private Vector3[] rainTileCenters;
        private float tileCullTimer;
        private static readonly int RainIntensityPropId = Shader.PropertyToID("_RoadRainIntensity");
        private const float RainTileCullRadius = 58f;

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
            cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
            playerSearched = true;
            CacheRainTiles();
            if (RoadBackState.Instance == null || !RoadBackState.Instance.IsInStartFlow)
            {
                TryInitializeAudio();
            }
            else
            {
                StopRainAudio();
            }
        }

        private void CacheRainTiles()
        {
            var rainRoot = GameObject.Find("Map-wide rainfall");
            if (rainRoot == null) return;
            rainTiles = rainRoot.GetComponentsInChildren<Renderer>(true);
            rainTileCenters = new Vector3[rainTiles.Length];
            for (int i = 0; i < rainTiles.Length; i++)
            {
                rainTileCenters[i] = rainTiles[i] != null ? rainTiles[i].bounds.center : Vector3.zero;
            }
        }

        private void UpdateRainTileCulling()
        {
            if (rainTiles == null || rainTiles.Length == 0 || cachedPlayer == null) return;
            tileCullTimer -= Time.unscaledDeltaTime;
            if (tileCullTimer > 0f) return;
            tileCullTimer = 0.25f;

            Vector3 p = cachedPlayer.transform.position;
            float maxDistSq = RainTileCullRadius * RainTileCullRadius;
            for (int i = 0; i < rainTiles.Length; i++)
            {
                var r = rainTiles[i];
                if (r == null) continue;
                Vector3 c = rainTileCenters[i];
                float dx = c.x - p.x;
                float dz = c.z - p.z;
                bool visible = (dx * dx + dz * dz) <= maxDistSq;
                if (r.enabled != visible) r.enabled = visible;
            }
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (state != null && state.IsInStartFlow)
            {
                StopRainAudio();
                return;
            }
            if (state != null && state.IsPaused) return;
            if (!audioInitialized) TryInitializeAudio();

            bool permanentHeavy = state != null && state.PermanentHeavyRain;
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
            if (cachedPlayer == null && !playerSearched)
            {
                cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
                playerSearched = true;
            }
            bool nearRavine = cachedPlayer != null && cachedPlayer.transform.position.x >= 56f && cachedPlayer.transform.position.x <= 116f;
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

        private void StopRainAudio()
        {
            audioInitialized = false;
            if (ambientDrizzleSource != null)
            {
                ambientDrizzleSource.volume = 0f;
                if (ambientDrizzleSource.isPlaying) ambientDrizzleSource.Stop();
            }
            if (tinRoofHeavySource != null)
            {
                tinRoofHeavySource.volume = 0f;
                if (tinRoofHeavySource.isPlaying) tinRoofHeavySource.Stop();
            }
        }

        private void TryInitializeAudio()
        {
            if (RoadBackAudio.Instance == null) return;
            audioInitialized = true;

            if (ambientDrizzleSource != null)
            {
                if (ambientDrizzleSource.clip == null) ambientDrizzleSource.clip = RoadBackAudio.Instance.RainDrizzleLoop;
                ambientDrizzleSource.loop = true;
                if (!ambientDrizzleSource.isPlaying) ambientDrizzleSource.Play();
            }

            if (tinRoofHeavySource != null)
            {
                if (tinRoofHeavySource.clip == null) tinRoofHeavySource.clip = RoadBackAudio.Instance.RainHeavyLoop;
                tinRoofHeavySource.loop = true;
                if (!tinRoofHeavySource.isPlaying) tinRoofHeavySource.Play();
            }
        }

        private static bool InBox(Vector3 p, float cx, float cz, float hx, float hz, float maxY) =>
            Mathf.Abs(p.x - cx) < hx && Mathf.Abs(p.z - cz) < hz && p.y < maxY;

        private void SampleShelterAcoustics(out bool underAnyRoof, out bool underTinRoof)
        {
            underAnyRoof = false;
            underTinRoof = false;
            if (cachedPlayer == null && !playerSearched)
            {
                cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
                playerSearched = true;
            }
            if (cachedPlayer == null) return;
            Vector3 p = cachedPlayer.transform.position;

            // Tin-roofed structures: Camp Shelter, Ravine Lookout, Cable Store, Pump House
            if (InBox(p, 47f, 63.72f, 3.95f, 2.70f, 6.45f) ||
                InBox(p, 73f, 68f, 3.55f, 2.95f, 7.45f) ||
                InBox(p, 102f, 70.5f, 3.55f, 3.10f, 7.60f) ||
                InBox(p, 133.5f, 71f, 4.00f, 3.45f, 11.60f))
            {
                underAnyRoof = true;
                underTinRoof = true;
                return;
            }

            // Solid/enclosed roofs: Drainage Culvert, Under-Bridge Deck, Dispatch Cabin, Valve Annex
            if (InBox(p, 62.5f, 69.3f, 3.35f, 1.05f, 4.65f) ||
                InBox(p, 88f, 68f, 8.30f, 1.90f, 4.15f) ||
                InBox(p, 149f, 77f, 4.60f, 4.60f, 11.85f) ||
                InBox(p, 134f, 82.04f, 3.05f, 1.95f, 12.10f))
            {
                underAnyRoof = true;
            }
        }

        /// <summary>Rain strength from 0.2 (drizzle) to 1 (heavy), and whether the player is sheltered.</summary>
        public float Intensity { get; private set; }
        public bool UnderRoof { get; private set; }

        private void ApplyVisualAndAudio(float intensity)
        {
            Intensity = intensity;
            Shader.SetGlobalFloat(RainIntensityPropId, intensity);
            UpdateRainTileCulling();
            SampleShelterAcoustics(out bool underRoof, out bool underTin);
            UnderRoof = underRoof;
            float dt = Mathf.Max(0.001f, Time.deltaTime);
            shelterBlend = Mathf.MoveTowards(shelterBlend, underRoof ? 1f : 0f, dt * 3.5f);
            tinRoofBlend = Mathf.MoveTowards(tinRoofBlend, underTin ? 1f : 0f, dt * 3.5f);

            if (ambientDrizzleSource != null)
            {
                // Woodland rain-on-leaves softens significantly when stepping inside any dry shelter/cabin/culvert,
                // while staying below the main music and gameplay cues.
                float outdoorVol = Mathf.Lerp(0.08f, 0.18f, intensity);
                ambientDrizzleSource.volume = outdoorVol * Mathf.Lerp(1f, 0.35f, shelterBlend) * RoadBackGraphicsSettings.CurrentSfxVolume;
            }

            if (tinRoofHeavySource != null)
            {
                // Metallic rain-on-tin patter stands out under corrugated roofs without drowning out the score.
                float baseTin = Mathf.Lerp(0.04f, 0.20f, intensity);
                float boostedTin = Mathf.Lerp(0.10f, 0.30f, intensity);
                tinRoofHeavySource.volume = Mathf.Lerp(baseTin, boostedTin, tinRoofBlend) * RoadBackGraphicsSettings.CurrentSfxVolume;
            }

            if (rainParticles != null)
            {
                var emission = rainParticles.emission;
                emission.rateOverTime = Mathf.Lerp(90f, 520f, intensity);
            }
        }
    }
}
