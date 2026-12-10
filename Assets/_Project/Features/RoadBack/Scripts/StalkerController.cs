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
    /// Single Butcher AI with strictly bounded Ravine and Station Yard patrol territories,
    /// low-clearance tunnel rejection, locked-room enforcement, NavMesh path validation,
    /// stuck recovery, active cover-checking search, and periodic guttural growls.
    /// </summary>
    public class StalkerController : MonoBehaviour
    {
        [Header("Speeds & Detection")]
        [Tooltip("Extra stalkers: walk their own loop and ignore the station chase.")]
        [SerializeField] private bool patrolOnly;
        [SerializeField] private float patrolSpeed = 1.9f;
        [SerializeField] private float investigateSpeed = 3.0f;
        [SerializeField] private float pursueSpeed = 4.9f;
        [SerializeField] private float viewConeHalfAngle = 55f; // 110 deg total
        [SerializeField] private float maxSightDistance = 13.5f;
        [SerializeField] private float sightCommitSeconds = 0.45f;
        [SerializeField] private float closeProximityChaseRadius = 4.6f;
        [SerializeField] private float closeProximityCrouchRadius = 2.6f;
        [SerializeField] private float closeCommitSeconds = 0.22f;
        [SerializeField] private float loseSightSeconds = 2.4f;
        [SerializeField] private float searchDurationSeconds = 4.5f;
        [SerializeField] private float captureDistance = 1.2f;
        [SerializeField] private float underBridgePauseSeconds = 2.0f;
        [SerializeField] private int underBridgeWaypointIndex = 2;

        [Header("Waypoints")]
        [SerializeField] private Vector3[] bridgePatrolPoints =
        {
            new Vector3(105.0f, 4.0f, 75.0f), // East fence post (C)
            new Vector3(97.5f,  4.0f, 73.5f), // Cable Shed north corner (B)
            new Vector3(95.0f,  3.0f, 63.5f), // Under bridge beam (A) — 2s pause
            new Vector3(96.5f,  3.2f, 59.0f), // Far bank south turn
            new Vector3(106.5f, 4.0f, 60.5f)  // East trail approach (strictly west of wind gate)
        };

        [SerializeField] private Vector3[] stationApproachPoints =
        {
            new Vector3(124.8f, 7.0f, 69.0f),
            new Vector3(128.0f, 8.0f, 66.0f),
            new Vector3(132.5f, 8.0f, 64.2f)
        };

        [SerializeField] private Vector3[] yardSearchPoints =
        {
            new Vector3(132.5f, 8.0f, 62.0f),
            new Vector3(139.0f, 8.0f, 61.5f),
            new Vector3(143.2f, 8.0f, 72.5f),
            new Vector3(134.0f, 8.0f, 71.0f),
            new Vector3(139.0f, 8.0f, 78.5f)
        };

        [Header("Visual & Audio")]
        [SerializeField] private Light facingLight;
        [SerializeField] private AudioSource stepAudioSource;
        [SerializeField] private Animator animator;
        [SerializeField] private float captureAttackLeadSeconds = 0.45f;
        [SerializeField] private LayerMask visionBlockerMask = ~0;
        [SerializeField] private float minGrowlInterval = 11f;
        [SerializeField] private float maxGrowlInterval = 19f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
        private static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
        private static readonly int AlertHash = Animator.StringToHash("Alert");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int TauntHash = Animator.StringToHash("Taunt");

        // Authored floor speeds from Butcher rig (build_butcher.py) for zero foot-sliding
        private const float WalkClipFloorSpeed = 1.13f;
        private const float RunClipFloorSpeed = 2.94f;
        private const float WalkClipCycleSeconds = 1.23f;
        private const float RunClipCycleSeconds = 0.83f;
        private const float RunStateSpeedThreshold = 2.45f;
        private const float AgentHeight = 1.9f;
        private const float AgentRadius = 0.35f;
        private const float StuckTimeoutSeconds = 2.2f;

        private NavMeshAgent agent;
        private NavMeshPath reusablePath;
        private RoadBackPlayerController player;
        private RadioRoomDoorLatch radioDoorLatch;
        private RainCycleController rainController;
        private Coroutine captureRoutine;
        private Coroutine bridgeRevealRoutine;
        private Coroutine doorSlamRoutine;
        private bool captureSequenceRunning;
        private bool bridgeRevealActive;
        private bool bridgeRevealCompleted;
        private bool revealWalkingIntoFog;
        private Transform visualRoot;
        private readonly RaycastHit[] groundHits = new RaycastHit[10];
        private float currentGroundLocalY;
        private float currentMoveAnimRate = 1f;
        private bool currentUsingRunClip;

        private StalkerState state = StalkerState.Patrol;
        private int patrolIndex;
        private int approachIndex;
        private int yardSearchIndex;
        private float pauseTimer;
        private float postHitRecoveryTimer;
        private float sightExposureTimer;
        private float timeSinceSeen;
        private bool loop2StationCuePlayed;
        private float searchTimer;
        private int searchProbeCount;
        private Vector3 currentSearchPoint;
        private bool movingToSearchPoint;
        private float turnBeatTimer;
        private float stepTimer;
        private float growlTimer;
        private bool inYardMode;
        private bool waitingForGeneratorRestart;
        private bool doorSlamApproaching;
        private bool alertSoundPlayed;
        private bool playerSearched;
        private bool hasActiveDestination;
        private Vector3 lastRequestedDestination;
        private float repathCooldown;
        private Vector3 lastKnownPosition;
        private Vector3 lastProgressPos;
        private float stuckTimer;
        private string lastDetectionReason = "Caught by the Butcher.";

        public bool PatrolOnly => patrolOnly;

        /// <summary>The single story Butcher.</summary>
        public static StalkerController FindMain()
        {
            foreach (var stalker in FindObjectsByType<StalkerController>())
                if (!stalker.patrolOnly) return stalker;
            return null;
        }

        public StalkerState CurrentState => state;
        public int CurrentPatrolIndex => patrolIndex;
        public Vector3[] BridgePatrolPoints => bridgePatrolPoints;
        public bool IsPausedUnderBridge => state == StalkerState.Patrol && patrolIndex == underBridgeWaypointIndex && pauseTimer > 0f;
        public bool IsWaitingForGeneratorRestart => waitingForGeneratorRestart;
        public Vector3 LastKnownPosition => lastKnownPosition;
        public bool IsInYardMode => inYardMode;
        public Animator CharacterAnimator => animator;

        private bool IsRadioRoomLatched =>
            (RoadBackState.Instance != null && RoadBackState.Instance.RadioRoomLatched)
            || (radioDoorLatch != null && radioDoorLatch.IsWestLatched);

        public void Configure(Light lightComp, AudioSource stepSrc)
        {
            facingLight = lightComp;
            stepAudioSource = stepSrc;
        }

        private void Awake()
        {
            reusablePath = new NavMeshPath();

            // Enforce strictly one main Butcher in the scene
            if (!patrolOnly)
            {
                var others = FindObjectsByType<StalkerController>();
                for (int i = 0; i < others.Length; i++)
                {
                    if (others[i] != this && !others[i].patrolOnly)
                    {
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            // Ensure no stray duplicate glimpse decoy remains active
            var strayGlimpse = GameObject.Find("DistantStalkerGlimpse");
            if (strayGlimpse != null && strayGlimpse != gameObject)
            {
                strayGlimpse.SetActive(false);
            }

            agent = GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                agent.radius = AgentRadius;
                agent.height = AgentHeight;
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
            rainController = FindAnyObjectByType<RainCycleController>();

            SanitizePatrolWaypoints();
            ResetGrowlTimer();

            // Enable NavMeshAgent in Start() strictly AFTER NavMeshSurface.OnEnable() has registered NavMeshData.
            if (agent != null)
            {
                if (!agent.enabled) agent.enabled = true;
                Vector3 safeStart = StalkerTerritory.ClampToAllowedArea(transform.position, inYardMode, IsRadioRoomLatched);
                if (!agent.isOnNavMesh && NavMesh.SamplePosition(safeStart, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.NoiseEmitted += OnNoiseHeard;
                RoadBackState.Instance.StateChanged += OnRoadBackStateChanged;
            }

            lastProgressPos = transform.position;
            MoveToTarget(bridgePatrolPoints[0], patrolSpeed);
            SnapVisualToGround(immediate: true);
        }

        private void SanitizePatrolWaypoints()
        {
            if (bridgePatrolPoints != null)
            {
                for (int i = 0; i < bridgePatrolPoints.Length; i++)
                    bridgePatrolPoints[i] = StalkerTerritory.ClampToAllowedArea(bridgePatrolPoints[i], false, true);
            }
            if (yardSearchPoints != null)
            {
                for (int i = 0; i < yardSearchPoints.Length; i++)
                    yardSearchPoints[i] = StalkerTerritory.ClampToAllowedArea(yardSearchPoints[i], true, true);
            }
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
                RoadBackState.Instance.StateChanged -= OnRoadBackStateChanged;
            }
        }

        private void OnRoadBackStateChanged(string change)
        {
            if (patrolOnly || !RoadBackState.IsLastSignalLoop || change != nameof(RoadBackState.JeepParts)) return;
            var game = RoadBackState.Instance;
            if (game == null || game.EndingPlayed) return;

            // M-2 Loop 2 tension beat: brief eerie Butcher presence in the yard when parking the Jeep, withdrawing once inside with the radio.
            if (game.JeepParts == JeepPartsStage.Parked && !loop2StationCuePlayed && state != StalkerState.Withdrawn)
            {
                loop2StationCuePlayed = true;
                inYardMode = true;
                waitingForGeneratorRestart = false;
                state = StalkerState.Patrol;
                WarpTo(new Vector3(133.5f, 8.0f, 62.5f));
                PlayGrowl(alert: false, showCaption: true);
                MoveToTarget(yardSearchPoints[0], patrolSpeed * 1.1f);
            }
            else if (game.JeepParts == JeepPartsStage.RadioInstalled && state != StalkerState.Withdrawn && state != StalkerState.DoorSlam)
            {
                SuppressForRescue();
            }
        }

        private void Update()
        {
            var game = RoadBackState.Instance;
            if (game != null && (game.IsPaused || game.IsTransitioning || game.EndingPlayed || game.IsInStartFlow))
            {
                StopMovement();
                if (facingLight != null && game.IsInStartFlow) facingLight.enabled = false;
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

            if (facingLight != null && state != StalkerState.Withdrawn) facingLight.enabled = true;
            if (animator != null) animator.speed = 1f;

            if (captureSequenceRunning)
            {
                StopMovement();
                FaceTarget(player != null ? player.transform.position : transform.position + transform.forward, 10f);
                UpdateAnimatorLocomotion(0f, false);
                return;
            }

            // C-1: After a non-fatal hit, stay physically in the world in a 2.5s recoil/taunt beat instead of teleporting away!
            if (postHitRecoveryTimer > 0f)
            {
                postHitRecoveryTimer -= Time.deltaTime;
                StopMovement();
                if (player != null) FaceTarget(player.transform.position, 5.5f);
                UpdateAnimatorLocomotion(0f, false);
                UpdateFacingLightColor();
                if (postHitRecoveryTimer <= 0f)
                {
                    sightExposureTimer = 0f;
                    alertSoundPlayed = false;
                    if (player != null && StalkerTerritory.IsInsideTerritory(player.transform.position, inYardMode)
                        && !StalkerTerritory.IsForbidden(player.transform.position, IsRadioRoomLatched, inYardMode))
                    {
                        lastKnownPosition = StalkerTerritory.ClampToAllowedArea(player.transform.position, inYardMode, IsRadioRoomLatched);
                        EnterPursue();
                    }
                    else
                    {
                        EnterSearchAt(lastKnownPosition);
                    }
                }
                return;
            }

            if (bridgeRevealActive)
            {
                float revealSpeed = revealWalkingIntoFog ? 0.85f : (agent != null && agent.isOnNavMesh ? agent.velocity.magnitude : 0f);
                UpdateAnimatorLocomotion(revealSpeed, false);
                UpdateFacingLightColor();
                return;
            }

            if (state == StalkerState.DoorSlam)
            {
                if (doorSlamApproaching && agent != null && agent.isOnNavMesh && agent.isStopped)
                    agent.isStopped = false;
                float slamSpeed = doorSlamApproaching && agent != null && agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
                UpdateAnimatorLocomotion(slamSpeed, doorSlamApproaching && slamSpeed > 0.25f);
                return;
            }
            if (state == StalkerState.Withdrawn)
            {
                if (facingLight != null) facingLight.enabled = false;
                return;
            }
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

            EnforceTerritoryAndLockedRooms();
            UpdateSightCheck();
            UpdateStateMachine();
            UpdateStuckWatchdog();
            UpdateFootstepAudio();
            UpdateGrowlAudio();
            UpdateFacingLightColor();
            UpdateAnimatorLocomotion();
        }

        /// <summary>
        /// Uses the one real Butcher for the post-gate reveal: he stands visibly under the Lookout lantern
        /// right after the East Service Gate opens, threatens with a growl, and is then completely swallowed
        /// by a rolling bank of storm fog before quietly returning to his Ravine patrol (zero visible pop-out).
        /// </summary>
        public void TriggerBridgeReveal(Transform playerTransform)
        {
            if (patrolOnly || inYardMode || state != StalkerState.Patrol || bridgeRevealActive || bridgeRevealCompleted) return;
            bridgeRevealCompleted = true;
            if (bridgeRevealRoutine != null) StopCoroutine(bridgeRevealRoutine);
            bridgeRevealRoutine = StartCoroutine(BridgeRevealRoutine(playerTransform));
        }

        private IEnumerator BridgeRevealRoutine(Transform playerTransform)
        {
            bridgeRevealActive = true;
            StopMovement();

            // Stage visibly under the warm Lookout lantern (X=72.8, Y=4.0, Z=67.8) facing west toward the open gate
            Vector3 lookoutPos = new Vector3(72.8f, 4.0f, 67.8f);
            WarpRaw(lookoutPos);
            Vector3 watchPos = playerTransform != null ? playerTransform.position : new Vector3(55f, 3f, 65f);
            FaceTarget(watchPos, 20f);

            PlayBootScrape();
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Through the open gate, a heavy figure stands beneath the lookout lantern...]", 3.4f);
            }

            // M-10: Hold visibly under the lookout lantern until the player actually looks toward him (or up to 2.8s),
            // then trigger a sharp lantern flare + boot stomp + growl so the first sighting never goes unnoticed.
            float lookWait = 0f;
            const float holdMax = 2.8f;
            var mainCam = Camera.main;
            while (lookWait < holdMax)
            {
                if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) { yield return null; continue; }
                lookWait += Time.deltaTime;
                if (playerTransform != null)
                {
                    FaceTarget(playerTransform.position, 5f);
                    float d = Vector3.Distance(playerTransform.position, transform.position);
                    if (d < 9.5f) break;
                    if (lookWait >= 0.85f && mainCam != null)
                    {
                        Vector3 toButcher = (transform.position + Vector3.up * 1.4f - mainCam.transform.position).normalized;
                        if (Vector3.Dot(mainCam.transform.forward, toButcher) > 0.58f) break;
                    }
                }
                yield return null;
            }

            // Threat beat: Alert snap + brief lantern flare + guttural growl + Taunt
            float savedLightIntensity = facingLight != null ? facingLight.intensity : 0f;
            if (facingLight != null) facingLight.intensity = Mathf.Max(savedLightIntensity * 1.45f, 24f);
            TriggerAnimator(AlertHash);
            PlayGrowl(alert: true, showCaption: true);

            float beatWait = 0f;
            while (beatWait < 1.15f)
            {
                if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) { yield return null; continue; }
                beatWait += Time.deltaTime;
                if (playerTransform != null)
                {
                    FaceTarget(playerTransform.position, 5f);
                    if (Vector3.Distance(playerTransform.position, transform.position) < 8.0f) break;
                }
                yield return null;
            }
            if (facingLight != null) facingLight.intensity = savedLightIntensity;
            TriggerAnimator(TauntHash);

            // Roll in a dense bank of sea fog directly over & in front of the Butcher to conceal him completely
            bool hiddenInFog = false;
            Vector3 viewerPos = playerTransform != null ? playerTransform.position : new Vector3(58f, 3f, 67f);
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[A thick bank of sea fog rolls across the lookout...]", 3.2f);
            }

            ButcherFogBank.Spawn(
                transform.position,
                viewerPos,
                onFullyHidden: () =>
                {
                    hiddenInFog = true;
                    // Silently reposition inside his Ravine patrol territory behind the Cable Shed while 100% hidden
                    WarpTo(bridgePatrolPoints[0]);
                },
                onCleared: () =>
                {
                    if (RoadBackState.Instance != null && !RoadBackState.Instance.EndingPlayed)
                    {
                        RoadBackState.Instance.AddCaption("[The fog thins. The lookout is empty.]", 3.0f);
                    }
                });

            // While the fog builds, step slowly backward deeper into the mist so his silhouette dissolves naturally
            revealWalkingIntoFog = true;
            float fadeWalk = 0f;
            while (!hiddenInFog && fadeWalk < 2.2f)
            {
                if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) { yield return null; continue; }
                fadeWalk += Time.deltaTime;
                transform.position += Vector3.right * (0.75f * Time.deltaTime);
                yield return null;
            }
            revealWalkingIntoFog = false;

            bridgeRevealActive = false;
            bridgeRevealRoutine = null;
            patrolIndex = 0;
            MoveToTarget(bridgePatrolPoints[0], patrolSpeed);
        }

        private void WarpRaw(Vector3 pos)
        {
            hasActiveDestination = false;
            repathCooldown = 0f;
            if (agent != null && agent.isOnNavMesh) agent.Warp(pos);
            else if (agent != null && NavMesh.SamplePosition(pos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) agent.Warp(hit.position);
            else transform.position = pos;
            SnapVisualToGround(immediate: true);
        }

        private void EnforceTerritoryAndLockedRooms()
        {
            bool latched = IsRadioRoomLatched;
            Vector3 pos = transform.position;
            if (StalkerTerritory.IsForbidden(pos, latched, inYardMode))
            {
                Vector3 safe = StalkerTerritory.ClampToAllowedArea(pos, inYardMode, latched);
                // Only hard-warp when actually inside a locked room/tunnel or off the NavMesh; otherwise steer smoothly out.
                if (agent == null || !agent.isOnNavMesh || StalkerTerritory.IsInLockedRoom(pos, latched, inYardMode))
                {
                    WarpTo(safe);
                }
                else
                {
                    MoveToTarget(safe, investigateSpeed);
                }
                ResumeDefaultBehavior();
                return;
            }

            // Soft leash: steer smoothly back into active territory instead of ever visibly popping
            var bounds = StalkerTerritory.GetBounds(inYardMode);
            if (pos.x < bounds.MinX - 1.5f || pos.x > bounds.MaxX + 1.5f ||
                pos.z < bounds.MinZ - 1.5f || pos.z > bounds.MaxZ + 1.5f)
            {
                if (state == StalkerState.Pursue || state == StalkerState.Investigate)
                {
                    EnterSearchAt(StalkerTerritory.ClampToAllowedArea(pos, inYardMode, latched));
                }
            }
        }

        private void UpdateSightCheck()
        {
            if (player == null || state == StalkerState.DoorSlam || state == StalkerState.Withdrawn) return;

            // Teaching stretch (west of culvert) keeps damage/sight disabled
            if (!patrolOnly && !inYardMode && player.transform.position.x < 68f)
            {
                sightExposureTimer = 0f;
                return;
            }

            bool visibleNow = HasLineOfSightToPlayer(out float dist);
            bool closeProximityNow = HasCloseProximityDetection(out float closeDist);
            if (closeProximityNow && (!visibleNow || closeDist < dist))
                dist = closeDist;

            if (visibleNow || closeProximityNow)
            {
                Vector3 playerPos = player.transform.position;
                bool playerReachableInZone = StalkerTerritory.IsInsideTerritory(playerPos, inYardMode)
                    && !StalkerTerritory.IsForbidden(playerPos, IsRadioRoomLatched, inYardMode);
                lastKnownPosition = StalkerTerritory.ClampToAllowedArea(playerPos, inYardMode, IsRadioRoomLatched);
                timeSinceSeen = 0f;

                if (state == StalkerState.ChaseApproach && turnBeatTimer > 0f)
                {
                    return; // Preserve the authored 1-second turn beat at yard strip
                }

                // C-2: Entering close personal space spins him around immediately to chase!
                if (closeProximityNow && state != StalkerState.Pursue)
                {
                    FaceTarget(playerPos, 11f);
                }

                float commitThreshold = closeProximityNow ? closeCommitSeconds : sightCommitSeconds;
                sightExposureTimer += Time.deltaTime;
                if (sightExposureTimer >= commitThreshold && state != StalkerState.Pursue)
                {
                    if (playerReachableInZone)
                    {
                        lastDetectionReason = inYardMode ? "Caught in the station yard." : patrolOnly ? "Spotted." : "Spotted near the ravine.";
                        EnterPursue();
                    }
                    else if (state == StalkerState.Patrol)
                    {
                        // RB-09: If the player taunts him right across his boundary (e.g. lookout edge),
                        // stalk right up to the boundary edge and glare/growl instead of passively ignoring them.
                        state = StalkerState.Investigate;
                        searchTimer = 0f;
                        searchProbeCount = 0;
                        movingToSearchPoint = false;
                        PlayGrowl(alert: false, showCaption: false);
                        MoveToTarget(lastKnownPosition, investigateSpeed);
                    }
                }

                // Fair capture check: never capture inside crouch tunnels, latched radio room, or during door grace
                bool inDoorGrace = radioDoorLatch != null && radioDoorLatch.IsInEntryGraceWindow;
                bool safeInRoom = IsRadioRoomLatched && playerPos.x >= 144.8f;
                if ((state == StalkerState.Pursue || closeProximityNow) && dist <= captureDistance && !inDoorGrace && !safeInRoom && !player.IsInTube)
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

        /// <summary>
        /// 360-degree close-proximity awareness radius so the player cannot casually stand right
        /// beside or behind the Butcher without provoking an immediate turn and chase.
        /// </summary>
        public bool HasCloseProximityDetection(out float distance)
        {
            distance = float.MaxValue;
            if (player == null) return false;
            if (player.IsInTube) return false;
            if (IsRadioRoomLatched && player.transform.position.x >= 144.8f) return false;

            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 chest = player.UpperBodyPosition;
            distance = Vector3.Distance(eye, chest);
            float radius = player.IsCrouched ? closeProximityCrouchRadius : closeProximityChaseRadius;
            if (distance > radius) return false;

            return RayHitsPlayer(eye, chest) || RayHitsPlayer(eye, chest + Vector3.up * 0.25f);
        }

        public bool HasLineOfSightToPlayer(out float distance)
        {
            distance = float.MaxValue;
            if (player == null) return false;
            if (player.IsInTube) return false;
            if (IsRadioRoomLatched && player.transform.position.x >= 144.8f) return false;

            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 chest = player.UpperBodyPosition;
            Vector3 head = chest + Vector3.up * 0.28f;
            Vector3 delta = chest - eye;
            distance = delta.magnitude;

            float effectiveSight = maxSightDistance;
            if (player.IsCrouched && rainController != null && rainController.IsHeavyRainActive)
            {
                effectiveSight *= 0.75f;
            }
            if (distance > effectiveSight) return false;

            float angle = Vector3.Angle(transform.forward, delta.normalized);
            if (angle > viewConeHalfAngle) return false;

            return RayHitsPlayer(eye, chest) || RayHitsPlayer(eye, head);
        }

        private bool RayHitsPlayer(Vector3 origin, Vector3 target)
        {
            Vector3 d = target - origin;
            float dist = d.magnitude;
            if (dist < 0.05f) return true;
            if (Physics.Raycast(origin, d / dist, out RaycastHit hit, dist, visionBlockerMask, QueryTriggerInteraction.Ignore))
            {
                return hit.transform == player.transform || hit.transform.IsChildOf(player.transform);
            }
            return false;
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
            if (!patrolOnly && !inYardMode && pulse.Position.x < 68f) return;

            // Ignore noises coming from far outside our territory (3.5m border margin) or inside forbidden tunnels/rooms
            var bounds = StalkerTerritory.GetBounds(inYardMode);
            if (pulse.Position.x < bounds.MinX - 3.5f || pulse.Position.x > bounds.MaxX + 3.5f ||
                pulse.Position.z < bounds.MinZ - 3.5f || pulse.Position.z > bounds.MaxZ + 3.5f)
            {
                return;
            }

            float dist = Vector3.Distance(transform.position, pulse.Position);
            if (dist > pulse.EffectiveRadius) return;

            Vector3 safeNoisePos = StalkerTerritory.ClampToAllowedArea(pulse.Position, inYardMode, IsRadioRoomLatched);
            if (!HasSufficientHeadroom(safeNoisePos)) return;

            lastKnownPosition = safeNoisePos;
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
            searchProbeCount = 0;
            movingToSearchPoint = false;
            PlayBootScrape();
            PlayGrowl(alert: false, showCaption: false);
            MoveToTarget(lastKnownPosition, investigateSpeed);

            if (game != null)
            {
                game.AddCaption("[Boot scrape! The Butcher turns toward the sound.]");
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
                    UpdateSearchOrInvestigate(investigateSpeed);
                    break;

                case StalkerState.ChaseApproach:
                    UpdateChaseApproach();
                    break;

                case StalkerState.Pursue:
                    // If the player escaped outside our territory or into a tunnel, stop at the edge and search
                    if (player != null && (player.IsInTube || !StalkerTerritory.IsInsideTerritory(player.transform.position, inYardMode)))
                    {
                        EnterSearchAt(StalkerTerritory.ClampToAllowedArea(lastKnownPosition, inYardMode, IsRadioRoomLatched));
                        break;
                    }
                    MoveToTarget(lastKnownPosition, pursueSpeed);
                    if (timeSinceSeen >= loseSightSeconds)
                    {
                        EnterSearchAt(lastKnownPosition);
                    }
                    break;

                case StalkerState.Search:
                    UpdateSearchOrInvestigate(patrolSpeed * 1.15f);
                    break;
            }
        }

        private void EnterSearchAt(Vector3 point)
        {
            state = StalkerState.Search;
            searchTimer = 0f;
            searchProbeCount = 0;
            movingToSearchPoint = false;
            lastKnownPosition = StalkerTerritory.ClampToAllowedArea(point, inYardMode, IsRadioRoomLatched);
            MoveToTarget(lastKnownPosition, investigateSpeed);
        }

        private void UpdateSearchOrInvestigate(float moveSpeed)
        {
            if (movingToSearchPoint)
            {
                if (ReachedDestination(0.75f))
                {
                    movingToSearchPoint = false;
                    StopMovement();
                }
                else
                {
                    MoveToTarget(currentSearchPoint, patrolSpeed * 1.05f);
                }
                return;
            }

            if (!ReachedDestination(0.85f) && searchProbeCount == 0)
            {
                MoveToTarget(lastKnownPosition, moveSpeed);
                return;
            }

            // Active cover-checking: scan, then pace cautiously to 1-2 nearby valid points within territory
            StopMovement();
            searchTimer += Time.deltaTime;
            transform.Rotate(0f, Mathf.Sin(searchTimer * 2.3f) * 60f * Time.deltaTime, 0f);

            if (searchProbeCount < 2 && searchTimer >= 1.4f * (searchProbeCount + 1))
            {
                searchProbeCount++;
                if (TryPickNearbySearchPoint(lastKnownPosition, out Vector3 probe))
                {
                    currentSearchPoint = probe;
                    movingToSearchPoint = true;
                    MoveToTarget(currentSearchPoint, patrolSpeed * 1.05f);
                    return;
                }
            }

            if (searchTimer >= searchDurationSeconds)
            {
                ResumeDefaultBehavior();
            }
        }

        private bool TryPickNearbySearchPoint(Vector3 origin, out Vector3 result)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(2.4f, 3.8f);
                Vector3 candidate = origin + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                candidate = StalkerTerritory.ClampToAllowedArea(candidate, inYardMode, IsRadioRoomLatched);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.4f, agent != null ? agent.areaMask : NavMesh.AllAreas)
                    && !StalkerTerritory.IsForbidden(hit.position, IsRadioRoomLatched, inYardMode)
                    && HasSufficientHeadroom(hit.position)
                    && IsPathComplete(hit.position))
                {
                    result = hit.position;
                    return true;
                }
            }
            result = origin;
            return false;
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
                FaceTarget(new Vector3(88f, 3f, 68f), 4f);
                if (pauseTimer <= 0f)
                {
                    patrolIndex = (patrolIndex + 1) % bridgePatrolPoints.Length;
                    MoveToTarget(bridgePatrolPoints[patrolIndex], patrolSpeed);
                }
                return;
            }

            Vector3 target = bridgePatrolPoints[patrolIndex];
            if (ReachedDestination(0.7f))
            {
                if (patrolIndex == underBridgeWaypointIndex)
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
                if (player != null) FaceTarget(player.transform.position, 5f);

                if (turnBeatTimer <= 0f)
                {
                    Vector3 chaseTarget = player != null ? player.transform.position : new Vector3(133f, 8f, 61f);
                    lastKnownPosition = StalkerTerritory.ClampToAllowedArea(chaseTarget, true, IsRadioRoomLatched);
                    lastDetectionReason = "Caught in the station yard.";
                    EnterPursue();
                }
                return;
            }

            if (approachIndex < stationApproachPoints.Length)
            {
                Vector3 wp = stationApproachPoints[approachIndex];
                if (ReachedDestination(0.7f))
                {
                    approachIndex++;
                    if (approachIndex >= stationApproachPoints.Length)
                    {
                        StopMovement();
                        turnBeatTimer = 1.0f;
                        PlayBootScrape();
                        PlayGrowl(alert: true, showCaption: true);
                        TriggerAnimator(AlertHash);
                        if (RoadBackState.Instance != null)
                        {
                            RoadBackState.Instance.AddCaption("[Boot scrape! The Butcher locks onto you in the yard!]");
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
            if (bridgeRevealRoutine != null) { StopCoroutine(bridgeRevealRoutine); bridgeRevealRoutine = null; bridgeRevealActive = false; }
            ButcherFogBank.ClearActive();
            waitingForGeneratorRestart = false;
            inYardMode = true;
            state = StalkerState.ChaseApproach;
            approachIndex = 0;
            turnBeatTimer = 0f;
            sightExposureTimer = 0f;

            // Choose an out-of-sight staging point behind the off-route ramp crest so he never pops in on-screen
            Vector3 spawn = PickHiddenYardApproachStart();
            WarpTo(spawn);
            MoveToTarget(stationApproachPoints[0], investigateSpeed * 1.15f);
        }

        private Vector3 PickHiddenYardApproachStart()
        {
            Vector3[] candidates =
            {
                new Vector3(122.2f, 6.4f, 72.5f),
                stationApproachPoints[0],
                new Vector3(123.0f, 6.6f, 66.0f)
            };
            var cam = Camera.main;
            if (cam == null) return stationApproachPoints[0];

            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 dir = (candidates[i] + Vector3.up * 1.2f) - cam.transform.position;
                bool inFront = Vector3.Dot(cam.transform.forward, dir.normalized) > 0.35f;
                bool blocked = Physics.Linecast(cam.transform.position, candidates[i] + Vector3.up * 1.2f, visionBlockerMask, QueryTriggerInteraction.Ignore);
                if (!inFront || blocked) return candidates[i];
            }
            return candidates[0];
        }

        public void OnRadioRoomLatched(Vector3 doorPos, RoadBackPlayerController playerRef)
        {
            if (state == StalkerState.Withdrawn) return;
            // Immediately guarantee the Butcher is strictly outside the latched west doorway!
            Vector3 outsideDoor = new Vector3(Mathf.Min(doorPos.x - 1.3f, 144.0f), doorPos.y, doorPos.z);
            if (transform.position.x >= 144.3f)
            {
                WarpTo(outsideDoor);
            }
            doorSlamRoutine = StartCoroutine(DoorSlamAndWithdrawRoutine(doorPos, outsideDoor, playerRef));
        }

        private IEnumerator DoorSlamAndWithdrawRoutine(Vector3 doorPos, Vector3 outsideDoor, RoadBackPlayerController playerRef)
        {
            state = StalkerState.DoorSlam;
            doorSlamApproaching = true;
            MoveToTarget(outsideDoor, pursueSpeed);

            float wait = 0f;
            while (wait < 1.6f && Vector3.Distance(transform.position, outsideDoor) > 1.3f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            doorSlamApproaching = false;
            StopMovement();
            FaceTarget(doorPos, 15f);
            TriggerAnimator(AttackHash);
            PlayGrowl(alert: true, showCaption: false);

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
            yield return AmbientCueTrigger.WaitPausable(1.2f, null);
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Then footsteps. He is still out there.]", 4f);
            }

            // He does not leave: he paces outside the latched door until you take the battery (GDD §4).
            Vector3 stepBack = outsideDoor + Vector3.left * 2.5f;
            bool atDoor = true;
            var game = RoadBackState.Instance;
            while (game != null && game.JeepParts == JeepPartsStage.NoBattery)
            {
                atDoor = !atDoor;
                doorSlamApproaching = true;
                MoveToTarget(atDoor ? outsideDoor : stepBack, patrolSpeed);
                yield return WaitForPace(game, 2.5f);
                doorSlamApproaching = false;
                StopMovement();
                Vector3 look = doorPos - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
                yield return WaitForPace(game, 2f);
            }

            if (game != null) game.AddCaption("[Heavy footsteps move away down the yard.]", 3.8f);

            // RB-11: Physically walk away down the dark yard ramp behind cover instead of popping out right outside the doorway!
            Vector3 retreatPoint = new Vector3(123.5f, 6.8f, 65.5f);
            doorSlamApproaching = true;
            MoveToTarget(retreatPoint, patrolSpeed * 1.15f);
            float retreatElapsed = 0f;
            float retreatStepClock = 0f;
            while (retreatElapsed < 4.5f && Vector3.Distance(transform.position, doorPos) < 16.5f)
            {
                if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) { yield return null; continue; }
                retreatElapsed += Time.deltaTime;
                retreatStepClock += Time.deltaTime;
                if (retreatStepClock >= 0.65f)
                {
                    retreatStepClock = 0f;
                    if (RoadBackAudio.Instance != null)
                    {
                        float atten = Mathf.Clamp01(1f - Vector3.Distance(transform.position, doorPos) / 20f);
                        RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.FootstepRockClip, transform.position, 0.55f * atten, 24f, 0.65f);
                    }
                }
                yield return null;
            }
            doorSlamApproaching = false;
            SuppressForRescue();
        }

        // A pause between paces that ends early once the battery is taken.
        private static IEnumerator WaitForPace(RoadBackState game, float seconds)
        {
            for (float t = 0f; t < seconds && game.JeepParts == JeepPartsStage.NoBattery; t += Time.deltaTime)
                yield return null;
        }

        public void SuppressForRescue()
        {
            state = StalkerState.Withdrawn;
            StopMovement();
            if (facingLight != null) facingLight.enabled = false;
            WarpTo(bridgePatrolPoints[0]);
            gameObject.SetActive(false);
        }

        public void ResetToSafeStart(bool yardGeneratorCheckpoint)
        {
            if (captureRoutine != null) { StopCoroutine(captureRoutine); captureRoutine = null; }
            if (bridgeRevealRoutine != null) { StopCoroutine(bridgeRevealRoutine); bridgeRevealRoutine = null; }
            if (doorSlamRoutine != null) { StopCoroutine(doorSlamRoutine); doorSlamRoutine = null; }
            doorSlamApproaching = false;
            ButcherFogBank.ClearActive();
            captureSequenceRunning = false;
            postHitRecoveryTimer = 0f;
            bridgeRevealActive = false;
            revealWalkingIntoFog = false;
            gameObject.SetActive(true);
            sightExposureTimer = 0f;
            timeSinceSeen = 0f;
            searchTimer = 0f;
            searchProbeCount = 0;
            movingToSearchPoint = false;
            pauseTimer = 0f;
            turnBeatTimer = 0f;
            stuckTimer = 0f;
            alertSoundPlayed = false;
            ResetGrowlTimer();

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
                WarpTo(new Vector3(116f, 5.5f, 77f)); // Hold off-route at fair distance until generator lever is pulled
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
            lastProgressPos = transform.position;
        }

        private void EnterPursue()
        {
            state = StalkerState.Pursue;
            timeSinceSeen = 0f;
            stuckTimer = 0f;
            if (!alertSoundPlayed)
            {
                alertSoundPlayed = true;
                PlayBootScrape();
                PlayGrowl(alert: true, showCaption: true);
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
            searchProbeCount = 0;
            movingToSearchPoint = false;
            stuckTimer = 0f;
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

        private void UpdateStuckWatchdog()
        {
            bool shouldBeMoving = (state == StalkerState.Patrol && pauseTimer <= 0f)
                || (state == StalkerState.ChaseApproach && turnBeatTimer <= 0f)
                || state == StalkerState.Pursue
                || ((state == StalkerState.Investigate || state == StalkerState.Search) && (movingToSearchPoint || searchProbeCount == 0));

            if (!shouldBeMoving)
            {
                stuckTimer = 0f;
                lastProgressPos = transform.position;
                return;
            }

            float movedSq = (transform.position - lastProgressPos).sqrMagnitude;
            if (movedSq >= 0.04f)
            {
                stuckTimer = 0f;
                lastProgressPos = transform.position;
                return;
            }

            stuckTimer += Time.deltaTime;
            if (stuckTimer < StuckTimeoutSeconds) return;

            stuckTimer = 0f;
            lastProgressPos = transform.position;
            if (state == StalkerState.Patrol)
            {
                if (inYardMode && yardSearchPoints.Length > 0)
                {
                    yardSearchIndex = (yardSearchIndex + 1) % yardSearchPoints.Length;
                    MoveToTarget(yardSearchPoints[yardSearchIndex], investigateSpeed);
                }
                else if (bridgePatrolPoints.Length > 0)
                {
                    patrolIndex = (patrolIndex + 1) % bridgePatrolPoints.Length;
                    MoveToTarget(bridgePatrolPoints[patrolIndex], patrolSpeed);
                }
            }
            else if (state == StalkerState.Pursue || state == StalkerState.Investigate || state == StalkerState.Search)
            {
                ResumeDefaultBehavior();
            }
            else if (state == StalkerState.ChaseApproach && approachIndex < stationApproachPoints.Length)
            {
                approachIndex++;
                if (approachIndex < stationApproachPoints.Length)
                    MoveToTarget(stationApproachPoints[approachIndex], investigateSpeed * 1.15f);
            }
        }

        private void TriggerCapture()
        {
            if (captureSequenceRunning) return;
            if (player != null && (player.IsInTube || (IsRadioRoomLatched && player.transform.position.x >= 144.8f))) return;
            StopMovement();
            if (captureAttackLeadSeconds > 0.01f && isActiveAndEnabled)
            {
                captureSequenceRunning = true;
                captureRoutine = StartCoroutine(CaptureAttackBeatRoutine());
                return;
            }
            if (RoadBackState.Instance != null)
            {
                ReleaseIfStillStanding(RoadBackState.Instance.NotifyCaptured(lastDetectionReason));
            }
        }

        /// <summary>
        /// C-1: A survivable hit leaves BOTH the player and the Butcher physically in the world.
        /// Instead of teleporting him away, the Butcher enters a 2.5s recoil/taunt beat matching
        /// CaptureGraceSeconds so the player can visibly sprint past him while preserving inYardMode.
        /// </summary>
        private void ReleaseIfStillStanding(bool stillStanding)
        {
            if (!stillStanding) return; // the run ended; the HUD is already resetting everything
            StopMovement();
            postHitRecoveryTimer = RoadBackState.CaptureGraceSeconds;
            sightExposureTimer = 0f;
            TriggerAnimator(TauntHash);
            PlayGrowl(alert: true, showCaption: false);
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("He struck you! Move!", 2.8f);
        }

        private IEnumerator CaptureAttackBeatRoutine()
        {
            TriggerAnimator(AttackHash);
            PlayBootScrape();
            PlayGrowl(alert: true, showCaption: false);
            float elapsed = 0f;
            while (elapsed < captureAttackLeadSeconds)
            {
                var game = RoadBackState.Instance;
                if (game != null && (game.IsTransitioning || game.EndingPlayed || (IsRadioRoomLatched && player != null && player.transform.position.x >= 144.8f)))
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
                ReleaseIfStillStanding(RoadBackState.Instance.NotifyCaptured(lastDetectionReason));
            }
        }

        private void UpdateAnimatorLocomotion()
        {
            float speed = agent != null && agent.isOnNavMesh ? new Vector3(agent.velocity.x, 0f, agent.velocity.z).magnitude : 0f;
            bool isRunning = speed > 0.25f && (
                state == StalkerState.Pursue
                || (state == StalkerState.Investigate && searchProbeCount == 0)
                || (state == StalkerState.ChaseApproach && turnBeatTimer <= 0f)
                || (state == StalkerState.DoorSlam && doorSlamApproaching));
            UpdateAnimatorLocomotion(speed, isRunning);
        }

        private void UpdateAnimatorLocomotion(float speed, bool isRunning)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;
            bool useRun = speed > 0.2f && (isRunning || speed >= RunStateSpeedThreshold);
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
            Vector3 origin = transform.position + Vector3.up * 0.65f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 1.8f, visionBlockerMask, QueryTriggerInteraction.Ignore);
            float bestGroundY = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                var col = hit.collider;
                if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (player != null && (col.transform == player.transform || col.transform.IsChildOf(player.transform))) continue;
                // Only accept flat/walkable ground surfaces below step height (ignore barrels/railings/lintels)
                if (hit.normal.y < 0.7f) continue;
                if (hit.point.y > transform.position.y + 0.35f) continue;
                if (hit.point.y > bestGroundY)
                {
                    bestGroundY = hit.point.y;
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

        private void ResetGrowlTimer()
        {
            growlTimer = Random.Range(minGrowlInterval, maxGrowlInterval);
        }

        private void UpdateGrowlAudio()
        {
            if (state != StalkerState.Patrol && state != StalkerState.Investigate && state != StalkerState.Search) return;
            growlTimer -= Time.deltaTime;
            if (growlTimer > 0f) return;

            ResetGrowlTimer();
            PlayGrowl(alert: false, showCaption: true);
        }

        public void PlayGrowl(bool alert, bool showCaption)
        {
            var audio = RoadBackAudio.Instance;
            if (audio == null) return;
            var clip = alert ? audio.ButcherAlertGrowlClip : audio.ButcherGrowlClip;
            if (clip == null) return;

            float vol = alert ? 0.78f : 0.56f;
            if (player != null)
            {
                Vector3 from = transform.position + Vector3.up * 1.4f;
                Vector3 dir = player.UpperBodyPosition - from;
                float dist = dir.magnitude;
                if (dist > 34f) return;
                if (Physics.Raycast(from, dir.normalized, out RaycastHit hit, dist, visionBlockerMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != player.transform && !hit.transform.IsChildOf(player.transform))
                        vol *= 0.45f;
                }
                if (showCaption && dist <= 22f && RoadBackState.Instance != null)
                {
                    RoadBackState.Instance.AddCaption(
                        alert ? "[A sharp, guttural snarl cuts through the rain!]" : "[A low, ragged growl rumbles in the dark]",
                        2.8f);
                }
            }

            float pitch = alert ? Random.Range(0.86f, 0.96f) : Random.Range(0.90f, 1.08f);
            if (stepAudioSource != null && stepAudioSource.isActiveAndEnabled)
            {
                stepAudioSource.pitch = pitch;
                stepAudioSource.PlayOneShot(clip, vol * RoadBackGraphicsSettings.CurrentSfxVolume);
            }
            else
            {
                audio.PlayAtPoint(clip, transform.position + Vector3.up * 1.4f, vol, 30f, pitch);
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
            Color target = state switch
            {
                StalkerState.Pursue => new Color(1f, 0.25f, 0.16f),
                StalkerState.Investigate or StalkerState.Search or StalkerState.ChaseApproach => new Color(1f, 0.72f, 0.22f),
                _ => new Color(0.95f, 0.94f, 0.85f)
            };
            facingLight.color = Color.Lerp(facingLight.color, target, Mathf.Clamp01(Time.deltaTime * 6f));
        }

        private void FaceTarget(Vector3 targetPos, float speed)
        {
            Vector3 look = targetPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * speed);
            }
        }

        public bool HasSufficientHeadroom(Vector3 pos)
        {
            if (StalkerTerritory.IsInLowClearanceTunnel(pos)) return false;
            Vector3 origin = pos + Vector3.up * 0.45f;
            if (Physics.SphereCast(origin, 0.28f, Vector3.up, out RaycastHit hit, 1.42f, visionBlockerMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null
                    && hit.collider.transform != transform
                    && !hit.collider.transform.IsChildOf(transform)
                    && (player == null || !hit.collider.transform.IsChildOf(player.transform)))
                {
                    return false;
                }
            }
            return true;
        }

        private bool IsPathComplete(Vector3 destination)
        {
            if (agent == null || !agent.isOnNavMesh) return false;
            return NavMesh.CalculatePath(transform.position, destination, agent.areaMask, reusablePath)
                && reusablePath.status == NavMeshPathStatus.PathComplete;
        }

        public string GetCurrentPatrolLegLabel()
        {
            if (inYardMode) return $"Yard patrol ({yardSearchIndex + 1}/{yardSearchPoints.Length})";
            if (IsPausedUnderBridge) return "Paused under bridge beam";
            return $"Ravine patrol ({patrolIndex + 1}/{bridgePatrolPoints.Length})";
        }

        public string GetDebugSummary()
        {
            float dist = player != null ? Vector3.Distance(transform.position, player.transform.position) : -1f;
            return $"Butcher: {state} | Dist: {dist:0.0}m\n" +
                   $"Sight: {sightExposureTimer:0.00}/{sightCommitSeconds:0.0}s | LastKnown: {lastKnownPosition:F1}\n" +
                   $"Zone: {(inYardMode ? "Station Yard" : "Ravine")} | {GetCurrentPatrolLegLabel()}";
        }

        private void WarpTo(Vector3 pos)
        {
            hasActiveDestination = false;
            repathCooldown = 0f;
            Vector3 safePos = StalkerTerritory.IsForbidden(pos, IsRadioRoomLatched, inYardMode)
                ? StalkerTerritory.ClampToAllowedArea(pos, inYardMode, IsRadioRoomLatched)
                : pos;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(safePos);
            }
            else if (agent != null && NavMesh.SamplePosition(safePos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                transform.position = safePos;
            }
            SnapVisualToGround(immediate: true);
        }

        private void MoveToTarget(Vector3 destination, float speed)
        {
            bool latched = IsRadioRoomLatched;
            Vector3 safeDest = (state == StalkerState.DoorSlam || state == StalkerState.ChaseApproach)
                ? destination
                : StalkerTerritory.ClampToAllowedArea(destination, inYardMode, latched);

            if (state != StalkerState.DoorSlam && (!HasSufficientHeadroom(safeDest) || StalkerTerritory.IsForbidden(safeDest, latched, inYardMode)))
            {
                if (state == StalkerState.Pursue || state == StalkerState.Investigate)
                {
                    EnterSearchAt(transform.position);
                }
                return;
            }

            if (agent != null && agent.isOnNavMesh)
            {
                bool wasStopped = agent.isStopped;
                agent.speed = speed;
                bool targetMoved = !hasActiveDestination || (safeDest - lastRequestedDestination).sqrMagnitude > 0.16f;
                if (wasStopped || targetMoved || repathCooldown <= 0f || (!agent.pathPending && !agent.hasPath))
                {
                    if (NavMesh.CalculatePath(transform.position, safeDest, agent.areaMask, reusablePath))
                    {
                        if (reusablePath.status == NavMeshPathStatus.PathComplete)
                        {
                            agent.isStopped = false;
                            agent.SetPath(reusablePath);
                        }
                        else if (reusablePath.status == NavMeshPathStatus.PathPartial && reusablePath.corners.Length > 1)
                        {
                            Vector3 edge = reusablePath.corners[reusablePath.corners.Length - 1];
                            if (!StalkerTerritory.IsForbidden(edge, latched, inYardMode) && HasSufficientHeadroom(edge))
                            {
                                agent.isStopped = false;
                                agent.SetPath(reusablePath);
                            }
                            else
                            {
                                StopMovement();
                                if (state == StalkerState.Pursue || state == StalkerState.Investigate) EnterSearchAt(transform.position);
                            }
                        }
                        else
                        {
                            StopMovement();
                            if (state == StalkerState.Pursue || state == StalkerState.Investigate) EnterSearchAt(transform.position);
                        }
                    }
                    else
                    {
                        agent.isStopped = false;
                        agent.SetDestination(safeDest);
                    }
                    lastRequestedDestination = safeDest;
                    hasActiveDestination = true;
                    repathCooldown = 0.25f;
                }
                return;
            }

            // Tight, capsule-checked off-NavMesh recovery (never warps through walls, doors, or tunnels)
            if (agent != null && agent.enabled)
            {
                Vector3 p1 = transform.position + Vector3.up * 0.4f;
                Vector3 p2 = transform.position + Vector3.up * 1.65f;
                float[] radii = { 0.5f, 1.2f, 2.0f };
                for (int i = 0; i < radii.Length; i++)
                {
                    if (NavMesh.SamplePosition(transform.position, out var recovery, radii[i], agent.areaMask))
                    {
                        if (StalkerTerritory.IsForbidden(recovery.position, latched, inYardMode)
                            || !HasSufficientHeadroom(recovery.position))
                            continue;

                        Vector3 move = recovery.position - transform.position;
                        float len = move.magnitude;
                        if (len < 0.05f || !Physics.CapsuleCast(p1, p2, 0.32f, move / len, len, visionBlockerMask, QueryTriggerInteraction.Ignore))
                        {
                            agent.Warp(recovery.position);
                            if (agent.isOnNavMesh)
                            {
                                agent.isStopped = false;
                                agent.speed = speed;
                                agent.SetDestination(safeDest);
                                return;
                            }
                        }
                    }
                }
            }

            // Unreachable: hold stationary search instead of clipping through walls
            if (state == StalkerState.Pursue || state == StalkerState.Investigate)
            {
                state = StalkerState.Search;
                searchTimer = 0f;
            }
            FaceTarget(safeDest, 5f);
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
                if (!agent.hasPath) return true;
                if (agent.pathStatus != NavMeshPathStatus.PathComplete)
                    return agent.remainingDistance <= threshold + 0.35f;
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
