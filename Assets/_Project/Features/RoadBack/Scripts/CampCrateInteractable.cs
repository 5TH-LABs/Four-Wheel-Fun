using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 1: three crates, each with a painted ring and a strap. The torn tag and the walkie each rule one out.
    /// Strained lids break once; the matching crate reveals the fuse and camp warning.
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

        public bool IsOpened => opened;
        public bool IsCorrectCrate => isCorrectCrate;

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

        RoadBackFieldKit fieldKit;
        void Start()
        {
            fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
            if (isCorrectCrate || !lidPivot) return;
            // Nothing on the outside may tell a wrong crate from the right one: only the ring and the strap.
            shell = lidPivot.parent.Find("OC_Crate_Visual") ?? lidPivot.parent.Find("CrateFallback");
            if (!shell) return;
            var faces = shell.GetComponentsInChildren<Renderer>();
            if (faces.Length == 0) return;
            shellBounds = faces[0].bounds;
            foreach (var face in faces) shellBounds.Encapsulate(face.bounds);
        }
        public override string Prompt => $"Open the crate ({symbolName})";
        public override bool CanInteract => base.CanInteract && !opened;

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
            opened = true;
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

        private System.Collections.IEnumerator BreakLid()
        {
            yield return new WaitForSeconds(0.32f);
            // The organizer mesh includes a baked-in lid. Replace its closed shell with
            // separated boards so the inward-folded lid is visible from the approach.
            if (shell && shellBounds.size.y > 0f)
            {
                shell.gameObject.SetActive(false);
                var marks = lidPivot.parent.Find("Crate markings");
                if (marks) marks.gameObject.SetActive(false);
                var wood = GetComponent<Renderer>().sharedMaterial;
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
            state.AddCaption("[The crate lid snaps inward.]");
            state.TakeDamage();
        }

        private void Update()
        {
            if (!isCorrectCrate || !opened || lidPivot == null || openLerp >= 1f) return;
            openLerp = Mathf.MoveTowards(openLerp, 1f, Time.deltaTime * 3.5f);
            lidPivot.localRotation = Quaternion.Euler(105f * openLerp, 0f, 0f);
        }
    }
}
