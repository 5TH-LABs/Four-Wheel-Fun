using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>
    /// Live-world 3D diegetic inspection & interaction rig attached in front of Camera.main.
    /// Replaces flat UI modal panels/sliders with real clickable, animated, weathered PBR 3D props
    /// lit by a warm inspection torch while the stormy world and Butcher remain 100% live behind it.
    /// </summary>
    public sealed class RoadBack3DWorkbench : MonoBehaviour
    {
        public enum Mode
        {
            None,
            Crate,
            Generator,
            DispatchRadio,
            TornNote,
            JeepBattery,
            JeepRadioBolts
        }

        private const float StageDistance = 0.50f;
        private const float WorkbenchNearClip = 0.04f;

        private Mode mode = Mode.None;
        private int openedFrame;
        private Camera hostCamera;
        private float savedNearClip = 0.1f;
        private RoadBackFieldKit fieldKit;
        private GameObject stageRoot;
        private GameObject propRoot;
        private RoadBackWorkbenchPart hoveredPart;
        private readonly RaycastHit[] rayHits = new RaycastHit[16];

        // Diegetic bottom hint text (surfaced as a minimal single-line HUD strip, never a flat modal panel)
        public bool IsOpen => mode != Mode.None;
        public Mode ActiveMode => mode;
        public string PrimaryHint { get; private set; } = "";
        public string StatusHint { get; private set; } = "";
        public string HoverHint => hoveredPart != null ? hoveredPart.HoverHint : "";

        // ---- Mode: Camp Crate (RotaryPadlock + RustedPryBar) ----
        private CampCrateInteractable activeCrate;
        private GameObject padlockModel;
        private Transform padlockDial;
        private Transform padlockShackle;
        private Quaternion padlockDialBaseRot = Quaternion.identity;
        private Quaternion shackleClosedRot;
        private Vector3 shackleClosedPos;
        private float padlockDialAngle;
        private float shackleOpenLerp;
        private float shackleJiggleTimer;
        private float dialRepeatTimer;
        private GameObject pryAssembly;
        private Transform pryBarTransform;
        private Transform pryLidTransform;
        private float prySparkCooldown;
        private bool pointerHoldingAction;

        // ---- Mode: Generator Breaker Box ----
        private GeneratorPanelController activeGenerator;
        private Transform genAmmeterNeedle;
        private Transform genYardBreaker;
        private Transform genDispatchBreaker;
        private readonly Transform[] genLoadBreakers = new Transform[5];
        private Quaternion genAmmeterBaseRot = Quaternion.identity;
        private Quaternion genYardBaseRot = Quaternion.identity;
        private Quaternion genDispatchBaseRot = Quaternion.identity;
        private readonly Quaternion[] genLoadBaseRots = new Quaternion[5];
        private Quaternion genStartBaseRot = Quaternion.identity;
        private readonly Renderer[] genLoadLamps = new Renderer[5];
        private Renderer genYardLamp;
        private Renderer genDispatchLamp;
        private Transform genStartLever;
        private float genAmmeterCurrentDeg = 56f;

        // ---- Mode: Dispatch Shortwave Radio ----
        private RadioDeskInteractable activeRadioDesk;
        private Transform radioDialNeedle;
        private Transform radioVuNeedle;
        private Transform radioFreqKnob;
        private Transform radioGainKnob;
        private Quaternion radioVuBaseRot = Quaternion.identity;
        private Quaternion radioFreqBaseRot = Quaternion.identity;
        private Quaternion radioGainBaseRot = Quaternion.identity;
        private Transform radioPttKey;
        private Renderer radioAmberLamp;
        private Renderer radioGreenLamp;
        private Vector3 radioNeedleBasePos;
        private Vector3 radioPttBasePos;
        private float radioPttPressTimer;
        private float radioVuAngle = 42f;
        private bool draggingFreqKnob;
        private bool draggingGainKnob;

        // ---- Mode: 3D Torn-Note Paper Match ----
        private Transform noteLeftHalf;
        private Transform noteRightHalf;
        private Vector3 noteRightBasePos;
        private Quaternion noteRightBaseRot = Quaternion.identity;
        private float noteOffsetY = 0.036f;
        private float noteTiltDeg = -14f;
        private bool noteMatched;
        private Action onNoteMatchedCallback;

        // ---- Mode: Loop 2 Jeep Battery & Clamps ----
        private JeepBatteryWiringLogic batteryLogic;
        private Vector3 jeepActionWorldPos;
        private Action onJeepComplete;
        private Transform clampRed;
        private Transform clampBlack;
        private Transform terminalPos;
        private Transform terminalNeg;
        private Vector3 clampRedRestPos;
        private Vector3 clampBlackRestPos;
        private int selectedClamp; // 0 = none, 1 = red, 2 = black
        private Renderer batteryIsolatorLamp;

        // ---- Mode: Loop 2 Jeep Radio Bolts & Box Wrench ----
        private JeepRadioBoltsLogic boltsLogic;
        private readonly Transform[] jeepBolts = new Transform[JeepRadioBoltsLogic.BoltCount];
        private readonly Vector3[] jeepBoltBasePos = new Vector3[JeepRadioBoltsLogic.BoltCount];
        private readonly Quaternion[] jeepBoltBaseRot = new Quaternion[JeepRadioBoltsLogic.BoltCount];
        private Transform jeepCabRadioBody;
        private Vector3 jeepCabRadioBasePos;
        private Transform steelWrench;
        private float wrenchAngle;
        private float boltSparkCooldown;
        private bool extractingRadio;
        private float radioExtractLerp;

        public void OpenCrate(CampCrateInteractable crate)
        {
            if (crate == null || crate.LockLogic == null) return;
            BeginStage(Mode.Crate);
            activeCrate = crate;
            StatusHint = "";

            SpawnCrateHardware();
            SyncCrateHardware(instant: true);
        }

        public void OpenGenerator(GeneratorPanelController generator)
        {
            if (generator == null) return;
            BeginStage(Mode.Generator);
            activeGenerator = generator;
            StatusHint = generator.CircuitStatus;

            SpawnGeneratorHardware();
            SyncGeneratorHardware(instant: true);
        }

        public void OpenDispatchRadio(RadioDeskInteractable desk)
        {
            if (desk == null) return;
            BeginStage(Mode.DispatchRadio);
            activeRadioDesk = desk;
            StatusHint = desk.StatusMessage;

            SpawnDispatchRadioHardware();
            SyncDispatchRadioHardware(instant: true);
        }

        public void OpenTornNoteMatch(Action onMatched)
        {
            BeginStage(Mode.TornNote);
            onNoteMatchedCallback = onMatched;
            noteOffsetY = 0.036f;
            noteTiltDeg = -14f;
            noteMatched = false;
            StatusHint = "Slide [W/S] and tilt [A/D] the right torn half until the jagged teeth and green arrow align.";

            SpawnTornNoteHardware();
            SyncTornNoteHardware();
        }

        public void OpenJeepBattery(Vector3 worldPos, Action onComplete)
        {
            BeginStage(Mode.JeepBattery);
            batteryLogic = new JeepBatteryWiringLogic();
            jeepActionWorldPos = worldPos;
            onJeepComplete = onComplete;
            selectedClamp = 1; // start holding RED clamp ready
            StatusHint = "Step 1: Click (+) Red Post to attach RED clamp first.";

            SpawnJeepBatteryHardware();
            SyncJeepBatteryHardware(instant: true);
        }

        public void OpenJeepRadioBolts(Vector3 worldPos, Action onComplete)
        {
            BeginStage(Mode.JeepRadioBolts);
            boltsLogic = new JeepRadioBoltsLogic();
            jeepActionWorldPos = worldPos;
            onJeepComplete = onComplete;
            extractingRadio = false;
            radioExtractLerp = 0f;
            wrenchAngle = 0f;
            StatusHint = "Hold [LMB / E / Space] to ratchet bolt 1. Release if it shudders!";

            SpawnJeepBoltsHardware();
            SyncJeepBoltsHardware(instant: true);
        }

        public void Close()
        {
            if (mode == Mode.None) return;

            var closingMode = mode;
            var desk = activeRadioDesk;

            mode = Mode.None;
            activeCrate = null;
            activeGenerator = null;
            activeRadioDesk = null;
            batteryLogic = null;
            boltsLogic = null;
            onJeepComplete = null;
            onNoteMatchedCallback = null;
            hoveredPart = null;
            pointerHoldingAction = false;
            draggingFreqKnob = false;
            draggingGainKnob = false;
            PrimaryHint = "";
            StatusHint = "";

            if (stageRoot != null)
            {
                Destroy(stageRoot);
                stageRoot = null;
                propRoot = null;
            }

            if (hostCamera != null)
            {
                hostCamera.nearClipPlane = savedNearClip;
                hostCamera = null;
            }

            if (fieldKit != null)
            {
                fieldKit.SetHandsStowed(false);
            }

            if (closingMode == Mode.DispatchRadio && desk != null)
            {
                desk.OnPanelClosed();
            }

            RoadBackState.Instance?.SetModalPanelOpen(false);
        }

        private void OnDestroy()
        {
            if (stageRoot != null) Destroy(stageRoot);
            if (hostCamera != null) hostCamera.nearClipPlane = savedNearClip;
        }

        private void BeginStage(Mode nextMode)
        {
            if (mode != Mode.None) Close();

            mode = nextMode;
            openedFrame = Time.frameCount;
            pointerHoldingAction = false;
            hoveredPart = null;

            hostCamera = Camera.main;
            if (hostCamera == null)
            {
                var player = FindAnyObjectByType<RoadBackPlayerController>();
                if (player != null) hostCamera = player.PlayerCamera;
            }

            if (fieldKit == null) fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
            if (fieldKit != null) fieldKit.SetHandsStowed(true);

            stageRoot = new GameObject("RoadBack3DWorkbenchStage");
            if (hostCamera != null)
            {
                savedNearClip = hostCamera.nearClipPlane;
                if (hostCamera.nearClipPlane > WorkbenchNearClip)
                    hostCamera.nearClipPlane = WorkbenchNearClip;

                stageRoot.transform.SetParent(hostCamera.transform, false);
                stageRoot.transform.localPosition = new Vector3(0f, -0.015f, StageDistance);
                stageRoot.transform.localRotation = Quaternion.identity;
            }

            propRoot = new GameObject("PropPivot");
            propRoot.transform.SetParent(stageRoot.transform, false);

            // Warm inspection flashlight + cool storm rim light so PBR rust, scratches & brass shine without blowing out dials/paper
            AddStageLight("WorkbenchTorchKey", new Vector3(-0.22f, 0.24f, -0.34f), new Color(1.0f, 0.86f, 0.68f), 1.45f, 1.5f);
            AddStageLight("WorkbenchStormRim", new Vector3(0.28f, 0.16f, -0.18f), new Color(0.55f, 0.75f, 1.0f), 0.85f, 1.4f);

            RoadBackState.Instance?.SetModalPanelOpen(true);
        }

        private void AddStageLight(string lightName, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(stageRoot.transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static RoadBackWorkbenchPart MakeClickable(Transform target, string partId, int index, string hint, Vector3? explicitSize = null)
        {
            if (target == null) return null;
            var col = target.GetComponent<BoxCollider>();
            if (col == null) col = target.gameObject.AddComponent<BoxCollider>();
            if (explicitSize.HasValue)
            {
                col.size = explicitSize.Value;
            }
            else
            {
                // Pad small switches/bolts slightly so clicking them feels crisp & forgiving
                var mf = target.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    col.center = b.center;
                    col.size = new Vector3(
                        Mathf.Max(b.size.x, 0.036f),
                        Mathf.Max(b.size.y, 0.036f),
                        Mathf.Max(b.size.z, 0.036f));
                }
                else
                {
                    col.size = Vector3.one * 0.05f;
                }
            }

            var tag = target.GetComponent<RoadBackWorkbenchPart>();
            if (tag == null) tag = target.gameObject.AddComponent<RoadBackWorkbenchPart>();
            tag.Configure(partId, index, hint, target.GetComponentInChildren<Renderer>());
            return tag;
        }

        private GameObject InstantiateNormalizedProp(string propName, float targetWidth, Vector3 localOffset, Vector3 eulerTilt)
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab(propName);
            if (prefab == null) return null;
            var instance = Instantiate(prefab, propRoot.transform);
            instance.name = propName + "_Workbench";
            RoadBackPropVisuals.ApplyPbrMaterials(instance);

            // Compute local bounds cleanly
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            float scale = 1f;
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float span = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.05f);
                scale = targetWidth / span;
            }
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.localPosition = localOffset;
            instance.transform.localRotation = Quaternion.Euler(eulerTilt);
            return instance;
        }

        // =========================================================================
        // 1. CAMP CRATE (RotaryPadlock.fbx + RustedPryBar.fbx)
        // =========================================================================
        private void SpawnCrateHardware()
        {
            padlockModel = InstantiateNormalizedProp("RotaryPadlock", 0.24f, new Vector3(0f, -0.01f, 0f), new Vector3(4f, 6f, 0f));
            if (padlockModel != null)
            {
                padlockDial = RoadBackPropVisuals.FindChildDeep(padlockModel.transform, "Padlock_Dial");
                padlockShackle = RoadBackPropVisuals.FindChildDeep(padlockModel.transform, "Padlock_Shackle");
                if (padlockShackle != null)
                {
                    shackleClosedRot = padlockShackle.localRotation;
                    shackleClosedPos = padlockShackle.localPosition;
                    MakeClickable(padlockShackle, "padlock-engage", 0, "Click Shackle / [Space] to Set Tumbler");
                }
                if (padlockDial != null)
                {
                    padlockDialBaseRot = padlockDial.localRotation;
                    MakeClickable(padlockDial, "padlock-dial", 0, "Scroll / [A][D] to Turn 0-39 Dial");
                }
            }

            // Stage 3 3D Crowbar + weathered wood crate lid edge (shown once padlock pops open!)
            pryAssembly = new GameObject("PryBarAssembly");
            pryAssembly.transform.SetParent(propRoot.transform, false);
            pryAssembly.transform.localPosition = new Vector3(0f, -0.04f, 0.04f);
            pryAssembly.transform.localRotation = Quaternion.Euler(8f, -18f, 0f);

            var lidGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lidGo.name = "SwollenCrateLid";
            lidGo.transform.SetParent(pryAssembly.transform, false);
            lidGo.transform.localPosition = new Vector3(-0.08f, -0.03f, 0.02f);
            lidGo.transform.localScale = new Vector3(0.28f, 0.032f, 0.16f);
            Destroy(lidGo.GetComponent<Collider>());
            var lidMr = lidGo.GetComponent<Renderer>();
            if (lidMr != null) lidMr.sharedMaterial = RoadBackPropVisuals.WoodMat;
            pryLidTransform = lidGo.transform;

            var pryPrefab = RoadBackPropVisuals.LoadPropPrefab("RustedPryBar");
            if (pryPrefab != null)
            {
                var bar = Instantiate(pryPrefab, pryAssembly.transform);
                bar.name = "RustedPryBar_Workbench";
                RoadBackPropVisuals.ApplyPbrMaterials(bar);
                bar.transform.localScale = Vector3.one * 0.56f;
                bar.transform.localPosition = new Vector3(0.05f, -0.015f, -0.01f);
                bar.transform.localRotation = Quaternion.Euler(0f, 82f, 0f);
                MakeClickable(bar.transform, "pry-bar", 0, "Hold [LMB / E / Space] to pry lid. Ease off before it cracks!", new Vector3(0.18f, 0.25f, 0.55f));
                pryBarTransform = bar.transform;
            }
            pryAssembly.SetActive(false);
        }

        private void UpdateCrateMode(Keyboard kb, Mouse mouse)
        {
            if (activeCrate == null || activeCrate.LockLogic == null) { Close(); return; }
            var logic = activeCrate.LockLogic;

            if (!logic.Unlocked)
            {
                // RB-08: Crisp non-duplicated padlock strip showing locked pips, current dial, direction, and single next action.
                string pips = $"{(logic.TumblerIndex >= 1 ? "●" : "○")} {(logic.TumblerIndex >= 2 ? "●" : "○")} {(logic.TumblerIndex >= 3 ? "●" : "○")}";
                string dirLabel = logic.ExpectedDirection > 0 ? "CW (+)" : "CCW (-)";
                string nextAction = logic.CurrentDistance <= 1 && logic.LastDirection == logic.ExpectedDirection
                    ? "PRESS [SPACE] TO SET!"
                    : "Turn [A/D / Scroll]  ·  Set [Space]";
                PrimaryHint = $"PADLOCK  {pips}  ·  DIAL {logic.Dial:00}  ·  {dirLabel}  ·  {nextAction}";

                int dir = 0;
                if (kb != null)
                {
                    if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) { dir = 1; dialRepeatTimer = 0.24f; }
                    else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) { dir = -1; dialRepeatTimer = 0.24f; }
                    else if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                    {
                        dialRepeatTimer -= Time.unscaledDeltaTime;
                        if (dialRepeatTimer <= 0f) { dir = 1; dialRepeatTimer = 0.08f; }
                    }
                    else if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                    {
                        dialRepeatTimer -= Time.unscaledDeltaTime;
                        if (dialRepeatTimer <= 0f) { dir = -1; dialRepeatTimer = 0.08f; }
                    }
                }
                if (mouse != null)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel != 0f) dir = wheel > 0f ? 1 : -1;
                }
                if (dir != 0) TurnCrateDial(dir);

                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                {
                    EngageCrateTumbler();
                }
            }
            else
            {
                PrimaryHint = "PRY BAR  ·  Hold [LMB / E / Space] to lever lid  ·  Release when wood shudders";
                bool holding = pointerHoldingAction ||
                    (kb != null && (kb.eKey.isPressed || kb.spaceKey.isPressed)) ||
                    (mouse != null && mouse.leftButton.isPressed);
                var res = logic.TickPry(holding, Time.deltaTime);

                if (logic.WoodStrain > 0.62f && holding)
                {
                    prySparkCooldown -= Time.deltaTime;
                    if (prySparkCooldown <= 0f && pryLidTransform != null)
                    {
                        prySparkCooldown = 0.14f;
                        RoadBackPropVisuals.SpawnSparks(pryLidTransform.position, new Color(0.62f, 0.44f, 0.24f), 8, 1.1f, 0.008f);
                    }
                }

                if (res == PryResult.Cracked)
                {
                    var audio = RoadBackAudio.Instance;
                    if (audio != null) audio.PlayAtPoint(audio.FootstepPlankClip, activeCrate.transform.position, 0.9f, 20f, 0.72f);
                    if (pryLidTransform != null)
                        RoadBackPropVisuals.SpawnSparks(pryLidTransform.position, new Color(0.76f, 0.56f, 0.32f), 20, 1.8f, 0.010f);
                    RoadBackState.Instance?.EmitNoise(activeCrate.transform.position, 20f, "Crate wood crack");
                    StatusHint = "CRACK! Rotten wood splintered. Ease off the crowbar!";
                    RoadBackState.Instance?.AddCaption("[CRACK! Swollen crate wood splinters loudly!]", 3.0f);

                    if (!activeCrate.IsCorrectCrate && logic.CrackCount >= 3)
                    {
                        var failed = activeCrate;
                        Close();
                        failed.CollapseWrongCrate();
                        return;
                    }
                }
                else if (res == PryResult.Opened)
                {
                    var done = activeCrate;
                    Close();
                    done.CompletePuzzle();
                    return;
                }
            }

            SyncCrateHardware(instant: false);
        }

        private void TurnCrateDial(int steps)
        {
            if (activeCrate == null || activeCrate.LockLogic == null) return;
            var fb = activeCrate.LockLogic.Turn(steps);
            activeCrate.SyncPadlockDialVisual();

            var audio = RoadBackAudio.Instance;
            switch (fb)
            {
                case PadlockFeedback.Click:
                    shackleJiggleTimer = 0.35f;
                    if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.80f, 1.25f);
                    StatusHint = "CLICK! Tumbler aligned. Press [Space] or click the shackle to lock it in.";
                    RoadBackState.Instance?.AddCaption("[CLICK. Heavy tumbler drops into place.]", 2.0f);
                    break;
                case PadlockFeedback.Catch:
                    shackleJiggleTimer = 0.14f;
                    if (audio != null) audio.PlayUi(audio.RadioClickClip, 0.55f, 0.78f);
                    StatusHint = "Tumbler catching nearby. Slow down...";
                    break;
                case PadlockFeedback.OvershootSnap:
                    shackleJiggleTimer = 0.25f;
                    if (audio != null) audio.PlayAtPoint(audio.GateSlamClip, activeCrate.transform.position, 0.75f, 18f, 1.45f);
                    RoadBackState.Instance?.EmitNoise(activeCrate.transform.position, 18f, "Padlock snap");
                    StatusHint = "Overshot the click! Turn back slowly.";
                    RoadBackState.Instance?.AddCaption("[SNAP! Padlock spring slips loudly]", 2.5f);
                    break;
                default:
                    if (audio != null) audio.PlayUi(audio.RadioClickClip, 0.26f, 1.15f);
                    StatusHint = activeCrate.LockLogic.ExpectedDirection > 0 ? "Turn clockwise [D / Wheel Up]" : "Turn counter-clockwise [A / Wheel Down]";
                    break;
            }
        }

        private void EngageCrateTumbler()
        {
            if (activeCrate == null || activeCrate.LockLogic == null) return;
            var fb = activeCrate.LockLogic.TryEngage();
            var audio = RoadBackAudio.Instance;
            switch (fb)
            {
                case PadlockFeedback.Unlocked:
                    if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.88f, 1.35f);
                    if (padlockShackle != null)
                        RoadBackPropVisuals.SpawnSparks(padlockShackle.position, new Color(1f, 0.82f, 0.45f), 10, 1.2f, 0.007f);
                    StatusHint = "SHACKLE POPPED! Hold [LMB / E / Space] to pry the lid.";
                    RoadBackState.Instance?.AddCaption("[Padlock shackle clicks open!]", 2.5f);
                    break;
                case PadlockFeedback.TumblerSet:
                    shackleJiggleTimer = 0.22f;
                    if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.78f, 1.05f);
                    StatusHint = $"LOCKED Tumbler {activeCrate.LockLogic.TumblerIndex}/3! Now reverse direction.";
                    break;
                default:
                    shackleJiggleTimer = 0.30f;
                    if (audio != null) audio.PlayAtPoint(audio.GateSlamClip, activeCrate.transform.position, 0.82f, 18f, 1.35f);
                    RoadBackState.Instance?.EmitNoise(activeCrate.transform.position, 18f, "Padlock wrong engage");
                    StatusHint = "Missed the stop! Tumbler slipped back.";
                    RoadBackState.Instance?.AddCaption("[CLACK! Forced padlock shackle snaps loudly]", 2.8f);
                    break;
            }
        }

        private void SyncCrateHardware(bool instant)
        {
            if (activeCrate == null || activeCrate.LockLogic == null) return;
            var logic = activeCrate.LockLogic;
            bool unlocked = logic.Unlocked;

            // Smoothly rotate 0-39 engraved brass dial so current digit sits dead-center under 12 o'clock red marker!
            float targetAngle = (logic.Dial / (float)CampCrateLockLogic.DialSize) * 360f;
            padlockDialAngle = instant ? targetAngle : Mathf.LerpAngle(padlockDialAngle, targetAngle, Time.unscaledDeltaTime * 20f);
            if (padlockDial != null)
                padlockDial.localRotation = Quaternion.Euler(0f, 0f, padlockDialAngle) * padlockDialBaseRot;

            if (shackleJiggleTimer > 0f) shackleJiggleTimer -= Time.unscaledDeltaTime;

            if (unlocked)
            {
                shackleOpenLerp = instant ? 1f : Mathf.MoveTowards(shackleOpenLerp, 1f, Time.unscaledDeltaTime * 3.8f);
                if (padlockShackle != null)
                {
                    padlockShackle.localPosition = shackleClosedPos + Vector3.up * (0.018f * shackleOpenLerp);
                    padlockShackle.localRotation = shackleClosedRot * Quaternion.Euler(0f, 48f * shackleOpenLerp, 0f);
                }
                if (padlockModel != null)
                {
                    padlockModel.transform.localPosition = Vector3.Lerp(new Vector3(0f, -0.01f, 0f), new Vector3(-0.22f, -0.08f, 0.08f), shackleOpenLerp);
                    padlockModel.SetActive(shackleOpenLerp < 0.98f);
                }
                if (pryAssembly != null) pryAssembly.SetActive(shackleOpenLerp >= 0.45f);

                if (pryBarTransform != null)
                {
                    float strain = logic.WoodStrain;
                    float shake = strain > 0.35f ? Mathf.Sin(Time.unscaledTime * 58f) * (strain * 4.5f) : 0f;
                    float leverPitch = Mathf.Lerp(-6f, 28f, logic.PryProgress) + shake;
                    pryBarTransform.localRotation = Quaternion.Euler(leverPitch, 82f, 0f);
                }
                if (pryLidTransform != null)
                {
                    float strainShake = logic.WoodStrain > 0.45f ? Mathf.Sin(Time.unscaledTime * 64f) * (logic.WoodStrain * 0.004f) : 0f;
                    pryLidTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -24f, logic.PryProgress));
                    pryLidTransform.localPosition = new Vector3(-0.08f, -0.03f + logic.PryProgress * 0.032f + strainShake, 0.02f);
                }
            }
            else if (padlockShackle != null)
            {
                float drop = logic.OnSweetSpot ? -0.004f : 0f;
                float jiggle = shackleJiggleTimer > 0f ? Mathf.Sin(Time.unscaledTime * 75f) * 0.003f : 0f;
                padlockShackle.localPosition = shackleClosedPos + new Vector3(jiggle, drop, 0f);
                padlockShackle.localRotation = shackleClosedRot;
            }
        }

        // =========================================================================
        // 2. STATION GENERATOR BREAKER CABINET (GeneratorBreakerBox.fbx)
        // =========================================================================
        private void SpawnGeneratorHardware()
        {
            var box = InstantiateNormalizedProp("GeneratorBreakerBox", 0.38f, new Vector3(0f, -0.01f, 0.02f), new Vector3(4f, 0f, 0f));
            if (box == null) return;

            genAmmeterNeedle = RoadBackPropVisuals.FindChildDeep(box.transform, "Ammeter_Needle");
            genYardBreaker = RoadBackPropVisuals.FindChildDeep(box.transform, "Breaker_YardFault");
            genDispatchBreaker = RoadBackPropVisuals.FindChildDeep(box.transform, "Breaker_DispatchRoute");
            genYardLamp = RoadBackPropVisuals.FindChildDeep(box.transform, "Lamp_YardFault")?.GetComponent<Renderer>();
            genDispatchLamp = RoadBackPropVisuals.FindChildDeep(box.transform, "Lamp_DispatchRoute")?.GetComponent<Renderer>();
            genStartLever = RoadBackPropVisuals.FindChildDeep(box.transform, "Start_Lever_Handle");

            if (genAmmeterNeedle != null) genAmmeterBaseRot = genAmmeterNeedle.localRotation;
            if (genYardBreaker != null) genYardBaseRot = genYardBreaker.localRotation;
            if (genDispatchBreaker != null) genDispatchBaseRot = genDispatchBreaker.localRotation;
            if (genStartLever != null) genStartBaseRot = genStartLever.localRotation;

            MakeClickable(genYardBreaker, "gen-yard", 0, "Click: Toggle YARD FAULT Breaker");
            MakeClickable(genDispatchBreaker, "gen-dispatch", 0, "Click: Toggle DISPATCH ROUTE Selector");
            MakeClickable(genStartLever, "gen-start", 0, "Click: Pull Red START Lever (Requires 12A + Fault Open + Dispatch)");

            string[] loadNames = { "Load_2A", "Load_3A", "Load_4A", "Load_5A", "Load_7A" };
            for (int i = 0; i < loadNames.Length; i++)
            {
                genLoadBreakers[i] = RoadBackPropVisuals.FindChildDeep(box.transform, "Breaker_" + loadNames[i]);
                genLoadBaseRots[i] = genLoadBreakers[i] != null ? genLoadBreakers[i].localRotation : Quaternion.identity;
                genLoadLamps[i] = RoadBackPropVisuals.FindChildDeep(box.transform, "Lamp_" + loadNames[i])?.GetComponent<Renderer>();
                var spec = activeGenerator.Breakers.Spec(i);
                MakeClickable(genLoadBreakers[i], "gen-load", i, $"Click [{i + 1}]: {spec.Label} ({spec.Amps}A)");
            }
        }

        private void UpdateGeneratorMode(Keyboard kb)
        {
            if (activeGenerator == null || activeGenerator.IsRunning) { Close(); return; }
            var b = activeGenerator.Breakers;
            PrimaryHint = $"3D BREAKER CABINET  ·  Ammeter: {b.CurrentAmps}A / 12A  ·  Click 3D Switches (or keys 1-5)  ·  Avoid Red Shorted 5A  ·  Esc: Step back";

            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ToggleGeneratorLoadFrom3D(0);
                else if (kb.digit2Key.wasPressedThisFrame) ToggleGeneratorLoadFrom3D(1);
                else if (kb.digit3Key.wasPressedThisFrame) ToggleGeneratorLoadFrom3D(2);
                else if (kb.digit4Key.wasPressedThisFrame) ToggleGeneratorLoadFrom3D(3);
                else if (kb.digit5Key.wasPressedThisFrame) ToggleGeneratorLoadFrom3D(4);
            }

            SyncGeneratorHardware(instant: false);
        }

        private void ToggleGeneratorLoadFrom3D(int index)
        {
            if (activeGenerator == null) return;
            var res = activeGenerator.ToggleLoadBreaker(index);
            if ((res == BreakerToggleResult.ShortedTrip || res == BreakerToggleResult.OverloadTrip) &&
                index >= 0 && index < genLoadBreakers.Length && genLoadBreakers[index] != null)
            {
                RoadBackPropVisuals.SpawnSparks(genLoadBreakers[index].position, new Color(0.42f, 0.78f, 1.0f), 26, 2.2f, 0.011f);
            }
            StatusHint = res switch
            {
                BreakerToggleResult.ShortedTrip => "ARC! Shorted 5A breaker tripped the board! Butcher may have heard that.",
                BreakerToggleResult.OverloadTrip => "OVERLOAD (>12A)! Main breaker tripped loudly!",
                BreakerToggleResult.Ready => "12A GREEN ZONE! Pull the red Start Lever on the right (or step back).",
                _ => $"Ammeter Load: {activeGenerator.Breakers.CurrentAmps}A / {GeneratorBreakerLogic.TargetAmps}A"
            };
        }

        private void SyncGeneratorHardware(bool instant)
        {
            if (activeGenerator == null) return;
            var b = activeGenerator.Breakers;

            // Analog 0-20A needle sweeps from +56 deg (0A left) to -56 deg (20A right); 12A sits cleanly in green arc!
            float targetDeg = Mathf.Lerp(56f, -56f, Mathf.Clamp(b.CurrentAmps, 0, 20) / 20f);
            genAmmeterCurrentDeg = instant ? targetDeg : Mathf.Lerp(genAmmeterCurrentDeg, targetDeg, Time.unscaledDeltaTime * 11f);
            if (genAmmeterNeedle != null)
                genAmmeterNeedle.localRotation = Quaternion.Euler(0f, 0f, genAmmeterCurrentDeg) * genAmmeterBaseRot;

            SetToggleVisual(genYardBreaker, genYardBaseRot, genYardLamp, activeGenerator.YardOpen, false, instant);
            SetToggleVisual(genDispatchBreaker, genDispatchBaseRot, genDispatchLamp, activeGenerator.DispatchSelected, false, instant);

            for (int i = 0; i < genLoadBreakers.Length && i < b.Count; i++)
            {
                bool isShorted = b.Spec(i).IsShorted;
                SetToggleVisual(genLoadBreakers[i], genLoadBaseRots[i], genLoadLamps[i], b.IsOn(i), isShorted, instant);
            }

            if (genStartLever != null)
            {
                float leverDeg = activeGenerator.IsRunning ? 52f : 0f;
                genStartLever.localRotation = Quaternion.Euler(leverDeg, 0f, 0f) * genStartBaseRot;
            }
        }

        private static void SetToggleVisual(Transform lever, Quaternion baseRot, Renderer lamp, bool isOn, bool isRedShort, bool instant)
        {
            if (lever != null)
            {
                Quaternion target = Quaternion.Euler(isOn ? -34f : 34f, 0f, 0f) * baseRot;
                lever.localRotation = instant ? target : Quaternion.Slerp(lever.localRotation, target, Time.unscaledDeltaTime * 18f);
            }
            if (lamp != null)
            {
                if (isRedShort)
                {
                    float pulse = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 8f);
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.95f, 0.15f, 0.10f), new Color(1.0f, 0.16f, 0.10f) * (1.8f * pulse));
                }
                else if (isOn)
                {
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.28f, 0.92f, 0.42f), new Color(0.25f, 0.95f, 0.38f) * 2.1f);
                }
                else
                {
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.14f, 0.12f, 0.10f), Color.black);
                }
            }
        }

        // =========================================================================
        // 3. DISPATCH SHORTWAVE TRANSCEIVER (DispatchShortwaveRadio.fbx)
        // =========================================================================
        private void SpawnDispatchRadioHardware()
        {
            var radio = InstantiateNormalizedProp("DispatchShortwaveRadio", 0.44f, new Vector3(-0.02f, -0.02f, 0.04f), new Vector3(6f, 0f, 0f));
            if (radio == null) return;

            radioDialNeedle = RoadBackPropVisuals.FindChildDeep(radio.transform, "Dial_Needle");
            radioVuNeedle = RoadBackPropVisuals.FindChildDeep(radio.transform, "VU_Needle");
            radioFreqKnob = RoadBackPropVisuals.FindChildDeep(radio.transform, "Knob_Frequency");
            radioGainKnob = RoadBackPropVisuals.FindChildDeep(radio.transform, "Knob_Gain");
            radioPttKey = RoadBackPropVisuals.FindChildDeep(radio.transform, "Mic_PTT_Key");
            radioAmberLamp = RoadBackPropVisuals.FindChildDeep(radio.transform, "Lamp_RescueAmber")?.GetComponent<Renderer>();
            radioGreenLamp = RoadBackPropVisuals.FindChildDeep(radio.transform, "Lamp_MimicGreen")?.GetComponent<Renderer>();

            if (radioDialNeedle != null) radioNeedleBasePos = radioDialNeedle.localPosition;
            if (radioVuNeedle != null) radioVuBaseRot = radioVuNeedle.localRotation;
            if (radioFreqKnob != null) radioFreqBaseRot = radioFreqKnob.localRotation;
            if (radioGainKnob != null) radioGainBaseRot = radioGainKnob.localRotation;
            if (radioPttKey != null) radioPttBasePos = radioPttKey.localPosition;

            MakeClickable(radioFreqKnob, "radio-freq", 0, "Drag Left/Right or [A/D / Scroll] to Tune 150-153 MHz");
            MakeClickable(radioGainKnob, "radio-gain", 0, "Drag Left/Right or [Z/X] to Match Signal Gain");
            MakeClickable(radioPttKey, "radio-ptt", 0, "Click Red Mic Paddle / [E] to Transmit SOS");
        }

        private void UpdateDispatchRadioMode(Keyboard kb, Mouse mouse)
        {
            if (activeRadioDesk == null) { Close(); return; }

            if (mouse != null)
            {
                if (!mouse.leftButton.isPressed)
                {
                    draggingFreqKnob = false;
                    draggingGainKnob = false;
                }
                else if (draggingFreqKnob)
                {
                    float dx = mouse.delta.ReadValue().x;
                    if (Mathf.Abs(dx) > 0.01f) activeRadioDesk.Nudge(dx * 0.0022f);
                }
                else if (draggingGainKnob)
                {
                    float dx = mouse.delta.ReadValue().x;
                    if (Mathf.Abs(dx) > 0.01f) activeRadioDesk.NudgeGain(dx * 0.0025f);
                }
            }

            if (radioPttPressTimer > 0f) radioPttPressTimer -= Time.unscaledDeltaTime;

            string lockState = activeRadioDesk.Locked ? "CARRIER LOCKED! PRESS MIC PTT [E]" : $"Lock {Mathf.RoundToInt(activeRadioDesk.Lock01 * 100f)}%";
            PrimaryHint = $"SHORTWAVE  ·  {activeRadioDesk.Frequency:0.000} MHz [A/D]  ·  Gain {Mathf.RoundToInt(activeRadioDesk.Gain * 100f)}% [Z/X]  ·  {lockState}";
            StatusHint = !string.IsNullOrEmpty(activeRadioDesk.Caption) ? activeRadioDesk.Caption : activeRadioDesk.StatusMessage;

            SyncDispatchRadioHardware(instant: false);
        }

        private void SyncDispatchRadioHardware(bool instant)
        {
            if (activeRadioDesk == null) return;

            // Slide orange frequency needle across backlit 150-153 MHz scale (-0.155m to +0.155m local X)
            if (radioDialNeedle != null)
            {
                float xOffset = Mathf.Lerp(-0.155f, 0.155f, activeRadioDesk.Dial01);
                Vector3 targetPos = new Vector3(radioNeedleBasePos.x + xOffset, radioNeedleBasePos.y, radioNeedleBasePos.z);
                radioDialNeedle.localPosition = instant ? targetPos : Vector3.Lerp(radioDialNeedle.localPosition, targetPos, Time.unscaledDeltaTime * 16f);
            }

            // Rotate fluted Frequency & Gain bakelite knobs continuously around parent Z while preserving FBX base rotation
            if (radioFreqKnob != null)
                radioFreqKnob.localRotation = Quaternion.Euler(0f, 0f, -activeRadioDesk.Dial01 * 540f) * radioFreqBaseRot;
            if (radioGainKnob != null)
                radioGainKnob.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(135f, -135f, activeRadioDesk.Gain)) * radioGainBaseRot;

            // Swing analog VU meter needle (+42 deg left idle -> -36 deg green LOCK zone)
            float vuFill = Mathf.Clamp01(activeRadioDesk.Clarity * 0.65f + activeRadioDesk.Lock01 * 0.35f);
            float targetVu = Mathf.Lerp(42f, -36f, vuFill);
            radioVuAngle = instant ? targetVu : Mathf.Lerp(radioVuAngle, targetVu, Time.unscaledDeltaTime * 10f);
            if (radioVuNeedle != null)
                radioVuNeedle.localRotation = Quaternion.Euler(0f, 0f, radioVuAngle) * radioVuBaseRot;

            // Physical chassis lamps: warm flickering amber = real static voice, eerie solid green = mimic bleed-in!
            bool isRescue = activeRadioDesk.Station != null && activeRadioDesk.Station.Kind == StationKind.Rescue && activeRadioDesk.Clarity > 0.25f;
            bool isMimic = (activeRadioDesk.Station != null && activeRadioDesk.Station.Clean && activeRadioDesk.Clarity > 0.25f) ||
                           (isRescue && activeRadioDesk.Lock01 >= 0.35f && activeRadioDesk.Lock01 <= 0.72f);

            if (radioAmberLamp != null)
            {
                float flicker = isRescue ? (0.65f + 0.35f * Mathf.PerlinNoise(Time.unscaledTime * 14f, 0.2f)) * activeRadioDesk.Clarity : 0f;
                RoadBackPropVisuals.SetRendererGlow(radioAmberLamp,
                    isRescue ? new Color(0.98f, 0.62f, 0.16f) : new Color(0.14f, 0.11f, 0.08f),
                    isRescue ? new Color(1.0f, 0.56f, 0.12f) * (2.6f * flicker + (activeRadioDesk.Locked ? 1.2f : 0f)) : Color.black);
            }
            if (radioGreenLamp != null)
            {
                RoadBackPropVisuals.SetRendererGlow(radioGreenLamp,
                    isMimic ? new Color(0.24f, 0.92f, 0.42f) : new Color(0.08f, 0.12f, 0.09f),
                    isMimic ? new Color(0.20f, 0.95f, 0.38f) * 2.8f : Color.black);
            }

            if (radioPttKey != null)
            {
                float press = radioPttPressTimer > 0f ? -0.008f : 0f;
                radioPttKey.localPosition = radioPttBasePos + new Vector3(0f, press, 0f);
            }
        }

        // =========================================================================
        // 4. 3D TORN-NOTE PAPER MATCH (TornNoteHalves.fbx)
        // =========================================================================
        private void SpawnTornNoteHardware()
        {
            var note = InstantiateNormalizedProp("TornNoteHalves", 0.38f, new Vector3(0f, 0f, 0.01f), new Vector3(3f, 0f, 0f));
            if (note == null) return;
            noteLeftHalf = RoadBackPropVisuals.FindChildDeep(note.transform, "Note_LeftHalf");
            noteRightHalf = RoadBackPropVisuals.FindChildDeep(note.transform, "Note_RightHalf");
            if (noteRightHalf != null)
            {
                noteRightBasePos = noteRightHalf.localPosition;
                noteRightBaseRot = noteRightHalf.localRotation;
                MakeClickable(noteRightHalf, "note-confirm", 0, "Align Torn Teeth ([W/S] Slide, [A/D] Tilt) then Click / [Space] to Confirm");
            }
        }

        private void UpdateTornNoteMode(Keyboard kb, Mouse mouse)
        {
            if (noteMatched) return;

            if (kb != null)
            {
                float dy = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) -
                           (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                float dr = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) -
                           (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                noteOffsetY = Mathf.Clamp(noteOffsetY + dy * 0.075f * Time.unscaledDeltaTime, -0.06f, 0.06f);
                noteTiltDeg = Mathf.Clamp(noteTiltDeg + dr * 32f * Time.unscaledDeltaTime, -28f, 28f);
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) noteTiltDeg = Mathf.Clamp(noteTiltDeg + Mathf.Sign(wheel) * 2.5f, -28f, 28f);
                if (mouse.leftButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    noteOffsetY = Mathf.Clamp(noteOffsetY + d.y * 0.00035f, -0.06f, 0.06f);
                }
            }

            bool aligned = IsTornNoteAligned;
            PrimaryHint = aligned
                ? "TORN TEETH INTERLOCKED! Press [Space / E] or Click the Page to Confirm Match"
                : "3D TORN PAGES  ·  [W/S] or Drag: Slide Vertically  ·  [A/D] or Scroll: Tilt  ·  Match the Jagged Tear & Green Arrow  ·  Esc: Back";
            StatusHint = aligned
                ? "The jagged paper teeth and hooked pencil arrow line up perfectly."
                : $"Offset {Mathf.RoundToInt(noteOffsetY * 1000f):+#;-#;0} mm  ·  Tilt {Mathf.RoundToInt(noteTiltDeg):+#;-#;0}°";

            SyncTornNoteHardware();

            if (aligned && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
            {
                ConfirmTornNoteMatch();
            }
        }

        private bool IsTornNoteAligned => Mathf.Abs(noteOffsetY) <= 0.007f && Mathf.Abs(noteTiltDeg) <= 4.5f;

        private void SyncTornNoteHardware()
        {
            if (noteRightHalf == null) return;
            bool aligned = IsTornNoteAligned;
            float gapX = aligned ? 0f : 0.018f;
            float effY = aligned ? 0f : noteOffsetY;
            float effTilt = aligned ? 0f : noteTiltDeg;
            noteRightHalf.localPosition = noteRightBasePos + new Vector3(gapX, effY, 0f);
            noteRightHalf.localRotation = Quaternion.Euler(0f, 0f, effTilt) * noteRightBaseRot;
        }

        private void ConfirmTornNoteMatch()
        {
            if (!IsTornNoteAligned || noteMatched) return;
            noteMatched = true;
            RoadBackAudio.Instance?.PlayUi(RoadBackAudio.Instance.DoorLatchClip, 0.72f, 1.18f);
            var cb = onNoteMatchedCallback;
            Close();
            cb?.Invoke();
        }

        // =========================================================================
        // 5. LOOP 2 JEEP BATTERY & ALLIGATOR CLAMPS (CarBatteryAndClamps.fbx)
        // =========================================================================
        private void SpawnJeepBatteryHardware()
        {
            var bat = InstantiateNormalizedProp("CarBatteryAndClamps", 0.34f, new Vector3(0f, -0.04f, 0.02f), new Vector3(14f, 0f, 0f));
            if (bat == null) return;

            terminalPos = RoadBackPropVisuals.FindChildDeep(bat.transform, "Terminal_Positive");
            terminalNeg = RoadBackPropVisuals.FindChildDeep(bat.transform, "Terminal_Negative");
            clampRed = RoadBackPropVisuals.FindChildDeep(bat.transform, "Clamp_Red_Pos");
            clampBlack = RoadBackPropVisuals.FindChildDeep(bat.transform, "Clamp_Black_Neg");

            if (clampRed != null) clampRedRestPos = clampRed.localPosition;
            if (clampBlack != null) clampBlackRestPos = clampBlack.localPosition;

            MakeClickable(clampRed, "bat-pick-red", 1, "Click [1]: Hold RED Positive Clamp");
            MakeClickable(clampBlack, "bat-pick-black", 2, "Click [2]: Hold BLACK Negative Clamp");
            MakeClickable(terminalPos, "bat-post-pos", 0, "Click: Clamp Held Lead onto (+) POSITIVE Post", new Vector3(0.06f, 0.07f, 0.06f));
            MakeClickable(terminalNeg, "bat-post-neg", 1, "Click: Clamp Held Lead onto (-) NEGATIVE Ground", new Vector3(0.06f, 0.07f, 0.06f));

            // RB-15: Prominent Isolator Switch button on the battery top center + clear "PWR" label
            var iso = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            iso.name = "BatteryIsolatorSwitch";
            iso.transform.SetParent(bat.transform, false);
            iso.transform.localPosition = new Vector3(0f, 0.125f, -0.055f);
            iso.transform.localScale = new Vector3(0.044f, 0.024f, 0.044f);
            batteryIsolatorLamp = iso.GetComponent<Renderer>();
            if (batteryIsolatorLamp != null) batteryIsolatorLamp.sharedMaterial = RoadBackPropVisuals.LampOffMat;
            MakeClickable(iso.transform, "bat-isolator", 0, "Click or press [E]: Switch Power Isolator ON", new Vector3(0.08f, 0.08f, 0.08f));
            AddBatteryPolarityLabel(bat.transform, "BatteryIsolatorLabel", "PWR", new Vector3(0f, 0.082f, -0.096f), new Color(0.32f, 0.96f, 0.56f), 0.0068f);

            // Add crisp diegetic (+) RED and (-) BLACK polarity stencils on the battery front face (M-2)
            if (terminalPos != null)
                AddBatteryPolarityLabel(bat.transform, "BatteryPolarityPos", "+", new Vector3(terminalPos.localPosition.x, 0.045f, -0.095f), new Color(1.0f, 0.24f, 0.18f));
            if (terminalNeg != null)
                AddBatteryPolarityLabel(bat.transform, "BatteryPolarityNeg", "-", new Vector3(terminalNeg.localPosition.x, 0.045f, -0.095f), new Color(0.90f, 0.93f, 0.98f));
        }

        private static void AddBatteryPolarityLabel(Transform parent, string name, string glyph, Vector3 localPos, Color color, float charSize = 0.020f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.text = glyph;
            tm.characterSize = charSize;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }

        private void UpdateJeepBatteryMode(Keyboard kb)
        {
            if (batteryLogic == null) { Close(); return; }
            bool isolatorReady = batteryLogic.RedPositiveConnected && batteryLogic.BlackNegativeConnected;
            if (isolatorReady)
            {
                // RB-15: Clear, unmissable single-action highlight when both clamps are locked!
                PrimaryHint = "POWER READY!  PRESS [E / SPACE] OR CLICK THE GLOWING GREEN PWR SWITCH";
                StatusHint = "Clamps locked! Press [E] or click the pulsing green PWR button to start the Jeep.";
            }
            else
            {
                string holding = selectedClamp == 1 ? "RED (+)" : (selectedClamp == 2 ? "BLACK (-)" : "None");
                PrimaryHint = $"JEEP BATTERY  ·  Holding: {holding}  ·  [1] Red  ·  [2] Black  ·  Click Posts (+) then (-)";
            }

            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) { selectedClamp = 1; StatusHint = "Holding RED clamp. Click (+) Positive post."; }
                else if (kb.digit2Key.wasPressedThisFrame) { selectedClamp = 2; StatusHint = "Holding BLACK clamp. Click (-) Ground post."; }
                else if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) HandleBatteryAction(batteryLogic.ThrowIsolator(), Vector3.zero);
            }

            SyncJeepBatteryHardware(instant: false);
        }

        private void HandleBatteryAction(BatteryStepResult result, Vector3 sparkPos)
        {
            var audio = RoadBackAudio.Instance;
            if (result == BatteryStepResult.ShortCircuit)
            {
                if (sparkPos != Vector3.zero)
                    RoadBackPropVisuals.SpawnSparks(sparkPos, new Color(0.45f, 0.80f, 1.0f), 28, 2.4f, 0.012f);
                if (audio != null)
                {
                    audio.PlayAtPoint(audio.GateSlamClip, jeepActionWorldPos, 0.88f, 22f, 1.5f);
                    audio.PlayUi(audio.TinTagRattleClip, 0.7f, 1.4f);
                }
                RoadBackState.Instance?.EmitNoise(jeepActionWorldPos, 22f, "Battery short circuit");
                RoadBackState.Instance?.AddCaption("[SPARK! Short circuit shocks your hand. Clamps reset!]", 3.2f);
                StatusHint = "SHORT CIRCUIT! Connect RED to (+) first, then BLACK to (-), then Isolator.";
                RoadBackState.Instance?.TakeDamage();
                selectedClamp = 1;
                return;
            }

            if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.70f, 1.15f);
            if (result == BatteryStepResult.Completed)
            {
                var cb = onJeepComplete;
                Close();
                cb?.Invoke();
                return;
            }

            if (batteryLogic.BlackNegativeConnected)
            {
                selectedClamp = 0;
                StatusHint = "Clamps locked! Press [E] or click the pulsing green PWR button to start the Jeep.";
            }
            else if (batteryLogic.RedPositiveConnected)
            {
                selectedClamp = 2;
                StatusHint = "RED locked on (+). Now click (-) Ground post for the BLACK clamp.";
            }
        }

        private void SyncJeepBatteryHardware(bool instant)
        {
            if (batteryLogic == null) return;
            float dt = instant ? 1f : Time.unscaledDeltaTime * 14f;

            if (clampRed != null && terminalPos != null)
            {
                Vector3 target = batteryLogic.RedPositiveConnected
                    ? terminalPos.localPosition + new Vector3(0f, 0.010f, -0.024f)
                    : clampRedRestPos + (selectedClamp == 1 ? new Vector3(0f, 0.026f, 0.015f) : Vector3.zero);
                clampRed.localPosition = Vector3.Lerp(clampRed.localPosition, target, dt);
            }

            if (clampBlack != null && terminalNeg != null)
            {
                Vector3 target = batteryLogic.BlackNegativeConnected
                    ? terminalNeg.localPosition + new Vector3(0f, 0.010f, -0.024f)
                    : clampBlackRestPos + (selectedClamp == 2 ? new Vector3(0f, 0.026f, 0.015f) : Vector3.zero);
                clampBlack.localPosition = Vector3.Lerp(clampBlack.localPosition, target, dt);
            }

            if (batteryIsolatorLamp != null)
            {
                bool ready = batteryLogic.RedPositiveConnected && batteryLogic.BlackNegativeConnected;
                if (ready)
                {
                    float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 7f);
                    batteryIsolatorLamp.transform.localScale = new Vector3(0.052f, 0.028f, 0.052f) * (0.94f + 0.14f * pulse);
                    RoadBackPropVisuals.SetRendererGlow(batteryIsolatorLamp, new Color(0.24f, 0.96f, 0.48f), new Color(0.22f, 1.0f, 0.45f) * (3.2f * pulse));
                }
                else
                {
                    batteryIsolatorLamp.transform.localScale = new Vector3(0.044f, 0.024f, 0.044f);
                    RoadBackPropVisuals.SetRendererGlow(batteryIsolatorLamp, new Color(0.18f, 0.14f, 0.12f), Color.black);
                }
            }
        }

        // =========================================================================
        // 6. LOOP 2 JEEP CAB RADIO BOLTS & BOX WRENCH (JeepDashRadioAndBolts + SteelBoxWrench)
        // =========================================================================
        private void SpawnJeepBoltsHardware()
        {
            var dash = InstantiateNormalizedProp("JeepDashRadioAndBolts", 0.34f, new Vector3(0f, 0f, 0.03f), new Vector3(6f, 0f, 0f));
            if (dash == null) return;

            jeepCabRadioBody = RoadBackPropVisuals.FindChildDeep(dash.transform, "CabRadio_Body");
            if (jeepCabRadioBody != null) jeepCabRadioBasePos = jeepCabRadioBody.localPosition;

            string[] boltNames = { "Bolt_Left", "Bolt_Right", "Bolt_CenterRusted" };
            string[] boltLabels = { "Left Dash Bolt [1]", "Right Dash Bolt [2]", "Rusted Center Bolt [3]" };
            for (int i = 0; i < JeepRadioBoltsLogic.BoltCount; i++)
            {
                jeepBolts[i] = RoadBackPropVisuals.FindChildDeep(dash.transform, boltNames[i]);
                if (jeepBolts[i] != null)
                {
                    jeepBoltBasePos[i] = jeepBolts[i].localPosition;
                    jeepBoltBaseRot[i] = jeepBolts[i].localRotation;
                    MakeClickable(jeepBolts[i], "jeep-bolt", i, "Click to Seat Wrench on " + boltLabels[i], new Vector3(0.048f, 0.048f, 0.048f));
                }
            }

            var wrenchPrefab = RoadBackPropVisuals.LoadPropPrefab("SteelBoxWrench");
            if (wrenchPrefab != null)
            {
                var w = Instantiate(wrenchPrefab, dash.transform);
                w.name = "SteelBoxWrench_Workbench";
                RoadBackPropVisuals.ApplyPbrMaterials(w);
                w.transform.localScale = Vector3.one * 0.85f;
                steelWrench = w.transform;
            }
        }

        private void UpdateJeepBoltsMode(Keyboard kb, Mouse mouse)
        {
            if (boltsLogic == null) { Close(); return; }

            if (extractingRadio)
            {
                radioExtractLerp = Mathf.MoveTowards(radioExtractLerp, 1f, Time.unscaledDeltaTime * 2.2f);
                if (jeepCabRadioBody != null)
                    jeepCabRadioBody.localPosition = jeepCabRadioBasePos + new Vector3(0f, 0f, -0.14f * radioExtractLerp);
                if (radioExtractLerp >= 1f)
                {
                    var cb = onJeepComplete;
                    Close();
                    cb?.Invoke();
                }
                return;
            }

            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) boltsLogic.SelectBolt(0);
                else if (kb.digit2Key.wasPressedThisFrame) boltsLogic.SelectBolt(1);
                else if (kb.digit3Key.wasPressedThisFrame) boltsLogic.SelectBolt(2);
            }

            bool turning = (kb != null && (kb.eKey.isPressed || kb.spaceKey.isPressed)) ||
                           (mouse != null && mouse.leftButton.isPressed && hoveredPart == null);
            var res = boltsLogic.Tick(turning, Time.deltaTime);

            PrimaryHint = $"3D CAB RADIO BOLTS  ·  Bolt {boltsLogic.ActiveBolt + 1}/3  ·  Hold [LMB / E / Space] to Ratchet Wrench  ·  Click Bolts (1-3)  ·  Esc: Step back";

            if (turning && boltsLogic.Torque > 0.62f && steelWrench != null)
            {
                boltSparkCooldown -= Time.deltaTime;
                if (boltSparkCooldown <= 0f)
                {
                    boltSparkCooldown = 0.14f;
                    RoadBackPropVisuals.SpawnSparks(steelWrench.position, new Color(1.0f, 0.72f, 0.28f), 8, 1.4f, 0.008f);
                }
            }

            var audio = RoadBackAudio.Instance;
            if (res == BoltTickResult.WrenchSlipped)
            {
                if (steelWrench != null)
                    RoadBackPropVisuals.SpawnSparks(steelWrench.position, new Color(1.0f, 0.84f, 0.45f), 20, 2.0f, 0.010f);
                if (audio != null) audio.PlayAtPoint(audio.TinTagRattleClip, jeepActionWorldPos, 0.85f, 18f, 1.25f);
                RoadBackState.Instance?.EmitNoise(jeepActionWorldPos, 18f, "Wrench slip");
                StatusHint = "CLANG! Wrench slipped off the rusted bolt. Ease off before it shudders!";
                RoadBackState.Instance?.AddCaption("[CLANG! Wrench slips on rusted bolt!]", 2.6f);
            }
            else if (res == BoltTickResult.BoltFreed)
            {
                if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.75f, 1.25f);
                StatusHint = $"Bolt drops free! Ratcheting Bolt {boltsLogic.ActiveBolt + 1} of 3.";
            }
            else if (res == BoltTickResult.AllBoltsFreed)
            {
                if (audio != null) audio.PlayUi(audio.DoorLatchClip, 0.88f, 1.38f);
                StatusHint = "All 3 bolts free! Pulling the Jeep cab radio out.";
                extractingRadio = true;
                if (steelWrench != null) steelWrench.gameObject.SetActive(false);
            }

            SyncJeepBoltsHardware(instant: false, turning: turning);
        }

        private void SyncJeepBoltsHardware(bool instant, bool turning = false)
        {
            if (boltsLogic == null) return;
            for (int i = 0; i < JeepRadioBoltsLogic.BoltCount; i++)
            {
                var bolt = jeepBolts[i];
                if (bolt == null) continue;
                bool freed = boltsLogic.IsBoltFreed(i);
                bolt.gameObject.SetActive(!freed);
                if (!freed)
                {
                    float p = boltsLogic.ProgressAt(i);
                    bolt.localPosition = jeepBoltBasePos[i] + new Vector3(0f, 0f, -0.028f * p);
                    bolt.localRotation = Quaternion.Euler(0f, 0f, p * 720f) * jeepBoltBaseRot[i];
                }
            }

            if (steelWrench != null && !extractingRadio)
            {
                int idx = Mathf.Clamp(boltsLogic.ActiveBolt, 0, JeepRadioBoltsLogic.BoltCount - 1);
                var activeBolt = jeepBolts[idx];
                if (activeBolt != null)
                {
                    Vector3 targetPos = activeBolt.localPosition + new Vector3(0f, 0f, -0.006f);
                    steelWrench.localPosition = instant ? targetPos : Vector3.Lerp(steelWrench.localPosition, targetPos, Time.unscaledDeltaTime * 18f);
                    if (turning) wrenchAngle += Time.unscaledDeltaTime * 190f;
                    float shudder = boltsLogic.Torque > 0.45f ? Mathf.Sin(Time.unscaledTime * 68f) * (boltsLogic.Torque * 9f) : 0f;
                    steelWrench.localRotation = Quaternion.Euler(0f, 0f, -35f + Mathf.PingPong(wrenchAngle, 95f) + shudder);
                }
            }
        }

        // =========================================================================
        // Direct 3D Hover & Click Raycasting
        // =========================================================================
        private void Update()
        {
            if (mode == Mode.None || Time.frameCount == openedFrame) return;

            var state = RoadBackState.Instance;
            if (state != null && (state.IsPaused || state.EndingPlayed || state.IsTransitioning))
            {
                Close();
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && !mouse.leftButton.isPressed)
                pointerHoldingAction = false;

            UpdateHoverAndClick(mouse);

            switch (mode)
            {
                case Mode.Crate:
                    UpdateCrateMode(kb, mouse);
                    break;
                case Mode.Generator:
                    UpdateGeneratorMode(kb);
                    break;
                case Mode.DispatchRadio:
                    UpdateDispatchRadioMode(kb, mouse);
                    break;
                case Mode.TornNote:
                    UpdateTornNoteMode(kb, mouse);
                    break;
                case Mode.JeepBattery:
                    UpdateJeepBatteryMode(kb);
                    break;
                case Mode.JeepRadioBolts:
                    UpdateJeepBoltsMode(kb, mouse);
                    break;
            }
        }

        private void UpdateHoverAndClick(Mouse mouse)
        {
            RoadBackWorkbenchPart nextHover = null;
            if (mouse != null && hostCamera != null && stageRoot != null)
            {
                Ray ray = hostCamera.ScreenPointToRay(mouse.position.ReadValue());
                int hitCount = Physics.RaycastNonAlloc(ray, rayHits, 2.0f, ~0, QueryTriggerInteraction.Collide);
                float bestDist = float.MaxValue;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = rayHits[i];
                    if (h.collider == null || !h.collider.transform.IsChildOf(stageRoot.transform)) continue;
                    var part = h.collider.GetComponentInParent<RoadBackWorkbenchPart>();
                    if (part != null && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        nextHover = part;
                    }
                }
            }

            if (nextHover != hoveredPart)
            {
                hoveredPart = nextHover;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && hoveredPart != null)
            {
                HandlePartClicked(hoveredPart);
            }
        }

        private void HandlePartClicked(RoadBackWorkbenchPart part)
        {
            switch (part.PartId)
            {
                case "padlock-engage":
                    EngageCrateTumbler();
                    break;
                case "padlock-dial":
                    TurnCrateDial(activeCrate != null && activeCrate.LockLogic != null ? activeCrate.LockLogic.ExpectedDirection : 1);
                    break;
                case "pry-bar":
                    pointerHoldingAction = true;
                    break;
                case "gen-yard":
                    activeGenerator?.ToggleCircuit(GeneratorInteractKind.YardBreaker);
                    StatusHint = activeGenerator != null ? activeGenerator.CircuitStatus : "";
                    break;
                case "gen-dispatch":
                    activeGenerator?.ToggleCircuit(GeneratorInteractKind.RouteSelector);
                    StatusHint = activeGenerator != null ? activeGenerator.CircuitStatus : "";
                    break;
                case "gen-load":
                    ToggleGeneratorLoadFrom3D(part.Index);
                    break;
                case "gen-start":
                    if (activeGenerator != null)
                    {
                        activeGenerator.TryPullLever();
                        if (activeGenerator.IsRunning) Close();
                        else StatusHint = activeGenerator.CircuitStatus;
                    }
                    break;
                case "radio-freq":
                    draggingFreqKnob = true;
                    break;
                case "radio-gain":
                    draggingGainKnob = true;
                    break;
                case "radio-ptt":
                    radioPttPressTimer = 0.24f;
                    activeRadioDesk?.Transmit();
                    break;
                case "note-confirm":
                    ConfirmTornNoteMatch();
                    break;
                case "bat-pick-red":
                    selectedClamp = 1;
                    StatusHint = "Holding RED clamp. Click (+) Positive post.";
                    break;
                case "bat-pick-black":
                    selectedClamp = 2;
                    StatusHint = "Holding BLACK clamp. Click (-) Ground post.";
                    break;
                case "bat-post-pos":
                    if (batteryLogic != null)
                    {
                        var res = selectedClamp == 2
                            ? batteryLogic.ConnectBlackToPositive()
                            : batteryLogic.ConnectRedToPositive();
                        HandleBatteryAction(res, part.transform.position);
                    }
                    break;
                case "bat-post-neg":
                    if (batteryLogic != null)
                    {
                        var res = selectedClamp == 1
                            ? batteryLogic.ConnectRedToNegative()
                            : batteryLogic.ConnectBlackToNegative();
                        HandleBatteryAction(res, part.transform.position);
                    }
                    break;
                case "bat-isolator":
                    if (batteryLogic != null)
                        HandleBatteryAction(batteryLogic.ThrowIsolator(), part.transform.position);
                    break;
                case "jeep-bolt":
                    boltsLogic?.SelectBolt(part.Index);
                    StatusHint = $"Wrench seated on Bolt {part.Index + 1}. Hold [E / Space / LMB] to ratchet.";
                    break;
            }
        }
    }
}
