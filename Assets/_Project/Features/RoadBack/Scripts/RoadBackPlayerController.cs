using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>
    /// First-person CharacterController built directly to the Road Back graybox metrics:
    /// 1.8m standing height, 1.05m crouched height, 0.35m radius,
    /// 4 m/s walk, 6.5 m/s sprint (5s stamina, 1s delay, 8s refill),
    /// 2 m/s crouch, 1.2 m/s drainage tube crawl, Space hop for the 0.45m low trunk,
    /// E interact within 2.4m, and Esc pause/close.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(CharacterController))]
    public class RoadBackPlayerController : MonoBehaviour
    {
        [Header("Dimensions")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchedHeight = 1.05f;
        [SerializeField] private float capsuleRadius = 0.35f;
        [SerializeField] private float standingEyeHeight = 1.62f;
        [SerializeField] private float crouchedEyeHeight = 0.90f;
        [SerializeField] private float tubeEyeHeight = 0.78f;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.0f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float crouchSpeed = 2.0f;
        [SerializeField] private float crawlSpeed = 1.2f;
        [SerializeField] private float hopJumpVelocity = 4.35f;
        [SerializeField] private float gravity = -18.5f;

        [Header("Stamina")]
        [SerializeField] private float maxStaminaSeconds = 5.0f;
        [SerializeField] private float staminaRecoveryDelay = 1.0f;
        [SerializeField] private float staminaFullRecoverySeconds = 8.0f;

        [Header("Noise Radii (metres)")]
        [SerializeField] private float crouchNoiseRadius = 2.0f;
        [SerializeField] private float walkNoiseRadius = 6.0f;
        [SerializeField] private float sprintNoiseRadius = 12.0f;
        [SerializeField] private float hopLandNoiseRadius = 5.0f;
        [SerializeField] private float creakyPlankBonus = 4.0f;

        [Header("Interaction & Look")]
        [SerializeField] private Transform cameraRoot;
        [SerializeField] private float maxPitch = 82f;
        [SerializeField] private float interactRange = 2.4f;
        [SerializeField] private LayerMask interactMask = ~0;
        [SerializeField] private LayerMask clearanceMask = ~0;

        private CharacterController controller;
        private Camera playerCamera;
        private float yaw;
        private float pitch;
        private float verticalVelocity;
        private float stamina;
        private float timeSinceSprint;
        private float stepDistanceAccum;
        private float bobTimer;
        private float lowClearanceBannerTimer;
        private float shakeTimer;
        private float shakeMagnitude;
        private bool wasGrounded = true;
        private bool isCrouched;
        private bool inLowClearanceZone;
        private bool inTubeZone;
        private bool onCreakyBridge;
        private bool isSprinting;
        private float creakCaptionCooldown;
        private float currentEyeY;

        readonly RaycastHit[] interactionHits = new RaycastHit[24];
        readonly Collider[] clearanceHits = new Collider[16];
        private RoadBackInteractable currentTarget;
        private DelayedShedBell activeWindingBell;
        private HangingTinTag activeTyingTag;
        private RoadBackHUD hud;
        private bool hudSearched;
        private RoadBackFieldKit fieldKit;
        private WreckInteraction wreckSeat;
        private Vector3 seatEntryEye;
        private float seatBlend;
        private float seatFacingYaw;
        private float standingYaw;
        private float standingPitch;

        private const float BonnetYawLimit = 100f;   // left/right from the seat facing; never behind the player
        private const float BonnetPitchUpLimit = 65f;    // look up at the sky
        private const float BonnetPitchDownLimit = 25f;
        private const float BonnetKeyLookSpeed = 90f;

        public bool IsCrouched => isCrouched;
        public bool IsInTube => inTubeZone;
        public bool IsSprinting => isSprinting;
        public bool OnCreakyBridge => onCreakyBridge;
        public float StaminaNormalized => Mathf.Clamp01(stamina / Mathf.Max(0.01f, maxStaminaSeconds));
        public bool ShowStaminaBar => isSprinting || stamina < maxStaminaSeconds - 0.02f;
        public bool ShowLowClearanceHint => lowClearanceBannerTimer > 0f;
        /// <summary>Facing in degrees (0 = north, clockwise). Read-only: the HUD compass uses it.</summary>
        public float Yaw => yaw;
        public RoadBackInteractable CurrentInteractTarget => currentTarget;
        public bool IsOnWreckBonnet => wreckSeat != null;
        public Camera PlayerCamera => playerCamera;
        internal Transform CameraRoot => cameraRoot;
        internal float StandingEyeHeight => standingEyeHeight;
        internal float CameraPitch => pitch;
        private RoadBackWakeUp wakeUp;
        public Vector3 UpperBodyPosition => transform.position + Vector3.up * (isCrouched ? 0.72f : 1.32f);

        public void Configure(Transform camRoot)
        {
            cameraRoot = camRoot;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            controller.height = standingHeight;
            controller.radius = capsuleRadius;
            controller.center = new Vector3(0f, standingHeight * 0.5f, 0f);
            controller.stepOffset = 0.25f;
            controller.slopeLimit = 48f;
            controller.skinWidth = 0.04f;
            controller.minMoveDistance = 0f;

            if (cameraRoot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraRoot = cam.transform;
            }
            if (cameraRoot != null)
            {
                playerCamera = cameraRoot.GetComponent<Camera>();
            }

            yaw = transform.eulerAngles.y;
            currentEyeY = standingEyeHeight;
            stamina = maxStaminaSeconds;
            hud = FindAnyObjectByType<RoadBackHUD>();
            hudSearched = hud != null;
            wakeUp = GetComponent<RoadBackWakeUp>();
            if (wakeUp == null) wakeUp = gameObject.AddComponent<RoadBackWakeUp>();
        }

        private void Start()
        {
            if (hud == null)
            {
                hud = FindAnyObjectByType<RoadBackHUD>();
                hudSearched = true;
            }
            fieldKit = GetComponent<RoadBackFieldKit>();
            if (RoadBackState.Instance != null)
            {
                if (playerCamera != null)
                {
                    playerCamera.fieldOfView = RoadBackState.Instance.FieldOfView;
                }
                RoadBackState.Instance.UpdateCursorState();
            }
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (hud == null && !hudSearched)
            {
                hud = FindAnyObjectByType<RoadBackHUD>();
                hudSearched = true;
            }

            if (state != null && playerCamera != null && !Mathf.Approximately(playerCamera.fieldOfView, state.FieldOfView))
            {
                playerCamera.fieldOfView = state.FieldOfView;
            }

            if (IsOnWreckBonnet)
            {
                if (state == null || state.IsInStartFlow || state.IsTransitioning || state.EndingPlayed)
                    LeaveWreckBonnet();
                else if (!state.IsPaused)
                    UpdateWreckBonnet(state);
                return;
            }

            if (state != null && state.IsInStartFlow)
            {
                return;
            }

            if (fieldKit && fieldKit.ProcessInput()) return;
            HandleGlobalHotkeys(state);

            if (lowClearanceBannerTimer > 0f)
            {
                lowClearanceBannerTimer -= Time.unscaledDeltaTime;
            }

            if (state != null && (state.IsPaused || state.IsInModalPanel || state.IsTransitioning || state.EndingPlayed))
            {
                return;
            }

            // Waking up on the shore: the blink and stand own the camera until you're on your feet.
            if (wakeUp != null && wakeUp.IsPlaying) return;

            HandleLook(state);
            HandleCrouchAndClearance();
            HandleMovementAndAudio(state);
            HandleInteraction();
            if (IsOnWreckBonnet) return;
            UpdateCameraHeightAndShake(state);
        }

        private void HandleGlobalHotkeys(RoadBackState state)
        {
            var kb = Keyboard.current;
            if (kb == null || state == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (hud != null && hud.TryCloseOpenPanel())
                {
                    return;
                }
                state.SetPaused(!state.IsPaused);
            }

            if (kb.f3Key.wasPressedThisFrame)
            {
                state.ShowStalkerDebug = !state.ShowStalkerDebug;
            }
        }

        private void HandleLook(RoadBackState state)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            // Clicking inside game view locks cursor cleanly (especially important for WebGL)
            if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            float sens = state != null ? state.MouseSensitivity : 0.16f;
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * sens;
            pitch = Mathf.Clamp(pitch - delta.y * sens, -maxPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraRoot != null)
            {
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void HandleCrouchAndClearance()
        {
            var kb = Keyboard.current;
#if UNITY_WEBGL
            bool crouchTogglePressed = kb != null && kb.cKey.wasPressedThisFrame;
#else
            bool crouchTogglePressed = kb != null && (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame);
#endif

            if (inTubeZone && !isCrouched)
            {
                ApplyCrouchState(true);
            }
            else if (crouchTogglePressed)
            {
                if (!isCrouched)
                {
                    ApplyCrouchState(true);
                }
                else
                {
                    TryStandUp();
                }
            }
        }

        public bool TryStandUp()
        {
            if (inTubeZone || inLowClearanceZone || !HasOverheadClearance())
            {
                lowClearanceBannerTimer = 1.6f;
                return false;
            }

            ApplyCrouchState(false);
            return true;
        }

        public void ApplyCrouchState(bool crouch)
        {
            isCrouched = crouch;
            float targetH = crouch ? crouchedHeight : standingHeight;
            controller.height = targetH;
            controller.center = new Vector3(0f, targetH * 0.5f, 0f);
        }

        private bool HasOverheadClearance()
        {
            Vector3 p0 = transform.position + Vector3.up * (capsuleRadius + 0.05f);
            Vector3 p1 = transform.position + Vector3.up * (standingHeight - capsuleRadius);
            float checkRadius = capsuleRadius * 0.88f;
            int hitCount = Physics.OverlapCapsuleNonAlloc(p0, p1, checkRadius, clearanceHits, clearanceMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var col = clearanceHits[i];
                if (col != null && col.transform != transform && !col.transform.IsChildOf(transform))
                {
                    return false;
                }
            }
            return true;
        }

        private void HandleMovementAndAudio(RoadBackState state)
        {
            var kb = Keyboard.current;
            Vector2 moveInput = Vector2.zero;
            bool wantSprint = false;
            bool wantHop = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                wantSprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                wantHop = kb.spaceKey.wasPressedThisFrame;
            }

            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
            bool hasMove = moveInput.sqrMagnitude > 0.01f;

            // Stamina and sprint logic
            bool canSprint = !isCrouched && !inTubeZone && hasMove && wantSprint && stamina > 0.05f;
            isSprinting = canSprint;

            if (isSprinting)
            {
                stamina = Mathf.Max(0f, stamina - Time.deltaTime);
                timeSinceSprint = 0f;
            }
            else
            {
                timeSinceSprint += Time.deltaTime;
                if (timeSinceSprint >= staminaRecoveryDelay)
                {
                    float refillRate = maxStaminaSeconds / Mathf.Max(0.1f, staminaFullRecoverySeconds);
                    stamina = Mathf.Min(maxStaminaSeconds, stamina + refillRate * Time.deltaTime);
                }
            }

            float speed = walkSpeed;
            if (inTubeZone) speed = crawlSpeed;
            else if (isCrouched) speed = crouchSpeed;
            else if (isSprinting) speed = sprintSpeed;

            // Hop over the low end of the fallen tree (standing or crouched if clear)
            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2.2f;

                if (wantHop && !inTubeZone && !inLowClearanceZone)
                {
                    if (!isCrouched || HasOverheadClearance())
                    {
                        verticalVelocity = hopJumpVelocity;
                    }
                    else
                    {
                        lowClearanceBannerTimer = 1.4f;
                    }
                }
            }

            verticalVelocity += gravity * Time.deltaTime;

            Vector3 planar = (transform.forward * moveInput.y + transform.right * moveInput.x) * speed;
            Vector3 velocity = new Vector3(planar.x, verticalVelocity, planar.z);

            Vector3 before = transform.position;
            controller.Move(velocity * Time.deltaTime);
            Vector3 moved = transform.position - before;
            moved.y = 0f;

            bool groundedNow = controller.isGrounded;

            // Landing thud after hop
            if (!wasGrounded && groundedNow && verticalVelocity < -3.5f)
            {
                EmitFootstep(hopLandNoiseRadius, "Hop landing");
            }
            wasGrounded = groundedNow;

            // Step cadence & noise emission
            if (groundedNow && moved.magnitude > 0.001f)
            {
                stepDistanceAccum += moved.magnitude;
                bobTimer += moved.magnitude * (isSprinting ? 2.4f : 1.9f);
                float stride = inTubeZone ? 1.05f : (isCrouched ? 1.35f : (isSprinting ? 2.0f : 1.7f));
                if (stepDistanceAccum >= stride)
                {
                    stepDistanceAccum = 0f;
                    float baseNoise = inTubeZone || isCrouched
                        ? crouchNoiseRadius
                        : (isSprinting ? sprintNoiseRadius : walkNoiseRadius);
                    EmitFootstep(baseNoise, isSprinting ? "Sprinting steps" : (isCrouched ? "Crouched steps" : "Footsteps"));
                }
            }
        }

        private void EmitFootstep(float baseRadius, string label)
        {
            float radius = baseRadius + (onCreakyBridge ? creakyPlankBonus : 0f);
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.EmitNoise(transform.position, radius, onCreakyBridge ? "Creaky bridge planks" : label);
                if (onCreakyBridge && !isCrouched && Time.unscaledTime >= creakCaptionCooldown)
                {
                    creakCaptionCooldown = Time.unscaledTime + 4.5f;
                    RoadBackState.Instance.AddCaption("[Wet timber bridge planks creak loudly underfoot]", 2.8f);
                }
            }

            if (RoadBackAudio.Instance != null)
            {
                AudioClip clip = onCreakyBridge
                    ? RoadBackAudio.Instance.FootstepPlankClip
                    : (isCrouched || inTubeZone ? RoadBackAudio.Instance.FootstepSoftClip : RoadBackAudio.Instance.FootstepRockClip);
                float vol = onCreakyBridge ? 0.65f : (isSprinting ? 0.45f : (isCrouched ? 0.18f : 0.3f));
                RoadBackAudio.Instance.PlayAtPoint(clip, transform.position, vol, 14f, Random.Range(0.92f, 1.08f));
            }
        }

        private void HandleInteraction()
        {
            currentTarget = null;
            if (cameraRoot == null) return;

            int count=Physics.RaycastNonAlloc(cameraRoot.position,cameraRoot.forward,interactionHits,interactRange,interactMask,QueryTriggerInteraction.Collide);
            float nearestSolid = interactRange, nearestTarget = float.PositiveInfinity;
            for(int i=0;i<count;i++) {
                var hit=interactionHits[i];
                if(hit.transform.IsChildOf(transform))continue;
                if(!hit.collider.isTrigger) nearestSolid=Mathf.Min(nearestSolid,hit.distance);
                if(hit.distance>=nearestTarget)continue;
                var target=hit.collider.GetComponentInParent<RoadBackInteractable>();
                if(target && target.CanInteract && hit.distance<=target.MaxUseDistance) {
                    currentTarget=target; nearestTarget=hit.distance;
                }
            }
            if(nearestTarget>nearestSolid+.015f)currentTarget=null;

            var kb = Keyboard.current;
            bool eHeld = kb != null && kb.eKey.isPressed;
            if (currentTarget != null && kb != null && kb.eKey.wasPressedThisFrame)
            {
                currentTarget.Interact(this);
                if (currentTarget is DelayedShedBell bell && bell.IsWinding) activeWindingBell = bell;
                if (currentTarget is HangingTinTag tag && tag.IsTying) activeTyingTag = tag;
            }
            if (currentTarget is CampCrateInteractable crate && kb != null && kb.qKey.wasPressedThisFrame)
            {
                crate.Knock(this);
            }

            if (activeWindingBell != null)
            {
                bool keepHolding = eHeld && currentTarget == activeWindingBell;
                activeWindingBell.TickWind(keepHolding, Time.deltaTime);
                if (!activeWindingBell.IsWinding) activeWindingBell = null;
            }
            if (activeTyingTag != null)
            {
                bool keepHolding = eHeld && currentTarget == activeTyingTag;
                activeTyingTag.TickTie(keepHolding, Time.deltaTime);
                if (!activeTyingTag.IsTying) activeTyingTag = null;
            }
        }

        internal bool TrySitOnWreck(WreckInteraction seat)
        {
            var state = RoadBackState.Instance;
            if (seat == null || IsOnWreckBonnet || cameraRoot == null || state == null || state.IsInStartFlow || state.IsPaused ||
                state.IsInModalPanel || state.IsTransitioning || state.EndingPlayed || state.ChaseActive ||
                (fieldKit && (fieldKit.Climbing || fieldKit.IsSpeaking))) return false;

            // Keep the controller on the approach spot so standing always returns to clear ground.
            wreckSeat = seat;
            seatEntryEye = cameraRoot.position;
            seatBlend = state.ReduceCameraMotion ? 1f : 0f;
            standingYaw = yaw;
            standingPitch = pitch;
            seatFacingYaw = Mathf.Atan2(seat.Facing.x, seat.Facing.z) * Mathf.Rad2Deg;
            yaw = seatFacingYaw;
            pitch = 4f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            cameraRoot.position = Vector3.Lerp(seatEntryEye, seat.EyePosition, seatBlend);
            currentTarget = null;
            isSprinting = false;
            verticalVelocity = 0f;
            if (fieldKit) fieldKit.SetHandsStowed(true);
            seat.StartRadio();
            state.SetModalPanelOpen(true);
            return true;
        }

        private void UpdateWreckBonnet(RoadBackState state)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                LeaveWreckBonnet();
                return;
            }

            // Hold left or right mouse and drag (cursor stays free so Exit is clickable), or use the arrow keys.
            Vector2 look = Vector2.zero;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.rightButton.isPressed || mouse.leftButton.isPressed))
                look += mouse.delta.ReadValue() * state.MouseSensitivity;
            if (keyboard != null)
            {
                float kx = (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f);
                float ky = (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f);
                look += new Vector2(kx, ky) * BonnetKeyLookSpeed * Time.unscaledDeltaTime;
            }
            if (look != Vector2.zero)
            {
                yaw = seatFacingYaw + Mathf.Clamp(Mathf.DeltaAngle(seatFacingYaw, yaw) + look.x, -BonnetYawLimit, BonnetYawLimit);
                pitch = Mathf.Clamp(pitch - look.y, -BonnetPitchUpLimit, BonnetPitchDownLimit);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            seatBlend = Mathf.MoveTowards(seatBlend, 1f, Time.deltaTime * 3.5f);
            cameraRoot.position = Vector3.Lerp(seatEntryEye, wreckSeat.EyePosition, Mathf.SmoothStep(0f, 1f, seatBlend));
        }

        internal void LeaveWreckBonnet()
        {
            if (!IsOnWreckBonnet) return;
            wreckSeat = null;
            if (fieldKit) fieldKit.SetHandsStowed(false);
            yaw = standingYaw;
            pitch = standingPitch;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            currentEyeY = isCrouched ? crouchedEyeHeight : standingEyeHeight;
            if (cameraRoot != null)
            {
                cameraRoot.localPosition = Vector3.up * currentEyeY;
                cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            RoadBackState.Instance?.SetModalPanelOpen(false);
        }

        private void UpdateCameraHeightAndShake(RoadBackState state)
        {
            if (cameraRoot == null) return;

            float targetY = inTubeZone ? tubeEyeHeight : (isCrouched ? crouchedEyeHeight : standingEyeHeight);
            currentEyeY = Mathf.Lerp(currentEyeY, targetY, Time.deltaTime * 11f);

            float bobOffset = 0f;
            bool reduceMotion = state != null && state.ReduceCameraMotion;
            if (!reduceMotion && controller.isGrounded)
            {
                float amp = inTubeZone ? 0.015f : (isSprinting ? 0.045f : 0.024f);
                bobOffset = Mathf.Sin(bobTimer * 1.4f) * amp;
            }

            Vector3 shakeOffset = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                if (!reduceMotion)
                {
                    shakeOffset = Random.insideUnitSphere * shakeMagnitude * Mathf.Clamp01(shakeTimer * 2f);
                }
            }

            cameraRoot.localPosition = new Vector3(shakeOffset.x, currentEyeY + bobOffset + shakeOffset.y, shakeOffset.z);
        }

        public void TriggerCameraShake(float duration, float magnitude)
        {
            shakeTimer = Mathf.Max(shakeTimer, duration);
            shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        }

        public event System.Action Teleported;

        public void TeleportTo(Vector3 worldFeetPosition, float targetYaw, bool forceStand = true)
        {
            LeaveWreckBonnet();
            controller.enabled = false;
            transform.position = worldFeetPosition;
            yaw = targetYaw;
            pitch = 0f;
            verticalVelocity = 0f;
            isSprinting = false;
            stamina = maxStaminaSeconds;
            timeSinceSprint = staminaRecoveryDelay;
            onCreakyBridge = false;
            lowClearanceBannerTimer = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraRoot != null)
            {
                cameraRoot.localRotation = Quaternion.identity;
            }

            if (forceStand)
            {
                inTubeZone = false;
                inLowClearanceZone = false;
                ApplyCrouchState(false);
                currentEyeY = standingEyeHeight;
            }
            controller.enabled = true;
            Teleported?.Invoke();
        }

        public void SetLowClearanceState(bool inZone, bool isTube)
        {
            inLowClearanceZone = inZone;
            inTubeZone = inZone && isTube;
            // Only auto-crouch inside the tight drainage tube; at the fallen log, let the player press C or hop Space!
            if (inZone && isTube && !isCrouched)
            {
                ApplyCrouchState(true);
            }
        }

        public void SetOnCreakyBridge(bool onBridge)
        {
            onCreakyBridge = onBridge;
        }
    }
}
