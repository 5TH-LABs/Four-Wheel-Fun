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

    public enum JeepPartsStage { AtTarp, BatteryCarried, BatteryFitted, RadioCarried }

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
        public bool BeaconActivated { get; private set; }
        public int Health { get; private set; } = MaxHealth;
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
        public bool HasJeepRadio => JeepParts == JeepPartsStage.RadioCarried;
        public bool NeedsJeepRadio => IsLastSignalLoop && !HasJeepRadio;
        public event Action Died;
        public event System.Action Damaged; // a hit the player survives

        // Checkpoint & UI state
        public RoadBackCheckpoint ActiveCheckpoint { get; private set; } = RoadBackCheckpoint.Wreck;
        public string CurrentObjective { get; private set; } = "Climb up from the shore to the road. Follow the hazard light.";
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

            if (captions.Count >= 4)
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
            if (!NeedsJeepRadio && !WashoutReached && !RoadReturned && !FuseCollected)
                SetObjective("Search the wreck. Then find help along the road.");
        }

        public bool WreckReached { get; private set; }

        public void MarkWashoutReached()
        {
            if (WashoutReached) return;
            WashoutReached = true;
            if (!NeedsJeepRadio) SetObjective("The road is washed out. Walk back to the wreck.");
            StateChanged?.Invoke(nameof(WashoutReached));
        }

        public void MarkRoadReturned()
        {
            if (RoadReturned) return;
            RoadReturned = true;
            if (!NeedsJeepRadio) SetObjective("Try the marked service path to the forestry yard.");
            StateChanged?.Invoke(nameof(RoadReturned));
        }

        public void ReachCampCheckpoint()
        {
            if (ActiveCheckpoint < RoadBackCheckpoint.Camp)
            {
                ActiveCheckpoint = RoadBackCheckpoint.Camp;
                if (!FuseCollected)
                {
                    SetObjective("Search the empty battery bay on the maintenance bench.");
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
            SetObjective("Reach the lit radio room and latch the west door.");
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
            SetObjective("The west door is secure. Answer the handset.");
            StateChanged?.Invoke(nameof(RadioRoomLatched));
            return true;
        }

        public bool AcknowledgeSos()
        {
            if (!RadioRoomLatched || SosAcknowledged || NeedsJeepRadio) return false;
            SosAcknowledged = true;
            ChaseActive = false;
            SetObjective(RescueLoopCompleted
                ? "Climb the tower. Route the relays to the mainland and leave the beacon dark."
                : "Climb the signal tower and light the beacon.");
            StateChanged?.Invoke(nameof(SosAcknowledged));
            return true;
        }

        public void MarkWarningCopied()
        {
            if (WarningCopied) return;
            WarningCopied = true;
            StateChanged?.Invoke(nameof(WarningCopied));
        }

        public bool ActivateBeacon()
        {
            // In the last-signal loop the beacon stays dark: it is the light that pulls the boat onto the reef.
            if (!SosAcknowledged || BeaconActivated || RescueLoopCompleted) return false;
            BeaconActivated = true;
            SetObjective("A boat is steering for the beacon. Take the station Jeep down the cliff road.");
            StateChanged?.Invoke(nameof(BeaconActivated));
            return true;
        }

        /// <summary>Takes one hit. False means that was the last one and the loop restarts.</summary>
        public bool TakeDamage()
        {
            if (Health <= 0) return false;
            if (EndingPlayed || JeepDriving) return true;
            Health--;
            if (Health > 0)
            {
                Damaged?.Invoke();
                return true;
            }
            Died?.Invoke();
            return false;
        }

        public bool TriggerEnding()
        {
            if (!BeaconActivated || EndingPlayed) return false;
            EndingPlayed = true;
            Ending = RoadBackEnding.LoopReset;
            SetObjective("The cliff road.");
            StateChanged?.Invoke(nameof(EndingPlayed));
            EndingTriggered?.Invoke();
            return true;
        }

        // ---- Jeep drive (loop 1 ending). FWF.Jeep drives; this only holds what the HUD and story need. ----

        /// <summary>Raised when the player takes the station Jeep. The drive ends with NotifyJeepCrashed().</summary>
        public event Action JeepDriveRequested;
        public bool JeepDriving { get; private set; }
        public bool JeepBrakesFailed { get; private set; }
        public float JeepSpeedKmh { get; private set; }

        /// <summary>False when the drive cannot start, including when nothing in the scene can drive the Jeep.</summary>
        public bool RequestJeepDrive()
        {
            if (!BeaconActivated || EndingPlayed || JeepDriving || JeepDriveRequested == null) return false;
            JeepDriveRequested.Invoke();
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

        public bool NotifyJeepCrashed()
        {
            SetJeepDriving(false);
            return TriggerEnding();
        }

        // ---- Jeep parts (last-signal loop only: you have to remember where the battery is). ----

        /// <summary>
        /// Last-signal loop only: the tower relays send the mayday to the mainland instead of lighting the beacon.
        /// This is the real escape.
        /// </summary>
        public bool TransmitToMainland()
        {
            if (!IsLastSignalLoop || !HasJeepRadio || !SosAcknowledged || EndingPlayed ||
                lastSignalLoop.Puzzle == null || !lastSignalLoop.Puzzle.Solved) return false;
            EndingPlayed = true;
            Ending = RoadBackEnding.SignalReceived;
            SetObjective("Signal received. Hold at the station until first light.");
            StateChanged?.Invoke("SignalReceived");
            EndingTriggered?.Invoke();
            return true;
        }

        public void BeginLastSignalLoop()
        {
            if (!IsLastSignalLoop || JeepParts != JeepPartsStage.AtTarp) return;
            SetObjective("Look under the tarp at the boat ramp for a spare battery.");
        }

        public bool CanTakeJeepBattery => IsLastSignalLoop && JeepParts == JeepPartsStage.AtTarp;
        public bool CanFitJeepBattery => IsLastSignalLoop && JeepParts == JeepPartsStage.BatteryCarried;
        public bool CanRemoveJeepRadio => IsLastSignalLoop && JeepParts == JeepPartsStage.BatteryFitted;

        public bool TryTakeJeepBattery()
        {
            if (!CanTakeJeepBattery) return false;
            JeepParts = JeepPartsStage.BatteryCarried;
            SetObjective("Fit the spare battery at the Jeep wreck.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        public bool TryFitJeepBattery()
        {
            if (!CanFitJeepBattery) return false;
            JeepParts = JeepPartsStage.BatteryFitted;
            SetObjective("The cab has power. Remove the Jeep radio.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        public bool TryRemoveJeepRadio(RoadBackFieldKit kit)
        {
            if (!CanRemoveJeepRadio || kit == null) return false;
            JeepParts = JeepPartsStage.RadioCarried;
            kit.ReceiveJeepRadio();
            SetObjective(RoadReturned
                ? "Take the Jeep radio to the station via the forestry yard."
                : "Take the Jeep radio to the station. Follow the road past the wreck.");
            StateChanged?.Invoke(nameof(JeepParts));
            return true;
        }

        public void NotifyCaptured(string reason)
        {
            if (IsTransitioning || EndingPlayed || JeepDriving) return;
            if (!TakeDamage()) return;
            CaptureTriggered?.Invoke(reason);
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

        public void GetCheckpointSpawn(out Vector3 position, out float yaw)
        {
            switch (ActiveCheckpoint)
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
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().name
                : "RoadBack_Graybox");
        }
    }
}
