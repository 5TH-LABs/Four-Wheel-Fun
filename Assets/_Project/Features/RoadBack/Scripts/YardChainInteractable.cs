using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The chain on the inside of the yard gate. Three axe blows break it and the gate stays open as a second
    /// way in and out. Every blow is loud.
    /// </summary>
    public sealed class YardChainInteractable : RoadBackInteractable
    {
        public const int StrikesNeeded = 3;
        const float Reach = 2.4f;
        const float NoiseRadius = 14f;
        const float OpenDegrees = 100f;

        [SerializeField] private Transform leftLeaf;
        [SerializeField] private Transform rightLeaf;
        [SerializeField] private GameObject[] heldShut; // chain, padlocks, the blocking collider

        private RoadBackFieldKit kit;
        private Quaternion leftClosed, rightClosed;
        private float swing;

        public bool IsOpen { get; private set; }
        public int Strikes { get; private set; }

        private RoadBackFieldKit Kit => kit ? kit : kit = FindAnyObjectByType<RoadBackFieldKit>();

        public override bool CanInteract => base.CanInteract && !IsOpen;

        public override string Prompt =>
            Kit && Kit.ActiveTool == HeldTool.Axe ? "Chop the chain"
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

        public void Strike()
        {
            var state = RoadBackState.Instance;
            if (IsOpen || !state) return;

            Strikes++;
            state.EmitNoise(transform.position, NoiseRadius, "Axe on the chain");
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayUi(audio.DoorLatchClip, 0.9f, 1.5f - Strikes * 0.2f);

            if (Strikes < StrikesNeeded)
            {
                state.AddCaption("[The chain rings and holds. Something out there heard that.]", 2.5f);
                return;
            }
            SetOpen(true);
            state.AddCaption("[The chain drops. The gate swings open.]", 3.5f);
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
            if (!open) Swing(0f);
        }

        private void Update()
        {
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
