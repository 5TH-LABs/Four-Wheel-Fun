using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The mesh gate at the foot of the tower stairs. It is on the station circuit, so it swings open
    /// once the dispatch radio has been answered.
    /// </summary>
    public sealed class TowerAccessGate : RoadBackInteractable
    {
        const float OpenAngle = -100f;
        const float SwingDegreesPerSecond = 120f;

        [SerializeField] private Transform hinge;
        [SerializeField] private Collider barrier;

        private float angle;

        public bool IsOpen => barrier != null && !barrier.enabled;
        public override string Prompt => "Tower gate (no power: reach rescue from the radio desk)";
        public override bool CanInteract => base.CanInteract && !IsOpen;

        public void Configure(Transform leafHinge, Collider block)
        {
            hinge = leafHinge;
            barrier = block;
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("The gate lock has no power. Reach rescue from the radio desk first.");
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            bool open = state != null && state.SosAcknowledged;
            if (barrier != null) barrier.enabled = !open;

            float target = open ? OpenAngle : 0f;
            if (hinge == null || Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, SwingDegreesPerSecond * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
