using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Marks the creaky center span of the bridge (X=85..91), adding +4m to footstep noise radius.
    /// </summary>
    public class BridgeCreakyZone : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player != null) player.SetOnCreakyBridge(true);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player != null) player.SetOnCreakyBridge(false);
        }
    }
}
