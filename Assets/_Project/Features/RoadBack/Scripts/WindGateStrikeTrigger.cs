using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Trigger child mounted on the swinging gate leaf so hitting the player during a slam resets them to the safe pad.
    /// </summary>
    public class WindGateStrikeTrigger : MonoBehaviour
    {
        [SerializeField] private WindGateController gate;

        public void Configure(WindGateController controller)
        {
            gate = controller;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (gate == null) return;
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player != null)
            {
                gate.OnPlayerStruck(player);
            }
        }
    }
}
