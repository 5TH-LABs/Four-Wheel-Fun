using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>Crossfades the score and keeps the gameplay track's position through a story reload.</summary>
    public sealed class RoadBackScore : MonoBehaviour
    {
        public enum Cue { Silence, Menu, Game, Butcher, Ending }

        private const float FadeSeconds = 1.8f;
        private const float ChaseReleaseSeconds = 2f;
        private static readonly string[] Tracks = { "Menu", "Game", "Butcher", "Ending" };
        private static readonly float[] Levels = { 0.75f, 0.6f, 0.7f, 0.7f };
        private static RoadBackScore instance;

        private readonly AudioSource[] sources = new AudioSource[Tracks.Length];
        private readonly bool[] paused = new bool[Tracks.Length];
        private RoadBackHUD hud;
        private bool playerInputReceived;
        private float chaseRemaining;
        public Cue CurrentCue { get; private set; }

        internal static void Bind(RoadBackHUD owner)
        {
            if (instance == null)
            {
                var root = new GameObject("Road Back score");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<RoadBackScore>();
            }
            instance.hud = owner;
            instance.chaseRemaining = 0f;
        }

        internal static void NotifyPlayerInput()
        {
            if (instance != null) instance.playerInputReceived = true;
        }

        public static Cue SelectCue(bool playerInput, bool inFrontEnd, bool menuVisible,
            bool openingCutscene, bool chasing, bool rescue)
        {
            if (!playerInput) return Cue.Silence;
            if (rescue) return Cue.Ending;
            if (openingCutscene) return Cue.Game;
            if (inFrontEnd) return menuVisible ? Cue.Menu : Cue.Silence;
            return chasing ? Cue.Butcher : Cue.Game;
        }

        private void Awake()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = i != (int)Cue.Ending - 1;
                source.volume = 0f;
                source.spatialBlend = 0f;
                source.clip = Resources.Load<AudioClip>("RoadBack/Mix/" + Tracks[i]);
                sources[i] = source;
            }
        }

        private void Update()
        {
            if (!playerInputReceived && (Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                Mouse.current?.leftButton.wasPressedThisFrame == true)) playerInputReceived = true;

            var state = RoadBackState.Instance;
            float delta = Time.unscaledDeltaTime;
            Cue cue = Cue.Silence;
            if (state != null && hud != null)
            {
                chaseRemaining = state.EndingPlayed || state.IsInStartFlow ? 0f :
                    hud.ButcherChasing ? ChaseReleaseSeconds : Mathf.Max(0f, chaseRemaining - (state.IsPaused ? 0f : delta));
                cue = SelectCue(playerInputReceived, state.IsInStartFlow, hud.ScoreMenuVisible,
                    hud.ScoreOpeningCutscene, chaseRemaining > 0f, hud.ScoreRescue);
            }

            for (int i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source.clip == null) continue;
                bool selected = i == (int)cue - 1;
                if (selected && cue != CurrentCue && !source.isPlaying)
                {
                    if (paused[i]) source.UnPause();
                    else source.Play();
                    paused[i] = false;
                }
                float level = Levels[i] * RoadBackGraphicsSettings.CurrentMusicVolume * RoadBackVoicePlayer.MusicDuckGain;
                float shelterGain = hud != null && hud.ScoreSheltered && cue != Cue.Menu ? 0.7f : 1f;
                float wreckGain = (i == (int)Cue.Game - 1 && RoadBackAudio.Instance != null)
                    ? RoadBackAudio.Instance.WreckMusicGain
                    : 1f;
                float targetVol = selected ? level * shelterGain * wreckGain : 0f;
                // Duck briskly when walking near the car radio so cab music stands out cleanly
                float speedScale = targetVol < source.volume && wreckGain < 0.95f ? 3.5f : 1f;
                float fadeSpeed = Mathf.Max(0.05f, Levels[i]) * delta / FadeSeconds * speedScale;
                source.volume = Mathf.MoveTowards(source.volume, targetVol, fadeSpeed);
                if (!selected && source.volume == 0f && source.isPlaying)
                {
                    if (i == (int)Cue.Game - 1 && cue == Cue.Butcher)
                    {
                        source.Pause();
                        paused[i] = true;
                    }
                    else source.Stop();
                }
                if (i == (int)Cue.Game - 1 && paused[i] && cue != Cue.Game && cue != Cue.Butcher)
                {
                    source.Stop();
                    paused[i] = false;
                }
            }
            CurrentCue = cue;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
