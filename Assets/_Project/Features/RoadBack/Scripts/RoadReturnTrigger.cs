using UnityEngine;

namespace FWF.RoadBack
{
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

            returningPlayer = player;
            RoadBackState.Instance?.SetObjective("The road is washed out. Walk back to the wreck.");
        }

        private RoadBackPlayerController returningPlayer;

        private void Update()
        {
            if (!returningPlayer) return;
            Vector3 delta = returningPlayer.transform.position - new Vector3(18f, 2f, 25f);
            if (delta.x * delta.x + delta.z * delta.z > 25f) return;
            returningPlayer = null;
            if (forestSpurMarker) forestSpurMarker.SetActive(true);
            if (forestSpurBlockerToDisable) forestSpurBlockerToDisable.SetActive(false);
            RoadBackState.Instance?.MarkRoadReturned();
        }
    }
}
