using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    public enum HeldTool
    {
        None,
        Torch,
        Handset
    }

    public sealed class RoadBackFieldKit : MonoBehaviour
    {
        [SerializeField] GameObject torch, handset;
        [SerializeField] Light beam;
        [SerializeField] Renderer receiveLed;

        [Header("Optional Handset Audio (leave empty for silent captioned mode)")]
        [SerializeField] AudioClip ringClip;
        [SerializeField] AudioClip[] callVoiceClips = new AudioClip[4];

        static readonly string[] Titles = { "Empty tray", "The far bank", "Pump yard", "Double pulse" };
        static readonly string[] Messages =
        {
            "I know what you're looking for. The tray was empty when I got here, too.|Find the station fuse. Dispatch has a transmitter that can reach the road.",
            "When the rain hits the roof, watch the far bank.|He always comes back to the beam. Get to the lookout.",
            "Take the service gate. The pump yard has the generator.|Get power back to dispatch.",
            "My log is on the desk. Match the double pulse, then send.|If someone else answers, listen to them."
        };
        const string RescueDirectionsText = "Station Three, we hear you. Climb the relay tower past Checkpoint 3 and light the beacon.";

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
        }

        RoadBackState State => RoadBackState.Instance;
        public bool HasHandset { get; private set; }
        public bool GateChecked { get; private set; }
        public bool Entered { get; private set; }
        public bool Climbing { get; private set; }
        public bool AwaitingDescent => awaitingDescent;
        public bool ClearedCulvert { get; private set; }
        public HeldTool ActiveTool => activeTool;
        public bool TorchOn => torchOn;
        public bool IsInventoryOpen => inventory;
        public bool IsSpeaking => speaking;
        public AudioClip RingClip => ringClip;
        public AudioClip[] CallVoiceClips => callVoiceClips;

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
                    stalker = FindAnyObjectByType<StalkerController>();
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
        int selectedTranscript = -1;
        bool showRescueTranscript;
        bool showObjectiveLog;
        ClueRecord? selectedNote;
        Vector2 scroll;
        Vector3 insideLanding;
        bool awaitingDescent;
        float ringCooldown;
        CharacterController motor;
        RoadBackPlayerController driver;
        StalkerController stalker;
        bool stalkerSearched;
        AudioSource handsetAudio;
        Coroutine activeCallRoutine;
        GameObject shelfHandsetObject;
        CheckpointSnapshot snapshot;

        public void Configure(GameObject flashlight, GameObject walkie, Light lamp, Renderer led)
        {
            torch = flashlight;
            handset = walkie;
            beam = lamp;
            receiveLed = led;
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
        }

        void Start()
        {
            motor = GetComponent<CharacterController>();
            driver = GetComponent<RoadBackPlayerController>();
            stalker = FindAnyObjectByType<StalkerController>();
            stalkerSearched = true;

            var shelfInteraction = FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include);
            foreach (var yi in shelfInteraction)
            {
                if (yi && yi.Action == YardAction.Handset)
                {
                    shelfHandsetObject = yi.gameObject;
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
                torchOn = speaking ? torchOnBeforeHandset : torchOn
            };
        }

        public void RestoreCheckpointSnapshot()
        {
            if (activeCallRoutine != null)
            {
                StopCoroutine(activeCallRoutine);
                activeCallRoutine = null;
            }
            if (handsetAudio && handsetAudio.isPlaying) handsetAudio.Stop();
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
                if (shelfHandsetObject) shelfHandsetObject.SetActive(!HasHandset);
            }
            RefreshHands();
        }

        public void InspectGate()
        {
            if (!State || !State.RoadReturned || Entered) return;
            GateChecked = true;
            State.AddCaption("[The chain draws tight. The padlock holds.]");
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
            State?.SetObjective("Jump down into the yard. Check the maintenance bench for a battery.");
        }

        void Update()
        {
            if (!State) return;
            if (!motor) motor = GetComponent<CharacterController>();

            bool canAlert = Pending && !speaking && !IsThreatActive && !Climbing;
            if (receiveLed)
            {
                receiveLed.enabled = Pending && (State.ReduceCameraMotion || Mathf.Repeat(Time.unscaledTime, 1.5f) < 0.65f);
            }

            // Optional ring audio slot (safely skipped when ringClip is unassigned)
            if (canAlert && ringClip != null && handsetAudio != null && !State.IsPaused && !State.IsInModalPanel)
            {
                ringCooldown -= Time.unscaledDeltaTime;
                if (ringCooldown <= 0f)
                {
                    handsetAudio.PlayOneShot(ringClip, 0.55f);
                    ringCooldown = 4.5f;
                }
            }
            else if (!canAlert)
            {
                ringCooldown = 0.5f;
            }

            // Handle landing inside the yard OR recovering cleanly if player drops back outside!
            if (awaitingDescent && motor && motor.isGrounded)
            {
                if (transform.position.z > insideLanding.z + 0.4f && transform.position.y < insideLanding.y - 1.0f)
                {
                    awaitingDescent = false;
                    Entered = true;
                    State.ReachCampCheckpoint();
                    State.SetObjective("Search the empty battery bay on the maintenance bench.");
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
            if (!Entered || HasHandset || !State) return false;
            HasHandset = true;
            if (RoadBackAudio.Instance)
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.InteractChimeClip, 0.5f);
            State.AddCaption("[Picked up forestry handset. Its receive light is blinking.]", 3.6f);
            State.SetObjective("The handset is flashing. Open inventory with Tab, select the walkie and click Answer.");
            SaveCheckpointSnapshot();
            return true;
        }

        public void EquipTorch()
        {
            activeTool = HeldTool.Torch;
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
                activeTool = HeldTool.Torch;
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
            activeTool = HeldTool.Handset;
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
            if (!IsThreatActive && kb != null && kb.tabKey.wasPressedThisFrame)
            {
                inventory = true;
                State.SetModalPanelOpen(true);
                return true;
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            {
                if (activeTool == HeldTool.Handset)
                {
                    if (!Answer() && !speaking)
                        StowHandset();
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

            // Optional recorded voice clip slot (empty by default; safe when null!)
            if (callVoiceClips != null && index >= 0 && index < callVoiceClips.Length && callVoiceClips[index] != null && handsetAudio != null)
            {
                handsetAudio.clip = callVoiceClips[index];
                handsetAudio.Play();
            }

            foreach (var line in Messages[index].Split('|'))
            {
                while (State != null && (State.IsTransitioning || State.IsInModalPanel || State.IsPaused || IsThreatActive || Climbing))
                    yield return null;
                if (!State) yield break;
                State.AddCaption("Your voice (handset)  ·  " + line, 5.0f);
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
                if (index == 0 && !State.FuseCollected)
                    State.SetObjective("Match the maintenance tag to a camp crate and recover the fuse.");
                else if (index == 1 && !State.CableCollected)
                    State.SetObjective("Observe the far bank from the lookout. Reach the cable store.");
                else if (index == 2 && !State.GeneratorRunning && !State.CableInstalled)
                    State.SetObjective("Take the service gate and restore power at the pump yard generator.");
                else if (index == 3 && !State.SosAcknowledged)
                    State.SetObjective("Read the dispatch log and transmit on the double pulse.");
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

        void RefreshHands()
        {
            bool showTorch = !Climbing && activeTool == HeldTool.Torch;
            bool showHandset = !Climbing && activeTool == HeldTool.Handset;
            if (torch) torch.SetActive(showTorch);
            if (beam) beam.enabled = showTorch && torchOn;
            if (handset) handset.SetActive(showHandset);
        }

        void Close()
        {
            inventory = false;
            selectedTranscript = -1;
            showRescueTranscript = false;
            showObjectiveLog = false;
            selectedNote = null;
            if (State) State.SetModalPanelOpen(false);
        }

        void OnGUI()
        {
            if (!State || State.IsTransitioning || State.EndingPlayed || State.IsPaused || State.IsInStartFlow) return;
            if (!inventory)
            {
                if (State.IsInModalPanel || Climbing || IsThreatActive) return;
                // Positioned bottom-right so it NEVER overlaps the bottom-left Stamina bar or Crouch badge!
                Rect badge = new Rect(Screen.width - 266f, Screen.height - 48f, 250f, 32f);
                if (Pending && !speaking)
                {
                    bool blink = State.ReduceCameraMotion || Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.65f;
                    Color prev = GUI.color;
                    GUI.color = blink ? new Color(1f, 0.78f, 0.35f, 1f) : new Color(0.8f, 0.8f, 0.8f, 0.9f);
                    GUI.Box(badge, blink ? "●  INCOMING CALL   [Tab]" : "○  INCOMING CALL   [Tab]");
                    GUI.color = prev;
                }
                else
                {
                    string toolLabel = activeTool switch
                    {
                        HeldTool.Torch => torchOn ? "Torch ON" : "Torch OFF",
                        HeldTool.Handset => "Handset",
                        _ => "Hands free"
                    };
                    GUI.Box(badge, $"[Tab]  Field kit  ·  {toolLabel}");
                }
                return;
            }

            // Defer mutations until AFTER GUILayout.EndArea() to guarantee zero Layout/Repaint mismatches!
            int deferredAction = 0; // 1=equipTorch, 2=stowTorch, 3=selectHandset, 4=stowHandset, 5=answer, 6=close, 7=replayCall, 8=replayRescue
            int deferredReplayIdx = -1;

            GUI.depth = -8;
            float w = Mathf.Min(540f, Screen.width - 24f);
            float h = Mathf.Min(540f, Screen.height - 24f);
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h), GUI.skin.window);
            GUILayout.Label("FIELD KIT     /     FORESTRY DISTRICT 3");
            scroll = GUILayout.BeginScrollView(scroll);

            // --- TOOLS ---
            GUILayout.Label("TOOLS");
            GUILayout.BeginHorizontal();
            if (activeTool == HeldTool.Torch)
            {
                if (GUILayout.Button($"Inspection torch (Equipped · {(torchOn ? "ON" : "OFF")})  —  Stow")) deferredAction = 2;
            }
            else
            {
                if (GUILayout.Button("Inspection torch  —  Equip")) deferredAction = 1;
            }
            GUILayout.EndHorizontal();

            if (HasHandset)
            {
                GUILayout.BeginHorizontal();
                if (activeTool == HeldTool.Handset)
                {
                    if (GUILayout.Button("Forestry handset (Selected)  —  Stow")) deferredAction = 4;
                }
                else
                {
                    if (GUILayout.Button(Pending ? "● Forestry handset (Flashing)  —  Select" : "Forestry handset  —  Select")) deferredAction = 3;
                }
                GUILayout.EndHorizontal();

                if (Pending && !speaking)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(1f, 0.84f, 0.42f, 1f);
                    if (GUILayout.Button("●  ANSWER WAITING CALL")) deferredAction = 5;
                    GUI.color = prev;
                }
            }

            // --- CARRIED PARTS ---
            GUILayout.Space(6);
            GUILayout.Label("PARTS");
            bool anyPart = false;
            if (State.FuseCollected && !State.FuseInstalled) { GUILayout.Label("  ·  Station fuse (carried)"); anyPart = true; }
            if (State.CableCollected && !State.CableInstalled) { GUILayout.Label("  ·  Heavy power cable (carried)"); anyPart = true; }
            if (!anyPart) GUILayout.Label("  ·  None carried");

            // --- CALL LOG & REPLAY ---
            if (Answered > 0 || State.SosAcknowledged)
            {
                GUILayout.Space(6);
                GUILayout.Label("CALL LOG");
                for (int i = 0; i < Messages.Length; i++)
                {
                    if (!IsCallAnswered(i)) continue;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Read  /  " + Titles[i]))
                    {
                        selectedTranscript = i;
                        showRescueTranscript = false;
                        showObjectiveLog = false;
                        selectedNote = null;
                    }
                    if (!speaking && GUILayout.Button("Replay", GUILayout.Width(74)))
                    {
                        deferredAction = 7;
                        deferredReplayIdx = i;
                    }
                    GUILayout.EndHorizontal();
                }

                if (State.SosAcknowledged)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Read  /  Rescue Operator (Checkpoint 3)"))
                    {
                        showRescueTranscript = true;
                        selectedTranscript = -1;
                        showObjectiveLog = false;
                        selectedNote = null;
                    }
                    if (GUILayout.Button("Repeat", GUILayout.Width(74)))
                    {
                        deferredAction = 8;
                    }
                    GUILayout.EndHorizontal();
                }
            }

            // --- FIELD NOTES ---
            if (State.DiscoveredClues.Count > 0)
            {
                GUILayout.Space(6);
                GUILayout.Label("FIELD NOTES");
                foreach (var clue in State.DiscoveredClues)
                {
                    if (GUILayout.Button("Note  /  " + clue.Title))
                    {
                        selectedNote = clue;
                        selectedTranscript = -1;
                        showRescueTranscript = false;
                        showObjectiveLog = false;
                    }
                }
            }

            // --- OBJECTIVE LOG ---
            GUILayout.Space(6);
            if (GUILayout.Button(showObjectiveLog ? "Hide Objective Log" : "Objective Log"))
            {
                showObjectiveLog = !showObjectiveLog;
                if (showObjectiveLog)
                {
                    selectedTranscript = -1;
                    showRescueTranscript = false;
                    selectedNote = null;
                }
            }

            // --- READER PANE ---
            if (selectedTranscript >= 0)
            {
                GUILayout.Space(8);
                GUILayout.Label("Your voice (handset)  ·  " + Titles[selectedTranscript]);
                GUILayout.Box(Messages[selectedTranscript].Replace("|", "\n"));
            }
            else if (showRescueTranscript)
            {
                GUILayout.Space(8);
                GUILayout.Label("Rescue operator  ·  Emergency Channel");
                GUILayout.Box(RescueDirectionsText);
            }
            else if (selectedNote.HasValue)
            {
                var c = selectedNote.Value;
                GUILayout.Space(8);
                GUILayout.Label(c.Title);
                if (!string.IsNullOrEmpty(c.RightBody))
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Box(c.Body, GUILayout.Width((w - 52f) * 0.5f));
                    GUILayout.Box(c.RightBody, GUILayout.Width((w - 52f) * 0.5f));
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.Box(c.Body);
                }
            }
            else if (showObjectiveLog)
            {
                GUILayout.Space(8);
                GUILayout.Label("OBJECTIVE LOG");
                for (int i = State.ObjectiveHistory.Count - 1; i >= 0; i--)
                {
                    string prefix = i == State.ObjectiveHistory.Count - 1 ? "▶ " : "✓ ";
                    GUILayout.Label(prefix + State.ObjectiveHistory[i]);
                }
            }

            GUILayout.EndScrollView();
            if (GUILayout.Button("Close   [Tab / Esc]")) deferredAction = 6;
            GUILayout.EndArea();

            switch (deferredAction)
            {
                case 1: EquipTorch(); Close(); break;
                case 2: StowTorch(); Close(); break;
                case 3: SelectHandset(); break; // Stay open so player can immediately click Answer!
                case 4: StowHandset(); Close(); break;
                case 5: Answer(); break;
                case 6: Close(); break;
                case 7: ReplayCall(deferredReplayIdx); break;
                case 8:
                    State.AddCaption("Rescue operator  ·  " + RescueDirectionsText, 4.8f);
                    Close();
                    break;
            }
        }
    }
}
