using UnityEngine;

namespace FWF.RoadBack
{
    public enum RepairPartType
    {
        Fuse,
        Cable
    }

    /// <summary>
    /// Collects the Fuse (Camp) or Power Cable (Cable Shed) once.
    /// Prevents duplicate pickups and sets the Cable Shed checkpoint on cable pickup.
    /// </summary>
    public class PickupItemInteractable : RoadBackInteractable
    {
        [SerializeField] private RepairPartType partType = RepairPartType.Fuse;

        private bool collected;

        public RepairPartType PartType => partType;
        public bool IsCollected => collected;

        public void Configure(RepairPartType type, string prompt)
        {
            partType = type;
            SetPrompt(prompt);
        }

        RoadBackFieldKit fieldKit;
        void Awake() => fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
        public override bool CanInteract => base.CanInteract && !collected && (partType != RepairPartType.Cable || !fieldKit || fieldKit.ClearedCulvert);

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            var state = RoadBackState.Instance;
            bool ok = false;

            if (partType == RepairPartType.Fuse)
            {
                ok = state == null || state.CollectFuse();
            }
            else
            {
                ok = state == null || state.CollectCable();
            }

            if (!ok) return;

            collected = true;
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.InteractChimeClip, 0.7f);
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (partType == RepairPartType.Fuse)
            {
                if (hud != null) hud.ShowToast("Station fuse recovered. Your handset is flashing — open Tab to answer.");
            }
            else
            {
                if (hud != null) hud.ShowToast("Power cable secured. Checkpoint saved at Cable Shed. Your handset is flashing.");
            }

            gameObject.SetActive(false);
        }
    }
}
