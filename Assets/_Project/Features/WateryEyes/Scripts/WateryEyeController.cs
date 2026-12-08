using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.WateryEyes
{
    /// <summary>
    /// Rain hitting the player's eyes. Put it on the first-person camera. The game may set
    /// RainIntensity, ForceSheltered, Suppressed and ReduceMotion; on its own it assumes heavy rain.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class WateryEyeController : MonoBehaviour
    {
        const float FullTurnSeconds = 3f, DrySeconds = 1.5f;

        [Header("Splashes")]
        [SerializeField] float splashesPerSecond = 2.2f;
        [SerializeField] Vector2 lifetime = new Vector2(1.5f, 3f);
        [SerializeField] Vector2 radius = new Vector2(0.09f, 0.2f); // screen heights
        [SerializeField] float lookUpMultiplier = 2.5f;
        [SerializeField] float lookDownMultiplier = 0.25f;

        [Header("Look")]
        [SerializeField] float distortionStrength = 0.0045f;
        [SerializeField] float blurRadius = 26f; // pixels at 1080p
        [SerializeField] float chromaticAberration = 0.004f;

        [Header("Shelter")]
        [SerializeField] LayerMask shelterMask = Physics.DefaultRaycastLayers;
        [SerializeField] float shelterHeight = 12f;
        [SerializeField] float shelterCheckInterval = 0.25f;

        [Header("Blink / wipe")]
        [SerializeField] Key wipeKey = Key.V;
        [SerializeField] bool autoBlink = true;
        [SerializeField] Vector2 blinkInterval = new Vector2(8f, 14f);
        [SerializeField] float wipeSeconds = 0.45f;

        struct Splash
        {
            public Vector2 Position;
            public float Radius, Age, Life, Strength, Fall, Seed, Distortion;
        }

        readonly Splash[] splashes = new Splash[WateryEyeState.SplashCount];
        Camera view;
        int next;
        float spawnDebt, shelterTimer, blinkTimer, wipeTime = -1f, clock;
        bool roofAbove;

        public float RainIntensity { get; set; } = 1f;
        public bool ForceSheltered { get; set; }
        public bool Suppressed { get; set; }   // menus: draw nothing, ignore the key
        public bool ReduceMotion { get; set; } // no falling or creeping, gentler warping

        public float Wetness { get; private set; }
        public bool IsSheltered => ForceSheltered || roofAbove;
        public bool IsWiping => wipeTime >= 0f;

        public int ActiveSplashes
        {
            get
            {
                int count = 0;
                for (int i = 0; i < splashes.Length; i++)
                    if (splashes[i].Age < splashes[i].Life) count++;
                return count;
            }
        }

        /// <summary>Looking up into the rain (upDot 1) catches more of it than looking at the ground (-1).</summary>
        public static float LookMultiplier(float upDot, float down, float up) =>
            upDot >= 0f ? Mathf.Lerp(1f, up, upDot) : Mathf.Lerp(1f, down, -upDot);

        /// <summary>Adds one splash, replacing the oldest slot when all eight are busy.</summary>
        public void SpawnSplash(Vector2 position, float size, float life, float strength = 1f)
        {
            splashes[next] = new Splash
            {
                Position = position,
                Radius = size,
                Life = life,
                Strength = strength,
                Fall = Random.Range(0.05f, 0.22f),
                Seed = Random.Range(0f, 40f),
                Distortion = Random.Range(0.7f, 1.3f)
            };
            next = (next + 1) % splashes.Length;
        }

        /// <summary>Sweeps the water off the screen, from top to bottom.</summary>
        public void TriggerBlinkOrWipe()
        {
            if (!IsWiping) wipeTime = 0f;
        }

        void OnEnable()
        {
            view = GetComponent<Camera>();
            WateryEyeState.Owner = view;
            blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
        }

        void OnDisable()
        {
            if (WateryEyeState.Owner == view) WateryEyeState.Clear();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (!Suppressed && wipeKey != Key.None && keyboard != null && keyboard[wipeKey].wasPressedThisFrame)
                TriggerBlinkOrWipe();
            Tick(Time.deltaTime);
        }

        /// <summary>One step of the simulation. Update calls it; tests call it directly.</summary>
        public void Tick(float dt)
        {
            shelterTimer -= dt;
            if (shelterTimer <= 0f)
            {
                shelterTimer = shelterCheckInterval;
                roofAbove = Physics.Raycast(transform.position, Vector3.up, shelterHeight, shelterMask,
                    QueryTriggerInteraction.Ignore);
            }

            bool sheltered = IsSheltered;
            float look = LookMultiplier(Vector3.Dot(transform.forward, Vector3.up), lookDownMultiplier, lookUpMultiplier);
            float rain = sheltered ? 0f : Mathf.Clamp01(RainIntensity);
            float target = Mathf.Clamp01(rain * look * 0.75f);
            Wetness = Mathf.MoveTowards(Wetness, target, dt / (target > Wetness ? FullTurnSeconds : DrySeconds));

            if (!IsWiping)
            {
                spawnDebt += dt * splashesPerSecond * rain * look;
                while (spawnDebt >= 1f)
                {
                    spawnDebt -= 1f;
                    SpawnSplash(new Vector2(Random.value, Random.Range(0.15f, 1f)),
                        Random.Range(radius.x, radius.y), Random.Range(lifetime.x, lifetime.y), Random.Range(0.65f, 1f));
                }
            }

            // Under cover, what is already there drains twice as fast.
            for (int i = 0; i < splashes.Length; i++)
                if (splashes[i].Age < splashes[i].Life) splashes[i].Age += sheltered ? dt * 2f : dt;

            if (autoBlink && Wetness > 0.2f)
            {
                blinkTimer -= dt;
                if (blinkTimer <= 0f)
                {
                    blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
                    TriggerBlinkOrWipe();
                }
            }

            if (IsWiping)
            {
                wipeTime += dt;
                if (wipeTime >= wipeSeconds)
                {
                    wipeTime = -1f;
                    Wetness = 0f;
                    System.Array.Clear(splashes, 0, splashes.Length);
                }
            }

            clock += ReduceMotion ? 0f : dt;
            Publish();
        }

        void Publish()
        {
            if (WateryEyeState.Owner != view) return;

            bool anyWater = Wetness > 0.002f || IsWiping;
            for (int i = 0; i < splashes.Length; i++)
            {
                var s = splashes[i];
                if (s.Age >= s.Life)
                {
                    WateryEyeState.Splashes[i] = Vector4.zero;
                    continue;
                }

                float t = s.Age / s.Life;
                float spread = ReduceMotion ? 1f : 0.7f + 0.45f * (1f - (1f - t) * (1f - t));
                float drop = ReduceMotion ? 0f : s.Fall * t * t;
                float opacity = s.Strength * Mathf.Clamp01(s.Age / 0.08f) * (1f - Mathf.SmoothStep(0f, 1f, t));
                WateryEyeState.Splashes[i] = new Vector4(s.Position.x, s.Position.y - drop, s.Radius * spread, opacity);
                WateryEyeState.Shapes[i] = new Vector4(ReduceMotion ? 0.3f : 0.3f + 1.8f * t, s.Seed, s.Distortion, 0f);
                anyWater = true;
            }

            float front = IsWiping ? Mathf.Lerp(1.15f, -0.15f, Mathf.SmoothStep(0f, 1f, wipeTime / wipeSeconds)) : 0f;
            WateryEyeState.Wipe = new Vector4(front, IsWiping ? 1f : 0f, Mathf.Clamp01(Wetness + 0.25f), 0f);
            WateryEyeState.GlobalWetness = Wetness;
            WateryEyeState.DistortionStrength = distortionStrength * (ReduceMotion ? 0.5f : 1f);
            WateryEyeState.BlurRadius = blurRadius;
            WateryEyeState.ChromaticAberration = chromaticAberration;
            WateryEyeState.Time = clock;
            WateryEyeState.Visible = anyWater && !Suppressed;
        }
    }
}
