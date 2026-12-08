using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.WateryEyes
{
    /// <summary>
    /// Rain hitting the player's eyes, the way an eye sees it rather than a windscreen: drops land rarely,
    /// each one pops into a small sharp lens with a splash crown, and a reflex blink clears it.
    /// Put it on the first-person camera. The game may set RainIntensity, ForceSheltered, Suppressed and
    /// ReduceMotion; on its own it assumes heavy rain.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class WateryEyeController : MonoBehaviour
    {
        const float DrySeconds = 4f;          // time for the tear film to go from full to dry
        const float WetnessPerHit = 0.25f;    // tear film added by one drop
        const float ImpactSeconds = 0.08f;    // the drop flattening onto the eye
        const float CrownSeconds = 0.35f;     // the splash ring and beads spreading out and vanishing

        [Header("Splashes")]
        [SerializeField] float splashesPerSecond = 0.15f; // looking ahead in full rain: one every ~7 s
        [SerializeField] Vector2 lifetime = new Vector2(0.7f, 1.3f);
        [SerializeField] Vector2 radius = new Vector2(0.035f, 0.08f); // screen heights
        [SerializeField] float lookUpMultiplier = 2.5f;
        [SerializeField] float lookDownMultiplier = 0.25f;

        [Header("Look")]
        [SerializeField] float distortionStrength = 0.0045f;
        [SerializeField] float blurRadius = 5f; // pixels at 1080p, inside drops only
        [SerializeField] float chromaticAberration = 0.004f;

        [Header("Shelter")]
        [SerializeField] LayerMask shelterMask = Physics.DefaultRaycastLayers;
        [SerializeField] float shelterHeight = 12f;
        [SerializeField] float shelterCheckInterval = 0.25f;

        [Header("Blink / wipe")]
        [SerializeField] Key wipeKey = Key.V;
        [SerializeField] bool autoBlink = true;
        [SerializeField, Range(0f, 1f)] float reflexBlinkChance = 0.65f; // chance a drop makes you blink
        [SerializeField] Vector2 reflexBlinkDelay = new Vector2(0.35f, 0.8f);
        [SerializeField] Vector2 blinkInterval = new Vector2(8f, 14f); // fallback while the eye stays wet
        [SerializeField] float wipeSeconds = 0.22f;

        struct Splash
        {
            public Vector2 Position;
            public float Radius, Age, Life, Strength, Seed, Distortion;
        }

        readonly Splash[] splashes = new Splash[WateryEyeState.SplashCount];
        Camera view;
        int next;
        float spawnDebt, shelterTimer, blinkTimer, reflexTimer = -1f, wipeTime = -1f, clock;
        bool roofAbove;

        public float RainIntensity { get; set; } = 1f;
        public bool ForceSheltered { get; set; }
        public bool Suppressed { get; set; }   // menus: draw nothing, ignore the key
        public bool ReduceMotion { get; set; } // no impact pop or splash crown, gentler warping

        public float ReflexBlinkChance
        {
            get => reflexBlinkChance;
            set => reflexBlinkChance = Mathf.Clamp01(value);
        }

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

        /// <summary>One drop hits the eye. Replaces the oldest slot when all eight are busy.</summary>
        public void SpawnSplash(Vector2 position, float size, float life, float strength = 1f)
        {
            splashes[next] = new Splash
            {
                Position = position,
                Radius = size,
                Life = life,
                Strength = strength,
                Seed = Random.Range(0f, 40f),
                Distortion = Random.Range(0.7f, 1.3f)
            };
            next = (next + 1) % splashes.Length;

            Wetness = Mathf.Clamp01(Wetness + WetnessPerHit * strength);
            if (autoBlink && reflexTimer < 0f && !IsWiping && Random.value < reflexBlinkChance)
                reflexTimer = Random.Range(reflexBlinkDelay.x, reflexBlinkDelay.y);
        }

        /// <summary>Sweeps the water off the screen, from top to bottom.</summary>
        public void TriggerBlinkOrWipe()
        {
            if (!IsWiping) wipeTime = 0f;
            reflexTimer = -1f;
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

            // The tear film only comes from drops that actually hit; it dries on its own, faster under cover.
            Wetness = Mathf.MoveTowards(Wetness, 0f, dt / DrySeconds * (sheltered ? 2f : 1f));

            if (!IsWiping)
            {
                spawnDebt += dt * splashesPerSecond * rain * look;
                while (spawnDebt >= 1f)
                {
                    spawnDebt -= 1f;
                    SpawnSplash(new Vector2(Random.value, Random.Range(0.15f, 0.95f)),
                        Random.Range(radius.x, radius.y), Random.Range(lifetime.x, lifetime.y), Random.Range(0.65f, 1f));
                }
            }

            // Under cover, what is already there drains twice as fast.
            for (int i = 0; i < splashes.Length; i++)
                if (splashes[i].Age < splashes[i].Life) splashes[i].Age += sheltered ? dt * 2f : dt;

            if (reflexTimer >= 0f)
            {
                reflexTimer -= dt;
                if (reflexTimer < 0f) TriggerBlinkOrWipe();
            }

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

                // A drop never slides: it pops (overshoots, settles), then slowly flattens out while it fades.
                float t = s.Age / s.Life;
                float size;
                if (ReduceMotion) size = 1f;
                else if (s.Age < ImpactSeconds) size = Mathf.Lerp(0.4f, 1.15f, s.Age / ImpactSeconds);
                else size = 1f + 0.15f * Mathf.Exp(-(s.Age - ImpactSeconds) * 14f) + 0.25f * t;

                float opacity = s.Strength * Mathf.Clamp01(s.Age / 0.04f) * (1f - Mathf.SmoothStep(0.35f, 1f, t));
                float crown = ReduceMotion ? 1f : Mathf.Clamp01(s.Age / CrownSeconds); // 1 = no crown left
                WateryEyeState.Splashes[i] = new Vector4(s.Position.x, s.Position.y, s.Radius * size, opacity);
                WateryEyeState.Shapes[i] = new Vector4(crown, s.Seed, s.Distortion, 0f);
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
