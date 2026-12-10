using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    public enum RoadBackCheckpoint
    {
        Wreck,
        Camp,
        CableShed,
        Generator
    }

    /// <summary>How the run ended. LoopReset wakes you again; SignalReceived is the escape.</summary>
    public enum RoadBackEnding
    {
        None,
        LoopReset,
        SignalReceived
    }

    /// <summary>Where the Jeep errand has got to. Both loops walk it in this order.</summary>
    public enum JeepPartsStage { NoBattery, BatteryCarried, BatteryFitted, Parked, RadioCarried, RadioInstalled }

    /// <summary>The Jeep drives up to the station, and (loop one only) back down into the crash.</summary>
    public enum JeepLeg { Up, Down }

    public struct NoisePulse
    {
        public Vector3 Position;
        public float BaseRadius;
        public float EffectiveRadius;
        public string SourceLabel;
        public bool IsGeneratorEvent;
    }

    public struct CaptionEntry
    {
        public string Text;
        public float ExpireTime;
    }

    public struct ClueRecord
    {
        public string Id;
        public string Title;
        public string Body;
        public string RightBody;
    }

    /// <summary>
    /// Single source of truth for Road Back progression flags (one-state-per-gate),
    /// checkpoints, objectives, captions, sound events, and debug toggles.
    /// </summary>
    public class RoadBackState : MonoBehaviour
    {
        public static RoadBackState Instance { get; private set; }

        [Header("Checkpoint Anchors")]
        [SerializeField] private Vector3 wreckSpawn = new Vector3(18f, 2f, 25f);
        [SerializeField] private float wreckYaw = 90f;
        [SerializeField] private Vector3 campSpawn = new Vector3(49f, 3f, 59f);
        [SerializeField] private float campYaw = 45f;
        [SerializeField] private Vector3 shedSpawn = new Vector3(102f, 4f, 68f);
        [SerializeField] private float shedYaw = 135f;
        [SerializeField] private Vector3 generatorSpawn = new Vector3(131.5f, 8f, 60.5f);
        [SerializeField] private float generatorYaw = 45f;

        public const string SafetyNoticeAcceptedKey = "FWF.RoadBack.SafetyAccepted";
        public const string ReduceMotionPreferenceKey = "FWF.RoadBack.ReduceMotion";
        public const string FieldOfViewPreferenceKey = "FWF.RoadBack.FieldOfView";

        /// <summary>
        /// Set before scene load by RestartRun() or automated gameplay tests to jump straight into gameplay.
        /// Reset automatically on Awake.
        /// </summary>
        internal static bool SkipStartFlowOnNextLoad;

        [Header("Settings")]
        [SerializeField] private bool subtitlesEnabled = true;
        [SerializeField] private bool reduceCameraMotion = false;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float fieldOfView = 70f;

        // Progression gates (each finishes once)
        public bool WashoutReached { get; private set; }
        public bool RoadReturned { get; private set; }
        public bool FuseCollected { get; private set; }
        public bool CampWarningRead { get; private set; }
        public bool CableCollected { get; private set; }
        public bool TinTagTied { get; private set; }
        public bool GateWedged { get; private set; }
        public bool FuseInstalled { get; private set; }
        public bool CableInstalled { get; private set; }
        public bool GeneratorRunning { get; private set; }
        public bool ChaseActive { get; private set; }
        public bool RadioRoomLatched { get; private set; }
        public bool SosAcknowledged { get; private set; }
        public bool WarningCopied { get; private set; }
        public bool EndingPlayed { get; private set; }
        public RoadBackEnding Ending { get; private set; }

        // Story layer
        public const int MaxHealth = 3;

        /// <summary>
        /// How many times the run may end inside one loop before the loop itself restarts.
        /// Three hits end a run and send the player back to the last checkpoint; three of those
        /// and everything goes dark and the next loop begins (D-049).
        /// </summary>
        public const int MaxRunsPerLoop = 3;

        /// <summary>
        /// How long after a stalker's hit another stalker hit is shrugged off. Without it one
        /// pounce would spend the whole bar. Only contact with a stalker is graced: a ravine
        /// fall, a gate strike, the wrong crate and the mimic carrier always cost health.
        /// </summary>
        public const float CaptureGraceSeconds = 2.5f;

        public bool BeaconActivated { get; private set; }
        public int Health { get; private set; } = MaxHealth;

        /// <summary>Runs ended so far in this loop. Reset with the scene, so a new loop starts at 0.</summary>
        public int RunsEndedThisLoop { get; private set; }

        /// <summary>True while another stalker hit would be shrugged off.</summary>
        public bool InCaptureGrace => Time.unscaledTime < captureGraceUntil;

        private float captureGraceUntil = float.NegativeInfinity;
        /// <summary>How many times the player has woken again (deaths included). Survives scene reloads.</summary>
        public static int LoopCount { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            LoopCount = 0;
            RescueLoopCompleted = false;
            WakeOnNextLoad = false;
        }

        /// <summary>
        /// Set by RestartRun (death, loop end, restart): the next load opens with the wake-up blink and stand.
        /// Tests that load the scene directly leave it false, so they start already standing.
        /// </summary>
        public static bool WakeOnNextLoad;

        /// <summary>Raised when Play leaves the title and the intro cards (the first wake of a session).</summary>
        public event Action PlayStarted;

        /// <summary>
        /// True once the player has finished the full first loop (beacon, truck, crash) and woken again.
        /// Dying never sets it. This is "loop 2, the last signal". Survives scene reloads, cleared on Title.
        /// </summary>
        public static bool RescueLoopCompleted { get; set; }
        public static bool IsLastSignalLoop => LoopCount > 0 && RescueLoopCompleted;
        public JeepPartsStage JeepParts { get; private set; }
        public bool HasJeepRadio => JeepParts >= JeepPartsStage.RadioCarried;
        /// <summary>The desk radio is gutted until the Jeep radio is fitted into it. Both loops.</summary>
        public bool NeedsJeepRadio => JeepParts != JeepPartsStage.RadioInstalled;
        public event Action Died;
        public event System.Action Damaged; // a hit the player survives

        // Checkpoint & UI state
        public RoadBackCheckpoint ActiveCheckpoint { get; private set; } = RoadBackCheckpoint.Wreck;
        public string CurrentObjective { get; private set; } = "Climb to the road and follow the hazard light.";
        public bool IsPaused { get; private set; }
        public bool IsInModalPanel { get; private set; }
        /// <summary>True while a scripted moment owns the player, including the Jeep drive.</summary>
        public bool IsTransitioning => transitioning || JeepDriving;
        private bool transitioning;
        public bool IsShowingSafetyNotice { get; private set; }
        public bool IsOnTitleScreen { get; private set; }
        public bool IsInStartFlow => IsShowingSafetyNotice || IsOnTitleScreen;
        public bool PermanentHeavyRain { get; set; }
        public bool ShowStalkerDebug { get; set; }

        public bool SubtitlesEnabled
        {
            get => subtitlesEnabled;
            set => subtitlesEnabled = value;
        }

        public bool ReduceCameraMotion
        {
            get => reduceCameraMotion;
            set
            {
                if (reduceCameraMotion == value) return;
                reduceCameraMotion = value;
                PlayerPrefs.SetInt(ReduceMotionPreferenceKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.04f, 0.6f);
        }

        public float FieldOfView
        {
            get => fieldOfView;
            set
            {
                float clamped = Mathf.Clamp(value, 60f, 90f);
                if (Mathf.Approximately(fieldOfView, clamped)) return;
                fieldOfView = clamped;
                PlayerPrefs.SetFloat(FieldOfViewPreferenceKey, clamped);
                PlayerPrefs.Save();
            }
        }

        public IReadOnlyList<CaptionEntry> Captions => captions;
        public IReadOnlyList<ClueRecord> DiscoveredClues => discoveredClues;
        public IReadOnlyList<string> ObjectiveHistory => objectiveHistory;

        public event Action<NoisePulse> NoiseEmitted;
        public event Action<string> StateChanged;
        public event Action<string> CaptureTriggered;
        public event Action EndingTriggered;
        public event Action<RoadBackCheckpoint> CheckpointReached;
        public event Action CheckpointRestored;

        private readonly List<CaptionEntry> captions = new List<CaptionEntry>(8);
        private readonly List<ClueRecord> discoveredClues = new List<ClueRecord>(8);
        private readonly HashSet<string> discoveredClueIds = new HashSet<string>();
        private readonly List<string> objectiveHistory = new List<string>(16);

        private RainCycleController rainController;
        private RoadBackLastSignalLoop lastSignalLoop;
        private LabradorEncounterController labradorEncounter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            lastSignalLoop = GetComponent<RoadBackLastSignalLoop>();
            if (lastSignalLoop == null) lastSignalLoop = gameObject.AddComponent<RoadBackLastSignalLoop>();
            if (GetComponent<RoadBackVoicePlayer>() == null) gameObject.AddComponent<RoadBackVoicePlayer>();
            labradorEncounter = GetComponent<LabradorEncounterController>();
            if (labradorEncounter == null) labradorEncounter = gameObject.AddComponent<LabradorEncounterController>();
            rainController = FindAnyObjectByType<RainCycleController>();
            Time.timeScale = 1f;

            reduceCameraMotion = PlayerPrefs.GetInt(ReduceMotionPreferenceKey, reduceCameraMotion ? 1 : 0) != 0;
            fieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(FieldOfViewPreferenceKey, fieldOfView), 60f, 90f);

            bool skipStart = SkipStartFlowOnNextLoad;
            SkipStartFlowOnNextLoad = false;
            if (!skipStart)
            {
                bool safetyAccepted = PlayerPrefs.GetInt(SafetyNoticeAcceptedKey, 0) != 0;
                IsShowingSafetyNotice = !safetyAccepted;
                IsOnTitleScreen = true;
            }

            if (IsLastSignalLoop)
            {
                CurrentObjective = "Check the tarp by the wreck for the spare battery.";
                // Carry forward key Loop 1 discoveries so Loop 2 feels directly connected to the first run.
                RecordClue("loop1_memory", "LOOP 1 MEMORY: THE WRECK",
                    "You drove the Station Three Jeep into the cliff barrier yourself after the Mimic lured you to the shore.\n\n" +
                    "The station log noted a spare battery under the tarp by the wreck. Use it to power the Jeep directly, recover its cab radio, and call the real Coast Guard on 151.625 MHz.");
            }

            RecordObjectiveHistory(CurrentObjective);
            UpdateCursorState();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (captions.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = captions.Count - 1; i >= 0; i--)
            {
                if (now >= captions[i].ExpireTime)
                {
                    captions.RemoveAt(i);
                }
            }
        }

        public void SetRainController(RainCycleController controller)
        {
            rainController = controller;
        }

        public float GetCurrentNoiseMultiplier()
        {
            if (PermanentHeavyRain) return 0.45f;
            return rainController != null ? rainController.NoiseMultiplier : 1f;
        }

        public void EmitNoise(Vector3 position, float baseRadius, string label, bool isGeneratorEvent = false)
        {
            float mult = isGeneratorEvent ? 1f : GetCurrentNoiseMultiplier();
            float effective = baseRadius * mult;
            var pulse = new NoisePulse
            {
                Position = position,
                BaseRadius = baseRadius,
                EffectiveRadius = effective,
                SourceLabel = label,
                IsGeneratorEvent = isGeneratorEvent
            };
            NoiseEmitted?.Invoke(pulse);
        }

        public void AddCaption(string text, float duration = 3.2f)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < captions.Count; i++)
            {
                if (captions[i].Text == text)
                {
                    captions[i] = new CaptionEntry { Text = text, ExpireTime = Time.unscaledTime + duration };
                    return;
                }
            }

            if (captions.Count >= 2)
            {
                captions.RemoveAt(0);
            }

            captions.Add(new CaptionEntry
            {
                Text = text,
                ExpireTime = Time.unscaledTime + duration
            });
        }

        public void RecordClue(string id, string title, string body, string rightBody = null)
        {
            if (string.IsNullOrEmpty(id) || discoveredClueIds.Contains(id)) return;
            discoveredClueIds.Add(id);
            discoveredClues.Add(new ClueRecord { Id = id, Title = title, Body = body, RightBody = rightBody });
        }

        private void RecordObjectiveHistory(string objective)
        {
            if (string.IsNullOrEmpty(objective)) return;
            if (objectiveHistory.Count == 0 || objectiveHistory[objectiveHistory.Count - 1] != objective)
                objectiveHistory.Add(objective);
        }

        public void SetObjective(string objective)
        {
            if (string.IsNullOrEmpty(objective)) return;
            CurrentObjective = objective;
            RecordObjectiveHistory(objective);
            StateChanged?.Invoke("Objective");
        }

        /// <summary>First time the player comes up from the shore to the wreck on the road.</summary>
        public void MarkWreckReached()
        {
            if (WreckReached) return;
            WreckReached = true;
            if (IsLastSignalLoop) return;
            if (!WashoutReached && !RoadReturned && !FuseCollected)
            {
                bool dogBarkingUpRoad = labradorEncounter != null &&
                    (labradorEncounter.Stage == LabradorStage.BarkingAtBarricade ||
                     labradorEncounter.Stage == LabradorStage.RunningOutFromBarricade ||
                     labradorEncounter.Stage == LabradorStage.WaitingAtBarricade);
                SetObjective(dogBarkingUpRoad
                    ? "Follow the barking up the road."
                    : "Search the wreck, then follow the road.");
            }
        }

        public bool WreckReached { get; private set; }

        public void MarkWashoutReached()
        {
            if (WashoutReached) return;
            WashoutReached = true;
            if (!IsLastSignalLoop) SetObjective("Road washed out. Return to the wreck.");
            StateChanged?.Invoke(nameof(WashoutReached));
        }

        public void MarkRoadReturned()
        {
            if (RoadReturned) return;
            RoadReturned = true;
            if (!IsLastSignalLoop) SetObjective("Follow the service path to the yard.");
            StateChanged?.Invoke(nameof(RoadReturned));
        }

        public void ReachCampCheckpoint()
        {
            if (IsLastSignalLoop) return; // Never overwrite Loop 2 spare-battery progression with Loop 1 camp steps
            if (ActiveCheckpoint < RoadBackCheckpoint.Camp)
            {
                ActiveCheckpoint = RoadBackCheckpoint.Camp;
                if (!FuseCollected)
                {
                    SetObjective("Check the flashing handset on the bench.");
                }
                StateChanged?.Invoke("CampCheckpoint");
                CheckpointReached?.Invoke(ActiveCheckpoint);
            }
        }

        public void MarkCampWarningRead()
        {
            if (CampWarningRead) return;
            CampWarningRead = true;
            StateChanged?.Invoke(nameof(CampWarningRead));
        }

        public bool CollectFuse()
        {
            if (FuseCollected) return false;
            FuseCollected = true;
            bool advancedCheckpoint = false;
            if (ActiveCheckpoint < RoadBackCheckpoint.Camp)
            {
                ActiveCheckpoint = RoadBackCheckpoint.Camp;
                advancedCheckpoint = true;
            }
            SetObjective(CableCollected
                ? "Head up the service trail to the radio station."
                : "Check the flashing handset for the next lead.");
            StateChanged?.Invoke(nameof(FuseCollected));
            if (advancedCheckpoint) CheckpointReached?.Invoke(ActiveCheckpoint);
            return true;
        }

        public bool CollectCable()
        {
            if (CableCollected) return false;
            CableCollected = true;
            bool advancedCheckpoint = false;
            if (ActiveCheckpoint < RoadBackCheckpoint.CableShed)
            {
                ActiveCheckpoint = RoadBackCheckpoint.CableShed;
                advancedCheckpoint = true;
            }
            SetObjective(FuseCollected
                ? "Check the handset for the way to the pump yard."
                : "Find the camp fuse, then head to the station generator.");
            StateChanged?.Invoke(nameof(CableCollected));
            if (advancedCheckpoint) CheckpointReached?.Invoke(ActiveCheckpoint);
            return true;
        }

        public void MarkTinTagTied()
        {
            if (TinTagTied) return;
            TinTagTied = true;
            StateChanged?.Invoke(nameof(TinTagTied));
        }

        public void MarkGateWedged()
        {
            if (GateWedged) return;
            GateWedged = true;
            StateChanged?.Invoke(nameof(GateWedged));
        }

        public bool InstallFuse()
        {
            if (!FuseCollected || FuseInstalled) return false;
            FuseInstalled = true;
            UpdateGeneratorObjective();
            StateChanged?.Invoke(nameof(FuseInstalled));
            return true;
        }

        public bool InstallCable()
        {
            if (!CableCollected || CableInstalled) return false;
            CableInstalled = true;
            UpdateGeneratorObjective();
            StateChanged?.Invoke(nameof(CableInstalled));
            return true;
        }

        private void UpdateGeneratorObjective()
        {
            if (FuseInstalled && CableInstalled && !GeneratorRunning)
            {
                SetObjective("Check the circuit plate and route power to Dispatch.");
            }
        }

        public bool StartGenerator()
        {
            if (!FuseInstalled || !CableInstalled || GeneratorRunning || RadioRoomLatched) return false;
            GeneratorRunning = true;
            ChaseActive = true;
            ActiveCheckpoint = RoadBackCheckpoint.Generator;
            SetObjective("Run to the lit radio room and latch the door.");
            StateChanged?.Invoke(nameof(GeneratorRunning));
            CheckpointReached?.Invoke(ActiveCheckpoint);
            return true;
        }

        public void NotifyCheckpointRestored()
        {
            CheckpointRestored?.Invoke();
        }

        public void ResetGeneratorForRetry()
        {
            if (RadioRoomLatched) return;
            GeneratorRunning = false;
            ChaseActive = false;
            SetObjective("Pull the generator lever and reach the radio room.");
            StateChanged?.Invoke("GeneratorRetry");
        }

        public bool LatchRadioRoom()
        {
            if (!GeneratorRunning || RadioRoomLatched) return false;
            RadioRoomLatched = true;
            ChaseActive = false;
            SetObjective("Grab the car battery inside for the Jeep.");
            StateChanged?.Invoke(nameof(RadioRoomLatched));
            return true;
        }

        /// <summary>
        /// The signal went out and was answered. Loop one: a mimic voice calls you to the shore. Loop two: the real
        /// rescue tells you to light the beacon.
        /// </summary>
        public bool AcknowledgeSos()
        {
            if (SosAcknowledged || NeedsJeepRadio || !(IsLastSignalLoop || RadioRoomLatched)) return false;
            SosAcknowledged = true;
            ChaseActive = false;
            SetObjective(IsLastSignalLoop
                ? "Climb the signal tower and light the beacon."
                : "Get back in the Jeep. Drive to the shore.");
            StateChanged?.Invoke(nameof(SosAcknowledged));
            return true;
        }

        public void MarkWarningCopied()
        {
            if (WarningCopied) return;
            WarningCopied = true;
            StateChanged?.Invoke(nameof(WarningCopied));
        }

        /// <summary>
        /// Takes one hit. True means the player is still standing and play carries on where it is;
        /// false means that hit emptied the bar and the run is over.
        ///
        /// A spent bar ends the run and restarts from the last checkpoint (CaptureTriggered), with
        /// health restored. Only when the run has ended <see cref="MaxRunsPerLoop"/> times does the
        /// loop itself end (Died): everything goes dark and the player wakes on the shore.
        /// </summary>
        /// <param name="reason">What to show on the fade if this hit ends the run.</param>
        public bool TakeDamage(string reason = null)
        {
            if (Health <= 0) return false;
            if (EndingPlayed || JeepDriving) return true;

            Health--;
            StateChanged?.Invoke(nameof(Health));

            if (Health > 0)
            {
                Damaged?.Invoke();
                return true;
            }

            RunsEndedThisLoop++;
            if (RunsEndedThisLoop >= MaxRunsPerLoop)
            {
                Died?.Invoke();
                return false;
            }

            CaptureTriggered?.Invoke(string.IsNullOrEmpty(reason)
                ? "Everything fades. Back to the last checkpoint."
                : reason);
            return false;
        }

        /// <summary>
        /// Fills the health bar again: the medic pack, and the restart from a checkpoint after a
        /// run ends. It never changes how damage is taken, only how much of it the player can take.
        /// </summary>
        public void RestoreHealth()
        {
            if (Health == MaxHealth) return;
            Health = MaxHealth;
            captureGraceUntil = Time.unscaledTime + CaptureGraceSeconds;
            StateChanged?.Invoke(nameof(Health));
        }

        public bool TriggerEnding()
        {
            if (!SosAcknowledged || IsLastSignalLoop || EndingPlayed) return false;
            EndingPlayed = true;
            Ending = RoadBackEnding.LoopReset;
            SetObjective("The shore.");
            StateChanged?.Invoke(nameof(EndingPlayed));
            EndingTriggered?.Invoke();
            return true;
        }

        // ---- The Jeep. FWF.Jeep drives; this holds what the HUD and the story need. ----

        /// <summary>Raised when the player starts a drive. The drive ends with NotifyJeepParked() or NotifyJeepCrashed().</summary>
        public event Action<JeepLeg> JeepDriveRequested;
        public bool JeepDriving { get; private set; }
        public bool JeepBrakesFailed { get; private set; }
        public float JeepSpeedKmh { get; private set; }

        public bool CanDriveJeep(JeepLeg leg)
        {
            if (EndingPlayed || JeepDriving) return false;
            return leg == JeepLeg.Up
                ? JeepParts == JeepPartsStage.BatteryFitted
                : !IsLastSignalLoop && SosAcknowledged && JeepParts == JeepPartsStage.RadioInstalled;
        }

        /// <summary>Starts whichever leg is open. False when none is, including when nothing in the scene can drive.</summary>
        public bool RequestJeepDrive()
        {
            var leg = CanDriveJeep(JeepLeg.Up) ? JeepLeg.Up : JeepLeg.Down;
            if (!CanDriveJeep(leg) || JeepDriveRequested == null) return false;
            JeepDriveRequested.Invoke(leg);
            return true;
        }

        public void SetJeepDriving(bool driving)
        {
            if (JeepDriving == driving) return;
            JeepDriving = driving;
            if (!driving) JeepSpeedKmh = 0f;
            StateChanged?.Invoke(nameof(JeepDriving));
        }

        /// <summary>Called every frame by the drive, so it raises no event: the speedometer reads the value.</summary>
        public void SetJeepSpeed(float kmh) => JeepSpeedKmh = Mathf.Max(0f, kmh);

        public void MarkBrakesFailed()
        {
            if (JeepBrakesFailed) return;
            JeepBrakesFailed = true;
            AddCaption("[The pedal goes to the floor. No brakes.]", 4f);
            StateChanged?.Invoke(nameof(JeepBrakesFailed));
        }

        /// <summary>The way up ends parked short of the station.</summary>
        public void NotifyJeepParked()
        {
            SetJeepDriving(false);
            if (JeepParts != JeepPartsStage.BatteryFitted) return;
            JeepParts = JeepPartsStage.Parked;
            SetObjective("Pull the radio out of the Jeep and fit it into the desk radio.");
            StateChanged?.Invoke(nameof(JeepParts));
        }

        /// <summary>The way down ends in the crash and the ending.</summary>
        public bool NotifyJeepCrashed()
        {
            SetJeepDriving(false);
            return TriggerEnding();
        }

        // ---- Jeep parts: battery in, drive up, radio out, radio into the desk. ----

        /// <summary>
        /// Loop two only: lighting the beacon at the top of the tower, once the relays are routed, is the real
        /// escape and ends the run.
        /// </summary>
        /// <summary>The tower gate has power only after the real rescue has answered, in loop two.</summary>
        public bool TowerOpen => IsLastSignalLoop && SosAcknowledged;

        public bool CanLightBeacon => IsLastSignalLoop && SosAcknowledged && !EndingPlayed &&
            lastSignalLoop != null && lastSignalLoop.Puzzle != null && lastSignalLoop.Puzzle.Solved;

        public bool TransmitToMainland()
        {
            if (!CanLightBeacon) return false;
            BeaconActivated = true;
            EndingPlayed = true;
            Ending = RoadBackEnding.SignalReceived;
            SetObjective("Signal received. Hold at the station until first light.");
            StateChanged?.Invoke("SignalReceived");
            EndingTriggered?.Invoke();
            return true;
        }

        public void BeginLastSignalLoop()
        {
            if (!IsLastSignalLoop || JeepParts != JeepPartsStage.NoBattery) return;
            SetObjective("Check the tarp by the wreck for the spare battery.");
        }

        /// <summary>Loop one: the battery on the station shelf, once the door is latched. Loop two: the spare under the tarp.</summary>
        public bool CanTakeJeepBattery => JeepParts == JeepPartsStage.NoBattery && (IsLastSignalLoop || RadioRoomLatched);
        public bool CanFitJeepBattery => JeepParts == JeepPartsStage.BatteryCarried;
        public bool CanRemoveJeepRadio => JeepParts == JeepPartsStage.Parked;
        public bool CanInstallJeepRadio => JeepParts == JeepPartsStage.RadioCarried;

        public bool TryTakeJeepBattery()
        {
            if (!CanTakeJeepBattery) return false;
            JeepParts = JeepPartsStage.BatteryCarried;
            SetObjective(IsLastSignalLoop
                ? "Fit the spare battery under the Jeep hood."
                : "Take the car battery down to the Jeep.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        public bool TryFitJeepBattery()
        {
            if (!CanFitJeepBattery) return false;
            JeepParts = JeepPartsStage.BatteryFitted;
            SetObjective("Get in the Jeep and drive up to the station.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        /// <summary>The kit is optional: in loop two the Jeep radio also stands in for the handset.</summary>
        public bool TryRemoveJeepRadio(RoadBackFieldKit kit)
        {
            if (!CanRemoveJeepRadio) return false;
            JeepParts = JeepPartsStage.RadioCarried;
            if (kit != null) kit.ReceiveJeepRadio();
            SetObjective("Fit the Jeep radio into the desk inside.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        public bool TryInstallJeepRadio()
        {
            if (!CanInstallJeepRadio) return false;
            JeepParts = JeepPartsStage.RadioInstalled;
            SetObjective("Tune the desk radio and transmit SOS.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        /// <summary>
        /// A stalker got a hand on the player. Costs one health like any other hit; the run only
        /// ends when the bar is empty. True means the player is still up and should be let go.
        /// </summary>
        public bool NotifyCaptured(string reason)
        {
            if (IsTransitioning || EndingPlayed || JeepDriving) return true;
            if (InCaptureGrace) return true;
            captureGraceUntil = Time.unscaledTime + CaptureGraceSeconds;
            return TakeDamage(reason);
        }

        public void AcceptSafetyNotice(bool enableReduceEffects)
        {
            ReduceCameraMotion = enableReduceEffects;
            PlayerPrefs.SetInt(SafetyNoticeAcceptedKey, 1);
            PlayerPrefs.Save();
            IsShowingSafetyNotice = false;
            IsOnTitleScreen = true;
            UpdateCursorState();
        }

        public void BeginPlayFromTitle()
        {
            bool wasInStartFlow = IsInStartFlow;
            IsShowingSafetyNotice = false;
            IsOnTitleScreen = false;
            IsPaused = false;
            Time.timeScale = 1f;
            UpdateCursorState();
            if (wasInStartFlow) PlayStarted?.Invoke();
        }

        public void ReturnToTitle()
        {
            SkipStartFlowOnNextLoad = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Resources.UnloadUnusedAssets();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().name
                : "RoadBack_Graybox");
        }

        public void SetPaused(bool paused)
        {
            if (EndingPlayed || IsInStartFlow) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            UpdateCursorState();
        }

        public void SetModalPanelOpen(bool open)
        {
            IsInModalPanel = open;
            UpdateCursorState();
        }

        public void SetTransitioning(bool active)
        {
            transitioning = active;
        }

        public void UpdateCursorState()
        {
            bool unlock = IsPaused || IsInModalPanel || EndingPlayed || IsInStartFlow;
            Cursor.lockState = unlock ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlock;
        }

        public void GetCheckpointSpawn(out Vector3 position, out float yaw) =>
            GetCheckpointSpawn(ActiveCheckpoint, out position, out yaw);

        /// <summary>Where the player stands when a run starts again at <paramref name="checkpoint"/>.</summary>
        public void GetCheckpointSpawn(RoadBackCheckpoint checkpoint, out Vector3 position, out float yaw)
        {
            switch (checkpoint)
            {
                case RoadBackCheckpoint.Camp:
                    position = campSpawn;
                    yaw = campYaw;
                    break;
                case RoadBackCheckpoint.CableShed:
                    position = shedSpawn;
                    yaw = shedYaw;
                    break;
                case RoadBackCheckpoint.Generator:
                    position = generatorSpawn;
                    yaw = generatorYaw;
                    break;
                default:
                    position = wreckSpawn;
                    yaw = wreckYaw;
                    break;
            }
        }

        public void RestartRun()
        {
            SkipStartFlowOnNextLoad = true;
            WakeOnNextLoad = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Resources.UnloadUnusedAssets();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().name
                : "RoadBack_Graybox");
        }
    }
}
