using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Grants the 1-second grace window to latch the radio room door upon first crossing inside.
    /// </summary>
    public class RadioDoorGraceTrigger : MonoBehaviour
    {
        [SerializeField] private RadioRoomDoorLatch latch;

        public void Configure(RadioRoomDoorLatch doorLatch)
        {
            latch = doorLatch;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (latch == null) return;
            if (other.GetComponentInParent<RoadBackPlayerController>() != null)
            {
                latch.NotifyPlayerEnteredDoorway();
            }
        }
    }
}
