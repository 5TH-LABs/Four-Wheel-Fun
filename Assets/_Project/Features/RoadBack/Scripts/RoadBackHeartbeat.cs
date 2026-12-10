using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// The player's own heartbeat while the Butcher is after them. The clip is a single lub-dub,
    /// so it simply loops: it fades up the moment he starts chasing and fades away once he has
    /// lost them, which is the only cue in the game that says "he has seen you" without a caption.
    ///
    /// Like the storm and the compound fog this builds itself at load rather than living in
    /// RoadBack_Graybox, so four people merging one scene never pay for it.
    /// </summary>
    public sealed class RoadBackHeartbeat : MonoBehaviour
    {
        private const string SceneName = "RoadBack_Graybox";
        private const string ClipResource = "RoadBack/Mix/Heartbeat";

        /// <summary>
        /// How loud the heartbeat gets at a full chase, before the player's SFX setting. It has
        /// to carry over the rain and the Butcher's own track, which is what it is competing
        /// with every time it plays, so it sits high rather than politely under them.
        /// </summary>
        public const float ChaseVolume = 0.9f;

        /// <summary>
        /// Seconds to reach full volume once the chase starts, and to fall silent once it ends.
        /// Coming up is quicker than going away: the jolt should land with the chase, while the
        /// calm afterwards is allowed to take its time.
        /// </summary>
        public const float FadeInSeconds = 0.6f, FadeOutSeconds = 2.2f;

        /// <summary>
        /// Playback rate for the loop. The clip is one lub-dub lasting about 1.15 s, so at 1.0
        /// the heart runs near 52 bpm; raise this to quicken it without re-cutting the asset.
        /// </summary>
        public const float BeatPitch = 1f;

        private AudioSource source;
        private RoadBackHUD hud;
        private bool heldForPause;

        /// <summary>0..1 fade level, before the player's SFX volume. Public for the tests.</summary>
        public float Level { get; private set; }

        /// <summary>True while the beat is being driven up rather than down.</summary>
        public bool Chasing { get; private set; }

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
            if (FindAnyObjectByType<RoadBackHeartbeat>() != null) return;
            new GameObject(nameof(RoadBackHeartbeat)).AddComponent<RoadBackHeartbeat>();
        }

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(ClipResource);
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;   // it is the player's own heart, not a thing in the world
            source.pitch = BeatPitch;
            source.volume = 0f;
            if (source.clip == null)
                Debug.LogWarning($"[{nameof(RoadBackHeartbeat)}] No heartbeat clip at Resources/{ClipResource}.");
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (hud == null) hud = FindAnyObjectByType<RoadBackHUD>();

            Chasing = ShouldBeat(state, hud);
            Level = Step(Level, Chasing, Time.unscaledDeltaTime);
            Apply(state);
        }

        /// <summary>
        /// Whether the heart should be racing this frame. It beats only while the Butcher is
        /// actually after the player, and never over the front end, the comic or the ending.
        /// </summary>
        public static bool ShouldBeat(RoadBackState state, RoadBackHUD hud)
        {
            if (state == null || hud == null) return false;
            if (state.IsInStartFlow || state.EndingPlayed || state.JeepDriving) return false;
            return hud.ButcherChasing;
        }

        /// <summary>
        /// Moves the fade one frame towards where the chase wants it. Separate from the rest so
        /// the ramps can be tested without a scene.
        /// </summary>
        public static float Step(float level, bool chasing, float deltaTime)
        {
            float seconds = chasing ? FadeInSeconds : FadeOutSeconds;
            float move = seconds <= 0f ? 1f : Mathf.Max(0f, deltaTime) / seconds;
            return Mathf.Clamp01(chasing ? level + move : level - move);
        }

        /// <summary>Pushes the current fade at the source, and starts or stops it as needed.</summary>
        private void Apply(RoadBackState state)
        {
            if (source.clip == null) return;

            // Hold the beat where it is while the game is paused rather than letting it run on
            // under the menu.
            if (state != null && state.IsPaused)
            {
                if (source.isPlaying)
                {
                    source.Pause();
                    heldForPause = true;
                }
                return;
            }

            if (Level <= 0f)
            {
                if (source.isPlaying || heldForPause) source.Stop();
                heldForPause = false;
                source.volume = 0f;
                return;
            }

            source.volume = Level * ChaseVolume * RoadBackGraphicsSettings.CurrentSfxVolume;
            if (source.isPlaying) return;
            // Carry on from where the pause caught it, so the beat does not restart mid-chase.
            if (heldForPause) source.UnPause();
            else source.Play();
            heldForPause = false;
        }
    }
}
