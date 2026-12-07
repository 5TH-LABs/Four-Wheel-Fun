using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 1: Camp crate matching the broken-circle maintenance tag.
    /// Wrong crates stay open showing ordinary supplies; the matching middle crate reveals the Fuse and Camp Warning.
    /// </summary>
    public class CampCrateInteractable : RoadBackInteractable
    {
        [SerializeField] private bool isCorrectCrate;
        [SerializeField] private Transform lidPivot;
        [SerializeField] private GameObject[] revealOnOpen;
        [SerializeField] private string symbolName = "Broken Circle";

        private bool opened;
        private float openLerp;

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
        void Start() => fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
        public override string Prompt => "Open storage crate";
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
            if (isCorrectCrate)
            {
                if (RoadBackState.Instance != null)
                {
                    RoadBackState.Instance.ReachCampCheckpoint();
                    RoadBackState.Instance.AddCaption("[Crate opened: Fuse and torn warning inside]");
                }
                if (hud != null)
                {
                    hud.ShowToast("Matched the broken-circle mark! Take the fuse and read the warning.");
                }
            }
            else
            {
                if (hud != null)
                {
                    RoadBackState.Instance?.TakeDamage();
                    hud.ShowToast($"The lid snaps on your hand. Only supplies inside ({symbolName}). Check the maintenance tag by the shelter entry.");
                }
            }
        }

        private void Update()
        {
            if (!opened || lidPivot == null || openLerp >= 1f) return;
            openLerp = Mathf.MoveTowards(openLerp, 1f, Time.deltaTime * 3.5f);
            lidPivot.localRotation = Quaternion.Euler(105f * openLerp, 0f, 0f);
        }
    }
}
