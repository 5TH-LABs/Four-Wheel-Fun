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
        const float MimicFuse = 3.8f;
        const float LureFuse = 3.2f;
        const float RepeatSeconds = 4f;
        const float HijackRange = 0.45f;
        const float HijackPullSpeed = 0.036f;

        private readonly RadioBand band = RadioStations.Walkie();
        private RoadBackFieldKit kit;
        private AudioSource hiss, voice;
        private float onTrap, lineClock;
        private int lineIndex, shownLine = -1, shownBucket = -1;
        private int playedLine = -1;
        private string playedStationId;
        private float activeLineSeconds = LineSeconds;
        private float shownFrequency = -1f;
        private string shownStationId;
        private bool hijackWarned;
        private bool hijackActive;
        private float dialSlack;
        private float heardClueTimer;
        private string heardClueStationId;

        // Diegetic 3D WalkieDialAssembly mounted onto the held handset
        private GameObject dialAssembly;
        private Transform dialNeedle;
        private Transform dialKnob;
        private readonly Renderer[] dialLeds = new Renderer[3];
        private Vector3 dialNeedleBasePos;

        public float Frequency { get; private set; } = 146f;
        public float Clarity { get; private set; }
        public RadioStation Station { get; private set; }
        /// <summary>True while the walkie is up and listening.</summary>
        public bool Listening { get; private set; }
        public string Readout { get; private set; } = "";
        public string Heard { get; private set; } = "";

        public void SetFrequency(float value)
        {
            dialSlack = 0f;
            Frequency = band.Clamp(RadioBand.Snap(value));
        }

        private void Awake()
        {
            kit = GetComponent<RoadBackFieldKit>();
            hiss = Source();
            voice = Source();
        }

        private void Start()
        {
            EnsureWalkieDial3D();
        }

        private void EnsureWalkieDial3D()
        {
            if (dialAssembly != null || kit == null || kit.HandsetObject == null) return;
            var prefab = RoadBackPropVisuals.LoadPropPrefab("WalkieDialAssembly");
            if (prefab == null) return;

            dialAssembly = Instantiate(prefab, kit.HandsetObject.transform);
            dialAssembly.name = "WalkieDialAssembly3D";
            RoadBackPropVisuals.ApplyPbrMaterials(dialAssembly);

            // Position neatly across the upper front face of the held left-hand handset facing the camera
            dialAssembly.transform.localPosition = new Vector3(0f, 0.055f, -0.028f);
            dialAssembly.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            dialAssembly.transform.localScale = Vector3.one * 0.92f;

            dialNeedle = RoadBackPropVisuals.FindChildDeep(dialAssembly.transform, "Walkie_Needle");
            dialKnob = RoadBackPropVisuals.FindChildDeep(dialAssembly.transform, "Walkie_Knob");
            if (dialNeedle != null) dialNeedleBasePos = dialNeedle.localPosition;
            for (int i = 0; i < 3; i++)
            {
                dialLeds[i] = RoadBackPropVisuals.FindChildDeep(dialAssembly.transform, $"Walkie_Led_{i + 1}")?.GetComponent<Renderer>();
            }
        }

        private void UpdateWalkieDial3D(float time)
        {
            if (dialAssembly == null) EnsureWalkieDial3D();
            if (dialAssembly == null) return;

            float norm = Mathf.InverseLerp(band.Min, band.Max, Frequency);
            if (dialNeedle != null)
            {
                float xOff = Mathf.Lerp(-0.021f, 0.021f, norm);
                dialNeedle.localPosition = dialNeedleBasePos + new Vector3(xOff, 0f, 0f);
            }
            if (dialKnob != null)
            {
                float twitch = hijackActive ? Mathf.Sin(time * 42f) * 14f : 0f;
                dialKnob.localRotation = Quaternion.Euler(0f, norm * 720f + twitch, 0f);
            }

            bool cleanTrap = Station != null && Station.Clean && Clarity >= 0.35f;
            bool realVoice = Station != null && !Station.Clean && Clarity >= 0.25f;
            for (int i = 0; i < dialLeds.Length; i++)
            {
                var r = dialLeds[i];
                if (r == null) continue;
                float threshold = (i + 1) * 0.28f;
                bool lit = Clarity >= threshold || (hijackActive && i == 2);
                if (!lit)
                {
                    RoadBackPropVisuals.SetRendererGlow(r, new Color(0.10f, 0.09f, 0.08f), Color.black);
                }
                else if (cleanTrap || hijackActive)
                {
                    // Eerie steady cold green/cyan LEDs = mimic!
                    Color c = new Color(0.18f, 0.96f, 0.56f);
                    RoadBackPropVisuals.SetRendererGlow(r, c, c * 2.6f);
                }
                else if (realVoice)
                {
                    // Warm flickering amber LEDs = real static signal!
                    float flicker = 0.6f + 0.4f * Mathf.PerlinNoise(time * 16f + i * 2.3f, 0.5f);
                    Color c = new Color(1.0f, 0.62f, 0.16f);
                    RoadBackPropVisuals.SetRendererGlow(r, c, c * (2.4f * flicker));
                }
                else
                {
                    Color c = new Color(0.75f, 0.48f, 0.16f);
                    RoadBackPropVisuals.SetRendererGlow(r, c, c * 0.8f);
                }
            }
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
                playedLine = -1;
                playedStationId = null;
                if (hiss.isPlaying) hiss.Stop();
                if (voice.isPlaying) voice.Stop();
                return;
            }

            var state = RoadBackState.Instance;
            var progress = RadioProgress.From(state);
            ApplyMimicHijack(state, progress, deltaTime);
            Station = band.Tune(Frequency, time, progress, out float clarity);
            Clarity = clarity;
            UpdateText(deltaTime);
            PlaySound();
            UpdateWalkieDial3D(time);
            UpdateTrap(state, deltaTime);
        }

        private void ApplyMimicHijack(RoadBackState state, RadioProgress progress, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            RadioStation nearbyTrap = null;
            float bestDist = HijackRange;
            for (int i = 0; i < band.Stations.Count; i++)
            {
                var s = band.Stations[i];
                if (!s.Clean || !s.IsOnAir(progress)) continue;
                float d = Mathf.Abs(Frequency - s.Frequency);
                if (d > 0.01f && d < bestDist)
                {
                    bestDist = d;
                    nearbyTrap = s;
                }
            }

            if (nearbyTrap == null)
            {
                hijackWarned = false;
                hijackActive = false;
                return;
            }

            hijackActive = true;
            float from = Frequency + dialSlack;
            float pull = Mathf.MoveTowards(from, nearbyTrap.Frequency, HijackPullSpeed * deltaTime) - from;
            Frequency = band.Turn(Frequency, pull, ref dialSlack);
            if (!hijackWarned && state != null)
            {
                hijackWarned = true;
                state.AddCaption("[The dial tugs toward a clean frequency. Pull it back!]", 2.6f);
            }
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

            // Never overlap a queued story/handset/player voice line with tunable walkie audio.
            if (RoadBackVoicePlayer.IsAnyVoicePlaying || Station == null || Clarity < 0.12f)
            {
                if (voice.isPlaying) voice.Stop();
                playedLine = -1;
                if (Station == null) playedStationId = null;
                return;
            }

            var clip = RadioSignals.ForLine(Station, lineIndex, out bool isRecorded);
            activeLineSeconds = isRecorded && clip != null ? Mathf.Max(LineSeconds, clip.length + 0.65f) : LineSeconds;
            bool lineChanged = Station.Id != playedStationId || lineIndex != playedLine || voice.clip != clip;
            if (lineChanged)
            {
                voice.Stop();
                voice.clip = clip;
                voice.loop = !isRecorded;
                playedStationId = Station.Id;
                playedLine = lineIndex;
                if (clip != null) voice.Play();
            }
            else if (!isRecorded && clip != null && !voice.isPlaying)
            {
                voice.Play();
            }
            voice.volume = Clarity * 0.85f * RoadBackGraphicsSettings.CurrentSfxVolume;
        }

        private void UpdateText(float deltaTime)
        {
            if (Station?.Id != shownStationId)
            {
                shownStationId = Station?.Id;
                lineIndex = 0;
                lineClock = 0f;
                shownLine = -1;
                activeLineSeconds = LineSeconds;
            }
            // Hold line progression while another voice line is speaking so lines never race ahead silently.
            if (!RoadBackVoicePlayer.IsAnyVoicePlaying) lineClock += deltaTime;
            if (Station != null && lineClock >= activeLineSeconds)
            {
                lineClock = 0f;
                lineIndex = (lineIndex + 1) % Station.Lines.Length;
            }

            if (Station != null && Clarity >= 0.62f && !string.IsNullOrEmpty(Station.Id))
            {
                if (heardClueStationId != Station.Id)
                {
                    heardClueStationId = Station.Id;
                    heardClueTimer = 0f;
                }
                heardClueTimer += deltaTime;
                if (heardClueTimer >= 0.8f && RoadBackState.Instance != null)
                {
                    // RB-06: Record heard walkie transmissions neutrally in Field Kit -> Notes so players can revisit them.
                    string signalTag = HissWord(Station, Clarity);
                    RoadBackState.Instance.RecordClue(
                        "walkie_" + Station.Id,
                        $"Walkie {Station.Frequency:0.000} MHz ({signalTag})",
                        $"Signal: {signalTag}\n\n" + string.Join("\n", Station.Lines));
                }
            }
            else
            {
                heardClueTimer = 0f;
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
