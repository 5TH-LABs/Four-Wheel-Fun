using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// A medic pack lying in the world. Taking it puts one in the field kit (Tab), where opening
    /// it fills the health bar. The pack itself never heals on pickup: the player chooses when.
    /// </summary>
    public sealed class MedkitPickupInteractable : RoadBackInteractable
    {
        private bool taken;
        private RoadBackFieldKit kit;

        public override string Prompt => "Take the medic pack";
        public override bool CanInteract => base.CanInteract && !taken;

        /// <summary>True once this pack has been picked up.</summary>
        public bool IsTaken => taken;

        private RoadBackFieldKit Kit => kit ? kit : kit = FindAnyObjectByType<RoadBackFieldKit>();

        public override void Interact(RoadBackPlayerController player)
        {
            if (taken || Kit == null) return;
            taken = true;
            Kit.TakeMedkit();

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
                hud.ShowToast(Kit.Medkits > 1
                    ? $"Medic pack stowed. You are carrying {Kit.Medkits}. Open Tab to use one."
                    : "Medic pack stowed. Open Tab and use it when you are hurt.", 4f);

            // Put the glow out before the pack goes: it marks a pack lying in the road, and
            // there is no longer one lying here.
            var glow = GetComponent<MedkitGlow>();
            if (glow != null) glow.SetLit(false);

            gameObject.SetActive(false);
        }
    }
}
