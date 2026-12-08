using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>The felling axe stuck in the chopping stump inside the yard.</summary>
    public sealed class AxePickupInteractable : RoadBackInteractable
    {
        [SerializeField] private GameObject worldAxe;

        private RoadBackFieldKit kit;

        public override string Prompt => "Take the felling axe";
        public override bool CanInteract => base.CanInteract && (!Kit || !Kit.HasAxe);

        private RoadBackFieldKit Kit => kit ? kit : kit = FindAnyObjectByType<RoadBackFieldKit>();

        public void Configure(GameObject axeInStump) => worldAxe = axeInStump;

        public override void Interact(RoadBackPlayerController player)
        {
            if (!Kit || Kit.HasAxe) return;
            Kit.TakeAxe();
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud) hud.ShowToast("A felling axe. Left click to swing. The chain on the gate looks old.", 4.5f);
        }

        public void SetTaken(bool taken)
        {
            if (worldAxe) worldAxe.SetActive(!taken);
            if (TryGetComponent(out Collider trigger)) trigger.enabled = !taken;
        }
    }
}
