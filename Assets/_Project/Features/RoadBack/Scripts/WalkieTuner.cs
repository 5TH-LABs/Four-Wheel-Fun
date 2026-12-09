using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>
    /// The raised walkie-talkie: tune it with the mouse wheel (or Z/X). It always hisses. Real voices break up
    /// through the static; a clean one is a mimic, and staying on it brings the Butcher.
    /// </summary>
    public sealed class WalkieTuner : MonoBehaviour
    {
        public const float Step = 0.025f;
        public const float CoarseStep = 0.25f;
        const float LineSeconds = 3.5f;
        const float HeardClarity = 0.6f;    // how well a trap must come in before it starts screaming
        const float MimicFuse = 3f;
        const float LureFuse = 2f;
        const float RepeatSeconds = 4f;

        private readonly RadioBand band = RadioStations.Walkie();
        private RoadBackFieldKit kit;
        private AudioSource hiss, voice;
        private float onTrap, lineClock;
        private int lineIndex, shownLine = -1, shownBucket = -1;
        private float shownFrequency = -1f;
        private string shownStationId;

        public float Frequency { get; private set; } = 146f;
        public float Clarity { get; private set; }
        public RadioStation Station { get; private set; }
        /// <summary>True while the walkie is up and listening.</summary>
        public bool Listening { get; private set; }
        public string Readout { get; private set; } = "";
        public string Heard { get; private set; } = "";

        public void SetFrequency(float value) => Frequency = band.Clamp(Mathf.Round(value * 1000f) / 1000f);

        private void Awake()
        {
            kit = GetComponent<RoadBackFieldKit>();
            hiss = Source();
            voice = Source();
        }

        private AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.loop = true;
            source.playOnAwake = false;
            return source;
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            bool held = state && kit && kit.ActiveTool == HeldTool.Handset && !kit.IsSpeaking && !kit.Climbing &&
                        !state.IsPaused && !state.IsInModalPanel && !state.IsTransitioning && !state.EndingPlayed;
            if (held) ReadInput();
            Tick(held, Time.deltaTime, Time.time);
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            bool coarse = keyboard != null && keyboard.shiftKey.isPressed;
            float turn = 0f;
            if (Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel != 0f) turn = Mathf.Sign(wheel);
            }
            if (keyboard != null)
            {
                if (keyboard.zKey.wasPressedThisFrame) turn = -1f;
                if (keyboard.xKey.wasPressedThisFrame) turn = 1f;
            }
            if (turn != 0f) SetFrequency(Frequency + turn * (coarse ? CoarseStep : Step));
        }

        /// <summary>One step of listening. Public so tests can drive it without waiting.</summary>
        public void Tick(bool held, float deltaTime, float time)
        {
            Listening = held;
            if (!held)
            {
                onTrap = 0f;
                if (hiss.isPlaying) hiss.Stop();
                if (voice.isPlaying) voice.Stop();
                return;
            }

            var state = RoadBackState.Instance;
            Station = band.Tune(Frequency, time, RadioProgress.From(state), out float clarity);
            Clarity = clarity;
            PlaySound();
            UpdateText(deltaTime);
            UpdateTrap(state, deltaTime);
        }

        private void PlaySound()
        {
            bool clean = Station != null && Station.Clean;
            if (!hiss.isPlaying && RoadBackAudio.Instance)
            {
                hiss.clip = RoadBackAudio.Instance.RadioStaticLoop;
                hiss.Play();
            }
            hiss.volume = Mathf.Lerp(0.45f, clean ? 0.03f : 0.18f, Clarity) * RoadBackGraphicsSettings.CurrentSfxVolume;

            var clip = RadioSignals.For(Station);
            if (voice.clip != clip)
            {
                voice.Stop();
                voice.clip = clip;
            }
            if (clip && !voice.isPlaying) voice.Play();
            voice.volume = Clarity * 0.55f * RoadBackGraphicsSettings.CurrentSfxVolume;
        }

        private void UpdateText(float deltaTime)
        {
            if (Station?.Id != shownStationId)
            {
                shownStationId = Station?.Id;
                lineIndex = 0;
                lineClock = 0f;
                shownLine = -1;
            }
            lineClock += deltaTime;
            if (Station != null && lineClock >= LineSeconds)
            {
                lineClock = 0f;
                lineIndex = (lineIndex + 1) % Station.Lines.Length;
            }

            // Rebuild the strings only when something visible changed.
            int bucket = Mathf.CeilToInt(Clarity * 10f);
            if (bucket == shownBucket && lineIndex == shownLine && Mathf.Approximately(Frequency, shownFrequency)) return;
            shownBucket = bucket;
            shownLine = lineIndex;
            shownFrequency = Frequency;

            Readout = $"WALKIE  {Frequency:0.000} MHz    signal {Meter(Clarity)}    {HissWord(Station, Clarity)}";
            Heard = Station == null
                ? ""
                : RadioBand.Garble(Station.Lines[lineIndex], Station.Clean && Clarity >= 0.5f ? 1f : Clarity, lineIndex + 17);
        }

        public static string Meter(float clarity)
        {
            int bars = Mathf.CeilToInt(clarity * 5f);
            return new string('|', bars) + new string('.', 5 - bars);
        }

        /// <summary>The caption version of the sound, so the rule also works with the volume off.</summary>
        public static string HissWord(RadioStation station, float clarity)
        {
            if (station == null || clarity < 0.35f) return "heavy static";
            return station.Clean && clarity >= HeardClarity ? "no static at all" : "static";
        }

        private void UpdateTrap(RoadBackState state, float deltaTime)
        {
            bool trap = Station != null && Station.Clean && Clarity >= HeardClarity;
            if (!trap)
            {
                onTrap = 0f;
                return;
            }
            float fuse = Station.Kind == StationKind.Lure ? LureFuse : MimicFuse;
            onTrap += deltaTime;
            if (onTrap < fuse) return;
            onTrap = fuse - RepeatSeconds;
            state.EmitNoise(transform.position, Station.Kind == StationKind.Lure ? 26f : 18f, "Walkie-talkie");
            state.AddCaption("[The walkie shrieks. Something turns toward the sound.]", 3.5f);

            // The shriek itself. The caption has promised it since D-030 and nothing ever
            // played it, so the one scare the player brings on themselves was silent.
            var audio = RoadBackAudio.Instance;
            if (audio != null)
            {
                // 2D, not positional: the handset is at the player's ear, and the point is that
                // it is loud enough to make them flinch and let go of the tuner.
                audio.PlayUi(audio.WalkieShriekClip, Station.Kind == StationKind.Lure ? 0.85f : 0.7f);
            }

            // A flinch, not a flash — D-015 bars the white-out a scare like this usually gets.
            FlinchScreen();
        }

        // Cached because the trap re-fires every RepeatSeconds while the player stays on it.
        private RoadBackScreenEffects screenFx;

        /// <summary>
        /// The screen's own reaction to the shriek: the blink the player would make anyway.
        /// Gated here rather than downstream — TriggerBlinkOrWipe only resets the wipe timer
        /// and does not check the preference itself.
        /// </summary>
        private void FlinchScreen()
        {
            var state = RoadBackState.Instance;
            if (state != null && state.ReduceCameraMotion) return;

            if (screenFx == null) screenFx = FindAnyObjectByType<RoadBackScreenEffects>();
            var eyes = screenFx != null ? screenFx.Eyes : null;
            if (eyes != null) eyes.TriggerBlinkOrWipe();
        }
    }
}
