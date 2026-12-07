using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>A ladder: fade out, move the player to the other end, fade in.</summary>
    public class ClimbInteractable : RoadBackInteractable
    {
        [SerializeField] private string label = "Climb";
        [SerializeField] private Vector3 destination;
        [SerializeField] private float destinationYaw;
        [Tooltip("Only usable once the station has powered the tower.")]
        [SerializeField] private bool needsTowerPower;

        public Vector3 Destination => destination;
        public override string Prompt => label;

        public override bool CanInteract => base.CanInteract &&
            (!needsTowerPower || (RoadBackState.Instance != null && RoadBackState.Instance.SosAcknowledged));

        public void Configure(string text, Vector3 to, float yaw, bool towerPower)
        {
            label = text;
            destination = to;
            destinationYaw = yaw;
            needsTowerPower = towerPower;
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.RunFadeTeleport("You climb...", 0.4f, () => player.TeleportTo(destination, destinationYaw, true));
            else player.TeleportTo(destination, destinationYaw, true);
        }
    }
}
