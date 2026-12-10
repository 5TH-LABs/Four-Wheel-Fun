using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    public enum HeldTool
    {
        None,
        Torch,
        Handset,
        Axe
    }

    public sealed partial class RoadBackFieldKit : MonoBehaviour
    {
        [SerializeField] GameObject torch, handset;
        [SerializeField] Light beam;
        [SerializeField] Renderer receiveLed;
        [SerializeField] Renderer torchLens;
        [SerializeField] HeldAxe heldAxe;

        [Header("Optional Handset Audio (leave empty for silent captioned mode)")]
        [SerializeField] AudioClip ringClip;
        [SerializeField] AudioClip[] callVoiceClips = new AudioClip[4];

        static readonly string[] Titles = { "Empty tray", "The far bank", "Pump yard", "Rescue band" };
        static readonly string[] Messages =
        {
            "The tray was empty when I got here, too.|Find the fuse. Press R and roll the dial. Someone is still talking.|Real voices break up in static with a flickering amber light.|If a voice comes through dead-clear on steady green, pull off the dial. That isn't us.",
            "When rain hits the roof, watch the far bank.|He always comes back to the beam. Get to the lookout.",
            "Take the service gate. Generator's in the pump yard.|Get power back to dispatch.",
            "My desk log has the front figures. The rest is on the air.|Hold the voice that breaks up. The clean one isn't us."
        };
        static readonly string[][] CallLineClipIds =
        {
            new[] { "vo_call_01a", "vo_call_01b", "vo_call_01c", "vo_call_01d" },
            new[] { "vo_call_02a", "vo_call_02b" },
            new[] { "vo_call_03a", "vo_call_03b" },
            new[] { "vo_call_04a", "vo_call_04b" }
        };
        const string RescueDirectionsText = "Station Three, we hear you. Route the relays and light the beacon.";

        struct CheckpointSnapshot
        {
            public bool valid;
            public bool hasHandset;
            public bool gateChecked;
            public bool entered;
            public bool clearedCulvert;
            public int answeredMask;
            public HeldTool activeTool;
            public bool torchOn;
            public bool hasAxe;
            public bool gateOpened;
            public int medkits;
        }

        RoadBackState State => RoadBackState.Instance;
        public bool HasHandset { get; private set; }
        public bool GateChecked { get; private set; }
        public bool Entered { get; private set; }
        public bool Climbing { get; private set; }
        public bool AwaitingDescent => awaitingDescent;
        public bool ClearedCulvert { get; private set; }
        public HeldTool ActiveTool => activeTool;
        public bool HasAxe { get; private set; }

        /// <summary>Medic packs carried. Each one fills the health bar when it is used.</summary>
        public int Medkits { get; private set; }
        /// <summary>The chain on the main gate has been cut: it is a second way in and out.</summary>
        public bool YardGateOpened { get; private set; }
        public bool TorchOn => torchOn;
        public bool IsInventoryOpen => inventory;
        public bool IsSpeaking => speaking;
        public AudioClip RingClip => ringClip;
        public AudioClip[] CallVoiceClips => callVoiceClips;
        internal GameObject HandsetObject => handset;

        private float axeChargeTime;
        private bool axeCharging;

        public int Answered
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Messages.Length; i++)
                    if ((answeredMask & (1 << i)) != 0) count++;
                return count;
            }
        }

        public int Available
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Messages.Length; i++)
                    if (IsMilestoneUnlocked(i)) count++;
                return count;
            }
        }

        public bool Pending => NextPendingCallIndex() >= 0;

        bool IsThreatActive
        {
            get
            {
                if (State != null && State.ChaseActive) return true;
                if (stalker == null && !stalkerSearched)
                {
                    stalker = StalkerController.FindMain();
                    stalkerSearched = true;
                }
                if (stalker == null) return false;
                return stalker.CurrentState == StalkerState.Pursue ||
                       stalker.CurrentState == StalkerState.ChaseApproach;
            }
        }

        HeldTool activeTool = HeldTool.Torch;
        HeldTool toolBeforeHandset = HeldTool.Torch;
        bool torchOnBeforeHandset = true;
        bool torchOn = true;
        bool inventory, speaking;
        int answeredMask;
        int activeCallIndex = -1;
        Vector3 insideLanding;
        bool awaitingDescent;
        /// <summary>Where the shipped ringing tone lives, used when no clip is set on the component.</summary>
        const string RingResource = "RoadBack/Mix/Ringtone";

        /// <summary>How loud the ring is before the player's SFX setting.</summary>
        public const float RingVolume = 0.9f;

        /// <summary>
        /// The tone opens with about 1.4 s of dead air before the first ring. Playback starts
        /// past it so the handset is heard at once; the loop keeps the silence afterwards, where
        /// it works as the gap between rings.
        /// </summary>
        public const float RingLeadIn = 1.35f;

        /// <summary>
        /// How far the ring drops out of the way while someone is speaking. It ducks rather than
        /// stopping: a phone does not stop ringing because a voice came on the radio, and
        /// stopping it would rewind the tone back into its dead air.
        /// </summary>
        public const float RingDuck = 0.35f;
        CharacterController motor;
        RoadBackPlayerController driver;
        RoadBackPhoneMap phoneMap;
        StalkerController stalker;
        bool stalkerSearched;
        AudioSource handsetAudio;
        AudioSource ringAudio;
        Coroutine activeCallRoutine;
        GameObject shelfHandsetObject;
        CheckpointSnapshot snapshot;
        Camera carryCamera;
        Vector3 torchRest, handsetRest, axeRest, collarBeamPosition;
        float baseBeamIntensity = 6.8f;
        static Texture2D sharedTorchCookie;
        float framedFov = float.NaN;
        static readonly float ReferenceHalfHeight = Mathf.Tan(35f * Mathf.Deg2Rad);

        public void Configure(GameObject flashlight, GameObject walkie, Light lamp, Renderer led, Renderer lens = null)
        {
            torch = flashlight;
            handset = walkie;
            beam = lamp;
            receiveLed = led;
            torchLens = lens;
        }

        public void CompleteCrawl()
        {
            if (Entered && HasHandset) ClearedCulvert = true;
        }

        void Awake()
        {
            if (callVoiceClips == null || callVoiceClips.Length != Messages.Length)
                callVoiceClips = new AudioClip[Messages.Length];
            handsetAudio = gameObject.AddComponent<AudioSource>();
            handsetAudio.spatialBlend = 0f;
            handsetAudio.playOnAwake = false;

            // The ring gets its own source so it can hold a loop while the handset is free to
            // play the call itself.
            ringAudio = gameObject.AddComponent<AudioSource>();
            ringAudio.spatialBlend = 0f;
            ringAudio.playOnAwake = false;
            ringAudio.loop = true;
            // An unassigned slot falls back to the shipped tone; a clip set in the Inspector wins.
            if (ringClip == null) ringClip = Resources.Load<AudioClip>(RingResource);
            ringAudio.clip = ringClip;
        }

        void Start()
        {
            motor = GetComponent<CharacterController>();
            driver = GetComponent<RoadBackPlayerController>();
            phoneMap = GetComponent<RoadBackPhoneMap>();
            if (driver) carryCamera = driver.PlayerCamera;
            if (torch) torchRest = torch.transform.localPosition;
            if (handset) handsetRest = handset.transform.localPosition;
            if (heldAxe) axeRest = heldAxe.transform.localPosition;
            if (beam)
            {
                collarBeamPosition = beam.transform.localPosition;
                baseBeamIntensity = Mathf.Max(beam.intensity, 6.8f);
                beam.range = Mathf.Max(beam.range, 32f);
                beam.innerSpotAngle = Mathf.Max(beam.innerSpotAngle, 30f);
                beam.spotAngle = Mathf.Max(beam.spotAngle, 60f);
                if (beam.cookie == null) beam.cookie = GetOrCreateTorchCookie();
            }
            if (!GetComponent<WalkieTuner>()) gameObject.AddComponent<WalkieTuner>();
            stalker = StalkerController.FindMain();
            stalkerSearched = true;

            var shelfInteraction = FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include);
            foreach (var yi in shelfInteraction)
            {
                if (yi && yi.Action == YardAction.Handset)
                {
                    shelfHandsetObject = yi.gameObject;
                    if (RoadBackState.IsLastSignalLoop) shelfHandsetObject.SetActive(false);
                    break;
                }
            }

            if (State != null)
            {
                State.CheckpointReached += OnCheckpointReached;
                State.CheckpointRestored += RestoreCheckpointSnapshot;
            }

            SaveCheckpointSnapshot();
            RefreshHands();
        }

        internal static Vector3 FrameHeldItem(Vector3 rest, float fieldOfView)
        {
            // Preserve the grip's distance from the bottom of the view when the vertical FOV changes.
            float halfHeight = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            rest.y -= rest.z * (halfHeight - ReferenceHalfHeight);
            return rest;
        }

        void UpdateCarryFraming()
        {
            if (!carryCamera || Mathf.Approximately(framedFov, carryCamera.fieldOfView)) return;
            framedFov = carryCamera.fieldOfView;
            if (torch) torch.transform.localPosition = FrameHeldItem(torchRest, framedFov);
            if (handset) handset.transform.localPosition = FrameHeldItem(handsetRest, framedFov);
            if (heldAxe) heldAxe.transform.localPosition = FrameHeldItem(axeRest, framedFov);
            PositionBeam();
        }

        void PositionBeam()
        {
            if (!carryCamera || !beam || !torchLens) return;
            beam.transform.localPosition = activeTool == HeldTool.Torch
                ? carryCamera.transform.InverseTransformPoint(torchLens.bounds.center) + Vector3.forward * 0.02f
                : collarBeamPosition;
        }

        void OnDestroy()
        {
            if (State != null)
            {
                State.CheckpointReached -= OnCheckpointReached;
                State.CheckpointRestored -= RestoreCheckpointSnapshot;
            }
        }

        bool IsMilestoneUnlocked(int index)
        {
            if (!HasHandset || State == null) return false;
            return index switch
            {
                0 => true,
                1 => State.FuseCollected,
                2 => State.CableCollected,
                3 => State.RadioRoomLatched,
                _ => false
            };
        }

        public int NextPendingCallIndex()
        {
            for (int i = 0; i < Messages.Length; i++)
            {
                if (IsMilestoneUnlocked(i) && (answeredMask & (1 << i)) == 0)
                    return i;
            }
            return -1;
        }

        public bool IsCallAnswered(int index) => index >= 0 && index < Messages.Length && (answeredMask & (1 << index)) != 0;

        void OnCheckpointReached(RoadBackCheckpoint checkpoint)
        {
            SaveCheckpointSnapshot();
        }

        public void SaveCheckpointSnapshot()
        {
            snapshot = new CheckpointSnapshot
            {
                valid = true,
                hasHandset = HasHandset,
                gateChecked = GateChecked,
                entered = Entered,
                clearedCulvert = ClearedCulvert,
                answeredMask = answeredMask,
                activeTool = speaking ? toolBeforeHandset : activeTool,
                torchOn = speaking ? torchOnBeforeHandset : torchOn,
                hasAxe = HasAxe,
                medkits = Medkits,
                gateOpened = YardGateOpened
            };
        }

        /// <summary>
        /// Whether the handset should be ringing this frame. A waiting call rings until it is
        /// answered, and only a pause stops it: a phone does not go quiet because the Butcher is
        /// about or because someone is talking. Those cases duck it instead, through
        /// <see cref="RingDuck"/>.
        /// </summary>
        public static bool ShouldRing(bool pending, bool answered, RoadBackState state) =>
            pending && !answered && state != null && !state.IsPaused;

        /// <summary>
        /// Starts, ducks or holds the ringing loop. It is paused rather than stopped while the
        /// game is paused, because stopping rewinds the tone into its opening silence and the
        /// next ring would be inaudible.
        /// </summary>
        void UpdateRing(bool ringing, bool ducked)
        {
            if (ringAudio == null || ringAudio.clip == null) return;

            if (!ringing)
            {
                if (ringAudio.isPlaying) ringAudio.Stop();
                return;
            }

            ringAudio.volume = RingVolume * (ducked ? RingDuck : 1f) * RoadBackGraphicsSettings.CurrentSfxVolume;
            if (ringAudio.isPlaying) return;
            ringAudio.Play();
            // Skip the dead air at the head of the clip so the first ring lands immediately.
            if (ringAudio.time < RingLeadIn) ringAudio.time = RingLeadIn;
        }

        public void RestoreCheckpointSnapshot()
        {
            if (activeCallRoutine != null)
            {
                StopCoroutine(activeCallRoutine);
                activeCallRoutine = null;
            }
            if (handsetAudio && handsetAudio.isPlaying) handsetAudio.Stop();
            UpdateRing(false, false);
            speaking = false;
            activeCallIndex = -1;
            Climbing = false;
            awaitingDescent = false;
            if (inventory) Close();

            if (snapshot.valid)
            {
                HasHandset = snapshot.hasHandset;
                GateChecked = snapshot.gateChecked;
                Entered = snapshot.entered;
                ClearedCulvert = snapshot.clearedCulvert;
                answeredMask = snapshot.answeredMask;
                activeTool = snapshot.activeTool;
                torchOn = snapshot.torchOn;
                HasAxe = snapshot.hasAxe;
                Medkits = snapshot.medkits;
                YardGateOpened = snapshot.gateOpened;
                if (shelfHandsetObject) shelfHandsetObject.SetActive(!HasHandset && !RoadBackState.IsLastSignalLoop);
                foreach (var pickup in FindObjectsByType<AxePickupInteractable>(FindObjectsInactive.Include)) pickup.SetTaken(HasAxe);
                foreach (var chain in FindObjectsByType<YardChainInteractable>(FindObjectsInactive.Include)) chain.SetOpen(YardGateOpened);
            }
            RefreshHands();
        }

        public void InspectGate()
        {
            if (!State || !State.RoadReturned || Entered) return;
            GateChecked = true;
            State.AddCaption("[The chain draws tight. The padlock holds.]");
            RoadBackVoicePlayer.Instance?.TriggerGateInspect();
            State.SetObjective("Find another way inside");
        }

        public void StartClimb(Vector3 mount, Vector3 crest, Vector3 top)
        {
            if (GateChecked && !Entered && !Climbing && !awaitingDescent)
                StartCoroutine(Climb(mount, crest, top));
        }

        IEnumerator Climb(Vector3 mount, Vector3 crest, Vector3 top)
        {
            if (inventory) Close();
            Climbing = true;
            RefreshHands();
            if (!motor) motor = GetComponent<CharacterController>();
            if (!driver) driver = GetComponent<RoadBackPlayerController>();
            if (motor) motor.enabled = false;

            Vector3 start = transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 2.6f)
            {
                if (t < 0.15f) transform.position = Vector3.Lerp(start, mount, t / 0.15f);
                else if (t < 0.8f) transform.position = Vector3.Lerp(mount, crest, (t - 0.15f) / 0.65f);
                else transform.position = Vector3.Lerp(crest, top, (t - 0.8f) / 0.2f);
                yield return null;
            }

            if (driver) driver.TeleportTo(top, 0f);
            else
            {
                transform.position = top;
                if (motor) motor.enabled = true;
            }

            Climbing = false;
            insideLanding = top;
            awaitingDescent = true;
            RefreshHands();
            State?.SetObjective("Jump down and check the maintenance bench.");
        }

        bool phoneWasShown;

        void Update()
        {
            bool phoneShown = phoneMap && phoneMap.Shown;
            if (phoneShown != phoneWasShown)
            {
                phoneWasShown = phoneShown;
                RefreshHands();
            }

            if (!State) return;
            if (!motor) motor = GetComponent<CharacterController>();

            bool canAlert = Pending && !speaking && !IsThreatActive && !Climbing;
            if (receiveLed)
            {
                receiveLed.enabled = Pending && (State.ReduceCameraMotion || Mathf.Repeat(Time.unscaledTime, 1.5f) < 0.65f);
            }

            // RB-05: Compensate flashlight intensity on Low preset (HDR & bloom off) so dark roads & clues stay crisp.
            if (beam != null)
            {
                float targetIntensity = RoadBackGraphicsSettings.IsLowTierActive ? baseBeamIntensity * 1.38f : baseBeamIntensity;
                if (!Mathf.Approximately(beam.intensity, targetIntensity))
                    beam.intensity = targetIntensity;
            }

            // The handset rings for as long as the call is waiting, and stops the moment it is
            // answered. The clip carries its own pauses between rings, so it simply loops.
            // It also holds off while a voice line is playing, so the ring never talks over it (RB-04).
            // The ring follows the call itself, not the alert conditions the LED uses: it is the
            // phone ringing, so it keeps ringing until the call is taken. A voice line or the
            // Butcher ducks it out of the way rather than silencing it.
            UpdateRing(ShouldRing(Pending, speaking, State),
                       RoadBackVoicePlayer.IsAnyVoicePlaying || IsThreatActive || State.IsInModalPanel);

            // Handle landing inside the yard OR recovering cleanly if player drops back outside!
            if (awaitingDescent && motor && motor.isGrounded)
            {
                if (transform.position.z > insideLanding.z + 0.4f && transform.position.y < insideLanding.y - 1.0f)
                {
                    awaitingDescent = false;
                    Entered = true;
                    if (!RoadBackState.IsLastSignalLoop)
                    {
                        State.ReachCampCheckpoint();
                        State.SetObjective("Take the flashing handset on the bench.");
                    }
                    else
                    {
                        RoadBackVoicePlayer.Instance?.EnqueueDialogue("vo_l2_camp_skip", "YOU",
                            "No need to search the camp. The spare battery is under the tarp by the wreck.",
                            DialogueAudioTone.PlayerThought, cooldownSeconds: 10f);
                    }
                }
                else if (transform.position.z < insideLanding.z - 0.55f && transform.position.y < insideLanding.y - 1.0f)
                {
                    // Player stepped back down to the outside ground — never soft-lock the ladder!
                    awaitingDescent = false;
                    State.AddCaption("[Back outside the wall. Climb the maintenance ladder to enter the yard.]", 3.4f);
                    State.SetObjective("Find another way inside");
                }
            }

            if (inventory && (State.IsTransitioning || IsThreatActive || State.EndingPlayed))
                Close();
        }

        public bool TakeHandset()
        {
            if (!Entered || HasHandset || !State || RoadBackState.IsLastSignalLoop) return false;
            HasHandset = true;
            RoadBackAudio.Instance?.PlayEquip();
            State.AddCaption("[Picked up walkie handset. Press R to raise/tune, Tab to answer.]", 4.2f);
            var hud = FindAnyObjectByType<RoadBackHUD>();
            hud?.ShowToast("Walkie-Talkie acquired! Press [Tab] to answer, or [R] to tune.", 5.0f);
            RoadBackVoicePlayer.Instance?.EnqueueDialogue("vo_handset_pickup", "YOU",
                "Got the forestry walkie. Its call light is blinking. Let's answer it.",
                DialogueAudioTone.PlayerThought, cooldownSeconds: 10f);
            State.SetObjective("Answer the flashing handset [Tab].");
            SaveCheckpointSnapshot();
            StartExamine();
            return true;
        }

        private static Texture2D GetOrCreateTorchCookie()
        {
            if (sharedTorchCookie != null) return sharedTorchCookie;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "FWF_TorchLedCookie",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp bright LED center + warm smooth outer spill, zero hard edge clipping
                    float core = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((r - 0.16f) / 0.34f));
                    float spill = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((r - 0.36f) / 0.58f)) * 0.42f;
                    float val = Mathf.Clamp01(Mathf.Max(core, spill));
                    if (r >= 0.96f) val = 0f;
                    pixels[y * size + x] = new Color(val, val, val, val);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, makeNoLongerReadable: true);
            sharedTorchCookie = tex;
            return tex;
        }

        internal void ReceiveJeepRadio()
        {
            if (!State || !RoadBackState.IsLastSignalLoop || !State.HasJeepRadio) return;
            HasHandset = true;
            // The pickup call describes the forestry handset. All later calls still use their normal milestones.
            answeredMask |= 1;
            if (shelfHandsetObject) shelfHandsetObject.SetActive(false);
            RefreshHands();
            SaveCheckpointSnapshot();
        }

        public void ConfigureAxe(HeldAxe axe) => heldAxe = axe;

        /// <summary>Picks a medic pack up off the ground and into the kit.</summary>
        public void TakeMedkit()
        {
            Medkits++;
            SaveCheckpointSnapshot();
        }

        /// <summary>
        /// Spends one medic pack and fills the health bar. False when there is nothing to spend or
        /// nothing to heal, so a full-health player cannot waste one.
        /// </summary>
        public bool UseMedkit()
        {
            var state = State;
            if (Medkits <= 0 || state == null || state.Health >= RoadBackState.MaxHealth) return false;
            Medkits--;
            state.RestoreHealth();
            SaveCheckpointSnapshot();
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("Patched up. The bar is full again.", 3f);
            return true;
        }

        public void TakeAxe()
        {
            HasAxe = true;
            foreach (var pickup in FindObjectsByType<AxePickupInteractable>(FindObjectsInactive.Include)) pickup.SetTaken(true);
            EquipAxe();
            SaveCheckpointSnapshot();
        }

        public void EquipAxe()
        {
            if (!HasAxe) return;
            EquipTool(HeldTool.Axe);
            RefreshHands();
        }

        /// <summary>One blow. It lands on the yard chain if you are close to it and facing it.</summary>
        public bool SwingAxe()
        {
            if (activeTool != HeldTool.Axe || !heldAxe || Climbing) return false;
            var chainAtSwing = FindAnyObjectByType<YardChainInteractable>();
            bool timedHit = chainAtSwing == null || chainAtSwing.InSweetSpot;
            return heldAxe.Play(() =>
            {
                var eye = Camera.main;
                var chain = FindAnyObjectByType<YardChainInteractable>();
                if (eye && chain && !chain.IsOpen && chain.InReach(eye.transform)) chain.Strike(timedHit);
            });
        }

        public void OpenYardGate()
        {
            YardGateOpened = true;
            EquipTorch(); // the job is done, so the torch comes back up
            SaveCheckpointSnapshot();
        }

        private void EquipTool(HeldTool tool)
        {
            if (activeTool == tool) return;
            activeTool = tool;
            RoadBackAudio.Instance?.PlayEquip();
        }

        public void EquipTorch()
        {
            EquipTool(HeldTool.Torch);
            RefreshHands();
        }

        public void StowTorch()
        {
            if (activeTool == HeldTool.Torch) activeTool = HeldTool.None;
            RefreshHands();
        }

        public void ToggleTorch()
        {
            if (activeTool != HeldTool.Torch)
            {
                EquipTool(HeldTool.Torch);
                torchOn = true;
            }
            else
            {
                torchOn = !torchOn;
            }
            RefreshHands();
        }

        public void SelectHandset()
        {
            if (!HasHandset) return;
            if (activeTool != HeldTool.Handset)
            {
                toolBeforeHandset = activeTool;
                torchOnBeforeHandset = torchOn;
            }
            EquipTool(HeldTool.Handset);
            RefreshHands();
        }

        public void StowHandset()
        {
            if (activeTool == HeldTool.Handset && !speaking)
            {
                activeTool = toolBeforeHandset;
                torchOn = torchOnBeforeHandset;
                RefreshHands();
            }
        }

        /// <summary>The walkie is held up on the left in place of the torch: you can listen or see, not both.</summary>
        public void ToggleWalkie()
        {
            if (activeTool == HeldTool.Handset) StowHandset();
            else if (HasHandset)
            {
                if (phoneMap && phoneMap.Raised) phoneMap.Toggle(); // one thing in the left hand
                SelectHandset();
            }
        }

        public void TogglePhone()
        {
            if (!phoneMap) return;
            phoneMap.Toggle();
            if (phoneMap.Raised) StowHandset();
            RefreshHands();
        }

        public bool ProcessInput()
        {
            if (!State) return false;
            var kb = Keyboard.current;
            if (inventory)
            {
                if (kb != null && (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) Close();
                return true;
            }
            if (Climbing) return !State.IsPaused;
            if (State.IsPaused || State.IsInModalPanel || State.IsTransitioning || State.EndingPlayed || State.IsInStartFlow) return false;
            if (kb != null && kb.mKey.wasPressedThisFrame) TogglePhone();
            if (kb != null && kb.rKey.wasPressedThisFrame) ToggleWalkie();
            if (!IsThreatActive && kb != null && kb.tabKey.wasPressedThisFrame)
            {
                inventory = true;
                State.SetModalPanelOpen(true);
                return true;
            }
            if (activeTool == HeldTool.Axe && heldAxe != null && !heldAxe.Swinging && Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    axeCharging = true;
                    axeChargeTime = 0f;
                }
                else if (axeCharging && Mouse.current.leftButton.isPressed)
                {
                    axeChargeTime += Time.deltaTime;
                    heldAxe.SetHoldCharge(Mathf.Clamp01(axeChargeTime / 0.28f));
                }
                else if (axeCharging && !Mouse.current.leftButton.isPressed)
                {
                    axeCharging = false;
                    axeChargeTime = 0f;
                    SwingAxe();
                }
            }
            else if (axeCharging)
            {
                axeCharging = false;
                axeChargeTime = 0f;
                if (heldAxe != null) heldAxe.SetHoldCharge(0f);
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            {
                if (activeTool == HeldTool.Handset)
                {
                    Answer();
                }
                else if (activeTool == HeldTool.Torch)
                {
                    torchOn = !torchOn;
                    RefreshHands();
                }
            }
            return false;
        }

        public bool Answer()
        {
            int nextIndex = NextPendingCallIndex();
            if (nextIndex < 0 || speaking || Climbing || !State || IsThreatActive || State.IsTransitioning || State.EndingPlayed)
                return false;
            if (inventory) Close();
            // Mark answered immediately for synchronous state queries; snapshot only updates at call completion
            // so capturing mid-call cleanly rolls answeredMask back to pending!
            answeredMask |= (1 << nextIndex);
            activeCallRoutine = StartCoroutine(PlayCall(nextIndex, isReplay: false));
            return true;
        }

        public bool ReplayCall(int index)
        {
            if (!IsCallAnswered(index) || speaking || Climbing || !State || IsThreatActive || State.IsTransitioning || State.EndingPlayed)
                return false;
            if (inventory) Close();
            activeCallRoutine = StartCoroutine(PlayCall(index, isReplay: true));
            return true;
        }

        IEnumerator PlayCall(int index, bool isReplay)
        {
            if (activeTool != HeldTool.Handset)
            {
                toolBeforeHandset = activeTool;
                torchOnBeforeHandset = torchOn;
            }
            speaking = true;
            activeCallIndex = index;
            activeTool = HeldTool.Handset;
            RefreshHands();

            if (RoadBackAudio.Instance)
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.55f);

            var lines = Messages[index].Split('|');
            var lineIds = index >= 0 && index < CallLineClipIds.Length ? CallLineClipIds[index] : null;
            var voicePlayer = RoadBackVoicePlayer.Instance;
            bool hasCustomSingleClip = callVoiceClips != null && index >= 0 && index < callVoiceClips.Length && callVoiceClips[index] != null;

            if (hasCustomSingleClip && handsetAudio != null)
            {
                handsetAudio.clip = callVoiceClips[index];
                handsetAudio.Play();
            }

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                while (State != null && (State.IsTransitioning || State.IsInModalPanel || State.IsPaused || IsThreatActive || Climbing))
                    yield return null;
                if (!State) yield break;

                string captionText = "Your voice (handset)  ·  " + lines[lineIdx];
                string clipId = !hasCustomSingleClip && lineIds != null && lineIdx < lineIds.Length ? lineIds[lineIdx] : null;

                if (voicePlayer != null && !string.IsNullOrEmpty(clipId))
                {
                    // Route strictly through RoadBackVoicePlayer so every line finishes completely before the next begins.
                    bool lineDone = false;
                    bool enqueued = voicePlayer.EnqueueCaptionLine(clipId, captionText, playRadioClicks: true, onCompleted: () => lineDone = true);
                    if (enqueued)
                    {
                        while (!lineDone)
                        {
                            if (!State) yield break;
                            yield return null;
                        }
                        continue;
                    }
                }

                State.AddCaption(captionText, 5.0f);
                float elapsed = 0f;
                while (elapsed < 4.4f)
                {
                    if (State != null && !State.IsPaused && !State.IsTransitioning && !IsThreatActive && !State.IsInModalPanel && !Climbing)
                        elapsed += Time.deltaTime;
                    yield return null;
                }
            }

            if (!isReplay && State != null)
            {
                if (index == 0)
                {
                    if (!State.FuseCollected)
                        State.SetObjective("Find the fuse crate using the tag and walkie [R].");
                    voicePlayer?.TriggerOwnVoiceRealization();
                }
                else if (index == 1 && !State.CableCollected)
                    State.SetObjective("Scout the far bank from the lookout.");
                else if (index == 2 && !State.GeneratorRunning && !State.CableInstalled)
                    State.SetObjective("Take the service gate to the pump yard.");
                else if (index == 3 && !State.SosAcknowledged)
                {
                    if (!State.NeedsJeepRadio)
                        State.SetObjective("Tune the desk radio to the rescue band.");
                    else if (State.JeepParts == JeepPartsStage.NoBattery)
                        State.SetObjective("Grab the car battery inside for the Jeep.");
                }
                SaveCheckpointSnapshot();
            }

            if (RoadBackAudio.Instance)
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.45f, 0.9f);

            activeCallIndex = -1;
            speaking = false;
            activeCallRoutine = null;
            // Stowing the handset after the call returns the previously equipped tool & torch setting!
            activeTool = toolBeforeHandset;
            torchOn = torchOnBeforeHandset;
            RefreshHands();
        }

        private bool handsStowed;

        internal void SetHandsStowed(bool stowed)
        {
            handsStowed = stowed;
            RefreshHands();
        }

        void RefreshHands()
        {
            bool showTorch = !handsStowed && !Climbing && activeTool == HeldTool.Torch;
            // The phone shares the left hand, so the walkie model hides while the phone is up.
            bool showHandset = !handsStowed && !Climbing && activeTool == HeldTool.Handset && !(phoneMap && phoneMap.Shown);
            bool showAxe = !handsStowed && !Climbing && activeTool == HeldTool.Axe;
            if (torch) torch.SetActive(showTorch);
            if (heldAxe) heldAxe.gameObject.SetActive(showAxe);
            // The torch clips to your collar while both hands swing the axe; only the walkie takes the light away.
            if (beam) beam.enabled = (showTorch || showAxe) && torchOn;
            PositionBeam();
            if (handset) handset.SetActive(showHandset || (Examining && !handsStowed && !Climbing));
        }

        void Close()
        {
            inventory = false;
            if (State) State.SetModalPanelOpen(false);
        }

    }
}
