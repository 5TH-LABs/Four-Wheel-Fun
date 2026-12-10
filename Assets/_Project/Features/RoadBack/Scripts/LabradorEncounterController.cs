using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FWF.RoadBack
{
    public enum LabradorStage
    {
        Inactive,
        WaitingForGameplay,
        WaitingForPassCar,
        BarkingAtBarricade,
        RunningOutFromBarricade,
        WaitingAtBarricade,
        GreetingThenScare,
        RunningBackToWreck,
        WaitingOnReturnBend,
        RunningToWreckJunction,
        WaitingByWreckForSpur,
        RunningToFallenTree,
        WaitingBeforeFallenTree,
        RunningToBuildingApproach,
        WaitingOutsideBuilding,
        FleeingIntoBuildingFog,
        Loop2WaitingAtTarp,
        Loop2TrottingIntoMist,
        Completed
    }

    /// <summary>
    /// Drives the animated Labrador dog encounter across both loops (runtime-spawned on RoadBackState
    /// so RoadBack_Graybox.unity stays untouched).
    /// - Loop 1: Silent until passing the wrecked Jeep -> barking rings out from the yellow-and-black
    ///   hairpin dead-end barricade & yellow tripod worklight -> dog runs partway out from the barricade
    ///   toward the road/wreck -> approaching triggers a greeting & "something behind you" horror scare
    ///   -> dog gallops back toward the wreck and down the unlocked forestry trail to the Forestry Yard
    ///   building, where sudden thick mist rolls in and conceals its disappearance.
    /// - Loop 2 ("Last Signal"): Labrador sits beside the boat-ramp tarp (or beached boat fallback)
    ///   sniffing and barking gently to point out the spare battery before walking into coastal mist.
    /// </summary>
    public sealed class LabradorEncounterController : MonoBehaviour
    {
        private const string ModelResourcePath = "Labrador/LabradorDog";
        private const string AlbedoResourcePath = "Labrador/Textures/Labrador_Albedo";
        private const string NormalResourcePath = "Labrador/Textures/Labrador_Normal";
        private const string MetalSmoothResourcePath = "Labrador/Textures/Labrador_MetallicSmoothness";

        // Key grounded landmarks matching RoadBack_Graybox geometry
        private static readonly Vector3 WreckCarSpot = new Vector3(24.4f, 2.04f, 26.64f);
        // Yellow-and-black Jersey barriers (Washout_Jersey_42..44) + Washout_AFrame + Tripod_Washout yellow light
        private static readonly Vector3 YellowBarricadeSpot = new Vector3(19.6f, 2.0f, 45.8f);
        private static readonly Vector3 BarricadeForwardSpot = new Vector3(21.2f, 2.0f, 45.8f);
        private static readonly Vector3 WreckJunctionSpot = new Vector3(31.5f, 2.0f, 24.0f);
        private static readonly Vector3[] ReturnToWreckJunctionRoute =
        {
            new Vector3(34.8f, 2.0f, 29.8f),
            new Vector3(31.5f, 2.0f, 24.0f)
        };
        private static readonly Vector3[] SpurToFallenTreeRoute =
        {
            // Clear cleanly around the east end of GR_CrashS_32 (X_max=34.0, Z=20.6) without touching OldRoad_Jersey_42 (36.8, 23.0)
            new Vector3(34.6f, 2.00f, 22.3f),
            new Vector3(35.5f, 2.05f, 19.4f),
            new Vector3(41.8f, 2.30f, 21.6f),
            new Vector3(45.8f, 2.50f, 31.5f),
            new Vector3(45.3f, 2.60f, 37.8f)
        };
        private static readonly Vector3[] FallenTreeToBuildingRoute =
        {
            new Vector3(45.0f, 2.60f, 41.0f),
            new Vector3(45.0f, 2.60f, 43.0f),
            new Vector3(44.8f, 2.60f, 45.6f),
            new Vector3(43.2f, 2.85f, 50.0f)
        };
        private static readonly Vector3 BuildingFogSpot = new Vector3(46.8f, 3.0f, 53.2f);
        private static readonly Vector3 DefaultShoreFallbackSpot = new Vector3(-5.6f, 1.1f, 40.4f);

        private const float GallopSpeed = 6.2f;
        private const float WalkSpeed = 2.6f;
        private const float TurnSpeedDeg = 460f;
        private const float ApproachRadius = 5.6f;
        private const float ChaseNudgeRadius = 9.0f;
        private const float DogCollisionRadius = 0.24f;
        private const float DogCollisionHeight = 0.48f;
        private static readonly float[] SteerAngles = { 28f, -28f, 56f, -56f, 84f, -84f };

        private enum DogAnimState { IdleTailWag, HeadTilt, Walk, RunGallop, BarkAlert, Greeting, SniffLookUp }

        public LabradorStage Stage { get; private set; } = LabradorStage.Inactive;
        public Transform DogTransform => dogRoot;
        public bool IsDogVisible => dogRoot != null && dogRoot.gameObject.activeSelf;
        public bool IsBlockedByObstacle { get; private set; }

        private RoadBackState state;
        private RoadBackPlayerController player;
        private RoadReturnTrigger roadReturnTrigger;
        private Transform dogRoot;
        private readonly RaycastHit[] sweepBuffer = new RaycastHit[16];
        private Material furMaterial;
        private SkinnedMeshRenderer bodyRenderer;
        private int blinkBlendShape = -1;
        private int breathBlendShape = -1;

        // PlayableGraph animation mixer
        private PlayableGraph playableGraph;
        private AnimationMixerPlayable mixer;
        private AnimationClip clipIdleTailWag;
        private AnimationClip clipHeadTilt;
        private AnimationClip clipWalkNatural;
        private AnimationClip clipRunGallop;
        private AnimationClip clipBarkAlert;
        private AnimationClip clipGreeting;
        private AnimationClip clipSniffLookUp;
        private AnimationClipPlayable currentPlayable;
        private AnimationClipPlayable previousPlayable;
        private AnimationClip currentClip;
        private AnimationClip previousClip;
        private float blendTimer;
        private float blendDuration = 0.18f;
        private DogAnimState activeAnim = DogAnimState.IdleTailWag;
        private DogAnimState restingAnimAfterBark = DogAnimState.IdleTailWag;
        private float barkAnimEndTime;
        private bool animFrozen;

        // State timers & route tracking
        private float nextBarkTime;
        private float blinkTimer = 2.4f;
        private Vector3[] activeRoute;
        private int activeRouteIndex;
        private float activeMoveSpeed = GallopSpeed;
        private LabradorStage stageAfterRoute;
        private Coroutine activeSequence;
        private bool loop2CaptionShown;
        private bool loop2UsingTarp;
        private Vector3 loop2AnchorPos;

        private IEnumerator Start()
        {
            // Prewarm mist texture & URP particle material once on load to prevent first-frame shader hitch (M-8)
            LabradorFogVeil.Prewarm();

            // Wait one frame so RoadBackLastSignalLoop and scene references initialize cleanly.
            yield return null;
            state = RoadBackState.Instance;
            player = FindAnyObjectByType<RoadBackPlayerController>();
            if (state == null || player == null)
            {
                Stage = LabradorStage.Inactive;
                yield break;
            }

            if (RoadBackState.IsLastSignalLoop)
            {
                SetupLoop2();
            }
            else
            {
                // Run the Loop 1 encounter only in scenes containing the opening hairpin road route.
                roadReturnTrigger = FindAnyObjectByType<RoadReturnTrigger>();
                if (roadReturnTrigger == null)
                {
                    Stage = LabradorStage.Inactive;
                    yield break;
                }
                SetupLoop1();
            }
        }

        private void SetupLoop1()
        {
            if (state.FuseCollected || state.CableCollected || state.GeneratorRunning ||
                state.ActiveCheckpoint != RoadBackCheckpoint.Wreck)
            {
                Stage = LabradorStage.Completed;
                return;
            }

            BuildDogRig();
            PlaceDogGrounded(YellowBarricadeSpot, 90f);
            restingAnimAfterBark = DogAnimState.IdleTailWag;
            PlayAnim(DogAnimState.IdleTailWag, immediate: true);
            Stage = LabradorStage.WaitingForGameplay;
        }

        private void SetupLoop2()
        {
            if (state.JeepParts != JeepPartsStage.NoBattery)
            {
                Stage = LabradorStage.Completed;
                return;
            }

            BuildDogRig();
            ResolveLoop2Spot(out Vector3 dogPos, out Vector3 lookTarget);
            loop2AnchorPos = lookTarget;
            Vector3 toTarget = lookTarget - dogPos;
            toTarget.y = 0f;
            float yaw = toTarget.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(toTarget.normalized).eulerAngles.y
                : 210f;
            PlaceDogGrounded(dogPos, yaw);
            restingAnimAfterBark = DogAnimState.SniffLookUp;
            PlayAnim(DogAnimState.SniffLookUp, immediate: true);
            nextBarkTime = Time.time + 3.0f;
            Stage = LabradorStage.WaitingForGameplay;
        }

        private void ResolveLoop2Spot(out Vector3 dogPos, out Vector3 lookTarget)
        {
            loop2UsingTarp = false;

            // 1. Prefer the actual boat-ramp tarp / spare battery interactable if placed in this scene.
            GameObject tarpObj = GameObject.Find("Jeep Spare Battery") ?? GameObject.Find("Boat ramp rack");
            if (tarpObj == null)
            {
                foreach (var inter in FindObjectsByType<RoadBackInteractable>(FindObjectsInactive.Exclude))
                {
                    if (inter == null || string.IsNullOrEmpty(inter.Prompt)) continue;
                    if (inter.Prompt.IndexOf("spare battery", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        tarpObj = inter.gameObject;
                        break;
                    }
                }
            }

            if (tarpObj != null)
            {
                loop2UsingTarp = true;
                lookTarget = tarpObj.transform.position;
                // RB-21: Stage the Loop 2 Labrador visibly on the open road shoulder in front of the tarp (toward the Jeep headlamps),
                // never hidden behind the tarp/guardrail where the player hears ghost barking without seeing a dog.
                dogPos = new Vector3(lookTarget.x + 1.15f, lookTarget.y, lookTarget.z + 1.55f);
                return;
            }

            // 2. Graceful fallback in RoadBack_Graybox beside the beached boat on the starter cove shore.
            GameObject boat = GameObject.Find("Wrecked boat (beached)");
            if (boat != null)
            {
                lookTarget = boat.transform.position;
                dogPos = lookTarget + new Vector3(1.75f, 0f, 0.45f);
                return;
            }

            lookTarget = DefaultShoreFallbackSpot + new Vector3(-1.5f, 0f, -0.4f);
            dogPos = DefaultShoreFallbackSpot;
        }

        private void Update()
        {
            if (Stage == LabradorStage.Inactive || Stage == LabradorStage.Completed) return;
            if (state == null || player == null) return;
            if (state.IsPaused || state.EndingPlayed) return;

            UpdateAnimationBlend(Time.deltaTime);
            UpdateBarkAnimRecovery();
            UpdateBlendShapes(Time.deltaTime);

            if (Stage == LabradorStage.WaitingForGameplay)
            {
                if (state.IsInStartFlow || RoadBackWakeUp.IsWaking) return;

                if (RoadBackState.IsLastSignalLoop)
                {
                    nextBarkTime = Time.time + 2.2f;
                    Stage = LabradorStage.Loop2WaitingAtTarp;
                }
                else
                {
                    Stage = LabradorStage.WaitingForPassCar;
                }
                return;
            }

            if (RoadBackState.IsLastSignalLoop)
            {
                UpdateLoop2();
            }
            else
            {
                UpdateLoop1();
            }
        }

        private void UpdateLoop1()
        {
            // Hide cleanly once the player enters camp or collects the fuse.
            if (state.FuseCollected || state.ActiveCheckpoint >= RoadBackCheckpoint.Camp)
            {
                HideDogAndComplete();
                return;
            }

            Vector3 playerPos = player.transform.position;
            float distToDog = dogRoot != null ? FlatDistance(playerPos, dogRoot.position) : float.MaxValue;

            switch (Stage)
            {
                case LabradorStage.WaitingForPassCar:
                {
                    if (state.RoadReturned)
                    {
                        MoveToSpurReady();
                        return;
                    }
                    // Trigger strictly when passing the wrecked car on the coast road (NOT early on the beach).
                    bool passingCar = (playerPos.x >= 24.8f && playerPos.z <= 34.0f) ||
                                      (playerPos.x >= 22.0f && FlatDistance(playerPos, WreckCarSpot) <= 5.6f) ||
                                      distToDog <= 18.0f;
                    if (passingCar)
                    {
                        TriggerPassCarBark();
                    }
                    break;
                }

                case LabradorStage.BarkingAtBarricade:
                {
                    if (state.RoadReturned)
                    {
                        MoveToSpurReady();
                        return;
                    }
                    FacePoint(playerPos, 220f);
                    TickPeriodicBark(4.2f, 5.8f, 0.86f, 58f, useDouble: true);

                    // Once the player rounds the hairpin bend into sight of the yellow barricade,
                    // the dog runs partway out from the barricade toward the road/wreck!
                    bool inBarricadeSight = (playerPos.z >= 41.0f && playerPos.x <= 34.5f) || distToDog <= 16.5f;
                    if (inBarricadeSight)
                    {
                        PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.88f, maxDistance: 46f);
                        BeginRoute(
                            new[] { BarricadeForwardSpot },
                            GallopSpeed * 0.82f,
                            LabradorStage.RunningOutFromBarricade,
                            LabradorStage.WaitingAtBarricade);
                    }
                    break;
                }

                case LabradorStage.RunningOutFromBarricade:
                case LabradorStage.RunningBackToWreck:
                case LabradorStage.RunningToWreckJunction:
                {
                    if (state.RoadReturned && Stage != LabradorStage.RunningOutFromBarricade)
                    {
                        MoveToSpurReady();
                        return;
                    }
                    TickRouteMovement();
                    break;
                }

                case LabradorStage.WaitingAtBarricade:
                {
                    if (state.RoadReturned)
                    {
                        MoveToSpurReady();
                        return;
                    }
                    FacePoint(playerPos, 260f);
                    TickPeriodicBark(4.0f, 5.6f, 0.82f, 40f, useDouble: false);
                    if (distToDog <= ApproachRadius)
                    {
                        Stage = LabradorStage.GreetingThenScare;
                        StartSequence(GreetingAndScareRoutine());
                    }
                    break;
                }

                case LabradorStage.GreetingThenScare:
                    // Driven by GreetingAndScareRoutine.
                    break;

                case LabradorStage.WaitingOnReturnBend:
                {
                    if (state.RoadReturned)
                    {
                        MoveToSpurReady();
                        return;
                    }
                    FacePoint(playerPos, 260f);
                    TickPeriodicBark(4.0f, 5.6f, 0.82f, 40f, useDouble: false);
                    if (distToDog <= ChaseNudgeRadius)
                    {
                        PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.84f, maxDistance: 40f);
                        BeginRoute(ReturnToWreckJunctionRoute, GallopSpeed, LabradorStage.RunningToWreckJunction, LabradorStage.WaitingByWreckForSpur);
                    }
                    break;
                }

                case LabradorStage.WaitingByWreckForSpur:
                {
                    FacePoint(playerPos, 260f);
                    TickPeriodicBark(4.2f, 5.8f, 0.84f, 42f, useDouble: true);
                    // Wait until RoadReturned removes SpurInitialBlocker so the player can chase smoothly into the trail
                    if (state.RoadReturned && distToDog <= 11.5f)
                    {
                        PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.86f, maxDistance: 42f);
                        BeginRoute(SpurToFallenTreeRoute, GallopSpeed, LabradorStage.RunningToFallenTree, LabradorStage.WaitingBeforeFallenTree);
                    }
                    break;
                }

                case LabradorStage.RunningToFallenTree:
                case LabradorStage.RunningToBuildingApproach:
                    TickRouteMovement();
                    break;

                case LabradorStage.WaitingBeforeFallenTree:
                {
                    FacePoint(playerPos, 260f);
                    TickPeriodicBark(4.2f, 5.8f, 0.80f, 38f, useDouble: false);
                    if (distToDog <= ChaseNudgeRadius)
                    {
                        PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.84f, maxDistance: 38f);
                        BeginRoute(FallenTreeToBuildingRoute, GallopSpeed, LabradorStage.RunningToBuildingApproach, LabradorStage.WaitingOutsideBuilding);
                    }
                    break;
                }

                case LabradorStage.WaitingOutsideBuilding:
                {
                    FacePoint(playerPos, 260f);
                    TickPeriodicBark(4.0f, 5.5f, 0.80f, 36f, useDouble: false);
                    if (distToDog <= 10.8f)
                    {
                        Stage = LabradorStage.FleeingIntoBuildingFog;
                        StartSequence(FleeIntoBuildingFogRoutine());
                    }
                    break;
                }

                case LabradorStage.FleeingIntoBuildingFog:
                    // Driven by FleeIntoBuildingFogRoutine.
                    break;
            }
        }

        private void UpdateLoop2()
        {
            if (dogRoot == null) return;
            Vector3 playerPos = player.transform.position;
            float dist = FlatDistance(playerPos, dogRoot.position);

            if (Stage == LabradorStage.Loop2WaitingAtTarp)
            {
                // RB-21: Only bark when the player has climbed up near the road/wreck AND the battery hasn't been picked up yet,
                // so barking always guides straight to the visibly waiting dog beside the tarp.
                Vector3 lookTarget = dist < 12f ? playerPos : loop2AnchorPos;
                FacePoint(lookTarget, 160f);
                if (state.JeepParts == JeepPartsStage.NoBattery && dist <= 16f && playerPos.x >= 13f)
                    TickPeriodicBark(5.5f, 8.0f, 0.62f, 24f, useDouble: false, pitch: 1.04f);

                if (!loop2CaptionShown && dist <= 9.5f)
                {
                    loop2CaptionShown = true;
                    state.AddCaption(loop2UsingTarp
                        ? "[The Labrador sits beside the tarp by the wreck, looking at you.]"
                        : "[The Labrador sits by the shoreline, looking back at you.]",
                        4.0f);
                }

                if (dist <= 3.6f || state.JeepParts != JeepPartsStage.NoBattery)
                {
                    Stage = LabradorStage.Loop2TrottingIntoMist;
                    StartSequence(Loop2DepartIntoCoastalMistRoutine());
                }
            }
        }

        private void TriggerPassCarBark()
        {
            Stage = LabradorStage.BarkingAtBarricade;
            nextBarkTime = Time.time + 4.8f;
            StartSequence(PassCarBarkCueRoutine());
        }

        private IEnumerator PassCarBarkCueRoutine()
        {
            PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.92f, maxDistance: 62f);
            yield return WaitUnpaused(0.60f);

            if (state != null && !state.EndingPlayed)
            {
                if (RoadBackVoicePlayer.Instance != null)
                    RoadBackVoicePlayer.Instance.TriggerLabradorBarkHeard();
                else
                    state.AddCaption("You \u00b7 \"What is that barking sound? Maybe I should go and check.\"", 4.8f);
                if (!state.WashoutReached && !state.RoadReturned && !state.FuseCollected && !RoadBackState.IsLastSignalLoop)
                {
                    state.SetObjective("Follow the barking toward the yellow barricade.");
                }
            }

            yield return WaitUnpaused(2.4f);
            if (Stage == LabradorStage.BarkingAtBarricade)
            {
                PlayBarkWithAnim(doubleBark: false, warning: false, volume: 0.84f, maxDistance: 58f, pitch: 1.03f);
            }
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
            restingAnimAfterBark = DogAnimState.IdleTailWag;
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
            PlayBarkWithAnim(doubleBark: false, warning: true, volume: 0.96f, maxDistance: 42f, pitch: 0.96f);
            yield return WaitUnpaused(0.16f);

            var audio = RoadBackAudio.Instance;
            if (audio != null)
            {
                Vector3 behindSoundPos = player.transform.position + behindDir * 8.2f + Vector3.up * 0.6f;
                audio.PlayAtPoint(audio.BranchSnapClip, behindSoundPos, 0.88f, 26f, 0.92f);
                audio.PlayAtPoint(audio.FootstepSoftClip, behindSoundPos + behindDir * 1.5f, 0.52f, 24f, 0.82f);
            }
            state.AddCaption("[Something snaps in the dark woods behind you. The dog barks sharply and bolts!]", 3.8f);

            yield return WaitUnpaused(0.55f);

            // 4. Player shouts as the dog gallops dynamically around them back toward the wreck!
            if (RoadBackVoicePlayer.Instance != null)
                RoadBackVoicePlayer.Instance.TriggerLabradorFleeCall();
            else
                state.AddCaption("You \u00b7 \"Wait, where are you going?!\"", 4.0f);
            if (!state.RoadReturned && !state.FuseCollected && !RoadBackState.IsLastSignalLoop)
            {
                state.SetObjective("Follow the dog back toward the wreck.");
            }

            // Swerve cleanly along the opposite road shoulder so the dog never clips through the player
            float passZ = player.transform.position.z <= 45.9f ? 47.4f : 44.3f;
            Vector3[] returnBendRoute =
            {
                new Vector3(26.2f, 2.0f, passZ),
                new Vector3(32.8f, 2.0f, 45.6f),
                new Vector3(36.6f, 2.0f, 38.2f)
            };
            BeginRoute(returnBendRoute, GallopSpeed, LabradorStage.RunningBackToWreck, LabradorStage.WaitingOnReturnBend);
        }

        private void MoveToSpurReady()
        {
            if (Stage == LabradorStage.Completed ||
                Stage == LabradorStage.WaitingByWreckForSpur ||
                Stage == LabradorStage.RunningToFallenTree ||
                Stage == LabradorStage.WaitingBeforeFallenTree ||
                Stage == LabradorStage.RunningToBuildingApproach ||
                Stage == LabradorStage.WaitingOutsideBuilding ||
                Stage == LabradorStage.FleeingIntoBuildingFog)
            {
                return;
            }

            StopActiveSequence();
            activeRoute = null;
            SetAnimFrozen(false);
            SetDogVisible(true);
            PlaceDogGrounded(WreckJunctionSpot, 295f);
            restingAnimAfterBark = DogAnimState.IdleTailWag;
            PlayAnim(DogAnimState.IdleTailWag, immediate: true);
            nextBarkTime = Time.time + 3.5f;
            Stage = LabradorStage.WaitingByWreckForSpur;

            PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.88f, maxDistance: 46f);
        }

        private IEnumerator FleeIntoBuildingFogRoutine()
        {
            // Sudden dense mist erupts over the Forestry Yard building front entrance
            bool concealed = false;
            LabradorFogVeil.Spawn(BuildingFogSpot, player.transform.position, 4.4f, () =>
            {
                concealed = true;
            });

            PlayBarkWithAnim(doubleBark: true, warning: false, volume: 0.86f, maxDistance: 38f);
            yield return WaitUnpaused(0.24f);

            // Full athletic gallop straight toward the building entrance into the heart of the mist
            barkAnimEndTime = 0f;
            PlayAnim(DogAnimState.RunGallop);

            float safety = 0f;
            while (safety < 4.0f)
            {
                if (state.IsPaused) { yield return null; continue; }
                safety += Time.deltaTime;
                if (StepToward(BuildingFogSpot, GallopSpeed, Time.deltaTime))
                {
                    break;
                }
                yield return null;
            }

            PlayAnim(DogAnimState.IdleTailWag);

            // Wait until the sudden mist reaches full peak opacity so the dog NEVER pops out in sight
            float waitHide = 0f;
            while (!concealed && waitHide < 2.2f)
            {
                if (!state.IsPaused) waitHide += Time.deltaTime;
                yield return null;
            }

            // Final muffled bark from deep inside the mist, then vanish completely out of sight
            PlayDogBarkAudio(doubleBark: false, warning: false, volume: 0.36f, maxDistance: 34f, pitch: 0.88f);
            SetDogVisible(false);

            state.AddCaption("[A sudden mist rolls over the forestry building. The dog vanishes inside it.]", 4.4f);
            Stage = LabradorStage.Completed;
        }

        private IEnumerator Loop2DepartIntoCoastalMistRoutine()
        {
            // Brief happy tail-wag acknowledgment once the player notices the tarp / battery
            restingAnimAfterBark = DogAnimState.IdleTailWag;
            PlayBarkWithAnim(doubleBark: false, warning: false, volume: 0.64f, maxDistance: 24f, pitch: 1.06f);
            yield return WaitUnpaused(0.90f);

            Vector3 departDir = dogRoot.position - player.transform.position;
            departDir.y = 0f;
            if (departDir.sqrMagnitude < 0.05f) departDir = new Vector3(-0.4f, 0f, 0.9f);
            departDir.Normalize();
            Vector3 mistTarget = dogRoot.position + departDir * 7.5f;

            bool concealed = false;
            LabradorFogVeil.Spawn(mistTarget, player.transform.position, 3.8f, () =>
            {
                concealed = true;
            });

            barkAnimEndTime = 0f;
            PlayAnim(DogAnimState.Walk);
            float safety = 0f;
            while (safety < 4.8f)
            {
                if (state.IsPaused) { yield return null; continue; }
                safety += Time.deltaTime;
                if (StepToward(mistTarget, WalkSpeed, Time.deltaTime))
                {
                    break;
                }
                yield return null;
            }

            float waitHide = 0f;
            while (!concealed && waitHide < 2.2f)
            {
                if (!state.IsPaused) waitHide += Time.deltaTime;
                yield return null;
            }

            // RB-21: Do NOT play another unseen bark after disappearing into the mist.
            SetDogVisible(false);
            Stage = LabradorStage.Completed;
        }

        private bool pausedForPlayerCatchup;
        private float catchupPauseUntil;
        private bool usedCatchupLookbackThisLeg;

        private void BeginRoute(Vector3[] route, float speed, LabradorStage runningStage, LabradorStage arrivalStage)
        {
            activeRoute = route;
            activeRouteIndex = 0;
            activeMoveSpeed = speed;
            Stage = runningStage;
            stageAfterRoute = arrivalStage;
            barkAnimEndTime = 0f;
            pausedForPlayerCatchup = false;
            usedCatchupLookbackThisLeg = false;
            PlayAnim(speed > 3.6f ? DogAnimState.RunGallop : DogAnimState.Walk);
        }

        private void TickRouteMovement()
        {
            if (activeRoute == null || activeRouteIndex >= activeRoute.Length)
            {
                activeRoute = null;
                pausedForPlayerCatchup = false;
                if (Stage != stageAfterRoute)
                {
                    Stage = stageAfterRoute;
                    restingAnimAfterBark = DogAnimState.IdleTailWag;
                    PlayAnim(DogAnimState.IdleTailWag);
                    nextBarkTime = Time.time + 0.9f;
                }
                return;
            }

            // RB-01: Never bolt completely out of sight at a bend — if the player falls >12.5m behind during Loop 1
            // guidance, pause for a brief 1.8s look-back bark to show the turn, then finish trotting to the waiting spot.
            if (!RoadBackState.IsLastSignalLoop && player != null && dogRoot != null &&
                (Stage == LabradorStage.RunningBackToWreck ||
                 Stage == LabradorStage.RunningToFallenTree ||
                 Stage == LabradorStage.RunningToBuildingApproach))
            {
                float distToPlayer = FlatDistance(player.transform.position, dogRoot.position);
                if (!pausedForPlayerCatchup && !usedCatchupLookbackThisLeg && distToPlayer > 12.5f)
                {
                    pausedForPlayerCatchup = true;
                    usedCatchupLookbackThisLeg = true;
                    catchupPauseUntil = Time.time + 1.8f;
                    restingAnimAfterBark = DogAnimState.IdleTailWag;
                    PlayAnim(DogAnimState.IdleTailWag);
                    PlayBarkWithAnim(doubleBark: false, warning: false, volume: 0.86f, maxDistance: 44f, pitch: 1.05f);
                }
                else if (pausedForPlayerCatchup && (distToPlayer <= 9.5f || Time.time >= catchupPauseUntil))
                {
                    pausedForPlayerCatchup = false;
                    barkAnimEndTime = 0f;
                    PlayAnim(activeMoveSpeed > 3.6f ? DogAnimState.RunGallop : DogAnimState.Walk);
                }

                if (pausedForPlayerCatchup)
                {
                    FacePoint(player.transform.position, 320f);
                    return;
                }
            }

            if (StepToward(activeRoute[activeRouteIndex], activeMoveSpeed, Time.deltaTime))
            {
                activeRouteIndex++;
                if (activeRouteIndex >= activeRoute.Length)
                {
                    activeRoute = null;
                    pausedForPlayerCatchup = false;
                    if (Stage != stageAfterRoute)
                    {
                        Stage = stageAfterRoute;
                        restingAnimAfterBark = DogAnimState.IdleTailWag;
                        PlayAnim(DogAnimState.IdleTailWag);
                        nextBarkTime = Time.time + 0.8f;
                    }
                }
            }
        }

        private bool StepToward(Vector3 target, float speed, float dt)
        {
            if (dogRoot == null) return true;
            Vector3 pos = dogRoot.position;
            Vector3 flat = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
            float dist = flat.magnitude;
            if (dist <= 0.42f)
            {
                IsBlockedByObstacle = false;
                return true;
            }

            Vector3 desiredDir = flat / dist;
            float step = Mathf.Min(dist, speed * dt);

            if (!TryResolveCollisionFreeDirection(pos, desiredDir, step, out Vector3 moveDir))
            {
                // Physically collided with a solid obstacle (guardrail, barrier, wall) — stop rather than phasing through!
                IsBlockedByObstacle = true;
                Quaternion lookGoal = Quaternion.LookRotation(desiredDir);
                dogRoot.rotation = Quaternion.RotateTowards(dogRoot.rotation, lookGoal, TurnSpeedDeg * dt);
                return false;
            }

            IsBlockedByObstacle = false;
            Quaternion goalRot = Quaternion.LookRotation(moveDir);
            dogRoot.rotation = Quaternion.RotateTowards(dogRoot.rotation, goalRot, TurnSpeedDeg * dt);

            Vector3 next = pos + moveDir * step;
            float groundY = SampleGroundY(next.x, next.z, Mathf.Min(pos.y, target.y));
            next.y = Mathf.Lerp(pos.y, groundY, Mathf.Clamp01(dt * 12f));
            dogRoot.position = next;
            return FlatDistance(next, target) <= 0.45f;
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

        private void TickPeriodicBark(float minInterval, float maxInterval, float volume, float maxDistance, bool useDouble, float pitch = 1f)
        {
            if (Time.time < nextBarkTime) return;
            nextBarkTime = Time.time + UnityEngine.Random.Range(minInterval, maxInterval);
            PlayBarkWithAnim(useDouble, false, volume, maxDistance, pitch + UnityEngine.Random.Range(-0.04f, 0.04f));
        }

        private void PlayBarkWithAnim(bool doubleBark, bool warning, float volume, float maxDistance, float pitch = 1f)
        {
            PlayDogBarkAudio(doubleBark, warning, volume, maxDistance, pitch);
            if (activeRoute == null)
            {
                PlayAnim(DogAnimState.BarkAlert, restart: true);
                barkAnimEndTime = Time.time + (doubleBark || warning ? 1.08f : 0.56f);
            }
        }

        private void UpdateBarkAnimRecovery()
        {
            if (barkAnimEndTime <= 0f) return;
            if (Time.time < barkAnimEndTime) return;
            barkAnimEndTime = 0f;
            if (activeRoute == null && activeAnim == DogAnimState.BarkAlert)
            {
                PlayAnim(restingAnimAfterBark);
            }
        }

        private void PlayDogBarkAudio(bool doubleBark, bool warning, float volume, float maxDistance, float pitch = 1f)
        {
            var audio = RoadBackAudio.Instance;
            if (audio == null || dogRoot == null) return;
            AudioClip clip = warning
                ? audio.DogWarningBarkClip
                : (doubleBark ? audio.DogDoubleBarkClip : audio.DogBarkClip);
            if (clip == null) return;
            // Boost dog barks cleanly above storm/car radio ducking with generous near-field falloff
            float boostedVol = Mathf.Clamp01(volume * 1.22f);
            float boostedRange = Mathf.Max(maxDistance, 48f);
            audio.PlayAtPoint(
                clip,
                dogRoot.position + Vector3.up * 0.55f,
                boostedVol,
                boostedRange,
                pitch,
                minDistance: 6.5f,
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
            clipWalkNatural = PickBestClip(clips, "Walk_Natural") ?? PickBestClip(clips, "Walk_Gentle");
            clipRunGallop = PickBestClip(clips, "Run_Gallop") ?? clipWalkNatural;
            clipBarkAlert = PickBestClip(clips, "Bark_Alert") ?? clipHeadTilt;
            clipGreeting = PickBestClip(clips, "Greeting_TippyTap");
            clipSniffLookUp = PickBestClip(clips, "Cute_SniffLookUp");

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
                DogAnimState.SniffLookUp => clipSniffLookUp ?? clipIdleTailWag,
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
                previousClip = currentClip;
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

            WrapIfNeeded(currentPlayable, currentClip);
            WrapIfNeeded(previousPlayable, previousClip);
        }

        private static void WrapIfNeeded(AnimationClipPlayable playable, AnimationClip clip)
        {
            if (!playable.IsValid() || clip == null || clip.isLooping || clip.length <= 0.05f) return;
            double t = playable.GetTime();
            if (t >= clip.length) playable.SetTime(t % clip.length);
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

        private void SetDogVisible(bool visible)
        {
            if (dogRoot != null) dogRoot.gameObject.SetActive(visible);
        }

        private void HideDogAndComplete()
        {
            StopActiveSequence();
            activeRoute = null;
            SetDogVisible(false);
            Stage = LabradorStage.Completed;
        }

        private void StartSequence(IEnumerator routine)
        {
            StopActiveSequence();
            activeSequence = StartCoroutine(routine);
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
            StopActiveSequence();
            if (playableGraph.IsValid()) playableGraph.Destroy();
            if (furMaterial != null) Destroy(furMaterial);
            if (dogRoot != null) Destroy(dogRoot.gameObject);
        }
    }
}
