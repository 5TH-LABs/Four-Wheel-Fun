using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    public enum AmbientCueKind
    {
        FallenTreeHint,
        ForestBranchSnap,
        CampCheckpointAndHint,
        CampExitGlimpse,
        LookoutFirstArrival
    }

    /// <summary>
    /// One-shot tension and guidance triggers along the route.
    /// </summary>
    public class AmbientCueTrigger : MonoBehaviour
    {
        [SerializeField] private AmbientCueKind cueKind;
        [SerializeField] private Transform audioOrigin;
        [SerializeField] private GameObject distantGlimpseSilhouette;

        private bool fired;

        public void Configure(AmbientCueKind kind, Transform soundPoint = null, GameObject glimpseObj = null)
        {
            cueKind = kind;
            audioOrigin = soundPoint;
            distantGlimpseSilhouette = glimpseObj;
            if (distantGlimpseSilhouette != null)
            {
                // Keep CampExitGlimpse active from startup so he is already standing under the
                // Lookout lantern when the player opens the East Service Door (zero pop-in).
                distantGlimpseSilhouette.SetActive(kind == AmbientCueKind.CampExitGlimpse);
            }
        }

        private void Start()
        {
            if (cueKind == AmbientCueKind.CampExitGlimpse && distantGlimpseSilhouette != null && !fired)
            {
                Transform t = distantGlimpseSilhouette.transform;
                Vector3 p = t.position;
                p.y = SampleGlimpseGround(p, t);
                t.position = p;
                distantGlimpseSilhouette.SetActive(true);

                var anim = distantGlimpseSilhouette.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    anim.speed = 1f;
                    anim.SetFloat("Speed", 0f);
                    anim.SetBool("IsChasing", false);
                    anim.SetFloat("MoveAnimSpeed", 1f);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (fired) return;
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;
            if (cueKind == AmbientCueKind.CampCheckpointAndHint && player.TryGetComponent<RoadBackFieldKit>(out var kit) && !kit.Entered) return;
            fired = true;

            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            Vector3 soundPos = audioOrigin != null ? audioOrigin.position : transform.position;

            switch (cueKind)
            {
                case AmbientCueKind.FallenTreeHint:
                    if (hud != null)
                    {
                        hud.ShowToast("Press C to crouch through the root gap, or Space to hop the low trunk end.", 4.5f);
                    }
                    break;

                case AmbientCueKind.ForestBranchSnap:
                    StartCoroutine(PlayBranchSnapRoutine(soundPos));
                    break;

                case AmbientCueKind.CampCheckpointAndHint:
                    if (state != null) state.ReachCampCheckpoint();
                    StartCoroutine(CampStuckHintRoutine());
                    break;

                case AmbientCueKind.CampExitGlimpse:
                    StartCoroutine(PlayCampGlimpseRoutine(soundPos, player.transform));
                    break;

                case AmbientCueKind.LookoutFirstArrival:
                    var rain = FindAnyObjectByType<RainCycleController>();
                    if (rain != null) rain.TriggerLookoutFirstArrival();
                    break;
            }
        }

        private IEnumerator PlayBranchSnapRoutine(Vector3 pos)
        {
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BranchSnapClip, pos, 0.85f, 24f);
            }
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[A dry branch snaps ahead in the trees]");
            }
            yield return new WaitForSeconds(0.55f);
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.FootstepSoftClip, pos + new Vector3(3f, 0f, 3f), 0.5f, 20f);
                yield return new WaitForSeconds(0.45f);
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.FootstepSoftClip, pos + new Vector3(4.5f, 0f, 4f), 0.4f, 20f);
            }
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Distant footsteps fade into the rain]");
            }
        }

        private IEnumerator CampStuckHintRoutine()
        {
            // Wait until the player discovers the empty battery bay & answers Call 1 before starting the 20s stuck-hint timer!
            var kit = FindAnyObjectByType<RoadBackFieldKit>();
            while (kit != null && (!kit.HasHandset || kit.Answered < 1))
            {
                var st = RoadBackState.Instance;
                if (st != null && st.FuseCollected) yield break;
                yield return new WaitForSeconds(0.5f);
            }

            yield return new WaitForSeconds(20f);
            var state = RoadBackState.Instance;
            if (state != null && !state.FuseCollected && state.ActiveCheckpoint >= RoadBackCheckpoint.Camp)
            {
                var hud = FindAnyObjectByType<RoadBackHUD>();
                if (hud != null)
                {
                    hud.ShowToast("Hint: the tag by the shelter is torn. Raise the walkie (R) and roll the dial: someone is still talking about the fuse.", 5.5f);
                }
            }
        }

        private IEnumerator PlayCampGlimpseRoutine(Vector3 pos, Transform playerTransform)
        {
            if (distantGlimpseSilhouette == null)
            {
                if (RoadBackState.Instance != null)
                {
                    RoadBackState.Instance.AddCaption("[Distant steps beyond the ravine fence]");
                }
                yield break;
            }

            Transform t = distantGlimpseSilhouette.transform;
            Vector3 start = t.position;
            start.y = SampleGlimpseGround(start, t);
            t.position = start;

            if (!distantGlimpseSilhouette.activeSelf)
            {
                distantGlimpseSilhouette.SetActive(true);
            }

            var anim = distantGlimpseSilhouette.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.speed = 1f;
                anim.SetFloat("Speed", 0f);
                anim.SetBool("IsChasing", false);
                anim.SetFloat("MoveAnimSpeed", 1f);
            }

            // Beat 1: Subtle metallic scrape draws attention; hold still in Idle_Menacing until the player
            // actually looks toward the Lookout Pavilion (or 2.4s max fallback so it never stalls).
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[A heavy scrape cuts through the rain]");
            }
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, start, 0.55f, 32f, 0.78f);
            }

            float lookWait = 0f;
            const float maxLookWait = 2.4f;
            const float minHold = 0.45f;
            while (lookWait < maxLookWait)
            {
                if (IsGamePaused())
                {
                    if (anim != null) anim.speed = 0f;
                    yield return null;
                    continue;
                }
                if (anim != null) anim.speed = 1f;
                lookWait += Time.deltaTime;

                if (lookWait >= minHold && IsCameraLookingAt(start + Vector3.up * 1.25f, 0.65f))
                {
                    break;
                }
                yield return null;
            }

            // Re-sample player direction at the exact moment eyes lock on
            Vector3 lookTarget = playerTransform != null ? playerTransform.position : transform.position;
            Vector3 toPlayer = lookTarget - start;
            toPlayer.y = 0f;
            Quaternion startRot = t.rotation;
            Quaternion facePlayerRot = toPlayer.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
                : startRot;

            // Beat 2: Smooth turn to lock onto the player + Alert head-snap + dread bass thud + single gentle lamp dip
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorThudClip, start, 0.65f, 34f, 0.55f);
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateRattleClip, start, 0.28f, 30f, 0.72f);
            }
            if (RoadBackState.Instance == null || !RoadBackState.Instance.ReduceCameraMotion)
            {
                StartCoroutine(PlaySingleLookoutLampDip());
            }

            const float turnDur = 0.42f;
            float turnElapsed = 0f;
            while (turnElapsed < turnDur)
            {
                if (IsGamePaused())
                {
                    if (anim != null) anim.speed = 0f;
                    yield return null;
                    continue;
                }
                if (anim != null) anim.speed = 1f;
                turnElapsed += Time.deltaTime;
                t.rotation = Quaternion.Slerp(startRot, facePlayerRot, Mathf.SmoothStep(0f, 1f, turnElapsed / turnDur));
                yield return null;
            }
            t.rotation = facePlayerRot;

            if (anim != null) anim.SetTrigger("Alert");
            yield return WaitPausable(0.85f, anim);

            // Beat 3: Cleaver Threat Taunt under the warm Lookout lantern
            if (anim != null) anim.SetTrigger("Taunt");
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[He saw you.]");
            }
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, start, 0.45f, 30f, 0.68f);
            }
            yield return WaitPausable(1.60f, anim);

            // Beat 4: Unhurried stalking walk East out of the Lookout Pavilion and straight across the
            // Ravine Maintenance Bridge into thick storm fog (~94% occluded by X=97), then behind the Cable Shed.
            Vector3[] waypoints =
            {
                new Vector3(77.5f, 4.00f, 68.0f), // Exit Lookout east gap onto BridgeWestApron
                new Vector3(96.5f, 4.00f, 68.0f), // Walk full length of creaking Ravine Bridge into deep fog
                new Vector3(101.2f, 4.00f, 63.2f) // Step behind dark trees / Cable Shed wall (100% occluded)
            };

            const float walkSpeed = 1.65f;
            if (anim != null)
            {
                anim.SetFloat("Speed", walkSpeed);
                anim.SetBool("IsChasing", false);
                anim.SetFloat("MoveAnimSpeed", 1.18f);
            }

            Vector3 currentPos = start;
            float stepTimer = 0.22f;
            bool bridgeCaptionShown = false;

            for (int w = 0; w < waypoints.Length; w++)
            {
                Vector3 segStart = currentPos;
                Vector3 segEnd = waypoints[w];
                Vector3 segDelta = segEnd - segStart;
                segDelta.y = 0f;
                float segDist = segDelta.magnitude;
                if (segDist < 0.05f) continue;

                Quaternion segRot = Quaternion.LookRotation(segDelta.normalized, Vector3.up);
                float segDur = segDist / walkSpeed;
                float segElapsed = 0f;

                while (segElapsed < segDur)
                {
                    if (IsGamePaused())
                    {
                        if (anim != null) anim.speed = 0f;
                        yield return null;
                        continue;
                    }
                    if (anim != null) anim.speed = 1f;

                    float dt = Time.deltaTime;
                    segElapsed += dt;
                    float u = Mathf.Clamp01(segElapsed / segDur);

                    currentPos = Vector3.Lerp(segStart, segEnd, u);
                    currentPos.y = SampleGlimpseGround(currentPos, t);
                    t.position = currentPos;
                    t.rotation = Quaternion.Slerp(t.rotation, segRot, Mathf.Clamp01(dt * 5.5f));

                    stepTimer -= dt;
                    if (stepTimer <= 0f)
                    {
                        stepTimer = 0.52f;
                        if (RoadBackAudio.Instance != null)
                        {
                            bool onBridge = currentPos.x >= 79.5f && currentPos.x <= 95.5f;
                            var clip = onBridge ? RoadBackAudio.Instance.FootstepPlankClip : RoadBackAudio.Instance.FootstepRockClip;
                            float distFade = 1f - Mathf.InverseLerp(73f, 99f, currentPos.x);
                            float vol = Mathf.Lerp(0.10f, 0.48f, distFade);
                            RoadBackAudio.Instance.PlayAtPoint(clip, currentPos, vol, 36f, onBridge ? 0.84f : 0.78f);
                        }
                    }

                    if (!bridgeCaptionShown && currentPos.x >= 83.0f)
                    {
                        bridgeCaptionShown = true;
                        if (RoadBackState.Instance != null)
                        {
                            RoadBackState.Instance.AddCaption("[Heavy boots creak across the bridge into the fog]");
                        }
                    }
                    yield return null;
                }
            }

            if (anim != null)
            {
                anim.SetFloat("Speed", 0f);
                anim.SetFloat("MoveAnimSpeed", 1f);
            }
            distantGlimpseSilhouette.SetActive(false);
        }

        internal static bool IsCameraLookingAt(Vector3 worldTarget, float minDot)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            Vector3 toTarget = worldTarget - cam.transform.position;
            if (toTarget.sqrMagnitude < 0.01f) return true;
            return Vector3.Dot(cam.transform.forward, toTarget.normalized) >= minDot;
        }

        internal static bool IsGamePaused() =>
            RoadBackState.Instance != null && RoadBackState.Instance.IsPaused;

        internal static IEnumerator WaitPausable(float duration, Animator anim)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsGamePaused())
                {
                    if (anim != null) anim.speed = 0f;
                    yield return null;
                    continue;
                }
                if (anim != null) anim.speed = 1f;
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private static float SampleGlimpseGround(Vector3 worldPos, Transform ignoreRoot)
        {
            var terrain = Terrain.activeTerrain;
            float terrainY = terrain != null
                ? terrain.SampleHeight(worldPos) + terrain.transform.position.y
                : worldPos.y;

            // Cast from waist/head height (+1.5m above expected deck Y) so overhead roofs (LookoutTinRoof at Y=6.34)
            // are never hit while BridgeDeck / LookoutPad / CableShedPad at Y=4.00 ARE hit cleanly.
            float expectedY = Mathf.Max(worldPos.y, terrainY);
            float rayStart = expectedY + 1.35f;
            var hits = Physics.RaycastAll(new Vector3(worldPos.x, rayStart, worldPos.z), Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = terrainY;
            bool foundWalkable = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (ignoreRoot != null && (col.transform == ignoreRoot || col.transform.IsChildOf(ignoreRoot))) continue;
                if (col.GetComponentInParent<RoadBackPlayerController>() != null) continue;
                if (col.GetComponentInParent<StalkerController>() != null) continue;

                string cn = col.name;
                if (cn.IndexOf("Roof", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Rail", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Post", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                bool walkable = col is TerrainCollider ||
                    cn.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Deck", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Plank", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Apron", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Ramp", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Pad", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!walkable) continue;
                if (hits[i].point.y > expectedY + 0.9f) continue;

                if (!foundWalkable || hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                    foundWalkable = true;
                }
            }
            return bestY;
        }

        private static IEnumerator PlaySingleLookoutLampDip()
        {
            var lampGo = GameObject.Find("LookoutOilLampLight");
            if (lampGo == null || !lampGo.TryGetComponent<Light>(out var light)) yield break;

            // Single smooth 0.85s dip (strictly GDD 9.1 safe: no strobing, <= 1.2 Hz equivalent)
            float baseIntensity = light.intensity;
            float elapsed = 0f;
            const float dipDur = 0.85f;
            while (elapsed < dipDur)
            {
                if (IsGamePaused())
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dipDur);
                float dip = 1f - 0.72f * Mathf.Sin(u * Mathf.PI);
                light.intensity = baseIntensity * dip;
                yield return null;
            }
            light.intensity = baseIntensity;
        }
    }
}
