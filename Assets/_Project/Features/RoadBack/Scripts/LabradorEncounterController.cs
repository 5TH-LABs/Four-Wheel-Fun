using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FWF.RoadBack
{
    public enum LabradorStage
    {
        Inactive, Leading, Waiting, Following, GreetingThenScare, Riding
    }

    /// <summary>One companion rig for the whole Road Back run. Movement owns the root; clips pose the dog.</summary>
    public sealed class LabradorEncounterController : MonoBehaviour
    {
        private const string ModelResourcePath = "Labrador/LabradorDog";
        private const string AlbedoResourcePath = "Labrador/Textures/Labrador_Albedo";
        private const string NormalResourcePath = "Labrador/Textures/Labrador_Normal";
        private const string MetalSmoothResourcePath = "Labrador/Textures/Labrador_MetallicSmoothness";

        private static readonly Vector3 Wreck = new Vector3(24.4f, 2f, 26.64f);
        private static readonly Vector3 DefaultRoadClosedPost = new Vector3(20.6f, 2f, 45.8f);
        private static readonly Vector3 BlockadeTunnelCenter = new Vector3(44.8f, 2.5f, 43.0f);
        private const float DiscoveryDistance = 7.5f;
        private const float CallBarkInterval = 4.2f;
        private const float InteractiveBarkCooldown = 12f;
        private const float BarkAnimHoldSeconds = 0.65f;
        private static readonly Vector3[] Hairpin =
        {
            new Vector3(34.8f, 2f, 29.8f), new Vector3(36.6f, 2f, 38.2f),
            new Vector3(32.8f, 2f, 45.6f), new Vector3(21.2f, 2f, 45.8f)
        };
        private static readonly Vector3[] BackToWreck =
        {
            Hairpin[2], Hairpin[1], Hairpin[0], new Vector3(30.4f, 2f, 25.1f)
        };
        private static readonly Vector3[] Forestry =
        {
            new Vector3(34.6f, 2f, 22.3f), new Vector3(35.5f, 2f, 19.4f),
            new Vector3(41.8f, 2.3f, 21.6f), new Vector3(45.8f, 2.5f, 31.5f),
            new Vector3(45f, 2.6f, 41f), new Vector3(44.8f, 2.6f, 45.6f),
            new Vector3(43.2f, 2.85f, 50f)
        };
        private const float WaitDistance = 13.5f, ResumeDistance = 8.5f;
        private const float TurnSpeedDeg = 290f;
        private const float DogCollisionRadius = 0.24f, DogCollisionHeight = 0.48f;
        private static readonly float[] SteerAngles = { 25f, -25f, 50f, -50f, 75f, -75f, 105f, -105f };

        private enum DogAnimState { IdleTailWag, HeadTilt, Walk, Trot, RunGallop, BarkAlert, Greeting, SitDown, Seated, StandUp, TurnLeft, TurnRight }
        public LabradorStage Stage { get; private set; }
        public Transform DogTransform => dogRoot;
        public Transform GuidanceTarget { get; private set; }
        public bool IsDogVisible => dogRoot && dogRoot.gameObject.activeInHierarchy;
        public bool IsBlockedByObstacle { get; private set; }
        public bool IsDiscovered { get; private set; }
        public int InteractiveBarkCount { get; private set; }
        public Vector3 RoadClosedSpot => roadClosedPost;
        public string CurrentClipName => currentClip != null ? currentClip.name : string.Empty;

        private RoadBackState state;
        private RoadBackPlayerController player;
        private RoadReturnTrigger roadReturnTrigger;
        private RoadBackFieldKit kit;
        private LabradorWaypoints waypoints;
        private Transform dogRoot, vehicle, hood;
        private readonly RaycastHit[] sweepBuffer = new RaycastHit[16];
        private Material furMaterial;
        private SkinnedMeshRenderer bodyRenderer;
        private int blinkBlendShape = -1, breathBlendShape = -1;
        private float blinkTimer = 2.4f;

        private PlayableGraph playableGraph;
        private AnimationMixerPlayable mixer;
        private AnimationClip clipIdleTailWag, clipHeadTilt, clipWalkNatural, clipRunGallop, clipBarkAlert, clipGreeting;
        private AnimationClip clipTrot, clipSit, clipSeated, clipStand, clipLeft, clipRight;
        private AnimationClipPlayable currentPlayable, previousPlayable;
        private AnimationClip currentClip;
        private float blendTimer;
        private const float blendDuration = 0.14f;
        private DogAnimState activeAnim;
        private bool animFrozen;

        private Vector3[] route;
        private int routeIndex;
        private bool passedWreck, greeted, heldBack, arrived, riding;
        private bool crossedYard, crossedCulvert;
        private Vector3 roadClosedPost = DefaultRoadClosedPost;
        private Transform lastBarkedTarget;
        private bool wreckCallStarted;
        private float nextCallBarkAt, nextInteractiveBarkAt, barkAnimUntil, stuckTimer;
        private float idleTime, turnStart, turnAngle, lastProgressTime;
        private Vector3 progressPosition;
        private NavMeshPath path;
        private readonly Vector3[] corners = new Vector3[128];
        private int cornerCount, cornerIndex;
        private Vector3 pathTarget;
        private float repathAt, resolveAt;
        private Coroutine activeSequence;

        private IEnumerator Start()
        {
            path = new NavMeshPath();
            yield return null;
            state = RoadBackState.Instance;
            player = FindAnyObjectByType<RoadBackPlayerController>();
            roadReturnTrigger = FindAnyObjectByType<RoadReturnTrigger>();
            if (!state || !player || !roadReturnTrigger) yield break;
            kit = player.GetComponent<RoadBackFieldKit>();
            waypoints = new LabradorWaypoints(state, kit);
            vehicle = GameObject.Find("Wreck Jeep")?.transform;
            hood = vehicle ? vehicle.Find("Hood") : null;
            roadClosedPost = ResolveRoadClosedSpot();
            BuildDogRig();
            player.Teleported += OnPlayerMovedOrRestored;
            state.CheckpointRestored += OnPlayerMovedOrRestored;
            if (ShouldStartAtRoadClosed()) PlaceAtRoadClosedPost();
            else { IsDiscovered = true; RejoinPlayer(); }
        }

        private Vector3 ResolveRoadClosedSpot()
        {
            var sign = GameObject.Find("Washout_AFrame");
            if (sign != null)
            {
                Vector3 p = sign.transform.position + new Vector3(2.2f, 0f, 0f);
                p.y = SampleGroundY(p.x, p.z, sign.transform.position.y);
                return p;
            }
            Vector3 fallback = DefaultRoadClosedPost;
            fallback.y = SampleGroundY(fallback.x, fallback.z, fallback.y);
            return fallback;
        }

        private bool ShouldStartAtRoadClosed() =>
            state != null &&
            !RoadBackState.IsLastSignalLoop &&
            !state.FuseCollected &&
            !state.WashoutReached &&
            !state.RoadReturned &&
            state.ActiveCheckpoint == RoadBackCheckpoint.Wreck;

        private void PlaceAtRoadClosedPost()
        {
            StopActiveSequence();
            SetAnimFrozen(false);
            IsDiscovered = false;
            passedWreck = false;
            greeted = false;
            heldBack = arrived = false;
            lastBarkedTarget = null;
            wreckCallStarted = false;
            nextCallBarkAt = barkAnimUntil = nextInteractiveBarkAt = stuckTimer = 0f;
            idleTime = resolveAt = repathAt = 0f;
            GuidanceTarget = null;
            route = null;
            routeIndex = 0;
            roadClosedPost = ResolveRoadClosedSpot();
            PlaceDogGrounded(roadClosedPost, 90f);
            PlayAnim(DogAnimState.Seated, immediate: true);
            Stage = LabradorStage.Waiting;
            lastProgressTime = Time.time;
            progressPosition = dogRoot.position;
        }

        private void OnPlayerMovedOrRestored()
        {
            if (!IsDiscovered && ShouldStartAtRoadClosed())
            {
                // Keep the dog waiting at the washout Road Closed barricade during Loop 1 start until discovered in Update().
                PlaceAtRoadClosedPost();
                return;
            }
            RejoinPlayer();
        }

        private void RejoinPlayer()
        {
            if (riding && state.JeepDriving) return;
            StopActiveSequence();
            SetAnimFrozen(false);
            Vector3 p = player.transform.position;
            Vector3 behind = -player.transform.forward;
            // Check both shoulders before using the same clear footprint as the player.
            foreach (float angle in SteerAngles)
            {
                Vector3 side = Quaternion.Euler(0f, angle, 0f) * behind;
                if (CastBlocked(p, side, 1.35f, out _)) continue;
                Vector3 candidate = p + side * 1.35f;
                float floor = SampleGroundY(candidate.x, candidate.z, p.y);
                if (Mathf.Abs(floor - p.y) > 1.1f) continue;
                p = new Vector3(candidate.x, floor, candidate.z);
                break;
            }
            PlaceDogGrounded(p, player.Yaw);
            PlayAnim(DogAnimState.IdleTailWag, immediate: true);
            Stage = LabradorStage.Following;
            heldBack = arrived = false;
            idleTime = resolveAt = repathAt = 0f;
            lastProgressTime = Time.time;
            progressPosition = dogRoot.position;
            GuidanceTarget = null;
            route = null;
            routeIndex = 0;
            crossedYard = kit && kit.Entered;
            crossedCulvert = kit && kit.ClearedCulvert;
        }

        private void Update()
        {
            if (!dogRoot || !player || !state || state.IsPaused || state.IsInStartFlow || RoadBackWakeUp.IsWaking) return;
            UpdateAnimationBlend(Time.deltaTime);
            UpdateBlendShapes(Time.deltaTime);
            if (state.JeepDriving)
            {
                if (vehicle && hood)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(hood.position - vehicle.position, Vector3.up).normalized;
                    dogRoot.SetPositionAndRotation(hood.position - forward * 1.65f - Vector3.up * 0.38f,
                        forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward) : vehicle.rotation);
                }
                if (!riding) PlayAnim(DogAnimState.Seated);
                riding = true;
                Stage = LabradorStage.Riding;
                return;
            }
            if (riding) { riding = false; RejoinPlayer(); }
            if (state.EndingPlayed || state.IsTransitioning) return;
            if (kit && ((kit.Entered && !crossedYard) || (kit.ClearedCulvert && !crossedCulvert)))
            {
                // The ladder drop and crouch tube cross gaps carved out of the humanoid navigation mesh.
                if (FlatDistance(player.transform.position, dogRoot.position) > 3f ||
                    Mathf.Abs(player.transform.position.y - dogRoot.position.y) > 1.2f) RejoinPlayer();
                crossedYard = kit.Entered;
                crossedCulvert = kit.ClearedCulvert;
            }
            if (Stage == LabradorStage.GreetingThenScare) return;
            if (state.IsInModalPanel || (kit && (kit.Climbing || kit.AwaitingDescent)))
            {
                Rest(player.transform.position);
                return;
            }

            bool opening = !RoadBackState.IsLastSignalLoop && !state.FuseCollected && state.ActiveCheckpoint == RoadBackCheckpoint.Wreck;
            if (!IsDiscovered)
            {
                if (!opening || state.WashoutReached || state.RoadReturned)
                {
                    IsDiscovered = true;
                    passedWreck = true;
                }
                else
                {
                    float distToPlayer = FlatDistance(player.transform.position, dogRoot.position);
                    if (distToPlayer <= DiscoveryDistance)
                    {
                        IsDiscovered = true;
                        passedWreck = true;
                        greeted = true;
                        Stage = LabradorStage.GreetingThenScare;
                        activeSequence = StartCoroutine(GreetingAndScareRoutine());
                        return;
                    }
                    else
                    {
                        Stage = LabradorStage.Waiting;
                        // Once the player reaches the Wreck Jeep for the first time, bark continuously
                        // from the washout Road Closed barricade until the player comes and finds the dog.
                        if (!wreckCallStarted && (state.WreckReached || FlatDistance(player.transform.position, Wreck) <= 7.5f))
                        {
                            wreckCallStarted = true;
                            nextCallBarkAt = 0f;
                            if (RoadBackVoicePlayer.Instance != null)
                                RoadBackVoicePlayer.Instance.TriggerLabradorBarkHeard();
                            else
                                state.AddCaption("You \u00b7 \"What is that barking sound? Maybe I should go and check.\"", 4.8f);
                            state.SetObjective("Follow the barking up the road.");
                        }
                        if (wreckCallStarted && Time.time >= nextCallBarkAt)
                        {
                            nextCallBarkAt = Time.time + CallBarkInterval;
                            barkAnimUntil = Time.time + BarkAnimHoldSeconds;
                            PlayAnim(DogAnimState.BarkAlert, restart: true);
                            PlayDogBarkAudio(doubleBark: true, warning: false, volume: 0.90f, maxDistance: 60f, pitch: 1.02f);
                        }
                        if (distToPlayer <= 16f) FacePoint(player.transform.position, 180f);
                        return;
                    }
                }
            }

            Vector3[] nextRoute = null;
            if (opening && !state.RoadReturned && (passedWreck || state.WashoutReached))
                nextRoute = state.WashoutReached ? BackToWreck : Hairpin;
            else if (opening && state.RoadReturned && kit && !kit.GateChecked && !kit.Entered)
                nextRoute = Forestry;
            if (route != nextRoute)
            {
                route = nextRoute;
                routeIndex = 0;
                // A player can reach the washout or unlock the spur independently of the dog.
                if (route != null)
                    for (int i = 1; i < route.Length; i++)
                        if (FlatDistance(dogRoot.position, route[i]) < FlatDistance(dogRoot.position, route[routeIndex])) routeIndex = i;
                ResetDestination();
            }
            if (route == Hairpin && !greeted && FlatDistance(player.transform.position, Hairpin[3]) <= 5.6f &&
                FlatDistance(dogRoot.position, Hairpin[3]) <= 5f && FlatDistance(dogRoot.position, player.transform.position) <= 5.6f)
            {
                greeted = true;
                Stage = LabradorStage.GreetingThenScare;
                activeSequence = StartCoroutine(GreetingAndScareRoutine());
                return;
            }
            if (route != null && routeIndex < route.Length)
            {
                Guide(route[routeIndex], 0.65f);
                if (FlatDistance(dogRoot.position, route[routeIndex]) <= 0.68f)
                {
                    routeIndex++;
                    ResetDestination();
                }
                return;
            }
            if (opening && !state.RoadReturned)
            {
                if (!passedWreck && !state.WashoutReached) Guide(Wreck, 2.4f);
                else FollowOrRest();
                return;
            }

            if (Time.time >= resolveAt || (GuidanceTarget && !GuidanceTarget.gameObject.activeInHierarchy))
            {
                resolveAt = Time.time + 0.2f;
                Transform next = waypoints.Next(player.transform.position);
                if (next != GuidanceTarget)
                {
                    GuidanceTarget = next;
                    if (next != lastBarkedTarget) lastBarkedTarget = null;
                    ResetDestination();
                }
            }
            if (GuidanceTarget && !arrived)
            {
                Guide(GuidanceTarget.position, 1.85f);
                if (GuidanceTarget && FlatDistance(dogRoot.position, GuidanceTarget.position) <= 2.35f)
                {
                    if (lastBarkedTarget != GuidanceTarget)
                    {
                        TriggerInteractiveBark(GuidanceTarget);
                    }
                    if (FlatDistance(player.transform.position, GuidanceTarget.position) <= 3f)
                    {
                        arrived = true;
                    }
                }
            }
            else
            {
                if (GuidanceTarget && arrived && Time.time >= nextInteractiveBarkAt &&
                    FlatDistance(dogRoot.position, GuidanceTarget.position) <= 3.2f)
                {
                    float playerGap = FlatDistance(player.transform.position, GuidanceTarget.position);
                    if (playerGap >= 2.2f && playerGap <= 14f && !state.ChaseActive)
                    {
                        TriggerInteractiveBark(GuidanceTarget);
                    }
                }
                FollowOrRest();
            }
        }

        private void TriggerInteractiveBark(Transform target)
        {
            if (target == null || !dogRoot) return;
            lastBarkedTarget = target;
            nextInteractiveBarkAt = Time.time + InteractiveBarkCooldown;
            barkAnimUntil = Time.time + BarkAnimHoldSeconds;
            InteractiveBarkCount++;
            FacePoint(player ? player.transform.position : target.position, 360f);
            PlayAnim(DogAnimState.BarkAlert, restart: true);
            PlayDogBarkAudio(doubleBark: false, warning: false, volume: 0.78f, maxDistance: 28f, pitch: 1.06f);
        }

        private void ResetDestination()
        {
            arrived = false;
            repathAt = 0f;
            cornerCount = 0;
            stuckTimer = 0f;
        }

        private Vector3 ApplyChokepointRouting(Vector3 pos, Vector3 target)
        {
            // Route cleanly through the 1.18m center crouch tunnel of Pack 28 (44.8, 43.0)
            // whenever crossing between south of the blockade and the forestry/camp side north of it.
            if (pos.x >= 36f && pos.x <= 56f && target.x >= 36f && target.x <= 58f)
            {
                bool crossingNorth = pos.z < 42.4f && target.z > 43.8f;
                bool crossingSouth = pos.z > 43.8f && target.z < 42.4f;
                if ((crossingNorth || crossingSouth) && FlatDistance(pos, BlockadeTunnelCenter) > 1.2f)
                {
                    return BlockadeTunnelCenter;
                }
            }
            return target;
        }

        private void Guide(Vector3 target, float radius)
        {
            float gap = FlatDistance(dogRoot.position, player.transform.position);
            if (gap >= WaitDistance) heldBack = true;
            if (gap <= ResumeDistance) heldBack = false;
            if (heldBack && gap > WaitDistance + 6f) { FollowOrRest(); return; }
            if (heldBack || FlatDistance(dogRoot.position, target) <= radius)
            {
                stuckTimer = 0f;
                Stage = LabradorStage.Waiting;
                Rest(player.transform.position);
                return;
            }
            Stage = LabradorStage.Leading;
            Vector3 routedTarget = ApplyChokepointRouting(dogRoot.position, target);
            float moveRadius = routedTarget == target ? radius : 0.45f;
            bool moved = MoveToward(routedTarget, moveRadius);
            TrackStuckAndRecover(moved, target, radius);
        }

        private void TrackStuckAndRecover(bool moved, Vector3 finalTarget, float radius)
        {
            if (FlatDistance(progressPosition, dogRoot.position) > 0.35f)
            {
                progressPosition = dogRoot.position;
                lastProgressTime = Time.time;
                stuckTimer = 0f;
                return;
            }

            if (FlatDistance(dogRoot.position, finalTarget) <= radius + 0.5f)
            {
                stuckTimer = 0f;
                return;
            }

            stuckTimer += Time.deltaTime;
            if (!moved) repathAt = 0f;

            // If wedged against a pier, boulder, or barrier for > 2.6s, step cleanly past the obstruction
            // onto a clear grounded spot toward the target (or rejoin the player if far away).
            if (stuckTimer >= 2.6f)
            {
                stuckTimer = 0f;
                if (FlatDistance(dogRoot.position, player.transform.position) > 6.5f)
                {
                    RejoinPlayer();
                    return;
                }
                Vector3 toTarget = Vector3.ProjectOnPlane(finalTarget - dogRoot.position, Vector3.up);
                if (toTarget.sqrMagnitude > 0.25f)
                {
                    Vector3 nudge = dogRoot.position + toTarget.normalized * Mathf.Min(2.4f, toTarget.magnitude * 0.5f);
                    if (NavMesh.SamplePosition(nudge, out var navHit, 3.5f, NavMesh.AllAreas))
                    {
                        nudge = navHit.position;
                    }
                    nudge.y = SampleGroundY(nudge.x, nudge.z, dogRoot.position.y);
                    PlaceDogGrounded(nudge, Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg);
                    progressPosition = dogRoot.position;
                    lastProgressTime = Time.time;
                    repathAt = 0f;
                }
            }
        }

        private void FollowOrRest()
        {
            Stage = LabradorStage.Following;
            Vector3 target = player.transform.position;
            float distance = FlatDistance(dogRoot.position, target);
            if (distance <= 2f)
            {
                lastProgressTime = Time.time;
                Rest(target);
                return;
            }
            Vector3 routedTarget = ApplyChokepointRouting(dogRoot.position, target);
            bool moving = MoveToward(routedTarget, routedTarget == target ? 1.55f : 0.45f);
            if (FlatDistance(progressPosition, dogRoot.position) > 0.4f)
            {
                progressPosition = dogRoot.position;
                lastProgressTime = Time.time;
                stuckTimer = 0f;
            }
            if (!moving)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer >= 2.8f && distance > 3.2f)
                {
                    stuckTimer = 0f;
                    RejoinPlayer();
                    return;
                }
                Rest(target);
            }
            // A shut door can split the path after the player passes. Regroup out of view.
            if (distance > WaitDistance && Time.time - lastProgressTime > 3f && player.PlayerCamera)
            {
                Vector3 view = player.PlayerCamera.WorldToViewportPoint(dogRoot.position + Vector3.up * 0.4f);
                if (view.z <= 0f || view.x < -0.1f || view.x > 1.1f || view.y < 0 || view.y > 1 ||
                    Physics.Linecast(player.PlayerCamera.transform.position, dogRoot.position + Vector3.up * 0.4f, ~0, QueryTriggerInteraction.Ignore))
                    RejoinPlayer();
            }
        }

        private bool MoveToward(Vector3 target, float radius)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return true;
            Vector3 pos = dogRoot.position;
            if (Time.time >= repathAt || FlatDistance(target, pathTarget) > 0.9f)
            {
                repathAt = Time.time + 0.65f;
                pathTarget = target;
                cornerIndex = cornerCount = 0;
                if (NavMesh.SamplePosition(pos, out var start, 1.4f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(target, out var end, 2.4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                    cornerCount = path.GetCornersNonAlloc(corners);
            }
            while (cornerIndex < cornerCount && FlatDistance(pos, corners[cornerIndex]) < 0.55f) cornerIndex++;
            Vector3 aim = cornerIndex < cornerCount ? corners[cornerIndex] : target;
            Vector3 desired = Vector3.ProjectOnPlane(aim - pos, Vector3.up);
            if (desired.sqrMagnitude < 0.001f) return false;
            float remaining = FlatDistance(pos, target) - radius;
            float speed = remaining < 0.7f ? 0.46f : remaining < 1.5f ? 1.4f : 4.2f;
            float step = Mathf.Min(Mathf.Max(0f, remaining), desired.magnitude, speed * dt);
            if (!TryResolveCollisionFreeDirection(pos, desired.normalized, step, out var dir))
            {
                IsBlockedByObstacle = true;
                return false;
            }
            IsBlockedByObstacle = false;
            Vector3 next = pos + dir * step;
            next.y = SampleGroundY(next.x, next.z, pos.y);
            if (Mathf.Abs(next.y - pos.y) > 0.40f) return false;
            idleTime = 0f;
            if (!ReadyToMove() || TurnFeet(dir)) return true;
            dogRoot.rotation = Quaternion.RotateTowards(dogRoot.rotation, Quaternion.LookRotation(dir), TurnSpeedDeg * dt);
            dogRoot.position = next;
            var gait = speed < 0.7f ? DogAnimState.Walk : speed < 2f ? DogAnimState.Trot : DogAnimState.RunGallop;
            PlayAnim(gait);
            if (currentPlayable.IsValid())
            {
                // Authored stride distances: 0.21 / 0.64 m for walk and 0.244 / 0.48 m for trot.
                double cadence = gait == DogAnimState.Walk ? currentClip.length / 0.328f :
                    gait == DogAnimState.Trot ? currentClip.length / 0.508f : 1f / 3.9f;
                currentPlayable.SetSpeed(step / dt * cadence);
            }
            return true;
        }

        private bool ReadyToMove()
        {
            if (activeAnim == DogAnimState.SitDown && !FinishedClip()) return false;
            if (activeAnim == DogAnimState.SitDown || activeAnim == DogAnimState.Seated)
            {
                PlayAnim(DogAnimState.StandUp);
                return false;
            }
            return activeAnim != DogAnimState.StandUp || FinishedClip();
        }

        private bool FinishedClip() => !currentPlayable.IsValid() || currentPlayable.GetTime() >= currentClip.length;

        private bool TurnFeet(Vector3 direction)
        {
            if (activeAnim == DogAnimState.TurnLeft || activeAnim == DogAnimState.TurnRight)
            {
                float t = currentPlayable.IsValid() ? (float)currentPlayable.GetTime() / currentClip.length : 1f;
                dogRoot.rotation = Quaternion.Euler(0, turnStart + turnAngle * Mathf.SmoothStep(0, 1, t), 0);
                if (t < 1f) return true;
                PlayAnim(DogAnimState.IdleTailWag);
            }
            float angle = Vector3.SignedAngle(dogRoot.forward, direction, Vector3.up);
            if (Mathf.Abs(angle) < 68f) return false;
            turnStart = dogRoot.eulerAngles.y;
            turnAngle = Mathf.Sign(angle) * 90f;
            PlayAnim(angle < 0f ? DogAnimState.TurnLeft : DogAnimState.TurnRight);
            return true;
        }

        private void Rest(Vector3 lookAt)
        {
            if (Time.time < barkAnimUntil)
            {
                FacePoint(lookAt, 260f);
                return;
            }
            if (activeAnim == DogAnimState.SitDown)
            {
                if (FinishedClip()) PlayAnim(DogAnimState.Seated);
                return;
            }
            if (activeAnim == DogAnimState.Seated || (activeAnim == DogAnimState.StandUp && !FinishedClip())) return;
            Vector3 direction = Vector3.ProjectOnPlane(lookAt - dogRoot.position, Vector3.up);
            if (direction.sqrMagnitude > 0.04f && TurnFeet(direction)) return;
            idleTime += Time.deltaTime;
            PlayAnim(idleTime >= 1.3f ? DogAnimState.SitDown : DogAnimState.IdleTailWag);
        }

        private IEnumerator GreetingAndScareRoutine()
        {
            // Reaching the dog at the yellow barricade counts as discovering the washout roadblock,
            // guaranteeing that chasing the dog back to the wreck cleanly unlocks the forestry spur.
            if (roadReturnTrigger != null && state != null && !state.WashoutReached)
            {
                roadReturnTrigger.TriggerReturn(player);
            }

            // 1. Brief warm tail-wag greeting

            PlayAnim(DogAnimState.Greeting);
            PlayDogBarkAudio(doubleBark: false, warning: false, volume: 0.78f, maxDistance: 30f, pitch: 1.08f);

            for (float t = 0f; t < 1.05f;)
            {
                if (state.IsPaused) { yield return null; continue; }
                t += Time.deltaTime;
                FacePoint(player.transform.position, 280f);
                yield return null;
            }

            // 2. Bonus Idea #1: Freeze & lock gaze past the player's shoulder into the dark woods behind them
            Vector3 playerPos = player.transform.position;
            Vector3 fromDog = playerPos - dogRoot.position;
            fromDog.y = 0f;
            Vector3 behindDir = fromDog.sqrMagnitude > 0.01f ? fromDog.normalized : Vector3.right;
            Vector3 shoulderRight = Vector3.Cross(Vector3.up, behindDir).normalized;
            Vector3 darkWoodsPoint = playerPos + behindDir * 9.5f - shoulderRight * 1.4f;

            PlayAnim(DogAnimState.HeadTilt);
            SetAnimFrozen(true);

            for (float t = 0f; t < 0.42f;)
            {
                if (state.IsPaused) { yield return null; continue; }
                t += Time.deltaTime;
                FacePoint(darkWoodsPoint, 560f);
                yield return null;
            }

            // 3. Sharp jaw-opening warning bark + branch snap directly behind the player!
            SetAnimFrozen(false);
            PlayAnim(DogAnimState.BarkAlert);
            PlayDogBarkAudio(doubleBark: false, warning: true, volume: 0.96f, maxDistance: 42f, pitch: 0.96f);
            yield return WaitUnpaused(0.16f);

            var audio = RoadBackAudio.Instance;
            if (audio != null)
            {
                Vector3 behindSoundPos = player.transform.position + behindDir * 8.2f + Vector3.up * 0.6f;
                audio.PlayAtPoint(audio.BranchSnapClip, behindSoundPos, 0.88f, 26f, 0.92f);
                audio.PlayAtPoint(audio.FootstepSoftClip, behindSoundPos + behindDir * 1.5f, 0.52f, 24f, 0.82f);
            }
            state.AddCaption("[Something snaps in the dark woods behind you\u2014the dog barks sharply and bolts!]", 3.8f);

            yield return WaitUnpaused(0.55f);

            // 4. Player shouts as the dog gallops dynamically around them back toward the wreck!
            state.AddCaption("You \u00b7 \"Wait\u2014where are you going?!\"", 4.0f);
            RoadBackVoicePlayer.Instance?.TriggerLabradorFleeCall();
            if (!state.RoadReturned && !state.FuseCollected && !RoadBackState.IsLastSignalLoop)
            {
                state.SetObjective("Follow the dog back toward the wreck.");
            }

            Stage = LabradorStage.Following;
            activeSequence = null;
        }

        /// <summary>
        /// Zero-allocation physics sweep at dog torso height to prevent the Labrador from ever running
        /// through guardrails, barriers, walls, cars, or boulders.
        /// </summary>
        public bool HasObstacleAhead(Vector3 direction, float distance)
        {
            if (dogRoot == null) return false;
            Vector3 dir = new Vector3(direction.x, 0f, direction.z);
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir.Normalize();
            return CastBlocked(dogRoot.position, dir, Mathf.Max(0.15f, distance), out _);
        }

        private bool TryResolveCollisionFreeDirection(Vector3 pos, Vector3 desiredDir, float step, out Vector3 chosenDir)
        {
            float probeDist = step + 0.36f;
            if (!CastBlocked(pos, desiredDir, probeDist, out RaycastHit primaryHit))
            {
                chosenDir = desiredDir;
                return true;
            }

            // Try clean detour angles around the obstacle edge (e.g., guardrail post or Jersey barrier corner)
            for (int i = 0; i < SteerAngles.Length; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, SteerAngles[i], 0f) * desiredDir;
                if (!CastBlocked(pos, candidate, probeDist, out _))
                {
                    chosenDir = candidate.normalized;
                    return true;
                }
            }

            // Fall back to tangential slide along the collider surface only if unobstructed and making progress
            Vector3 flatNormal = new Vector3(primaryHit.normal.x, 0f, primaryHit.normal.z);
            if (flatNormal.sqrMagnitude > 0.01f)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(desiredDir, flatNormal.normalized);
                tangent.y = 0f;
                if (tangent.sqrMagnitude > 0.04f)
                {
                    tangent.Normalize();
                    if (!CastBlocked(pos, tangent, probeDist, out _))
                    {
                        chosenDir = tangent;
                        return true;
                    }
                }
            }

            chosenDir = Vector3.zero;
            return false;
        }

        private bool CastBlocked(Vector3 pos, Vector3 flatDir, float distance, out RaycastHit blockingHit)
        {
            blockingHit = default;
            Vector3 origin = pos + Vector3.up * DogCollisionHeight;
            int count = Physics.SphereCastNonAlloc(
                origin,
                DogCollisionRadius,
                flatDir,
                sweepBuffer,
                distance,
                ~0,
                QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            bool blocked = false;
            Transform playerRoot = player != null ? player.transform : null;

            for (int i = 0; i < count; i++)
            {
                var hit = sweepBuffer[i];
                var col = hit.collider;
                if (col == null || col is TerrainCollider) continue;
                Transform t = col.transform;
                if (dogRoot != null && (t == dogRoot || t.IsChildOf(dogRoot))) continue;
                if (playerRoot != null && (t == playerRoot || t.IsChildOf(playerRoot))) continue;
                // Ignore gentle walkable road/trail ground slabs underfoot
                if (hit.normal.y > 0.62f) continue;
                string colName = col.name;
                if (colName.StartsWith("HairpinRoad", StringComparison.Ordinal) ||
                    colName.StartsWith("ForestSpurTrail", StringComparison.Ordinal) ||
                    colName == "CampPad" || colName == "FallenTreePad")
                    continue;

                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    blockingHit = hit;
                    blocked = true;
                }
            }

            return blocked;
        }

        private void FacePoint(Vector3 worldPoint, float degPerSec)
        {
            if (dogRoot == null) return;
            Vector3 flat = worldPoint - dogRoot.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.002f) return;
            Quaternion targetRot = Quaternion.LookRotation(flat.normalized);
            dogRoot.rotation = Quaternion.RotateTowards(dogRoot.rotation, targetRot, degPerSec * Time.deltaTime);
        }

        private void PlaceDogGrounded(Vector3 pos, float yaw)
        {
            if (dogRoot == null) return;
            float y = SampleGroundY(pos.x, pos.z, pos.y);
            dogRoot.SetPositionAndRotation(new Vector3(pos.x, y, pos.z), Quaternion.Euler(0f, yaw, 0f));
        }

        private float SampleGroundY(float x, float z, float referenceY)
        {
            // Start only 1.15m above reference ground so ray passes cleanly UNDER the Fallen Tree trunk (bottom Y=3.85).
            Vector3 origin = new Vector3(x, referenceY + 1.15f, z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.55f)
                {
                    return hit.point.y;
                }
            }
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
            }
            return referenceY;
        }

        private void PlayDogBarkAudio(bool doubleBark, bool warning, float volume, float maxDistance, float pitch = 1f)
        {
            var audio = RoadBackAudio.Instance;
            if (audio == null || !IsDogVisible) return;
            AudioClip clip = warning
                ? audio.DogWarningBarkClip
                : (doubleBark ? audio.DogDoubleBarkClip : audio.DogBarkClip);
            if (clip == null) return;
            // Boost dog barks cleanly above storm/car radio ducking with generous near-field falloff
            float boostedVol = Mathf.Clamp01(volume * 1.22f);
            audio.PlayAtPoint(
                clip,
                dogRoot.position + Vector3.up * 0.55f,
                boostedVol,
                maxDistance,
                pitch,
                minDistance: 2f,
                bypassWreckDucking: true);
        }

        private void BuildDogRig()
        {
            if (dogRoot != null) return;

            var rootGo = new GameObject("LabradorDog");
            dogRoot = rootGo.transform;

            GameObject prefab = Resources.Load<GameObject>(ModelResourcePath);
            if (prefab != null)
            {
                var inst = Instantiate(prefab, dogRoot);
                inst.name = "LabradorVisual";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                ApplyUrpCoatMaterial(inst);
                AlignNoseForwardAndGround(inst.transform);
                CacheBlendShapes(inst);
                SetupPlayableGraph(inst);
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback.name = "LabradorFallback";
                fallback.transform.SetParent(dogRoot, false);
                fallback.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                fallback.transform.localScale = new Vector3(0.42f, 0.70f, 1.15f);
                Destroy(fallback.GetComponent<Collider>());
                furMaterial = CampCrateCoordinator.CreateUrpMaterial(new Color(0.68f, 0.53f, 0.34f), 0f, 0.22f);
                fallback.GetComponent<Renderer>().sharedMaterial = furMaterial;
            }
        }

        private void ApplyUrpCoatMaterial(GameObject inst)
        {
            Texture2D albedo = Resources.Load<Texture2D>(AlbedoResourcePath);
            Texture2D normal = Resources.Load<Texture2D>(NormalResourcePath);
            Texture2D metalSmooth = Resources.Load<Texture2D>(MetalSmoothResourcePath);

            furMaterial = CampCrateCoordinator.CreateUrpMaterial(
                albedo != null ? Color.white : new Color(0.74f, 0.58f, 0.38f),
                0f,
                metalSmooth != null ? 0.85f : 0.24f);

            if (albedo != null) furMaterial.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                furMaterial.SetTexture("_BumpMap", normal);
                furMaterial.SetFloat("_BumpScale", 0.9f);
                furMaterial.EnableKeyword("_NORMALMAP");
            }
            if (metalSmooth != null)
            {
                furMaterial.SetTexture("_MetallicGlossMap", metalSmooth);
                furMaterial.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = furMaterial;
                r.sharedMaterials = mats;
            }
        }

        private void AlignNoseForwardAndGround(Transform visual)
        {
            Transform head = null;
            Transform tail = null;
            foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head") head = t;
                else if (t.name == "Tail1") tail = t;
            }

            if (head != null && tail != null)
            {
                Vector3 noseDir = dogRoot.InverseTransformPoint(head.position) - dogRoot.InverseTransformPoint(tail.position);
                noseDir.y = 0f;
                if (noseDir.sqrMagnitude > 0.01f)
                {
                    float currentYaw = Mathf.Atan2(noseDir.x, noseDir.z) * Mathf.Rad2Deg;
                    visual.localRotation = Quaternion.Euler(0f, -currentYaw, 0f);
                }
            }

            var smr = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
            {
                float minY = smr.bounds.min.y - dogRoot.position.y;
                if (Mathf.Abs(minY) > 0.03f && Mathf.Abs(minY) < 0.8f)
                {
                    visual.localPosition = new Vector3(0f, -minY, 0f);
                }
            }
        }

        private void CacheBlendShapes(GameObject inst)
        {
            bodyRenderer = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (bodyRenderer == null || bodyRenderer.sharedMesh == null) return;
            var mesh = bodyRenderer.sharedMesh;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string n = mesh.GetBlendShapeName(i);
                if (n.IndexOf("blink", StringComparison.OrdinalIgnoreCase) >= 0) blinkBlendShape = i;
                else if (n.IndexOf("breath", StringComparison.OrdinalIgnoreCase) >= 0) breathBlendShape = i;
            }
        }

        private void SetupPlayableGraph(GameObject inst)
        {
            var animator = inst.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = inst.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var clips = Resources.LoadAll<AnimationClip>(ModelResourcePath);
            clipIdleTailWag = PickBestClip(clips, "Idle_TailWag") ?? PickBestClip(clips, "Idle_HappyWag");
            clipHeadTilt = PickBestClip(clips, "Idle_HeadTilt");
            const string prefix = "Labrador/CompanionAnimations/Labrador_";
            clipTrot = Resources.Load<AnimationClip>(prefix + "Trot");
            clipSit = Resources.Load<AnimationClip>(prefix + "Sit_Down");
            clipSeated = Resources.Load<AnimationClip>(prefix + "Idle_Seated");
            clipStand = Resources.Load<AnimationClip>(prefix + "Stand_Up");
            clipLeft = Resources.Load<AnimationClip>(prefix + "Turn_Left_90");
            clipRight = Resources.Load<AnimationClip>(prefix + "Turn_Right_90");
            clipWalkNatural = Resources.Load<AnimationClip>(prefix + "Walk") ?? PickBestClip(clips, "Walk_Natural") ?? PickBestClip(clips, "Walk_Gentle");
            clipRunGallop = PickBestClip(clips, "Run_Gallop") ?? clipWalkNatural;
            clipBarkAlert = PickBestClip(clips, "Bark_Alert") ?? clipHeadTilt;
            clipGreeting = PickBestClip(clips, "Greeting_TippyTap");

            if (clipIdleTailWag == null && clipWalkNatural == null && clipRunGallop == null) return;

            playableGraph = PlayableGraph.Create("LabradorAnimGraph");
            playableGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(playableGraph, "LabradorAnimOut", animator);
            mixer = AnimationMixerPlayable.Create(playableGraph, 2);
            output.SetSourcePlayable(mixer);
            playableGraph.Play();
        }

        private static AnimationClip PickBestClip(AnimationClip[] clips, string token)
        {
            if (clips == null || clips.Length == 0) return null;
            AnimationClip fallback = null;
            foreach (var c in clips)
            {
                if (c == null || c.length < 0.05f) continue;
                if (c.name.IndexOf("__preview__", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (c.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) < 0) continue;

                bool isRigClip = c.name.IndexOf("Labrador_Rig", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 !c.name.StartsWith("Key|", StringComparison.OrdinalIgnoreCase);
                if (isRigClip) return c;
                if (fallback == null) fallback = c;
            }
            return fallback;
        }

        private void PlayAnim(DogAnimState animState, bool immediate = false, bool restart = false)
        {
            activeAnim = animState;
            if (!playableGraph.IsValid()) return;

            AnimationClip clip = animState switch
            {
                DogAnimState.HeadTilt => clipHeadTilt ?? clipIdleTailWag,
                DogAnimState.Walk => clipWalkNatural ?? clipIdleTailWag,
                DogAnimState.RunGallop => clipRunGallop ?? clipWalkNatural ?? clipIdleTailWag,
                DogAnimState.BarkAlert => clipBarkAlert ?? clipIdleTailWag,
                DogAnimState.Greeting => clipGreeting ?? clipIdleTailWag,
                DogAnimState.Trot => clipTrot ?? clipWalkNatural,
                DogAnimState.SitDown => clipSit,
                DogAnimState.Seated => clipSeated,
                DogAnimState.StandUp => clipStand,
                DogAnimState.TurnLeft => clipLeft,
                DogAnimState.TurnRight => clipRight,
                _ => clipIdleTailWag ?? clipHeadTilt ?? clipWalkNatural
            };
            if (clip == null) return;

            float speed = animState switch
            {
                DogAnimState.RunGallop => clip == clipRunGallop ? 1.12f : 1.85f,
                DogAnimState.Walk => 1.05f,
                DogAnimState.BarkAlert => 1.15f,
                _ => 1.0f
            };
            if (animFrozen) speed = 0.22f;

            if (clip == currentClip && currentPlayable.IsValid())
            {
                currentPlayable.SetSpeed(speed);
                if (restart) currentPlayable.SetTime(0d);
                return;
            }

            if (previousPlayable.IsValid())
            {
                playableGraph.Disconnect(mixer, 1);
                previousPlayable.Destroy();
            }

            if (currentPlayable.IsValid())
            {
                playableGraph.Disconnect(mixer, 0);
                previousPlayable = currentPlayable;
                playableGraph.Connect(previousPlayable, 0, mixer, 1);
            }

            currentClip = clip;
            currentPlayable = AnimationClipPlayable.Create(playableGraph, clip);
            currentPlayable.SetSpeed(speed);
            currentPlayable.SetTime(0d);
            playableGraph.Connect(currentPlayable, 0, mixer, 0);

            if (immediate || !previousPlayable.IsValid())
            {
                blendTimer = blendDuration;
                mixer.SetInputWeight(0, 1f);
                mixer.SetInputWeight(1, 0f);
            }
            else
            {
                blendTimer = 0f;
                mixer.SetInputWeight(0, 0f);
                mixer.SetInputWeight(1, 1f);
            }
        }

        private void SetAnimFrozen(bool frozen)
        {
            animFrozen = frozen;
            if (currentPlayable.IsValid())
            {
                float normalSpeed = activeAnim == DogAnimState.RunGallop
                    ? (currentClip == clipRunGallop ? 1.12f : 1.85f)
                    : (activeAnim == DogAnimState.Walk ? 1.05f : 1f);
                currentPlayable.SetSpeed(frozen ? 0.22f : normalSpeed);
            }
        }

        private void UpdateAnimationBlend(float dt)
        {
            if (!playableGraph.IsValid()) return;

            if (blendTimer < blendDuration)
            {
                blendTimer = Mathf.Min(blendDuration, blendTimer + dt);
                float w = Mathf.SmoothStep(0f, 1f, blendTimer / blendDuration);
                mixer.SetInputWeight(0, w);
                mixer.SetInputWeight(1, 1f - w);
            }

            // The authored sit, stand and turn clips must hold their final frame until the next state.
        }

        private void UpdateBlendShapes(float dt)
        {
            if (bodyRenderer == null || !IsDogVisible) return;
            if (breathBlendShape >= 0)
            {
                float breath = (0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f)) * 42f;
                bodyRenderer.SetBlendShapeWeight(breathBlendShape, breath);
            }
            if (blinkBlendShape >= 0)
            {
                blinkTimer -= dt;
                if (blinkTimer <= 0f) blinkTimer = UnityEngine.Random.Range(3.2f, 5.4f);
                float blink = blinkTimer < 0.14f ? Mathf.Sin((blinkTimer / 0.14f) * Mathf.PI) * 100f : 0f;
                bodyRenderer.SetBlendShapeWeight(blinkBlendShape, blink);
            }
        }

        private void StopActiveSequence()
        {
            if (activeSequence != null)
            {
                StopCoroutine(activeSequence);
                activeSequence = null;
            }
        }

        private IEnumerator WaitUnpaused(float seconds)
        {
            for (float t = 0f; t < seconds;)
            {
                if (state != null && state.IsPaused) { yield return null; continue; }
                t += Time.deltaTime;
                yield return null;
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void OnDestroy()
        {
            if (player) player.Teleported -= OnPlayerMovedOrRestored;
            if (state) state.CheckpointRestored -= OnPlayerMovedOrRestored;
            StopActiveSequence();
            if (playableGraph.IsValid()) playableGraph.Destroy();
            if (furMaterial != null) Destroy(furMaterial);
            if (dogRoot != null) Destroy(dogRoot.gameObject);
        }
    }
}
