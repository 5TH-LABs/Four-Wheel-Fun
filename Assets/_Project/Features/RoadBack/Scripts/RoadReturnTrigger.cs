using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// One-time looping road return at (21,2,46).
    /// On the first westbound crossing, fades briefly, returns the player to (10,2,25) facing east,
    /// reveals the lit forest spur marker at (26,2,25), and prevents further repeats.
    /// </summary>
    public class RoadReturnTrigger : MonoBehaviour
    {
        [SerializeField] private Vector3 returnPosition = new Vector3(10f, 2f, 25f);
        [SerializeField] private float returnYaw = 90f;
        [SerializeField] private GameObject forestSpurMarker;
        [SerializeField] private GameObject forestSpurBlockerToDisable;
        [SerializeField] private WreckAmbience wreckAmbience;

        private bool triggered;

        public void Configure(
            Vector3 targetPos,
            float targetYaw,
            GameObject spurMarker,
            GameObject spurBlocker,
            WreckAmbience ambience)
        {
            returnPosition = targetPos;
            returnYaw = targetYaw;
            forestSpurMarker = spurMarker;
            forestSpurBlockerToDisable = spurBlocker;
            wreckAmbience = ambience;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggered) return;
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;

            TriggerReturn(player);
        }

        public void TriggerReturn(RoadBackPlayerController player)
        {
            if (triggered) return;
            triggered = true;

            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();

            void ApplyReturn()
            {
                if (player != null)
                {
                    player.TeleportTo(returnPosition, returnYaw, true);
                }
                if (forestSpurMarker != null) forestSpurMarker.SetActive(true);
                if (forestSpurBlockerToDisable != null) forestSpurBlockerToDisable.SetActive(false);
                if (wreckAmbience != null) wreckAmbience.RestartCabPhrase();
                if (state != null)
                {
                    state.MarkRoadReturned();
                    state.AddCaption("[Same cab song and hazard light ahead...]");
                }
            }

            if (hud != null)
            {
                hud.RunFadeTeleport("The road bends back...", 0.45f, ApplyReturn);
            }
            else
            {
                ApplyReturn();
            }
        }
    }
}
