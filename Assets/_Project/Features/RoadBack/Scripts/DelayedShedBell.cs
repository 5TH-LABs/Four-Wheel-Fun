using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 2 (optional): the cable shed's spring alarm. Winding the sheltered handle
    /// starts a four-second tick, then rings a bell out on the service fence so the patrolling
    /// stalker investigates away from the cable. The lure is one of several ways through — the
    /// natural patrol opening, heavy rain and the tied-back tin tag all still work.
    /// </summary>
    public sealed class DelayedShedBell : RoadBackInteractable
    {
        private const float WindUpSeconds = 4f;
        public const float MinWindDelay = 3f;
        public const float MaxWindDelay = 8f;
        public const float OverwindSnapThreshold = 9.2f;
        private const float WindChargeRate = 2.6f;

        private RoadBackState state;
        private bool hooked;
        private Vector3 ringPoint;
        private float remaining;
        private bool winding;
        private float woundDelay;
        private int lastRatchetStep;

        // Articulated 3D SpringBellCrank visuals
        private Transform crankTransform;
        private Transform springTransform;
        private Transform strikerTransform;
        private Transform stopPinTransform;
        private Vector3 springBaseScale = Vector3.one;
        private float strikerRingTimer;
        private float overwindSparkCooldown;

        public bool Armed => remaining > 0f;
        public bool IsWinding => winding;
        public float WoundDelay => woundDelay;
        public float WindNormalized => Mathf.Clamp01((woundDelay - MinWindDelay) / (OverwindSnapThreshold - MinWindDelay));
        public bool InOverwindDanger => winding && woundDelay >= MaxWindDelay;
        public override string Prompt => Armed ? $"Spring alarm ticking ({remaining:0.0}s)"
            : winding ? $"Winding spring ({woundDelay:0.0}s — release E to set!)"
            : "Hold E to wind fence bell (3-8s, don't overwind)";

        /// <summary>
        /// RoadBackState lives on its own object, so Instance can still be null while the shed
        /// props run their Start(). Resolve it on demand and hook the cancel events once.
        /// </summary>
        private RoadBackState State
        {
            get
            {
                if (state != null) return state;
                state = RoadBackState.Instance;
                if (state != null && !hooked)
                {
                    hooked = true;
                    state.CaptureTriggered += CancelCapture;
                    state.Died += Cancel;
                    state.CheckpointRestored += Cancel;
                }
                return state;
            }
        }

        internal static void Install(HangingTinTag tag)
        {
            var mount = tag.transform.parent.parent;
            var origin = tag.transform.position;
            var material = tag.GetComponent<Renderer>().sharedMaterial;
            var handle = EncounterFixture.Part(mount, "Spring alarm handle", PrimitiveType.Cube,
                origin + new Vector3(-1f, 0.15f, -0.65f), new Vector3(0.36f, 0.14f, 0.22f), material, true);
            EncounterFixture.Part(mount, "Alarm winding post", PrimitiveType.Cube,
                handle.transform.position + new Vector3(0f, -0.56f, 0.10f), new Vector3(0.10f, 1.24f, 0.12f), material);
            var bell = handle.AddComponent<DelayedShedBell>();
            bell.Mount3DSpringBell(handle);
            var fence = origin + new Vector3(9f, 0f, -2f);
            bell.ringPoint = NavMesh.SamplePosition(fence, out var hit, 5f, NavMesh.AllAreas) ? hit.position : fence;
            EncounterFixture.Part(mount, "Service bell post", PrimitiveType.Cube,
                bell.ringPoint + new Vector3(0f, 0.63f, 0.16f), new Vector3(0.11f, 1.26f, 0.11f), material);
            EncounterFixture.Part(mount, "Service fence bell", PrimitiveType.Cylinder,
                bell.ringPoint + Vector3.up * 1.15f, new Vector3(0.34f, 0.15f, 0.34f), material);
            _ = bell.State;
        }

        private void Mount3DSpringBell(GameObject handleHost)
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("SpringBellCrank");
            if (prefab == null || handleHost == null) return;

            var hostRenderer = handleHost.GetComponent<Renderer>();
            if (hostRenderer != null) hostRenderer.enabled = false;

            var prop = Instantiate(prefab, handleHost.transform);
            prop.name = "SpringBellCrank3D";
            RoadBackPropVisuals.ApplyPbrMaterials(prop);
            // Undo non-uniform scale of handleHost cube so the 3D bell retains exact proportions
            Vector3 parentScale = handleHost.transform.localScale;
            prop.transform.localScale = new Vector3(
                1.45f / Mathf.Max(0.01f, parentScale.x),
                1.45f / Mathf.Max(0.01f, parentScale.y),
                1.45f / Mathf.Max(0.01f, parentScale.z));
            prop.transform.localPosition = Vector3.zero;
            prop.transform.localRotation = Quaternion.identity;

            crankTransform = RoadBackPropVisuals.FindChildDeep(prop.transform, "Bell_Crank");
            springTransform = RoadBackPropVisuals.FindChildDeep(prop.transform, "Bell_Spring");
            strikerTransform = RoadBackPropVisuals.FindChildDeep(prop.transform, "Bell_Striker");
            stopPinTransform = RoadBackPropVisuals.FindChildDeep(prop.transform, "Bell_StopPin");
            if (springTransform != null) springBaseScale = springTransform.localScale;
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var game = State;
            if (Armed || game == null || game.IsTransitioning) return;
            if (player == null)
            {
                remaining = WindUpSeconds;
                game.AddCaption("[The spring alarm starts ticking.]");
                TickSound();
                return;
            }
            BeginWind();
        }

        public void BeginWind()
        {
            var game = State;
            if (Armed || winding || game == null || game.IsTransitioning) return;
            winding = true;
            woundDelay = MinWindDelay;
            lastRatchetStep = 0;
            TickSound();
        }

        public void TickWind(bool holding, float deltaTime)
        {
            var game = State;
            if (!winding || game == null) return;
            if (game.IsPaused || game.IsTransitioning) { winding = false; return; }

            if (holding)
            {
                woundDelay += WindChargeRate * deltaTime;
                int step = Mathf.FloorToInt(woundDelay * 2f);
                if (step > lastRatchetStep)
                {
                    lastRatchetStep = step;
                    TickSound();
                }

                if (woundDelay >= OverwindSnapThreshold)
                {
                    winding = false;
                    woundDelay = 0f;
                    strikerRingTimer = 0.85f;
                    if (stopPinTransform != null)
                        RoadBackPropVisuals.SpawnSparks(stopPinTransform.position, new Color(1.0f, 0.65f, 0.22f), 20, 2.2f, 0.012f);
                    var audio = RoadBackAudio.Instance;
                    if (audio) audio.PlayAtPoint(audio.TinTagRattleClip, transform.position + Vector3.up * 0.4f, 1f, 34f, 1.35f);
                    game.AddCaption("[SNAP! The over-wound spring fires right beside you!]", 3.5f);
                    game.EmitNoise(transform.position, 32f, "overwound spring bell");
                }
                else if (InOverwindDanger)
                {
                    overwindSparkCooldown -= deltaTime;
                    if (overwindSparkCooldown <= 0f && stopPinTransform != null)
                    {
                        overwindSparkCooldown = 0.18f;
                        RoadBackPropVisuals.SpawnSparks(stopPinTransform.position, new Color(1.0f, 0.48f, 0.14f), 6, 1.2f, 0.008f);
                    }
                }
                return;
            }

            // Released cleanly: arm the countdown!
            winding = false;
            remaining = Mathf.Clamp(woundDelay, MinWindDelay, MaxWindDelay);
            game.AddCaption($"[Spring alarm set for {remaining:0.0} seconds — move away!]", 2.8f);
            TickSound();
        }

        private void TickSound()
        {
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.22f, 6f, 1.5f);
        }

        void Update()
        {
            Update3DSpringVisuals();

            var game = State;
            if (!Armed || game == null || game.IsPaused) return;
            if (game.IsTransitioning) { Cancel(); return; }
            int beat = Mathf.CeilToInt(remaining);
            remaining -= Time.deltaTime;
            if (remaining > 0f)
            {
                if (Mathf.CeilToInt(remaining) < beat) TickSound();
                return;
            }
            // Armed is now false, so the handle can be wound again straight away.
            strikerRingTimer = 1.2f;
            var audio = RoadBackAudio.Instance;
            if (audio) audio.PlayAtPoint(audio.TinTagRattleClip, ringPoint + Vector3.up, 1f, 36f);
            game.AddCaption("[The service fence bell rings.]");
            game.EmitNoise(ringPoint, 40f, "service fence bell");
        }

        private void Update3DSpringVisuals()
        {
            if (crankTransform == null && springTransform == null && strikerTransform == null) return;

            float tension01 = winding
                ? WindNormalized
                : (Armed ? Mathf.Clamp01(remaining / MaxWindDelay) : 0f);

            if (crankTransform != null)
            {
                float shudder = InOverwindDanger ? Mathf.Sin(Time.time * 68f) * 8f : 0f;
                float angle = -tension01 * 540f + shudder;
                crankTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            if (springTransform != null)
            {
                float radial = Mathf.Lerp(1f, 0.72f, tension01);
                springTransform.localScale = new Vector3(springBaseScale.x * radial, springBaseScale.y * radial, springBaseScale.z);
                springTransform.localRotation = Quaternion.Euler(0f, 0f, -tension01 * 180f);
            }
            if (strikerTransform != null)
            {
                if (strikerRingTimer > 0f)
                {
                    strikerRingTimer -= Time.deltaTime;
                    strikerTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 58f) * 24f);
                }
                else
                {
                    strikerTransform.localRotation = Quaternion.identity;
                }
            }
        }

        private void Cancel() { remaining = 0f; winding = false; }
        private void CancelCapture(string reason) => Cancel();

        void OnDestroy()
        {
            if (!hooked || state == null) return;
            hooked = false;
            state.CaptureTriggered -= CancelCapture;
            state.Died -= Cancel;
            state.CheckpointRestored -= Cancel;
        }
    }
}
