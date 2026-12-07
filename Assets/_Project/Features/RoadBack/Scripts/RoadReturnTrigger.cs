using UnityEngine;

namespace FWF.RoadBack
{
    public class RoadReturnTrigger : MonoBehaviour
    {
        [SerializeField] private GameObject forestSpurMarker;
        [SerializeField] private GameObject forestSpurBlockerToDisable;
        [SerializeField] private Vector3 wreckReferencePosition = new Vector3(24.4f, 2.0f, 26.64f);
        [SerializeField] private float wreckReturnRadius = 7.4f;

        private bool triggered;
        private RoadBackPlayerController returningPlayer;
        private Transform wreckTransform;

        public void Configure(
            Vector3 targetPos,
            float targetYaw,
            GameObject spurMarker,
            GameObject spurBlocker,
            WreckAmbience ambience)
        {
            forestSpurMarker = spurMarker;
            forestSpurBlockerToDisable = spurBlocker;
        }

        private void Start()
        {
            var wreckObj = GameObject.Find("WreckCollider");
            if (wreckObj != null) wreckTransform = wreckObj.transform;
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
            RoadBackState.Instance?.MarkWashoutReached();
        }

        private void Update()
        {
            if (!returningPlayer) return;
            Vector3 anchor = wreckTransform ? wreckTransform.position : wreckReferencePosition;
            Vector3 delta = returningPlayer.transform.position - anchor;
            float r2 = wreckReturnRadius * wreckReturnRadius;
            if (delta.x * delta.x + delta.z * delta.z > r2) return;

            returningPlayer = null;
            if (forestSpurMarker) forestSpurMarker.SetActive(true);
            if (forestSpurBlockerToDisable) forestSpurBlockerToDisable.SetActive(false);
            RoadBackState.Instance?.MarkRoadReturned();
        }
    }
}
