using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    public enum StalkerState
    {
        Patrol,
        Investigate,
        Pursue,
        Search,
        ChaseApproach,
        DoorSlam,
        Withdrawn
    }

    /// <summary>
    /// Single visible Stalker with pale shoulder stripe and directional facing light.
    /// Implements Bridge Patrol (2.4 m/s, 2s check under bridge), Hearing with rain masking,
    /// Sight cone (90 deg, 12m, 0.7s unobstructed raycast), Pursuit (5 m/s), Lose Sight (2s -> 4s search),
    /// Capture (1.2m clear LOS), and Authored Station Yard Chase + Door Slam withdrawal.
    /// </summary>
    public class StalkerController : MonoBehaviour
    {
        [Header("Speeds & Detection")]
        [Tooltip("Extra stalkers: walk their own loop and ignore the station chase.")]
        [SerializeField] private bool patrolOnly;
        [SerializeField] private float patrolSpeed = 1.9f;
        [SerializeField] private float investigateSpeed = 3.0f;
        [SerializeField] private float pursueSpeed = 4.9f;
        [SerializeField] private float viewConeHalfAngle = 45f; // 90 deg total
        [SerializeField] private float maxSightDistance = 12f;
        [SerializeField] private float sightCommitSeconds = 0.7f;
        [SerializeField] private float loseSightSeconds = 2.0f;
        [SerializeField] private float searchDurationSeconds = 4.0f;
        [SerializeField] private float captureDistance = 1.2f;
        [SerializeField] private float underBridgePauseSeconds = 2.0f;

        [Header("Waypoints")]
        [SerializeField] private Vector3[] bridgePatrolPoints =
        {
            new Vector3(104f, 4.0f, 76f), // Fence post (C)
            new Vector3(96f,  4.0f, 74f), // Shed corner (B)
            new Vector3(95f,  3.0f, 63f), // Under bridge beam (A) — 2s pause
            new Vector3(97f,  3.2f, 59f), // Far bank south turn
            new Vector3(104f, 4.0f, 61f)  // East return loop
        };

        [SerializeField] private Vector3[] stationApproachPoints =
        {
            new Vector3(124.8f, 7.0f, 69f),
            new Vector3(128.0f, 8.0f, 66f),
            new Vector3(132.5f, 8.0f, 64.2f)
        };

        [SerializeField] private Vector3[] yardSearchPoints =
        {
            new Vector3(133f, 8f, 62f),
            new Vector3(139f, 8f, 61f),
            new Vector3(143.5f, 8f, 73f),
            new Vector3(133.5f, 8f, 71f),
            new Vector3(139f, 8f, 79f)
        };

        [Header("Visual & Audio")]
        [SerializeField] private Light facingLight;
        [SerializeField] private AudioSource stepAudioSource;
        [SerializeField] private Animator animator;
        [SerializeField] private float captureAttackLeadSeconds = 0.45f;
        [SerializeField] private LayerMask visionBlockerMask = ~0;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
        private static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
        private static readonly int AlertHash = Animator.StringToHash("Alert");
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        // Authored floor speeds from Butcher rig (build_butcher.py) for zero foot-sliding
        private const float WalkClipFloorSpeed = 1.13f;
        private const float RunClipFloorSpeed = 2.94f;
        private const float WalkClipCycleSeconds = 1.23f;
        private const float RunClipCycleSeconds = 0.83f;
        private const float RunStateSpeedThreshold = 2.45f;

        private NavMeshAgent agent;
        private RoadBackPlayerController player;
        private RadioRoomDoorLatch radioDoorLatch;
        private Coroutine captureRoutine;
        private bool captureSequenceRunning;
        private Transform visualRoot;
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private float currentGroundLocalY;
        private float currentMoveAnimRate = 1f;
        private bool currentUsingRunClip;

        private StalkerState state = StalkerState.Patrol;
        private int patrolIndex;
        private int approachIndex;
        private int yardSearchIndex;
        private float pauseTimer;
        private float sightExposureTimer;
        private float timeSinceSeen;
        private float searchTimer;
        private float turnBeatTimer;
        private float stepTimer;
        private bool inYardMode;
        private bool waitingForGeneratorRestart;
        private bool doorSlamApproaching;
        private bool alertSoundPlayed;
        private bool playerSearched;
        private bool hasActiveDestination;
        private Vector3 lastRequestedDestination;
        private float repathCooldown;
        private Vector3 lastKnownPosition;
        private string lastDetectionReason = "Caught by the stalker.";

        public bool PatrolOnly => patrolOnly;

        /// <summary>The story stalker (bridge and station), never one of the extras.</summary>
        public static StalkerController FindMain()
        {
            foreach (var stalker in FindObjectsByType<StalkerController>())
                if (!stalker.patrolOnly) return stalker;
            return null;
        }

        public StalkerState CurrentState => state;
        public int CurrentPatrolIndex => patrolIndex;
        public Vector3[] BridgePatrolPoints => bridgePatrolPoints;
        public bool IsPausedUnderBridge => state == StalkerState.Patrol && patrolIndex == 2 && pauseTimer > 0f;
        public bool IsWaitingForGeneratorRestart => waitingForGeneratorRestart;
        public Vector3 LastKnownPosition => lastKnownPosition;
        public bool IsInYardMode => inYardMode;
        public Animator CharacterAnimator => animator;

        public void Configure(Light lightComp, AudioSource stepSrc)
        {
            facingLight = lightComp;
            stepAudioSource = stepSrc;
        }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.speed = patrolSpeed;
                agent.angularSpeed = 320f;
                agent.acceleration = 14f;
                agent.stoppingDistance = 0.25f;
                agent.autoBraking = true;
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }
            if (animator != null)
            {
                animator.applyRootMotion = false;
                visualRoot = animator.transform;
            }
            else
            {
                visualRoot = transform.Find("StalkerCharacterModel");
            }
        }

        private void Start()
        {
            player = FindAnyObjectByType<RoadBackPlayerController>();
            playerSearched = true;
            radioDoorLatch = FindAnyObjectByType<RadioRoomDoorLatch>();

            // Enable NavMeshAgent in Start() strictly AFTER NavMeshSurface.OnEnable() has registered NavMeshData!
            if (agent != null)
            {
                if (!agent.enabled) agent.enabled = true;
                if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.NoiseEmitted += OnNoiseHeard;
            }

            MoveToTarget(bridgePatrolPoints[0], patrolSpeed);
            SnapVisualToGround(immediate: true);
        }

        private void LateUpdate()
        {
            SnapVisualToGround(immediate: false);
        }

        private void OnDestroy()
        {
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.NoiseEmitted -= OnNoiseHeard;
            }
        }

        private void Update()
        {
            var game = RoadBackState.Instance;
            if (game != null && (game.IsPaused || game.IsTransitioning || game.EndingPlayed || game.IsInStartFlow))
            {
                StopMovement();
                if (animator != null)
                {
                    if (game.IsPaused)
                    {
                        animator.speed = 0f;
                    }
                    else
                    {
                        animator.speed = 1f;
                        UpdateAnimatorLocomotion(0f, false);
                    }
                }
                return;
            }

            if (animator != null) animator.speed = 1f;

            if (captureSequenceRunning)
            {
                StopMovement();
                if (player != null)
                {
                    Vector3 look = player.transform.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 10f);
                    }
                }
                UpdateAnimatorLocomotion(0f, false);
                return;
            }

            if (state == StalkerState.DoorSlam)
            {
                // Restore movement cleanly if game was paused mid-approach during DoorSlam
                if (doorSlamApproaching && agent != null && agent.isOnNavMesh && agent.isStopped)
                    agent.isStopped = false;
                float slamSpeed = doorSlamApproaching && agent != null && agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
                UpdateAnimatorLocomotion(slamSpeed, doorSlamApproaching);
                return;
            }
            if (state == StalkerState.Withdrawn) return;
            if (waitingForGeneratorRestart)
            {
                StopMovement();
                UpdateAnimatorLocomotion(0f, false);
                return;
            }
            if (player == null && !playerSearched)
            {
                player = FindAnyObjectByType<RoadBackPlayerController>();
                playerSearched = true;
            }
            if (repathCooldown > 0f) repathCooldown -= Time.deltaTime;

            UpdateSightCheck();
            UpdateStateMachine();
            UpdateFootstepAudio();
            UpdateFacingLightColor();
            UpdateAnimatorLocomotion();
        }

        private void UpdateSightCheck()
        {
            if (player == null || state == StalkerState.DoorSlam || state == StalkerState.Withdrawn) return;

            // Teaching stretch (west of runoff) keeps damage/sight disabled
            if (!patrolOnly && !inYardMode && player.transform.position.x < 66f)
            {
                sightExposureTimer = 0f;
                return;
            }

            bool visibleNow = HasLineOfSightToPlayer(out float dist);
            if (visibleNow)
            {
                lastKnownPosition = player.transform.position;
                timeSinceSeen = 0f;

                if (state == StalkerState.ChaseApproach && turnBeatTimer > 0f)
                {
                    return; // Give the authored 1-second turn beat at yard strip
                }

                sightExposureTimer += Time.deltaTime;
                if (sightExposureTimer >= sightCommitSeconds && state != StalkerState.Pursue)
                {
                    lastDetectionReason = inYardMode ? "Caught in the station yard." : patrolOnly ? "Spotted." : "Spotted near the ravine.";
                    EnterPursue();
                }

                // Capture check: <= 1.2m with clear view (respecting 1s radio room entry grace window)
                bool inDoorGrace = radioDoorLatch != null && radioDoorLatch.IsInEntryGraceWindow;
                if (state == StalkerState.Pursue && dist <= captureDistance && !inDoorGrace)
                {
                    TriggerCapture();
                }
            }
            else
            {
                sightExposureTimer = Mathf.MoveTowards(sightExposureTimer, 0f, Time.deltaTime * 1.4f);
                timeSinceSeen += Time.deltaTime;
            }
        }

        public bool HasLineOfSightToPlayer(out float distance)
        {
            distance = float.MaxValue;
            if (player == null) return false;

            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 target = player.UpperBodyPosition;
            Vector3 delta = target - eye;
            distance = delta.magnitude;
            if (distance > maxSightDistance) return false;

            float angle = Vector3.Angle(transform.forward, delta.normalized);
            if (angle > viewConeHalfAngle) return false;

            if (Physics.Raycast(eye, delta.normalized, out RaycastHit hit, distance, visionBlockerMask, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == player.transform || hit.transform.IsChildOf(player.transform);
            }
            return true;
        }

        private void OnNoiseHeard(NoisePulse pulse)
        {
            if (state == StalkerState.Withdrawn || state == StalkerState.DoorSlam) return;
            var game = RoadBackState.Instance;
            if (game != null && (game.IsPaused || game.IsTransitioning || game.RadioRoomLatched)) return;

            if (pulse.IsGeneratorEvent)
            {
                if (patrolOnly) return;
                BeginStationChaseApproach();
                return;
            }

            if (waitingForGeneratorRestart) return;

            // Do not react to noises on the early teaching stretch west of the lookout
            if (!patrolOnly && !inYardMode && pulse.Position.x < 68f) return;

            float dist = Vector3.Distance(transform.position, pulse.Position);
            if (dist > pulse.EffectiveRadius) return;

            lastKnownPosition = pulse.Position;
            lastDetectionReason = pulse.SourceLabel.Contains("bridge") || pulse.SourceLabel.Contains("plank")
                ? "You were heard on the bridge."
                : $"Heard ({pulse.SourceLabel}).";

            if (state == StalkerState.Pursue)
            {
                MoveToTarget(lastKnownPosition, pursueSpeed);
                return;
            }

            state = StalkerState.Investigate;
            searchTimer = 0f;
            PlayBootScrape();
            MoveToTarget(lastKnownPosition, investigateSpeed);

            if (game != null)
            {
                game.AddCaption("[Boot scrape — stalker turns toward the sound]");
            }
        }

        private void UpdateStateMachine()
        {
            switch (state)
            {
                case StalkerState.Patrol:
                    UpdatePatrol();
                    break;

                case StalkerState.Investigate:
                    if (ReachedDestination(0.7f))
                    {
                        searchTimer += Time.deltaTime;
                        transform.Rotate(0f, Mathf.Sin(searchTimer * 2.2f) * 55f * Time.deltaTime, 0f);
                        if (searchTimer >= searchDurationSeconds)
                        {
                            ResumeDefaultBehavior();
                        }
                    }
                    else
                    {
                        MoveToTarget(lastKnownPosition, investigateSpeed);
                    }
                    break;

                case StalkerState.ChaseApproach:
                    UpdateChaseApproach();
                    break;

                case StalkerState.Pursue:
                    MoveToTarget(lastKnownPosition, pursueSpeed);
                    if (timeSinceSeen >= loseSightSeconds)
                    {
                        state = StalkerState.Search;
                        searchTimer = 0f;
                    }
                    break;

                case StalkerState.Search:
                    if (!ReachedDestination(0.8f))
                    {
                        MoveToTarget(lastKnownPosition, investigateSpeed);
                    }
                    else
                    {
                        searchTimer += Time.deltaTime;
                        transform.Rotate(0f, Mathf.Sin(searchTimer * 2.5f) * 70f * Time.deltaTime, 0f);
                        if (searchTimer >= searchDurationSeconds)
                        {
                            ResumeDefaultBehavior();
                        }
                    }
                    break;
            }
        }

        private void UpdatePatrol()
        {
            if (inYardMode)
            {
                if (yardSearchPoints == null || yardSearchPoints.Length == 0) return;
                Vector3 wp = yardSearchPoints[yardSearchIndex];
                if (ReachedDestination(0.75f))
                {
                    yardSearchIndex = (yardSearchIndex + 1) % yardSearchPoints.Length;
                    MoveToTarget(yardSearchPoints[yardSearchIndex], investigateSpeed);
                }
                else
                {
                    MoveToTarget(wp, investigateSpeed);
                }
                return;
            }

            if (bridgePatrolPoints == null || bridgePatrolPoints.Length == 0) return;

            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.deltaTime;
                // Look directly under the bridge supports while paused at waypoint 2 (95,3,63)
                Vector3 lookDir = new Vector3(88f, 3f, 68f) - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), Time.deltaTime * 4f);
                }
                if (pauseTimer <= 0f)
                {
                    patrolIndex = (patrolIndex + 1) % bridgePatrolPoints.Length;
                    MoveToTarget(bridgePatrolPoints[patrolIndex], patrolSpeed);
                }
                return;
            }

            Vector3 target = bridgePatrolPoints[patrolIndex];
            if (ReachedDestination(0.65f))
            {
                if (patrolIndex == 2)
                {
                    pauseTimer = underBridgePauseSeconds;
                    StopMovement();
                }
                else
                {
                    patrolIndex = (patrolIndex + 1) % bridgePatrolPoints.Length;
                    MoveToTarget(bridgePatrolPoints[patrolIndex], patrolSpeed);
                }
            }
            else
            {
                MoveToTarget(target, patrolSpeed);
            }
        }

        private void UpdateChaseApproach()
        {
            if (turnBeatTimer > 0f)
            {
                turnBeatTimer -= Time.deltaTime;
                if (player != null)
                {
                    Vector3 look = player.transform.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 5f);
                    }
                }

                if (turnBeatTimer <= 0f)
                {
                    lastKnownPosition = player != null ? player.transform.position : new Vector3(133f, 8f, 61f);
                    lastDetectionReason = "Caught in the station yard.";
                    EnterPursue();
                }
                return;
            }

            if (approachIndex < stationApproachPoints.Length)
            {
                Vector3 wp = stationApproachPoints[approachIndex];
                if (ReachedDestination(0.65f))
                {
                    approachIndex++;
                    if (approachIndex >= stationApproachPoints.Length)
                    {
                        // 1-second turn beat & boot scrape at the exposed yard strip
                        StopMovement();
                        turnBeatTimer = 1.0f;
                        PlayBootScrape();
                        TriggerAnimator(AlertHash);
                        if (RoadBackState.Instance != null)
                        {
                            RoadBackState.Instance.AddCaption("[Boot scrape — stalker locks onto you in the yard!]");
                        }
                    }
                    else
                    {
                        MoveToTarget(stationApproachPoints[approachIndex], investigateSpeed * 1.15f);
                    }
                }
                else
                {
                    MoveToTarget(wp, investigateSpeed * 1.15f);
                }
            }
        }

        public void BeginStationChaseApproach()
        {
            if (state == StalkerState.Withdrawn || state == StalkerState.DoorSlam) return;
            waitingForGeneratorRestart = false;
            inYardMode = true;
            state = StalkerState.ChaseApproach;
            approachIndex = 0;
            turnBeatTimer = 0f;
            sightExposureTimer = 0f;
            WarpTo(stationApproachPoints[0]);
            MoveToTarget(stationApproachPoints[0], investigateSpeed * 1.15f);
        }

        public void OnRadioRoomLatched(Vector3 doorPos, RoadBackPlayerController playerRef)
        {
            if (state == StalkerState.Withdrawn) return;
            StartCoroutine(DoorSlamAndWithdrawRoutine(doorPos, playerRef));
        }

        private IEnumerator DoorSlamAndWithdrawRoutine(Vector3 doorPos, RoadBackPlayerController playerRef)
        {
            state = StalkerState.DoorSlam;
            doorSlamApproaching = true;
            Vector3 outsideDoor = doorPos + new Vector3(-1.3f, 0f, 0f);
            MoveToTarget(outsideDoor, pursueSpeed);

            float wait = 0f;
            while (wait < 1.6f && Vector3.Distance(transform.position, outsideDoor) > 1.3f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            doorSlamApproaching = false;
            StopMovement();
            TriggerAnimator(AttackHash);

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorThudClip, doorPos, 0.95f, 24f);
            }
            if (playerRef != null)
            {
                playerRef.TriggerCameraShake(0.45f, 0.16f);
            }
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Heavy blow slams the radio room door]", 3.2f);
            }

            // The latch taking his weight. This is the beat that sells the door as the only
            // thing between you and him, and it is the reason the second blow lands at all.
            yield return AmbientCueTrigger.WaitPausable(0.26f, null);
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(
                    RoadBackAudio.Instance.GateRattleClip, doorPos, 0.7f, 22f, 0.8f);
            }

            // Second blow, a shade softer: he is already giving up, he just has not said so.
            yield return AmbientCueTrigger.WaitPausable(0.42f, null);
            TriggerAnimator(AttackHash);
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(
                    RoadBackAudio.Instance.DoorThudClip, doorPos, 0.8f, 24f, 0.92f);
            }
            if (playerRef != null)
            {
                playerRef.TriggerCameraShake(0.3f, 0.1f);
            }

            // Then nothing, held long enough that the player starts to believe it.
            yield return AmbientCueTrigger.WaitPausable(1.5f, null);
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Then silence. The footsteps go away.]", 4f);
            }

            yield return AmbientCueTrigger.WaitPausable(0.6f, null);
            SuppressForRescue();
        }

        public void SuppressForRescue()
        {
            state = StalkerState.Withdrawn;
            StopMovement();
            WarpTo(new Vector3(104f, 4f, 76f));
            gameObject.SetActive(false);
        }

        public void ResetToSafeStart(bool yardGeneratorCheckpoint)
        {
            if (captureRoutine != null)
            {
                StopCoroutine(captureRoutine);
                captureRoutine = null;
            }
            captureSequenceRunning = false;
            gameObject.SetActive(true);
            sightExposureTimer = 0f;
            timeSinceSeen = 0f;
            searchTimer = 0f;
            pauseTimer = 0f;
            turnBeatTimer = 0f;
            alertSoundPlayed = false;

            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                animator.speed = 1f;
                animator.ResetTrigger(AlertHash);
                animator.ResetTrigger(AttackHash);
                animator.SetFloat(SpeedHash, 0f);
                animator.SetBool(IsChasingHash, false);
            }

            if (yardGeneratorCheckpoint && !patrolOnly)
            {
                inYardMode = true;
                waitingForGeneratorRestart = true;
                state = StalkerState.Patrol;
                WarpTo(new Vector3(116f, 5.5f, 77f)); // Hold off-route at fair distance until player pulls generator lever!
                StopMovement();
            }
            else
            {
                inYardMode = false;
                waitingForGeneratorRestart = false;
                state = StalkerState.Patrol;
                patrolIndex = 0;
                WarpTo(bridgePatrolPoints[0]);
                MoveToTarget(bridgePatrolPoints[0], patrolSpeed);
            }
        }

        private void EnterPursue()
        {
            state = StalkerState.Pursue;
            timeSinceSeen = 0f;
            if (!alertSoundPlayed)
            {
                alertSoundPlayed = true;
                PlayBootScrape();
            }
            MoveToTarget(lastKnownPosition, pursueSpeed);
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Fast footsteps closing in!]");
            }
        }

        private void ResumeDefaultBehavior()
        {
            state = StalkerState.Patrol;
            searchTimer = 0f;
            alertSoundPlayed = false;
            if (inYardMode)
            {
                MoveToTarget(yardSearchPoints[yardSearchIndex], investigateSpeed);
            }
            else
            {
                MoveToTarget(bridgePatrolPoints[patrolIndex], patrolSpeed);
            }
        }

        private void TriggerCapture()
        {
            if (captureSequenceRunning) return;
            StopMovement();
            if (captureAttackLeadSeconds > 0.01f && isActiveAndEnabled)
            {
                captureSequenceRunning = true;
                captureRoutine = StartCoroutine(CaptureAttackBeatRoutine());
                return;
            }
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.NotifyCaptured(lastDetectionReason);
            }
        }

        private IEnumerator CaptureAttackBeatRoutine()
        {
            TriggerAnimator(AttackHash);
            PlayBootScrape();
            float elapsed = 0f;
            while (elapsed < captureAttackLeadSeconds)
            {
                var game = RoadBackState.Instance;
                if (game != null && (game.IsTransitioning || game.EndingPlayed))
                {
                    captureSequenceRunning = false;
                    captureRoutine = null;
                    yield break;
                }
                if (game == null || !game.IsPaused)
                {
                    elapsed += Time.deltaTime;
                }
                yield return null;
            }
            captureSequenceRunning = false;
            captureRoutine = null;
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.NotifyCaptured(lastDetectionReason);
            }
        }

        private void UpdateAnimatorLocomotion()
        {
            float speed = agent != null && agent.isOnNavMesh ? new Vector3(agent.velocity.x, 0f, agent.velocity.z).magnitude : 0f;
            bool isRunning = state == StalkerState.Pursue
                || state == StalkerState.Investigate
                || (state == StalkerState.ChaseApproach && turnBeatTimer <= 0f)
                || (state == StalkerState.DoorSlam && doorSlamApproaching);
            UpdateAnimatorLocomotion(speed, isRunning);
        }

        private void UpdateAnimatorLocomotion(float speed, bool isRunning)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            bool useRun = speed > 0.15f && (isRunning || speed >= RunStateSpeedThreshold);
            float rate = speed <= 0.12f
                ? 1f
                : (useRun
                    ? Mathf.Clamp(speed / RunClipFloorSpeed, 0.85f, 1.75f)
                    : Mathf.Clamp(speed / WalkClipFloorSpeed, 0.65f, 1.75f));

            currentUsingRunClip = useRun;
            currentMoveAnimRate = rate;

            animator.SetFloat(SpeedHash, speed, 0.08f, Time.deltaTime);
            animator.SetBool(IsChasingHash, useRun);
            animator.SetFloat(MoveAnimSpeedHash, rate, 0.08f, Time.deltaTime);
        }

        private void SnapVisualToGround(bool immediate)
        {
            if (visualRoot == null || visualRoot == transform) return;
            Vector3 origin = transform.position + Vector3.up * 1.15f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 2.5f, visionBlockerMask, QueryTriggerInteraction.Ignore);
            float bestGroundY = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var col = groundHits[i].collider;
                if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (groundHits[i].point.y > bestGroundY)
                {
                    bestGroundY = groundHits[i].point.y;
                }
            }

            float targetLocalY = bestGroundY > float.NegativeInfinity
                ? Mathf.Clamp(bestGroundY - transform.position.y, -0.35f, 0.10f)
                : 0f;

            currentGroundLocalY = immediate
                ? targetLocalY
                : Mathf.Lerp(currentGroundLocalY, targetLocalY, Mathf.Clamp01(Time.deltaTime * 18f));

            Vector3 lp = visualRoot.localPosition;
            lp.y = currentGroundLocalY;
            visualRoot.localPosition = lp;
        }

        private void TriggerAnimator(int triggerHash)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            animator.SetTrigger(triggerHash);
        }

        private void PlayBootScrape()
        {
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, transform.position, 0.78f, 26f);
            }
        }

        private void UpdateFootstepAudio()
        {
            float speed = agent != null && agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
            if (speed < 0.4f) return;

            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                float cycle = currentUsingRunClip ? RunClipCycleSeconds : WalkClipCycleSeconds;
                stepTimer = Mathf.Clamp((cycle * 0.5f) / Mathf.Max(0.5f, currentMoveAnimRate), 0.22f, 0.75f);
                if (stepAudioSource != null && RoadBackAudio.Instance != null)
                {
                    // Muffle steps behind solid walls (pump room / tank)
                    float vol = 0.55f;
                    if (player != null)
                    {
                        Vector3 dir = player.UpperBodyPosition - (transform.position + Vector3.up * 1.2f);
                        if (Physics.Raycast(transform.position + Vector3.up * 1.2f, dir.normalized, out RaycastHit hit, dir.magnitude, visionBlockerMask, QueryTriggerInteraction.Ignore))
                        {
                            if (hit.transform != player.transform && !hit.transform.IsChildOf(player.transform))
                            {
                                vol = 0.22f;
                            }
                        }
                    }
                    stepAudioSource.pitch = Random.Range(0.85f, 1.02f);
                    stepAudioSource.PlayOneShot(RoadBackAudio.Instance.FootstepRockClip, vol * RoadBackGraphicsSettings.CurrentSfxVolume);
                }
            }
        }

        private void UpdateFacingLightColor()
        {
            if (facingLight == null) return;
            switch (state)
            {
                case StalkerState.Pursue:
                    facingLight.color = new Color(1f, 0.25f, 0.16f);
                    break;
                case StalkerState.Investigate:
                case StalkerState.Search:
                case StalkerState.ChaseApproach:
                    facingLight.color = new Color(1f, 0.72f, 0.22f);
                    break;
                default:
                    facingLight.color = new Color(0.95f, 0.94f, 0.85f);
                    break;
            }
        }

        public string GetCurrentPatrolLegLabel()
        {
            switch (patrolIndex)
            {
                case 0: return "East loop -> C (Fence Post)";
                case 1: return "C (Fence) -> B (Shed Corner)";
                case 2: return IsPausedUnderBridge ? "Paused under A (Bridge Beam)" : "B (Shed) -> A (Bridge Beam)";
                case 3: return "A (Bridge) -> South Bank (away)";
                default: return "South Bank -> C (Fence Post)";
            }
        }

        public string GetDebugSummary()
        {
            float dist = player != null ? Vector3.Distance(transform.position, player.transform.position) : -1f;
            return $"Stalker: {state} | Dist: {dist:0.0}m\n" +
                   $"Sight: {sightExposureTimer:0.00}/{sightCommitSeconds:0.0}s | LastKnown: {lastKnownPosition:F1}\n" +
                   $"YardMode: {inYardMode} | PatrolIdx: {patrolIndex}";
        }

        private void WarpTo(Vector3 pos)
        {
            hasActiveDestination = false;
            repathCooldown = 0f;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(pos);
            }
            else if (agent != null && NavMesh.SamplePosition(pos, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                transform.position = pos;
            }
            SnapVisualToGround(immediate: true);
        }

        private void MoveToTarget(Vector3 destination, float speed)
        {
            if (agent != null && agent.isOnNavMesh)
            {
                bool wasStopped = agent.isStopped;
                agent.isStopped = false;
                agent.speed = speed;
                bool targetMoved = !hasActiveDestination || (destination - lastRequestedDestination).sqrMagnitude > 0.16f;
                if (wasStopped || targetMoved || repathCooldown <= 0f || (!agent.pathPending && !agent.hasPath))
                {
                    agent.SetDestination(destination);
                    lastRequestedDestination = destination;
                    hasActiveDestination = true;
                    repathCooldown = 0.25f;
                }
                return;
            }

            // Wall-safe progressive off-NavMesh recovery; never warp across solid walls/gates.
            if (agent != null && agent.enabled)
            {
                Vector3 eye = transform.position + Vector3.up * 1.1f;
                float[] radii = { 0.9f, 2.4f, 5.0f };
                for (int i = 0; i < radii.Length; i++)
                {
                    if (NavMesh.SamplePosition(transform.position, out var recovery, radii[i], agent.areaMask))
                    {
                        Vector3 candEye = recovery.position + Vector3.up * 1.1f;
                        if (!Physics.Linecast(eye, candEye, visionBlockerMask, QueryTriggerInteraction.Ignore))
                        {
                            agent.Warp(recovery.position);
                            if (agent.isOnNavMesh)
                            {
                                agent.isStopped = false;
                                agent.speed = speed;
                                agent.SetDestination(destination);
                                return;
                            }
                        }
                    }
                }
            }

            // Still unreachable: hold a stationary search posture instead of clipping through walls!
            if (state == StalkerState.Pursue || state == StalkerState.Investigate)
            {
                state = StalkerState.Search;
                searchTimer = 0f;
            }
            Vector3 to = destination - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), Time.deltaTime * 5f);
            }
        }

        private void StopMovement()
        {
            hasActiveDestination = false;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = true;
            }
        }

        private bool ReachedDestination(float threshold)
        {
            if (agent != null && agent.isOnNavMesh)
            {
                if (agent.pathPending) return false;
                return agent.remainingDistance <= threshold;
            }
            Vector3 target = state == StalkerState.Patrol
                ? (inYardMode ? yardSearchPoints[yardSearchIndex] : bridgePatrolPoints[patrolIndex])
                : (state == StalkerState.ChaseApproach && approachIndex < stationApproachPoints.Length
                    ? stationApproachPoints[approachIndex]
                    : lastKnownPosition);
            return Vector3.Distance(transform.position, target) <= threshold;
        }
    }
}
