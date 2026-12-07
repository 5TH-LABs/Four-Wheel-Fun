using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Lookout rail observation zone (74,4,68).
    /// Holding Q while looking at the visible patrolling stalker fills a 1-second pencil bar
    /// and updates the patrol sketch with observed landmark legs and the pause dot under the bridge.
    /// Stops updating and greys out if the stalker investigates, pursues, or leaves sight.
    /// </summary>
    public class LookoutObservationZone : MonoBehaviour
    {
        [SerializeField] private float observeFillSeconds = 1.0f;
        [SerializeField] private float maxViewAngle = 36f;

        private StalkerController stalker;
        private RoadBackHUD hud;
        private float fillTimer;
        private string lastObservedLeg = "";
        private bool observedPauseDot;

        private void Start()
        {
            stalker = FindAnyObjectByType<StalkerController>();
            hud = FindAnyObjectByType<RoadBackHUD>();
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player != null) player.SetLookoutZone(this);
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player != null && player.ActiveLookoutZone == this)
            {
                player.SetLookoutZone(null);
            }
        }

        public void UpdateObservation(RoadBackPlayerController player, bool holdingQ, float dt)
        {
            if (stalker == null) stalker = FindAnyObjectByType<StalkerController>();
            if (hud == null) hud = FindAnyObjectByType<RoadBackHUD>();
            if (stalker == null || hud == null || player == null) return;

            bool offPatrol = stalker.CurrentState != StalkerState.Patrol;
            if (offPatrol)
            {
                fillTimer = 0f;
                if (holdingQ)
                {
                    hud.UpdatePatrolSketch(0f, lastObservedLeg, -1, observedPauseDot, true, false, true);
                }
                return;
            }

            if (!holdingQ)
            {
                fillTimer = Mathf.MoveTowards(fillTimer, 0f, dt * 1.5f);
                return;
            }

            bool canSeeStalker = IsStalkerInSight(player);
            int recordedLeg = -1;
            if (canSeeStalker)
            {
                fillTimer = Mathf.Min(observeFillSeconds, fillTimer + dt);
                if (fillTimer >= observeFillSeconds)
                {
                    lastObservedLeg = stalker.GetCurrentPatrolLegLabel();
                    recordedLeg = stalker.CurrentPatrolIndex;
                    if (stalker.IsPausedUnderBridge) observedPauseDot = true;
                }
            }
            else
            {
                fillTimer = Mathf.MoveTowards(fillTimer, 0f, dt * 0.8f);
            }

            hud.UpdatePatrolSketch(
                fillTimer / Mathf.Max(0.05f, observeFillSeconds),
                string.IsNullOrEmpty(lastObservedLeg) ? "Watching far bank..." : lastObservedLeg,
                recordedLeg,
                observedPauseDot,
                false,
                !canSeeStalker,
                true);
        }

        private bool IsStalkerInSight(RoadBackPlayerController player)
        {
            if (player.PlayerCamera == null || stalker == null) return false;
            Vector3 eye = player.PlayerCamera.transform.position;
            Vector3 target = stalker.transform.position + Vector3.up * 1.25f;
            Vector3 toTarget = target - eye;
            float dist = toTarget.magnitude;
            if (dist > 45f) return false;

            float angle = Vector3.Angle(player.PlayerCamera.transform.forward, toTarget.normalized);
            if (angle > maxViewAngle) return false;

            if (Physics.Raycast(eye, toTarget.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == stalker.transform || hit.transform.IsChildOf(stalker.transform);
            }
            return true;
        }
    }
}
