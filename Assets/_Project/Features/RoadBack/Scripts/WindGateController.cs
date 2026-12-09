using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    public enum WindGatePhase
    {
        OpenHold,
        RattleWarning,
        Slamming,
        ClosedHold,
        Opening,
        WedgedOpen
    }

    /// <summary>
    /// Swinging service trail wind gate at (114,5,59.5).
    /// Repeatable wind cycle with 2.5s open hold and metal rattle warning before slamming shut.
    /// Striking the player pushes them back to the safe near pad keeping all parts.
    /// </summary>
    public class WindGateController : MonoBehaviour
    {
        [SerializeField] private Transform hingePivot;
        [SerializeField] private Collider strikeTrigger;
        [SerializeField] private Vector3 safeNearPadPosition = new Vector3(111f, 5f, 61f);
        [SerializeField] private float safeNearPadYaw = 115f;
        [SerializeField] private float openAngleY = -88f;
        [SerializeField] private float closedAngleY = 0f;
        [SerializeField] private float openHoldSeconds = 2.5f;
        [SerializeField] private float rattleSeconds = 1.0f;
        [SerializeField] private float slamSeconds = 0.38f;
        [SerializeField] private float closedHoldSeconds = 1.35f;
        [SerializeField] private float reopenSeconds = 0.85f;

        private WindGatePhase phase = WindGatePhase.OpenHold;
        private float phaseTimer;
        private float currentAngleY;
        private bool strikeBusy;
        private RoadBackPlayerController cachedPlayer;
        private NavMeshObstacle gateNavObstacle;

        public WindGatePhase Phase => phase;
        public bool IsWedged => phase == WindGatePhase.WedgedOpen;

        public void Configure(Transform hinge, Collider hazardTrigger, Vector3 safePad, float safeYaw)
        {
            hingePivot = hinge;
            strikeTrigger = hazardTrigger;
            safeNearPadPosition = safePad;
            safeNearPadYaw = safeYaw;
            currentAngleY = openAngleY;
            if (hingePivot != null) hingePivot.localRotation = Quaternion.Euler(0f, currentAngleY, 0f);
        }

        private void Start()
        {
            cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
            currentAngleY = openAngleY;
            if (hingePivot != null) hingePivot.localRotation = Quaternion.Euler(0f, currentAngleY, 0f);
            EnsureGateNavObstacle();
        }

        private void EnsureGateNavObstacle()
        {
            var host = strikeTrigger != null ? strikeTrigger.gameObject : gameObject;
            gateNavObstacle = host.GetComponent<NavMeshObstacle>();
            if (gateNavObstacle == null) gateNavObstacle = host.AddComponent<NavMeshObstacle>();
            gateNavObstacle.shape = NavMeshObstacleShape.Box;
            if (strikeTrigger is BoxCollider box)
            {
                gateNavObstacle.center = box.center;
                gateNavObstacle.size = new Vector3(Mathf.Max(box.size.x, 0.8f), Mathf.Max(box.size.y, 2.4f), Mathf.Max(box.size.z, 2.2f));
            }
            else
            {
                gateNavObstacle.size = new Vector3(0.9f, 2.4f, 2.6f);
            }
            gateNavObstacle.carving = true;
            gateNavObstacle.carveOnlyStationary = false;
            gateNavObstacle.enabled = false;
        }

        private void Update()
        {
            if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) return;
            if (phase == WindGatePhase.WedgedOpen)
            {
                // Smoothly swing open to wedged position instead of a 1-frame snap!
                if (hingePivot != null && Mathf.Abs(currentAngleY - openAngleY) > 0.1f)
                {
                    currentAngleY = Mathf.MoveTowards(currentAngleY, openAngleY, Time.deltaTime * 210f);
                    hingePivot.localRotation = Quaternion.Euler(0f, currentAngleY, 0f);
                }
                return;
            }

            phaseTimer += Time.deltaTime;

            switch (phase)
            {
                case WindGatePhase.OpenHold:
                    currentAngleY = openAngleY;
                    if (phaseTimer >= openHoldSeconds)
                    {
                        EnterPhase(WindGatePhase.RattleWarning);
                    }
                    break;

                case WindGatePhase.RattleWarning:
                    float jitter = Mathf.Sin(phaseTimer * 48f) * 4.5f;
                    currentAngleY = openAngleY + jitter;
                    if (phaseTimer >= rattleSeconds)
                    {
                        EnterPhase(WindGatePhase.Slamming);
                    }
                    break;

                case WindGatePhase.Slamming:
                    float slamT = Mathf.Clamp01(phaseTimer / Mathf.Max(0.05f, slamSeconds));
                    currentAngleY = Mathf.Lerp(openAngleY, closedAngleY, slamT * slamT);
                    if (slamT >= 1f)
                    {
                        EnterPhase(WindGatePhase.ClosedHold);
                    }
                    break;

                case WindGatePhase.ClosedHold:
                    currentAngleY = closedAngleY;
                    if (phaseTimer >= closedHoldSeconds)
                    {
                        EnterPhase(WindGatePhase.Opening);
                    }
                    break;

                case WindGatePhase.Opening:
                    float openT = Mathf.Clamp01(phaseTimer / Mathf.Max(0.05f, reopenSeconds));
                    currentAngleY = Mathf.Lerp(closedAngleY, openAngleY, Mathf.SmoothStep(0f, 1f, openT));
                    if (openT >= 1f)
                    {
                        EnterPhase(WindGatePhase.OpenHold);
                    }
                    break;
            }

            if (hingePivot != null)
            {
                hingePivot.localRotation = Quaternion.Euler(0f, currentAngleY, 0f);
            }

            if (strikeTrigger != null)
            {
                strikeTrigger.enabled = phase == WindGatePhase.Slamming;
            }
            if (gateNavObstacle != null)
            {
                gateNavObstacle.enabled = phase == WindGatePhase.Slamming || phase == WindGatePhase.ClosedHold;
            }
        }

        private void EnterPhase(WindGatePhase next)
        {
            phase = next;
            phaseTimer = 0f;

            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
            bool playerNear = cachedPlayer != null && Vector3.Distance(cachedPlayer.transform.position, transform.position) <= 22f;

            if (next == WindGatePhase.RattleWarning && playerNear)
            {
                if (RoadBackAudio.Instance != null)
                {
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateRattleClip, transform.position, 0.72f, 24f);
                }
                if (RoadBackState.Instance != null)
                {
                    RoadBackState.Instance.AddCaption("[Wind gate rattles — about to slam]");
                }
            }
            else if (next == WindGatePhase.Opening && playerNear)
            {
                if (RoadBackAudio.Instance != null)
                {
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.MetalDoorClip, transform.position, 0.38f, 20f, 1.05f);
                }
            }
            else if (next == WindGatePhase.ClosedHold && playerNear)
            {
                if (RoadBackAudio.Instance != null)
                {
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateSlamClip, transform.position, 0.85f, 26f);
                }
                if (RoadBackState.Instance != null)
                {
                    RoadBackState.Instance.AddCaption("[Metal gate slams shut]");
                }
            }
        }

        public void LockOpenWithWedge()
        {
            if (phase == WindGatePhase.WedgedOpen) return;
            phase = WindGatePhase.WedgedOpen;
            if (strikeTrigger != null) strikeTrigger.enabled = false;
            if (gateNavObstacle != null) gateNavObstacle.enabled = false;
            RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.MarkGateWedged();
                RoadBackState.Instance.AddCaption("[Timber wedge jammed under hinge — service gate held open]");
            }
        }

        public void OnPlayerStruck(RoadBackPlayerController player)
        {
            if (strikeBusy || player == null || phase != WindGatePhase.Slamming) return;
            strikeBusy = true;
            player.TriggerCameraShake(0.35f, 0.14f);

            if (RoadBackState.Instance != null && !RoadBackState.Instance.TakeDamage()) return;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
            {
                hud.RunFadeTeleport("Struck by the swinging gate — stepping back to safety.", 0.45f, () =>
                {
                    player.TeleportTo(safeNearPadPosition, safeNearPadYaw, true);
                    strikeBusy = false;
                });
            }
            else
            {
                player.TeleportTo(safeNearPadPosition, safeNearPadYaw, true);
                strikeBusy = false;
            }
        }
    }
}
