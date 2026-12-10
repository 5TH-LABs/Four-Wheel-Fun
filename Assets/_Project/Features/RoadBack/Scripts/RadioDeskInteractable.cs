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
        public const float GainStep = 0.05f;
        public const float GainTolerance = 0.23f;
        public const float LockSeconds = 3f;
        const float LockClarity = 0.7f;
        const float MimicLockSeconds = 0.5f;
        const float LineSeconds = 3.5f;
        internal const string LastSignalDirections = "Station Three, we hear you. Route the relays and light the beacon.";
        internal const string ShoreCall = "Station Three, we hear you. Come down to the shore.";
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
        private int playedLine = -1;
        private string playedStationId;
        private float activeLineSeconds = LineSeconds;
        private string shownStationId = "?";

        // In-world weathered 3D DispatchShortwaveRadio.fbx mounted on the radio desk
        private GameObject worldRadioModel;
        private Transform worldDialNeedle;
        private Transform worldVuNeedle;
        private Transform worldFreqKnob;
        private Transform worldGainKnob;
        private Quaternion worldVuBaseRot = Quaternion.identity;
        private Quaternion worldFreqBaseRot = Quaternion.identity;
        private Quaternion worldGainBaseRot = Quaternion.identity;
        private Renderer worldAmberLamp;
        private Renderer worldGreenLamp;
        private Vector3 worldNeedleBasePos;

        private float dialSlack, gainSlack; // drag movement not yet big enough for a whole step

        public float Frequency { get; private set; } = 150f;
        public float Gain { get; private set; } = 0.65f;
        public float TargetGain { get; private set; } = 0.65f;
        public float GainMatch01 { get; private set; } = 1f;
        public float Clarity { get; private set; }
        public float Lock01 { get; private set; }
        public bool Locked => Lock01 >= 1f;
        public RadioStation Station { get; private set; }
        public string Caption { get; private set; } = "";
        public float Dial01 => Mathf.InverseLerp(band.Min, band.Max, Frequency);
        public string StatusMessage { get; private set; } = "";

        public void SetGain(float value)
        {
            if (transmitting) return;
            gainSlack = 0f;
            Gain = SnapGain(value);
        }

        public void NudgeGain(float delta)
        {
            if (transmitting) return;
            float target = Gain + gainSlack + delta;
            float snapped = Mathf.Round(target / GainStep) * GainStep;
            gainSlack = target - snapped;
            Gain = Mathf.Clamp01(snapped);
        }

        private static float SnapGain(float value) => Mathf.Clamp01(Mathf.Round(value / GainStep) * GainStep);

        public void Configure(RadioRoomDoorLatch latch, AudioSource audioSrc, Light deskLamp)
        {
            doorLatch = latch;
            radioAudioSource = audioSrc;
            radioDeskLamp = deskLamp;
            SetPrompt("Operate Emergency Radio");
        }

        private void Start()
        {
            MountWorldDispatchRadio();
        }

        private void MountWorldDispatchRadio()
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("DispatchShortwaveRadio");
            if (prefab == null) return;

            worldRadioModel = Instantiate(prefab, transform);
            worldRadioModel.name = "DispatchShortwaveRadio3D";
            RoadBackPropVisuals.ApplyPbrMaterials(worldRadioModel);
            worldRadioModel.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            worldRadioModel.transform.localRotation = Quaternion.identity;
            worldRadioModel.transform.localScale = Vector3.one * 0.95f;

            worldDialNeedle = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "Dial_Needle");
            worldVuNeedle = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "VU_Needle");
            worldFreqKnob = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "Knob_Frequency");
            worldGainKnob = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "Knob_Gain");
            worldAmberLamp = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "Lamp_RescueAmber")?.GetComponent<Renderer>();
            worldGreenLamp = RoadBackPropVisuals.FindChildDeep(worldRadioModel.transform, "Lamp_MimicGreen")?.GetComponent<Renderer>();
            if (worldDialNeedle != null) worldNeedleBasePos = worldDialNeedle.localPosition;
            if (worldVuNeedle != null) worldVuBaseRot = worldVuNeedle.localRotation;
            if (worldFreqKnob != null) worldFreqBaseRot = worldFreqKnob.localRotation;
            if (worldGainKnob != null) worldGainBaseRot = worldGainKnob.localRotation;
        }

        private void SyncWorldDispatchRadio()
        {
            if (worldRadioModel == null) return;
            if (worldDialNeedle != null)
                worldDialNeedle.localPosition = worldNeedleBasePos + new Vector3(Mathf.Lerp(-0.155f, 0.155f, Dial01), 0f, 0f);
            if (worldFreqKnob != null)
                worldFreqKnob.localRotation = Quaternion.Euler(0f, 0f, -Dial01 * 540f) * worldFreqBaseRot;
            if (worldGainKnob != null)
                worldGainKnob.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(135f, -135f, Gain)) * worldGainBaseRot;
            if (worldVuNeedle != null)
                worldVuNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(42f, -36f, Mathf.Clamp01(Clarity * 0.65f + Lock01 * 0.35f))) * worldVuBaseRot;

            var state = RoadBackState.Instance;
            bool powered = state != null && state.GeneratorRunning;
            if (worldAmberLamp != null)
            {
                bool on = powered && (state.SosAcknowledged || (Station != null && Station.Kind == StationKind.Rescue && Clarity > 0.25f));
                RoadBackPropVisuals.SetRendererGlow(worldAmberLamp,
                    on ? new Color(1f, 0.62f, 0.16f) : new Color(0.14f, 0.11f, 0.08f),
                    on ? new Color(1f, 0.58f, 0.12f) * 2.2f : Color.black);
            }
            if (worldGreenLamp != null)
            {
                bool on = powered && (state.SosAcknowledged || (Station != null && Station.Clean && Clarity > 0.25f));
                RoadBackPropVisuals.SetRendererGlow(worldGreenLamp,
                    on ? new Color(0.24f, 0.92f, 0.42f) : new Color(0.08f, 0.12f, 0.09f),
                    on ? new Color(0.22f, 0.94f, 0.38f) * 2.2f : Color.black);
            }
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
                else
                {
                    state.AddCaption(state.JeepParts == JeepPartsStage.NoBattery && !RoadBackState.IsLastSignalLoop ? GuttedDesk : MissingJeepRadio);
                    if (!RoadBackState.IsLastSignalLoop && state.JeepParts == JeepPartsStage.NoBattery)
                        RoadBackVoicePlayer.Instance?.TriggerGuttedRadio();
                }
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
            if (player != null) SetGain(0.2f); // real players must dial in Gain as well as Frequency
            StatusMessage = "Match Frequency AND Gain (Z/X) to lock the drifting rescue carrier.";
            Tick(0f, Time.unscaledTime);
            if (hud != null) hud.OpenRadioPanel(this);
        }

        public void SetFrequency(float value)
        {
            if (transmitting) return;
            dialSlack = 0f;
            Frequency = band.Clamp(RadioBand.Snap(value));
        }

        public void Nudge(float delta)
        {
            if (transmitting) return;
            Frequency = band.Turn(Frequency, delta, ref dialSlack);
        }

        /// <summary>One step of listening: what is on the dial and how far the lock has filled.</summary>
        public void Tick(float deltaTime, float time)
        {
            Station = band.Tune(Frequency, time, RadioProgress.From(RoadBackState.Instance), out float freqClarity);
            TargetGain = 0.65f + 0.10f * Mathf.Sin(time * 0.45f);
            float gainOff = Mathf.Abs(Gain - TargetGain);
            GainMatch01 = 1f - Mathf.Clamp01(gainOff / (GainTolerance * 1.8f));

            bool needsGain = Station != null && Station.Kind == StationKind.Rescue;
            Clarity = needsGain ? freqClarity * Mathf.Lerp(0.35f, 1f, GainMatch01) : freqClarity;

            if (Station?.Id != lockStationId && Clarity >= LockClarity)
            {
                lockStationId = Station.Id;
                Lock01 = 0f;
            }
            bool gainOk = !needsGain || gainOff <= GainTolerance;
            bool holding = Station != null && Station.Id == lockStationId && Clarity >= LockClarity && gainOk;
            float seconds = Station != null && Station.Clean ? MimicLockSeconds : LockSeconds;
            // Drifting off drains the lock slowly, so a small correction does not start it all again.
            Lock01 = Mathf.MoveTowards(Lock01, holding ? 1f : 0f, deltaTime / (holding ? seconds : LockSeconds * 2f));

            UpdateCaption(deltaTime);
        }

        private void UpdateCaption(float deltaTime)
        {
            if (!RoadBackVoicePlayer.IsAnyVoicePlaying) lineClock += deltaTime;
            if (Station?.Id != shownStationId)
            {
                shownStationId = Station?.Id;
                lineIndex = 0;
                lineClock = 0f;
                shownLine = -1;
                activeLineSeconds = LineSeconds;
            }
            if (Station != null && lineClock >= activeLineSeconds)
            {
                lineClock = 0f;
                lineIndex = (lineIndex + 1) % Station.Lines.Length;
            }
            int bucket = Mathf.CeilToInt(Clarity * 10f);
            bool mimicBleed = Station != null && Station.Kind == StationKind.Rescue && Lock01 >= 0.35f && Lock01 <= 0.72f;
            if (mimicBleed)
            {
                Caption = "[no static at all · BLEED-IN]  \"Station Three! Send NOW before you lose us!\"";
                return;
            }
            if (bucket == shownBucket && lineIndex == shownLine) return;
            shownBucket = bucket;
            shownLine = lineIndex;
            Caption = Station == null
                ? "[Heavy static.]"
                : $"[{WalkieTuner.HissWord(Station, Clarity)}]  " +
                  RadioBand.Garble(Station.Lines[lineIndex], Station.Clean && Clarity >= LockClarity ? 1f : Clarity, lineIndex + 29);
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
                RoadBackVoicePlayer.Instance?.TriggerDeskMimicTrap();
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
            if (state == null || state.SosAcknowledged || state.NeedsJeepRadio || !(RoadBackState.IsLastSignalLoop || state.RadioRoomLatched))
            {
                transmitting = false;
                StopSound();
                yield break;
            }

            // Enqueue the Rescue Operator reply BEFORE AcknowledgeSos raises StateChanged so Loop 2 tower
            // handset lines always queue cleanly AFTER the rescue reply finishes (strictly non-overlapping).
            string reply = RoadBackState.IsLastSignalLoop ? LastSignalDirections : ShoreCall;
            string replyCaption = $"Rescue operator  ·  \"{reply}\"";
            var voicePlayer = RoadBackVoicePlayer.Instance;
            if (voicePlayer != null) voicePlayer.TriggerSosReply(RoadBackState.IsLastSignalLoop, replyCaption);
            else state.AddCaption(replyCaption, 6.5f);

            if (!state.AcknowledgeSos())
            {
                transmitting = false;
                StopSound();
                yield break;
            }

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
                    ? "The tower gate has power. Climb the tower and route all five relays."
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
            SyncWorldDispatchRadio();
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

            // Yield cleanly whenever a queued spoken voice line is playing so voices never overlap.
            if (RoadBackVoicePlayer.IsAnyVoicePlaying || Station == null || Clarity < 0.12f)
            {
                if (voice.isPlaying) voice.Stop();
                playedLine = -1;
                if (Station == null) playedStationId = null;
                return;
            }

            bool isWreckSong = Station.Id == "wreck-song";
            bool isRecorded = false;
            var clip = isWreckSong ? RoadBackAudio.Instance.CabTuneClip : RadioSignals.ForLine(Station, lineIndex, out isRecorded);
            activeLineSeconds = isRecorded && clip != null ? Mathf.Max(LineSeconds, clip.length + 0.65f) : LineSeconds;

            bool changed = Station.Id != playedStationId || lineIndex != playedLine || voice.clip != clip;
            if (changed)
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
            voice.volume = Clarity * (isRecorded ? 0.85f : 0.6f) * RoadBackGraphicsSettings.CurrentSfxVolume;
        }

        private void StopSound()
        {
            if (radioAudioSource != null) radioAudioSource.Stop();
            if (voice != null) voice.Stop();
            playedStationId = null;
            playedLine = -1;
        }
    }
}
