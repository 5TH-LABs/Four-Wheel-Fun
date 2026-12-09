using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Grades the Road Back a few stops darker and runs the storm over the top of it: lightning
    /// that strikes on its own schedule, and thunder that follows it after a delay of its own.
    ///
    /// Nothing here is on a fixed beat. The wait between strikes is random, the shape of each
    /// flash is random (two to four pulses, each its own length), the gap before the thunder is
    /// random, and which of the three recorded claps you hear is random. The gap is also what
    /// sets the volume: a clap three seconds behind its flash is close and loud, one nine
    /// seconds behind is far away and soft, the way distance actually reads.
    ///
    /// The flash drives the scene's own lighting — the storm sun, the trilight ambient and the
    /// fog colour — so it lights the rain, the fog bank over the compound and the wet road all
    /// at once, instead of being a white rectangle over the screen. Everything it borrows is put
    /// back when it is destroyed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackStorm : MonoBehaviour
    {
        /// <summary>The scene this belongs to. Other scenes (tests, feature scenes) are left alone.</summary>
        public const string SceneName = RoadBackStartFog.SceneName;

        /// <summary>The directional light the graybox builder names for the storm.</summary>
        public const string SunName = "StormDirectionalLight";

        /// <summary>The three recorded claps, under Assets/_Project/Audio/Resources.</summary>
        public static readonly string[] ThunderResources =
        {
            "RoadBack/Thunder1", "RoadBack/thunder2", "RoadBack/thunder3"
        };

        [Header("Darkness")]
        // Everything the scene lights with is multiplied by this. 1 = as authored.
        [SerializeField, Range(0f, 1f)] private float darkness = 0.26f;
        // Ambient is graded harder than the sun on purpose. Ambient is flat fill: it lights
        // every surface from every side, so it is what makes a torch beam and a lightning flash
        // read as "a bit brighter" instead of as the only light there is. Drop it and both
        // carry the scene.
        [SerializeField, Range(0f, 1f)] private float ambientDarkness = 0.10f;

        [Header("Lightning")]
        [SerializeField] private float minSecondsBetweenStrikes = 9f;
        [SerializeField] private float maxSecondsBetweenStrikes = 27f;
        // How much brighter the scene goes at the peak of a pulse.
        [SerializeField] private float flashStrength = 3.4f;
        // Two pulses at most, and never closer together than MinPulseGapSeconds. D-015 bars
        // flashing outright and the project's standard (see AmbientCueTrigger's lamp dip) is
        // 1.2 Hz: a fast 2-4 pulse burst reads as a strobe, so a strike is a swell or a
        // deliberate double, never a flicker.
        [SerializeField] private int minPulses = 1;
        [SerializeField] private int maxPulses = 2;

        [Header("Thunder")]
        // The gap between seeing the flash and hearing the clap — i.e. how far away it struck.
        [SerializeField] private float minThunderDelay = 1.6f;
        [SerializeField] private float maxThunderDelay = 9f;
        [SerializeField] private float nearVolume = 0.95f;
        [SerializeField] private float farVolume = 0.32f;

        private Light sun;
        private AudioSource thunderSource;
        private AudioClip[] thunder;

        private float authoredSunIntensity;
        private Color authoredSky, authoredEquator, authoredGround;
        private bool authoredCaptured;

        /// <summary>Hard ceiling on how far a flash may push the fog toward white.</summary>
        public const float MaxFogLift = 0.45f;

        /// <summary>
        /// Shortest gap allowed between two pulses of one strike. GDD 9.1 / D-015 cap flicker
        /// at 1.2 Hz, so one pulse per 0.85 s is the fastest a strike may ever go.
        /// </summary>
        public const float MinPulseGapSeconds = 0.85f;

        /// <summary>
        /// True when the player has asked for reduced motion. Then a strike is a single slow
        /// swell with no second pulse at all — same contract every other effect here honours.
        /// </summary>
        public static bool ReduceMotion =>
            RoadBackState.Instance != null && RoadBackState.Instance.ReduceCameraMotion;

        // Earliest time the random cycle may fire again. A scripted beat pushes this forward so
        // an ambient strike cannot land on top of it.
        private float nextStrikeEarliest;

        /// <summary>True while a scripted beat is holding the random cycle off.</summary>
        public bool AmbientSuppressed => Time.time < nextStrikeEarliest;

        // The fog colour the rest of the game wants. Sampled only while no strike is running,
        // so a flash can never be mistaken for the weather's own colour.
        private Color baseFogColor;
        private bool fogOverridden;

        /// <summary>Brightness multiplier the current flash is applying. 0 between strikes.</summary>
        public float FlashAmount { get; private set; }

        /// <summary>True from the first pulse until the clap has been scheduled and played.</summary>
        public bool StrikeInProgress { get; private set; }

        /// <summary>How many strikes have fired. Lets tests watch the cycle turn over.</summary>
        public int StrikeCount { get; private set; }

        /// <summary>The clips that loaded. Empty means the move into Resources went wrong.</summary>
        public AudioClip[] ThunderClips => thunder;

        /// <summary>The darkness grade on the sun, as a multiplier on the authored intensity.</summary>
        public float Darkness => darkness;

        /// <summary>The darkness grade on ambient fill. Lower than <see cref="Darkness"/>.</summary>
        public float AmbientDarkness => ambientDarkness;

        /// <summary>The storm sun's intensity before the grade was laid over it.</summary>
        public float AuthoredSunIntensity => authoredSunIntensity;

        /// <summary>The storm sun this is grading, if it found one.</summary>
        public Light Sun => sun;

        /// <summary>
        /// Volume for a clap heard this many seconds after its flash: close is loud, far is soft.
        /// </summary>
        public float VolumeForDelay(float delaySeconds) =>
            VolumeForDelay(delaySeconds, minThunderDelay, maxThunderDelay, nearVolume, farVolume);

        /// <summary>
        /// The distance-to-loudness curve on its own, so it can be checked without a scene.
        /// </summary>
        public static float VolumeForDelay(
            float delaySeconds, float minDelay, float maxDelay, float near, float far)
        {
            float t = Mathf.InverseLerp(minDelay, maxDelay, delaySeconds);
            return Mathf.Lerp(near, far, Mathf.Clamp01(t));
        }

        /// <summary>
        /// Creates the controller on load, so no scene edit (and no 34 MB scene diff) is needed.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureFor(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

        private static void EnsureFor(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<RoadBackStorm>() != null) return;
            new GameObject(nameof(RoadBackStorm)).AddComponent<RoadBackStorm>();
        }

        /// <summary>The storm running in the loaded scene, if there is one.</summary>
        public static RoadBackStorm Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            sun = FindSun();
            LoadThunder();

            thunderSource = gameObject.AddComponent<AudioSource>();
            thunderSource.playOnAwake = false;
            thunderSource.loop = false;
            thunderSource.spatialBlend = 0f;   // the sky is everywhere, not over there
            thunderSource.priority = 32;

            CaptureAuthoredLighting();
            baseFogColor = RenderSettings.fogColor;
            ApplyLighting(0f);
        }

        private void OnEnable()
        {
            // EditMode tests build this outside play mode, where coroutines are an error.
            if (Application.isPlaying) StartCoroutine(StormCycle());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            FlashAmount = 0f;
            StrikeInProgress = false;
            ApplyLighting(0f);
        }

        private Light FindSun()
        {
            var named = GameObject.Find(SunName);
            if (named != null)
            {
                var light = named.GetComponent<Light>();
                if (light != null) return light;
            }

            // Fall back to whatever directional light the scene does have, so a renamed sun
            // only costs us the name lookup rather than the whole effect.
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            {
                if (light.type == LightType.Directional) return light;
            }
            return null;
        }

        private void LoadThunder()
        {
            var loaded = new System.Collections.Generic.List<AudioClip>();
            foreach (string path in ThunderResources)
            {
                var clip = Resources.Load<AudioClip>(path);
                if (clip != null) loaded.Add(clip);
                else Debug.LogWarning($"[{nameof(RoadBackStorm)}] No thunder clip at Resources/{path}. " +
                                      "It should sit under Assets/_Project/Audio/Resources/.");
            }
            thunder = loaded.ToArray();
        }

        private void CaptureAuthoredLighting()
        {
            if (authoredCaptured) return;
            authoredCaptured = true;
            authoredSunIntensity = sun != null ? sun.intensity : 0f;
            authoredSky = RenderSettings.ambientSkyColor;
            authoredEquator = RenderSettings.ambientEquatorColor;
            authoredGround = RenderSettings.ambientGroundColor;
        }

        /// <summary>
        /// Lays the darkness grade and the current flash over the authored lighting. Called every
        /// frame of a strike and once when it ends, so nothing drifts.
        /// </summary>
        private void ApplyLighting(float flash)
        {
            FlashAmount = flash;
            float sunScale = darkness + flash;
            float ambientScale = ambientDarkness + flash;

            if (sun != null) sun.intensity = authoredSunIntensity * sunScale;
            RenderSettings.ambientSkyColor = authoredSky * ambientScale;
            RenderSettings.ambientEquatorColor = authoredEquator * ambientScale;
            RenderSettings.ambientGroundColor = authoredGround * ambientScale;

            if (flash > 0f)
            {
                // Lightning lights the fog itself, which is what sells it over the compound.
                // Capped well short of white: the fog is lit, not replaced.
                float lift = Mathf.Min(flash * 0.12f, MaxFogLift);
                RenderSettings.fogColor = Color.Lerp(baseFogColor, Color.white, lift);
                fogOverridden = true;
            }
            else if (fogOverridden)
            {
                // Put the weather's own colour back. Never re-sample here: sampling the colour
                // we just brightened is what used to bleach the scene a little more per strike.
                RenderSettings.fogColor = baseFogColor;
                fogOverridden = false;
            }
        }

        private IEnumerator StormCycle()
        {
            // Never open on a strike — let the player arrive first.
            yield return new WaitForSeconds(Random.Range(minSecondsBetweenStrikes * 0.4f, maxSecondsBetweenStrikes));

            while (true)
            {
                // Hold while a scripted beat owns the sky, so two flashes never collide.
                while (AmbientSuppressed || StrikeInProgress) yield return null;

                yield return Strike();
                yield return new WaitForSeconds(Random.Range(minSecondsBetweenStrikes, maxSecondsBetweenStrikes));
            }
        }

        /// <summary>
        /// Fires a strike on cue for a scripted beat and keeps the random cycle quiet either
        /// side of it, so the beat gets the only flash in the sky.
        /// </summary>
        public IEnumerator StrikeNow(float quietSecondsAfter = 6f)
        {
            SuppressAmbientFor(quietSecondsAfter);
            yield return Strike();
            SuppressAmbientFor(quietSecondsAfter);
        }

        /// <summary>Keeps the random cycle quiet for this long from now. Never shortens it.</summary>
        public void SuppressAmbientFor(float seconds)
        {
            nextStrikeEarliest = Mathf.Max(nextStrikeEarliest, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>Runs one strike: the flicker, then the clap a random distance behind it.</summary>
        public IEnumerator Strike()
        {
            // Whatever owns the fog colour right now (RoadBackStartFog, a later reveal) sets the
            // base this strike brightens from. Taken before the first pulse, never after one.
            if (!fogOverridden) baseFogColor = RenderSettings.fogColor;

            StrikeInProgress = true;
            StrikeCount++;

            // The clap is scheduled the moment the sky lights up, and runs on its own.
            float delay = Random.Range(minThunderDelay, maxThunderDelay);
            StartCoroutine(ThunderAfter(delay));

            // Reduced motion gets one slow swell and nothing else; otherwise at most a double.
            bool gentle = ReduceMotion;
            int pulses = gentle ? 1 : Random.Range(minPulses, maxPulses + 1);

            for (int i = 0; i < pulses; i++)
            {
                // Each pulse: a rise, then a fall. Lengths vary per pulse so no two strikes
                // look the same. Under reduced motion the envelope is stretched right out, so
                // the sky brightens and settles instead of snapping.
                float peak = flashStrength * (gentle ? 0.6f : Random.Range(0.55f, 1f));
                float up = gentle ? 0.18f : Random.Range(0.02f, 0.05f);
                float down = gentle ? 0.55f : Random.Range(0.06f, 0.16f);

                for (float t = 0f; t < up; t += Time.deltaTime)
                {
                    ApplyLighting(Mathf.Lerp(0f, peak, t / up));
                    yield return null;
                }
                for (float t = 0f; t < down; t += Time.deltaTime)
                {
                    ApplyLighting(Mathf.Lerp(peak, 0f, t / down));
                    yield return null;
                }

                ApplyLighting(0f);
                // The 1.2 Hz floor. A second pulse is a distinct second flash, not a flicker.
                if (i < pulses - 1)
                    yield return new WaitForSeconds(Random.Range(MinPulseGapSeconds, MinPulseGapSeconds + 0.35f));
            }

            ApplyLighting(0f);
            StrikeInProgress = false;
        }

        private IEnumerator ThunderAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            PlayThunder(delay);
        }

        /// <summary>
        /// Sets the grade and applies it on the spot. The grade is otherwise only written
        /// during a strike, so without this a change would not show until the next flash.
        /// Ignored mid-strike, which would fight the flash for the same frame.
        /// </summary>
        public void SetGrade(float sunGrade, float ambientGrade)
        {
            darkness = Mathf.Clamp01(sunGrade);
            ambientDarkness = Mathf.Clamp01(ambientGrade);
            if (!StrikeInProgress) ApplyLighting(0f);
        }

        /// <summary>Plays one of the three claps at the volume that delay earns it.</summary>
        public void PlayThunder(float delay)
        {
            if (thunder == null || thunder.Length == 0 || thunderSource == null) return;
            var clip = thunder[Random.Range(0, thunder.Length)];
            if (clip == null) return;
            thunderSource.PlayOneShot(clip, VolumeForDelay(delay));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (!authoredCaptured) return;
            if (sun != null) sun.intensity = authoredSunIntensity;
            RenderSettings.ambientSkyColor = authoredSky;
            RenderSettings.ambientEquatorColor = authoredEquator;
            RenderSettings.ambientGroundColor = authoredGround;
            RenderSettings.fogColor = baseFogColor;
        }
    }
}
