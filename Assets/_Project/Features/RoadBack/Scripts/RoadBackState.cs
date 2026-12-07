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

        [Header("Settings")]
        [SerializeField] private bool subtitlesEnabled = true;
        [SerializeField] private bool reduceCameraMotion = false;
        [SerializeField] private float mouseSensitivity = 0.16f;

        // Progression gates (each finishes once)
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

        // Story layer
        public const int MaxHealth = 3;
        public bool HasWalkie { get; private set; }
        public bool BeaconActivated { get; private set; }
        public int Health { get; private set; } = MaxHealth;
        /// <summary>How many times the player has woken at the car. Survives scene reloads.</summary>
        public static int LoopCount { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => LoopCount = 0;
        public event Action Died;

        // Checkpoint & UI state
        public RoadBackCheckpoint ActiveCheckpoint { get; private set; } = RoadBackCheckpoint.Wreck;
        public string CurrentObjective { get; private set; } = "Follow the road ahead.";
        public bool IsPaused { get; private set; }
        public bool IsInModalPanel { get; private set; }
        public bool IsTransitioning { get; private set; }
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
            set => reduceCameraMotion = value;
        }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.04f, 0.6f);
        }

        public IReadOnlyList<CaptionEntry> Captions => captions;
        public IReadOnlyList<ClueRecord> DiscoveredClues => discoveredClues;

        public event Action<NoisePulse> NoiseEmitted;
        public event Action<string> StateChanged;
        public event Action<string> CaptureTriggered;
        public event Action EndingTriggered;

        private readonly List<CaptionEntry> captions = new List<CaptionEntry>(8);
        private readonly List<ClueRecord> discoveredClues = new List<ClueRecord>(8);
        private readonly HashSet<string> discoveredClueIds = new HashSet<string>();

        private RainCycleController rainController;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            rainController = FindAnyObjectByType<RainCycleController>();
            Time.timeScale = 1f;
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

        public void RecordClue(string id, string title, string body)
        {
            if (string.IsNullOrEmpty(id) || discoveredClueIds.Contains(id)) return;
            discoveredClueIds.Add(id);
            discoveredClues.Add(new ClueRecord { Id = id, Title = title, Body = body });
        }

        public void SetObjective(string objective)
        {
            if (string.IsNullOrEmpty(objective)) return;
            CurrentObjective = objective;
            StateChanged?.Invoke("Objective");
        }

        public void MarkRoadReturned()
        {
            if (RoadReturned) return;
            RoadReturned = true;
            CurrentObjective = "Follow the lit forest trail to camp.";
            StateChanged?.Invoke(nameof(RoadReturned));
        }

        public void ReachCampCheckpoint()
        {
            if (ActiveCheckpoint < RoadBackCheckpoint.Camp)
            {
                ActiveCheckpoint = RoadBackCheckpoint.Camp;
                if (!FuseCollected)
                {
                    CurrentObjective = "Find the fuse in the camp crates.";
                }
                StateChanged?.Invoke("CampCheckpoint");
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
            if (ActiveCheckpoint < RoadBackCheckpoint.Camp)
            {
                ActiveCheckpoint = RoadBackCheckpoint.Camp;
            }
            CurrentObjective = CableCollected
                ? "Head up the service trail to the radio station."
                : "Cross the ravine to the cable shed.";
            StateChanged?.Invoke(nameof(FuseCollected));
            return true;
        }

        public bool CollectCable()
        {
            if (CableCollected) return false;
            CableCollected = true;
            if (ActiveCheckpoint < RoadBackCheckpoint.CableShed)
            {
                ActiveCheckpoint = RoadBackCheckpoint.CableShed;
            }
            CurrentObjective = FuseCollected
                ? "Pass the service gate and reach the station generator."
                : "Find the camp fuse, then head to the station generator.";
            StateChanged?.Invoke(nameof(CableCollected));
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
                CurrentObjective = "Pull the generator lever to restore power.";
            }
        }

        public bool StartGenerator()
        {
            if (!FuseInstalled || !CableInstalled || GeneratorRunning || RadioRoomLatched) return false;
            GeneratorRunning = true;
            ChaseActive = true;
            ActiveCheckpoint = RoadBackCheckpoint.Generator;
            CurrentObjective = "Reach the lit radio room and latch the west door.";
            StateChanged?.Invoke(nameof(GeneratorRunning));
            return true;
        }

        public void ResetGeneratorForRetry()
        {
            if (RadioRoomLatched) return;
            GeneratorRunning = false;
            ChaseActive = false;
            CurrentObjective = "Pull the generator lever and reach the radio room.";
            StateChanged?.Invoke("GeneratorRetry");
        }

        public bool LatchRadioRoom()
        {
            if (!GeneratorRunning || RadioRoomLatched) return false;
            RadioRoomLatched = true;
            ChaseActive = false;
            CurrentObjective = "Inspect the desk log and tune the radio to send SOS.";
            StateChanged?.Invoke(nameof(RadioRoomLatched));
            return true;
        }

        public bool AcknowledgeSos()
        {
            if (!RadioRoomLatched || SosAcknowledged) return false;
            SosAcknowledged = true;
            ChaseActive = false;
            CurrentObjective = "Climb the signal tower and light the beacon.";
            StateChanged?.Invoke(nameof(SosAcknowledged));
            return true;
        }

        public void MarkWarningCopied()
        {
            if (WarningCopied) return;
            WarningCopied = true;
            StateChanged?.Invoke(nameof(WarningCopied));
        }

        public void CollectWalkie()
        {
            if (HasWalkie) return;
            HasWalkie = true;
            if (!FuseCollected) CurrentObjective = "Find the fuse in the camp crates.";
            StateChanged?.Invoke(nameof(HasWalkie));
        }

        public bool ActivateBeacon()
        {
            if (!SosAcknowledged || BeaconActivated) return false;
            BeaconActivated = true;
            CurrentObjective = "Climb down and leave by the lit road through Checkpoint 3.";
            StateChanged?.Invoke(nameof(BeaconActivated));
            return true;
        }

        /// <summary>Takes one hit. False means that was the last one and the loop restarts.</summary>
        public bool TakeDamage()
        {
            if (Health <= 0) return false;
            if (EndingPlayed) return true;
            Health--;
            if (Health > 0) return true;
            Died?.Invoke();
            return false;
        }

        public bool TriggerEnding()
        {
            if (!BeaconActivated || EndingPlayed) return false;
            EndingPlayed = true;
            CurrentObjective = "Rescued.";
            StateChanged?.Invoke(nameof(EndingPlayed));
            EndingTriggered?.Invoke();
            return true;
        }

        public void NotifyCaptured(string reason)
        {
            if (IsTransitioning || EndingPlayed) return;
            if (!TakeDamage()) return;
            CaptureTriggered?.Invoke(reason);
        }

        public void SetPaused(bool paused)
        {
            if (EndingPlayed) return;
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
            IsTransitioning = active;
        }

        public void UpdateCursorState()
        {
            bool unlock = IsPaused || IsInModalPanel || EndingPlayed;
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
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().name
                : "RoadBack_Graybox");
        }
    }
}
