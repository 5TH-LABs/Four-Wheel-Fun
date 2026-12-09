using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The chain on the inside of the yard gate. Mounts 3 weathered 3D CrackedChainLink props
    /// across the gate latch; one stressed link visibly glints & sparks in rhythm. Aim and swing
    /// the 3D axe (tap or hold-and-release LMB) when the stressed link flares to snap all 3 links.
    /// </summary>
    public sealed class YardChainInteractable : RoadBackInteractable
    {
        public const int StrikesNeeded = 3;
        public const float SweetSpotMin = 0.34f;
        public const float SweetSpotMax = 0.66f;
        const float Reach = 2.4f;
        const float NoiseRadius = 14f;
        const float MissNoiseRadius = 28f;
        const float OpenDegrees = 100f;

        [SerializeField] private Transform leftLeaf;
        [SerializeField] private Transform rightLeaf;
        [SerializeField] private GameObject[] heldShut; // chain, padlocks, the blocking collider

        private sealed class ChainLinkVisual
        {
            public GameObject Root;
            public GameObject Intact;
            public GameObject Cracked;
            public GameObject CrackGlow;
            public Renderer CrackGlowRenderer;
            public GameObject SnappedA;
            public GameObject SnappedB;
        }

        private RoadBackFieldKit kit;
        private Quaternion leftClosed, rightClosed;
        private float swing;
        private float timingPhase = 0.5f;
        private bool freezeTimingForTest;
        private readonly ChainLinkVisual[] linkVisuals = new ChainLinkVisual[StrikesNeeded];
        private GameObject linksHolder;

        public bool IsOpen { get; private set; }
        public int Strikes { get; private set; }
        public float TimingPos => Mathf.PingPong(timingPhase, 1f);
        public bool InSweetSpot => TimingPos >= SweetSpotMin && TimingPos <= SweetSpotMax;
        public bool ShowTimingBar => !IsOpen && Kit != null && Kit.ActiveTool == HeldTool.Axe &&
            Camera.main != null && InReach(Camera.main.transform);

        public void SetTimingPosForTest(float normalized)
        {
            timingPhase = Mathf.Clamp01(normalized);
            freezeTimingForTest = true;
        }

        private RoadBackFieldKit Kit => kit ? kit : kit = FindAnyObjectByType<RoadBackFieldKit>();

        public override bool CanInteract => base.CanInteract && !IsOpen;

        public override string Prompt =>
            Kit && Kit.ActiveTool == HeldTool.Axe
                ? (InSweetSpot ? "WEAK LINK FLARING — Swing Axe NOW! [LMB / E]" : $"Watch the glowing rusted link ({Strikes}/{StrikesNeeded}) — hold/tap LMB to chop")
            : Kit && Kit.HasAxe ? "Chained gate (take out the axe)"
            : "Chained gate (something heavy could break it)";

        public void Configure(Transform left, Transform right, GameObject[] holding)
        {
            leftLeaf = left;
            rightLeaf = right;
            heldShut = holding;
        }

        private void Awake()
        {
            if (leftLeaf) leftClosed = leftLeaf.rotation;
            if (rightLeaf) rightClosed = rightLeaf.rotation;
        }

        private void Start()
        {
            Mount3DChainLinks();
            RefreshLinkStages();
        }

        private void Mount3DChainLinks()
        {
            if (linksHolder != null) return;
            var prefab = RoadBackPropVisuals.LoadPropPrefab("CrackedChainLink");
            if (prefab == null) return;

            linksHolder = new GameObject("DiegeticChainLinks3D");
            linksHolder.transform.SetParent(transform, false);
            linksHolder.transform.localPosition = Vector3.zero;
            linksHolder.transform.localRotation = Quaternion.identity;

            for (int i = 0; i < StrikesNeeded; i++)
            {
                var inst = Instantiate(prefab, linksHolder.transform);
                inst.name = $"YardChainLink3D_{i + 1}";
                RoadBackPropVisuals.ApplyPbrMaterials(inst);
                float xOff = (i - 1) * 0.145f;
                inst.transform.localPosition = new Vector3(xOff, 0.02f, 0.055f);
                inst.transform.localRotation = Quaternion.Euler(i == 1 ? 0f : 38f, 0f, 0f);
                inst.transform.localScale = Vector3.one * 1.45f;

                var glow = RoadBackPropVisuals.FindChildDeep(inst.transform, "ChainLink_CrackGlow");
                linkVisuals[i] = new ChainLinkVisual
                {
                    Root = inst,
                    Intact = RoadBackPropVisuals.FindChildDeep(inst.transform, "ChainLink_Intact")?.gameObject,
                    Cracked = RoadBackPropVisuals.FindChildDeep(inst.transform, "ChainLink_Cracked")?.gameObject,
                    CrackGlow = glow != null ? glow.gameObject : null,
                    CrackGlowRenderer = glow != null ? glow.GetComponent<Renderer>() : null,
                    SnappedA = RoadBackPropVisuals.FindChildDeep(inst.transform, "ChainLink_Snapped_A")?.gameObject,
                    SnappedB = RoadBackPropVisuals.FindChildDeep(inst.transform, "ChainLink_Snapped_B")?.gameObject
                };
            }
        }

        private void RefreshLinkStages()
        {
            if (linksHolder != null) linksHolder.SetActive(!IsOpen);
            for (int i = 0; i < linkVisuals.Length; i++)
            {
                var lv = linkVisuals[i];
                if (lv == null) continue;
                bool snapped = IsOpen || i < Strikes;
                bool activeWeak = !IsOpen && i == Strikes;

                if (lv.Intact != null) lv.Intact.SetActive(!snapped && !activeWeak);
                if (lv.Cracked != null) lv.Cracked.SetActive(activeWeak);
                if (lv.CrackGlow != null) lv.CrackGlow.SetActive(activeWeak);
                if (lv.SnappedA != null) lv.SnappedA.SetActive(snapped);
                if (lv.SnappedB != null) lv.SnappedB.SetActive(snapped);
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (IsOpen) return;
            if (Kit && Kit.ActiveTool == HeldTool.Axe)
            {
                Kit.SwingAxe();
                return;
            }
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud) hud.ShowToast("Chained from this side. The old links would not survive an axe.", 3.5f);
        }

        /// <summary>True when someone inside the yard is close to the chain and facing it.</summary>
        public bool InReach(Transform eye)
        {
            Vector3 to = transform.position - eye.position;
            return to.magnitude <= Reach && Vector3.Angle(eye.forward, to) <= 40f &&
                   Vector3.Dot(eye.position - transform.position, transform.forward) > -0.3f;
        }

        public void Strike(bool? timedHit = null)
        {
            var state = RoadBackState.Instance;
            if (IsOpen || !state) return;

            bool cleanHit = timedHit ?? InSweetSpot;
            var audio = RoadBackAudio.Instance;
            Vector3 sparkPos = Strikes < linkVisuals.Length && linkVisuals[Strikes]?.Root != null
                ? linkVisuals[Strikes].Root.transform.position
                : transform.position;

            if (!cleanHit)
            {
                RoadBackPropVisuals.SpawnSparks(sparkPos, new Color(0.85f, 0.92f, 1.0f), 14, 3.2f, 0.014f);
                state.EmitNoise(transform.position, MissNoiseRadius, "Axe glance clang");
                if (audio) audio.PlayUi(audio.TinTagRattleClip, 0.95f, 1.35f);
                state.AddCaption("[CLANG! The blade glances off a solid link — loud echo across the yard!]", 3.2f);
                return;
            }

            RoadBackPropVisuals.SpawnSparks(sparkPos, new Color(1.0f, 0.68f, 0.20f), 26, 3.4f, 0.018f);
            Strikes++;
            RefreshLinkStages();
            state.EmitNoise(transform.position, NoiseRadius, "Axe on the chain");
            if (audio) audio.PlayUi(audio.DoorLatchClip, 0.9f, 1.5f - Strikes * 0.2f);

            if (Strikes < StrikesNeeded)
            {
                state.AddCaption($"[Clean strike ({Strikes}/{StrikesNeeded}) — the rusted link snaps! Watch the next stressed link.]", 2.8f);
                return;
            }
            SetOpen(true);
            if (audio) audio.PlayAtPoint(audio.MetalDoorClip, transform.position, 0.72f, 24f);
            state.AddCaption("[The final link splits. The heavy metal gate swings open.]", 3.5f);
            if (Kit) Kit.OpenYardGate();
        }

        /// <summary>Also used when a checkpoint is restored, which snaps a shut gate closed.</summary>
        public void SetOpen(bool open)
        {
            IsOpen = open;
            Strikes = open ? StrikesNeeded : 0;
            if (heldShut != null)
                foreach (var part in heldShut)
                    if (part) part.SetActive(!open);
            RefreshLinkStages();
            if (!open) Swing(0f);
        }

        private void Update()
        {
            if (!IsOpen && !freezeTimingForTest)
            {
                var state = RoadBackState.Instance;
                if (state == null || (!state.IsPaused && !state.IsInStartFlow))
                {
                    float speed = state != null && state.ReduceCameraMotion ? 0.65f : 1.05f;
                    timingPhase += Time.deltaTime * speed;
                }
            }

            // Diegetic visual cue directly on the 3D stressed chain link (zero flat UI timing bar!)
            if (!IsOpen && Strikes < linkVisuals.Length)
            {
                var active = linkVisuals[Strikes];
                if (active != null && active.CrackGlowRenderer != null)
                {
                    float distFromCenter = Mathf.Abs(TimingPos - 0.5f);
                    float flare = Mathf.Clamp01(1f - distFromCenter / 0.24f);
                    bool hot = InSweetSpot;
                    Color baseCol = hot ? new Color(1.0f, 0.80f, 0.28f) : new Color(0.55f, 0.24f, 0.08f);
                    Color emitCol = hot
                        ? new Color(1.0f, 0.68f, 0.16f) * (2.2f + flare * 2.4f)
                        : new Color(0.75f, 0.28f, 0.06f) * (0.25f + flare * 0.6f);
                    RoadBackPropVisuals.SetRendererGlow(active.CrackGlowRenderer, baseCol, emitCol);
                    if (active.Root != null)
                    {
                        float jitter = hot ? Mathf.Sin(Time.time * 42f) * 2.8f : 0f;
                        active.Root.transform.localRotation = Quaternion.Euler((Strikes == 1 ? 0f : 38f) + jitter, 0f, 0f);
                    }
                }
            }

            if (IsOpen && swing < 1f) Swing(Mathf.MoveTowards(swing, 1f, Time.deltaTime * 1.4f));
        }

        private void Swing(float amount)
        {
            swing = amount;
            if (leftLeaf) leftLeaf.rotation = Quaternion.AngleAxis(-OpenDegrees * amount, Vector3.up) * leftClosed;
            if (rightLeaf) rightLeaf.rotation = Quaternion.AngleAxis(OpenDegrees * amount, Vector3.up) * rightClosed;
        }
    }
}
