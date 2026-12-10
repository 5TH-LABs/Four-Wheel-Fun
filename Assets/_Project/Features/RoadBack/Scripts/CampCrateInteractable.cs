using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 1 (3 stages): randomized camp crates with painted ring, coloured strap, and weathered rotary padlock.
    /// Stage 1: Identify via torn tag, walkie clue vs. mimic, and risky knock test (Q).
    /// Stage 2: Crack the 3-tumbler rotary padlock (live world, by ear/feel or yard codes).
    /// Stage 3: Pry the swollen lid open without snapping the wood. Wrong crates collapse inward for 1 damage.
    /// </summary>
    public class CampCrateInteractable : RoadBackInteractable
    {
        [SerializeField] private bool isCorrectCrate;
        [SerializeField] private Transform lidPivot;
        [SerializeField] private GameObject[] revealOnOpen;
        [SerializeField] private string symbolName = "painted ring";

        private bool opened;
        private float openLerp;
        private Transform shell;
        private Bounds shellBounds;
        private RoadBackFieldKit fieldKit;
        private GameObject padlockInstance;
        private Transform padlockDial;
        private Quaternion padlockDialBaseRot = Quaternion.identity;
        private float knockCooldown;
        private float lidRattleTimer;

        public bool IsOpened => opened;
        public bool IsCorrectCrate => isCorrectCrate;
        public CampCrateLockLogic LockLogic { get; private set; }
        public Transform CrateRoot => lidPivot != null && lidPivot.parent != null ? lidPivot.parent : transform.parent;

        public void Configure(bool correct, string symbol, Transform lid, GameObject[] revealObjects)
        {
            isCorrectCrate = correct;
            symbolName = symbol;
            lidPivot = lid;
            revealOnOpen = revealObjects;
            SetPrompt("Open storage crate");
            if (revealOnOpen != null)
            {
                foreach (var obj in revealOnOpen)
                {
                    if (obj != null) obj.SetActive(false);
                }
            }
        }

        private void Start()
        {
            fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
            CampCrateCoordinator.EnsureInitialized();
            CacheShellBounds();
        }

        internal void TransferIdentityTo(CampCrateInteractable other, Vector3 contentShift)
        {
            bool myCorrect = isCorrectCrate;
            string mySymbol = symbolName;
            GameObject[] myReveal = revealOnOpen;

            isCorrectCrate = other.isCorrectCrate;
            symbolName = other.symbolName;
            revealOnOpen = other.revealOnOpen;

            other.isCorrectCrate = myCorrect;
            other.symbolName = mySymbol;
            other.revealOnOpen = myReveal;

            if (other.revealOnOpen != null)
            {
                foreach (var obj in other.revealOnOpen)
                {
                    if (obj == null) continue;
                    obj.transform.position += contentShift;
                    obj.SetActive(false);
                }
            }
            if (revealOnOpen != null)
            {
                foreach (var obj in revealOnOpen)
                {
                    if (obj == null) continue;
                    obj.transform.position -= contentShift;
                    obj.SetActive(false);
                }
            }

            CacheShellBounds();
            other.CacheShellBounds();
        }

        private void CacheShellBounds()
        {
            shell = null;
            shellBounds = default;
            if (!lidPivot || lidPivot.parent == null) return;
            shell = lidPivot.parent.Find("OC_Crate_Visual") ?? lidPivot.parent.Find("CrateFallback");
            if (!shell) return;
            var faces = shell.GetComponentsInChildren<Renderer>();
            if (faces.Length == 0) return;
            shellBounds = faces[0].bounds;
            foreach (var face in faces) shellBounds.Encapsulate(face.bounds);
        }

        internal void InitializePuzzle(int[] combination, GameObject padlockPrefab, Material ironMat, Material brassMat)
        {
            LockLogic = new CampCrateLockLogic(combination[0], combination[1], combination[2]);
            if (padlockInstance != null) Destroy(padlockInstance);
            if (padlockPrefab == null) return;

            CacheShellBounds();
            Transform anchor = lidPivot != null && lidPivot.parent != null ? lidPivot.parent : transform;
            padlockInstance = Instantiate(padlockPrefab, anchor);
            padlockInstance.name = "CratePadlock";
            if (shellBounds.size.y > 0.05f)
            {
                padlockInstance.transform.position = new Vector3(
                    shellBounds.center.x,
                    shellBounds.max.y - 0.14f,
                    shellBounds.min.z - 0.032f);
            }
            else
            {
                padlockInstance.transform.localPosition = new Vector3(0f, 0.2f, -0.45f);
            }
            padlockInstance.transform.localRotation = Quaternion.identity;
            padlockInstance.transform.localScale = Vector3.one * 1.18f;
            RoadBackPropVisuals.ApplyPbrMaterials(padlockInstance);
            padlockDial = RoadBackPropVisuals.FindChildDeep(padlockInstance.transform, "Padlock_Dial")
                          ?? padlockInstance.transform.Find("PadlockDial");
            if (padlockDial != null) padlockDialBaseRot = padlockDial.localRotation;
        }

        public void SyncPadlockDialVisual()
        {
            if (padlockDial == null || LockLogic == null) return;
            float angle = (LockLogic.Dial / (float)CampCrateLockLogic.DialSize) * 360f;
            padlockDial.localRotation = Quaternion.Euler(0f, 0f, angle) * padlockDialBaseRot;
        }

        public override string Prompt => $"Open the crate ({symbolName})  [Q: Knock]";
        public override bool CanInteract => base.CanInteract && !opened && !RoadBackState.IsLastSignalLoop;

        /// <summary>Stage 1 risky test: knock on the lid to listen for dense fuse weight vs. hollow rot.</summary>
        public void Knock(RoadBackPlayerController player)
        {
            if (!CanInteract || knockCooldown > 0f) return;
            knockCooldown = 1.2f;
            lidRattleTimer = 0.36f;

            var audio = RoadBackAudio.Instance;
            if (audio != null)
            {
                if (isCorrectCrate)
                {
                    audio.PlayAtPoint(audio.FootstepRockClip, transform.position, 0.58f, 14f, 0.72f);
                    audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.32f, 12f, 1.35f);
                }
                else
                {
                    audio.PlayAtPoint(audio.FootstepPlankClip, transform.position, 0.65f, 14f, 1.15f);
                }
            }

            var state = RoadBackState.Instance;
            if (state != null)
            {
                state.EmitNoise(transform.position, 12f, "Crate knock");
                state.AddCaption(isCorrectCrate
                    ? "[Dense muffled thud. Something metallic shifted inside.]"
                    : "[Hollow rattle. Rotten boards, nothing heavy inside.]", 3.2f);
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            if (fieldKit != null && !fieldKit.HasHandset)
            {
                var earlyHud = FindAnyObjectByType<RoadBackHUD>();
                if (earlyHud != null)
                    earlyHud.ShowToast("Check the maintenance bench and flashing handset before sorting the crates.", 3.5f);
                RoadBackState.Instance?.AddCaption("[Something is flashing on the maintenance bench behind you.]", 3.2f);
                return;
            }

            if (LockLogic == null)
            {
                LockLogic = new CampCrateLockLogic(14, 27, 8);
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
            {
                hud.OpenCratePuzzle(this);
            }
            else
            {
                CompletePuzzle();
            }
        }

        /// <summary>Called when the player finishes Stage 2 (padlock) and Stage 3 (pry), or by tests.</summary>
        public void CompletePuzzle()
        {
            if (opened) return;
            opened = true;
            if (padlockInstance != null) padlockInstance.SetActive(false);

            if (!isCorrectCrate)
            {
                StartCoroutine(BreakLid());
                return;
            }

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.6f, 12f, 0.85f);
            }

            if (revealOnOpen != null)
            {
                foreach (var obj in revealOnOpen)
                {
                    if (obj != null) obj.SetActive(true);
                }
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.ReachCampCheckpoint();
                RoadBackState.Instance.AddCaption("[Crate opened: Fuse and torn warning inside]");
            }
            if (hud != null)
            {
                hud.ShowToast("The right crate. Take the fuse and read the warning.");
            }
        }

        /// <summary>If a wrong crate's rotten lid is cracked twice during Stage 3, it immediately collapses.</summary>
        public void CollapseWrongCrate()
        {
            if (opened || isCorrectCrate) return;
            opened = true;
            if (padlockInstance != null) padlockInstance.SetActive(false);
            StartCoroutine(BreakLid());
        }

        private System.Collections.IEnumerator BreakLid()
        {
            yield return new WaitForSeconds(0.32f);
            if (shell && shellBounds.size.y > 0f)
            {
                shell.gameObject.SetActive(false);
                var marks = lidPivot.parent.Find("Crate markings");
                if (marks) marks.gameObject.SetActive(false);
                var wood = GetComponent<Renderer>() != null ? GetComponent<Renderer>().sharedMaterial : null;
                var size = shellBounds.size;
                var centre = shellBounds.center;
                var frame = lidPivot.parent;
                foreach (float side in new[] { -1f, 1f })
                {
                    EncounterFixture.Part(frame, "Crate side", PrimitiveType.Cube,
                        centre + Vector3.right * (side * size.x * 0.47f),
                        new Vector3(0.06f, size.y, size.z), wood);
                    float height = side < 0f ? size.y * 0.54f : size.y;
                    EncounterFixture.Part(frame, "Cracked end board", PrimitiveType.Cube,
                        new Vector3(centre.x, shellBounds.min.y + height * 0.5f, centre.z + side * size.z * 0.47f),
                        new Vector3(size.x, height, 0.06f), wood);
                }
            }
            if (lidPivot) lidPivot.localRotation = Quaternion.Euler(-67f, 5f, 12f);
            var audio = RoadBackAudio.Instance;
            if (audio)
            {
                audio.PlayAtPoint(audio.FootstepPlankClip, transform.position, 0.95f, 16f, 0.68f);
                audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.7f, 16f, 0.8f);
            }
            var state = RoadBackState.Instance;
            if (!state) yield break;
            state.AddCaption("[The rotten crate lid snaps inward on your hand!]");
            RoadBackVoicePlayer.Instance?.TriggerWrongCrateHit();
            state.TakeDamage();
        }

        private void Update()
        {
            if (knockCooldown > 0f) knockCooldown -= Time.deltaTime;
            if (!opened && lidRattleTimer > 0f && lidPivot != null)
            {
                lidRattleTimer -= Time.deltaTime;
                float amp = (isCorrectCrate ? 1.6f : 4.2f) * Mathf.Clamp01(lidRattleTimer / 0.36f);
                float rattle = Mathf.Sin(Time.time * (isCorrectCrate ? 34f : 56f)) * amp;
                lidPivot.localRotation = Quaternion.Euler(Mathf.Abs(rattle), 0f, rattle * 0.4f);
                if (lidRattleTimer <= 0f) lidPivot.localRotation = Quaternion.identity;
            }
            if (!isCorrectCrate || !opened || lidPivot == null || openLerp >= 1f) return;
            openLerp = Mathf.MoveTowards(openLerp, 1f, Time.deltaTime * 3.5f);
            lidPivot.localRotation = Quaternion.Euler(105f * openLerp, 0f, 0f);
        }
    }
}
