using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Water hazard at the runoff (62,2.6,67) and ravine floor safety net.
    /// Returns the player quickly to the dry shelf keeping all collected parts.
    /// </summary>
    public class RunoffHazardTrigger : MonoBehaviour
    {
        [SerializeField] private Vector3 dryReturnPosition = new Vector3(58f, 3f, 66f);
        [SerializeField] private float dryReturnYaw = 90f;
        [SerializeField] private string captionMessage = "Swept off footing — returning to the dry bank.";

        private bool busy;

        public void Configure(Vector3 returnPos, float yaw, string message)
        {
            dryReturnPosition = returnPos;
            dryReturnYaw = yaw;
            captionMessage = message;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (busy) return;
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;

            busy = true;
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.FootstepPlankClip, player.transform.position, 0.8f, 16f, 0.65f);
            }

            if (RoadBackState.Instance != null && !RoadBackState.Instance.TakeDamage()) return;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
            {
                hud.RunFadeTeleport(captionMessage, 0.55f, () =>
                {
                    player.TeleportTo(dryReturnPosition, dryReturnYaw, true);
                    busy = false;
                });
            }
            else
            {
                player.TeleportTo(dryReturnPosition, dryReturnYaw, true);
                busy = false;
            }
        }
    }
}
