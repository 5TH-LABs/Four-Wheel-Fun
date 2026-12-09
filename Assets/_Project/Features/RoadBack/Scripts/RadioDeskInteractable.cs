using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The emergency radio on the dispatch desk, once the generator runs and the west door is latched.
    /// Find the rescue carrier on the dial and hold the needle on it while the storm drags it about.
    /// A second voice sits on the same figures swapped round: it comes in clean and instantly, and it is not rescue.
    /// </summary>
    public class RadioDeskInteractable : RoadBackInteractable
    {
        public const float FineStep = 0.005f;
        public const float CoarseStep = 0.1f;
        public const float SweepPerSecond = 0.05f; // while a tune key is held
        public const float LockSeconds = 3f;
        const float LockClarity = 0.7f;
        const float MimicLockSeconds = 0.5f;
        const float LineSeconds = 3.5f;
        internal const string LastSignalDirections = "Station Three, we hear you. Light the beacon so we can get your coordinates. Route the relays first.";
        internal const string ShoreCall = "Station Three, we hear you. Come to the shore. Come down to the shore.";
        private const string GuttedDesk = "[The radio module is gone from the desk. The Jeep on the shore road has one, but it needs a battery.]";
        private const string MissingJeepRadio = "[Bring the radio from the Jeep.]";

        [SerializeField] private RadioRoomDoorLatch doorLatch;
        [SerializeField] private AudioSource radioAudioSource;
        [SerializeField] private Light radioDeskLamp;

        private readonly RadioBand band = RadioStations.Desk();
        private AudioSource voice;
        private bool transmitting;
        private bool panelOpen;
        private string lockStationId;
        private float lineClock;
        private int lineIndex, shownLine = -1, shownBucket = -1;
        private string shownStationId = "?";

        public float Frequency { get; private set; } = 150f;
        public float Clarity { get; private set; }
        public float Lock01 { get; private set; }
        public bool Locked => Lock01 >= 1f;
        public RadioStation Station { get; private set; }
        public string Caption { get; private set; } = "";
        public float Dial01 => Mathf.InverseLerp(band.Min, band.Max, Frequency);
        public string StatusMessage { get; private set; } = "";

        public void Configure(RadioRoomDoorLatch latch, AudioSource audioSrc, Light deskLamp)
        {
            doorLatch = latch;
            radioAudioSource = audioSrc;
            radioDeskLamp = deskLamp;
            SetPrompt("Operate Emergency Radio");
        }

        public override string Prompt
        {
            get
            {
                var state = RoadBackState.Instance;
                if (state == null) return "Operate Emergency Radio";
                if (state.CanInstallJeepRadio) return "Fit the Jeep radio into the desk";
                if (state.NeedsJeepRadio) return "Emergency Radio (the radio module is missing)";
                if (!RoadBackState.IsLastSignalLoop)
                {
                    if (!state.GeneratorRunning) return "Emergency Radio (no power: start the generator)";
                    if (!state.RadioRoomLatched) return "Emergency Radio (latch the west door first)";
                }
                if (state.SosAcknowledged) return "Emergency Radio (answered)";
                return "Tune Emergency Radio";
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null) return;

            if (state.NeedsJeepRadio)
            {
                if (state.TryInstallJeepRadio())
                {
                    state.AddCaption("[The Jeep radio clicks into the desk. The dial lights.]");
                    if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.8f, 0.8f);
                }
                else state.AddCaption(state.JeepParts == JeepPartsStage.NoBattery && !RoadBackState.IsLastSignalLoop ? GuttedDesk : MissingJeepRadio);
                return;
            }

            if (!RoadBackState.IsLastSignalLoop)
            {
                if (!state.GeneratorRunning)
                {
                    if (hud != null) hud.ShowToast("No power. Install the parts and start the yard generator first.");
                    return;
                }

                if (!state.RadioRoomLatched)
                {
                    if (hud != null) hud.ShowToast("Latch the west radio-room door before tuning the radio.");
                    return;
                }
            }

            if (state.SosAcknowledged)
            {
                if (hud != null) hud.ShowToast(RoadBackState.IsLastSignalLoop
                    ? "Rescue is listening. Climb the tower and light the beacon."
                    : "They are waiting at the shore.");
                return;
            }

            if (transmitting || panelOpen) return;

            panelOpen = true;
            StatusMessage = "Find the rescue carrier. The log on the desk has the first figures.";
            Tick(0f, Time.unscaledTime);
            if (hud != null) hud.OpenRadioPanel(this);
        }

        public void SetFrequency(float value)
        {
            if (transmitting) return;
            Frequency = band.Clamp(value);
        }

        public void Nudge(float delta) => SetFrequency(Frequency + delta);

        /// <summary>One step of listening: what is on the dial and how far the lock has filled.</summary>
        public void Tick(float deltaTime, float time)
        {
            Station = band.Tune(Frequency, time, RadioProgress.From(RoadBackState.Instance), out float clarity);
            Clarity = clarity;

            if (Station?.Id != lockStationId && clarity >= LockClarity)
            {
                lockStationId = Station.Id;
                Lock01 = 0f;
            }
            bool holding = Station != null && Station.Id == lockStationId && clarity >= LockClarity;
            float seconds = Station != null && Station.Clean ? MimicLockSeconds : LockSeconds;
            // Drifting off drains the lock slowly, so a small correction does not start it all again.
            Lock01 = Mathf.MoveTowards(Lock01, holding ? 1f : 0f, deltaTime / (holding ? seconds : LockSeconds * 2f));

            UpdateCaption(deltaTime);
        }

        private void UpdateCaption(float deltaTime)
        {
            lineClock += deltaTime;
            if (Station?.Id != shownStationId)
            {
                shownStationId = Station?.Id;
                lineIndex = 0;
                lineClock = 0f;
                shownLine = -1;
            }
            if (Station != null && lineClock >= LineSeconds)
            {
                lineClock = 0f;
                lineIndex = (lineIndex + 1) % Station.Lines.Length;
            }
            int bucket = Mathf.CeilToInt(Clarity * 10f);
            if (bucket == shownBucket && lineIndex == shownLine) return;
            shownBucket = bucket;
            shownLine = lineIndex;
            Caption = Station == null
                ? "[Heavy static.]"
                : $"[{WalkieTuner.HissWord(Station, Clarity)}]  " +
                  RadioBand.Garble(Station.Lines[lineIndex], Station.Clean && Clarity >= 0.5f ? 1f : Clarity, lineIndex + 29);
        }

        public void Transmit()
        {
            var state = RoadBackState.Instance;
            if (transmitting || state == null || state.SosAcknowledged) return;
            if (state.NeedsJeepRadio)
            {
                StatusMessage = "The radio module is missing.";
                return;
            }
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.7f, 0.75f);

            if (Station == null || Clarity < 0.2f)
            {
                StatusMessage = "No carrier. Nobody can hear that.";
            }
            else if (!Locked)
            {
                StatusMessage = "Carrier unstable. Hold the needle on it until the lock fills.";
            }
            else if (Station.Kind == StationKind.Rescue || (Station.Kind == StationKind.Mimic && !RoadBackState.IsLastSignalLoop))
            {
                // Loop one: both voices answer the same way. Loop two only the real band does.
                StartCoroutine(TransmitSosSuccessRoutine());
            }
            else if (Station.Kind == StationKind.Mimic)
            {
                state.TakeDamage();
                state.EmitNoise(transform.position, 30f, "Dispatch radio");
                StatusMessage = "\"Thank you. Now we know exactly where you are.\" The set arcs and burns your hand.";
            }
            else
            {
                StatusMessage = "That is the song from the wreck. Nobody is listening.";
            }
        }

        private IEnumerator TransmitSosSuccessRoutine()
        {
            transmitting = true;
            StatusMessage = $"Transmitting SOS on {RadioStations.RescueFrequency:0.000} MHz...";

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.75f);
            }

            yield return new WaitForSeconds(3.0f);

            var state = RoadBackState.Instance;
            if (state == null || !state.AcknowledgeSos())
            {
                transmitting = false;
                StopSound();
                yield break;
            }
            string reply = RoadBackState.IsLastSignalLoop ? LastSignalDirections : ShoreCall;
            state.AddCaption($"Rescue operator  ·  \"{reply}\"", 6.5f);

            // Loop two: the real rescue opens the way to the tower. Loop one's mimic only calls you to the shore.
            if (RoadBackState.IsLastSignalLoop && doorLatch != null) doorLatch.UnlockEastExitAndCheckpoint();

            var stalker = StalkerController.FindMain();
            if (stalker != null) stalker.SuppressForRescue();

            StatusMessage = $"REPLY: \"{reply}\"";
            transmitting = false;
            StopSound();
            if (radioDeskLamp != null) radioDeskLamp.color = new Color(0.24f, 0.92f, 0.46f);

            yield return new WaitForSeconds(1.4f);

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
            {
                hud.CloseRadioPanel();
                hud.ShowToast(RoadBackState.IsLastSignalLoop
                    ? "The tower gate has power. Climb the tower and route all three relays."
                    : "Go back to the Jeep. Drive down to the shore.", 5.0f);
            }
        }

        public void OnPanelClosed()
        {
            panelOpen = false;
            if (!transmitting) StopSound();
        }

        private void Update()
        {
            if (!panelOpen || transmitting) return;
            Tick(Time.unscaledDeltaTime, Time.unscaledTime);
            PlaySound();
        }

        private void PlaySound()
        {
            if (radioAudioSource == null || RoadBackAudio.Instance == null) return;
            if (voice == null)
            {
                voice = gameObject.AddComponent<AudioSource>();
                voice.loop = true;
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
            }
            if (!radioAudioSource.isPlaying || radioAudioSource.clip != RoadBackAudio.Instance.RadioStaticLoop)
            {
                radioAudioSource.clip = RoadBackAudio.Instance.RadioStaticLoop;
                radioAudioSource.loop = true;
                radioAudioSource.Play();
            }
            radioAudioSource.volume = Mathf.Lerp(0.45f, Station != null && Station.Clean ? 0.03f : 0.18f, Clarity) * RoadBackGraphicsSettings.CurrentSfxVolume;

            var clip = Station != null && Station.Id == "wreck-song" ? RoadBackAudio.Instance.CabTuneClip : RadioSignals.For(Station);
            if (voice.clip != clip)
            {
                voice.Stop();
                voice.clip = clip;
            }
            if (clip && !voice.isPlaying) voice.Play();
            voice.volume = Clarity * 0.6f * RoadBackGraphicsSettings.CurrentSfxVolume;
        }

        private void StopSound()
        {
            if (radioAudioSource != null) radioAudioSource.Stop();
            if (voice != null) voice.Stop();
        }
    }
}
