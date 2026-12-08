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
            if (distantGlimpseSilhouette != null) distantGlimpseSilhouette.SetActive(false);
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

            Vector3 lookTarget = playerTransform != null ? playerTransform.position : transform.position;
            Vector3 toPlayer = lookTarget - start;
            toPlayer.y = 0f;
            Quaternion facePlayerRot = toPlayer.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(toPlayer.normalized, Vector3.up)
                : t.rotation;
            // Start half-turned away in ominous silhouette before snapping onto the player
            Quaternion initialSilhouetteRot = facePlayerRot * Quaternion.Euler(0f, 52f, 0f);
            t.rotation = initialSilhouetteRot;

            distantGlimpseSilhouette.SetActive(true);

            var anim = distantGlimpseSilhouette.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.speed = 1f;
                anim.SetFloat("Speed", 0f);
                anim.SetBool("IsChasing", false);
                anim.SetFloat("MoveAnimSpeed", 1f);
            }

            // Beat 1 (0.0s - 1.05s): Watchful silhouette in Idle_Menacing + low metallic scrape
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[A heavy scrape cuts through the rain]");
            }
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, start, 0.55f, 30f, 0.78f);
            }
            yield return WaitPausable(1.05f, anim);

            // Beat 2 (1.05s - 2.35s): Smooth turn to face player + Alert head-snap + dread thud + single slow lamp dip
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorThudClip, start, 0.65f, 32f, 0.55f);
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateRattleClip, start, 0.28f, 28f, 0.72f);
            }
            if (RoadBackState.Instance == null || !RoadBackState.Instance.ReduceCameraMotion)
            {
                StartCoroutine(PlaySingleLookoutLampDip());
            }

            float turnDur = 0.42f;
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
                t.rotation = Quaternion.Slerp(initialSilhouetteRot, facePlayerRot, Mathf.SmoothStep(0f, 1f, turnElapsed / turnDur));
                yield return null;
            }
            t.rotation = facePlayerRot;

            if (anim != null) anim.SetTrigger("Alert");
            yield return WaitPausable(0.95f, anim);

            // Beat 3 (2.35s - 4.00s): Cleaver Threat Taunt while locked onto the player
            if (anim != null) anim.SetTrigger("Taunt");
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[He saw you.]");
            }
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, start, 0.45f, 28f, 0.68f);
            }
            yield return WaitPausable(1.65f, anim);

            // Beat 4 (4.00s - 7.80s): Grounded stalking walk into dark trees behind the Lookout Pavilion
            Vector3 retreatEnd = start + new Vector3(2.8f, 0f, 5.2f);
            Vector3 retreatDir = retreatEnd - start;
            retreatDir.y = 0f;
            float walkDist = retreatDir.magnitude;
            Quaternion walkRot = retreatDir.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(retreatDir.normalized, Vector3.up)
                : facePlayerRot;

            const float walkSpeed = 1.45f;
            float walkDuration = Mathf.Max(2.5f, walkDist / walkSpeed);
            if (anim != null)
            {
                anim.SetFloat("Speed", walkSpeed);
                anim.SetBool("IsChasing", false);
                anim.SetFloat("MoveAnimSpeed", 1.15f);
            }

            float elapsed = 0f;
            float stepTimer = 0.20f;
            bool fadeCaptionShown = false;
            while (elapsed < walkDuration)
            {
                if (IsGamePaused())
                {
                    if (anim != null) anim.speed = 0f;
                    yield return null;
                    continue;
                }
                if (anim != null) anim.speed = 1f;

                float dt = Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / walkDuration);

                Vector3 posNow = Vector3.Lerp(start, retreatEnd, u);
                posNow.y = SampleGlimpseGround(posNow, t);
                t.position = posNow;
                t.rotation = Quaternion.Slerp(t.rotation, walkRot, Mathf.Clamp01(dt * 6.5f));

                stepTimer -= dt;
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.54f;
                    if (RoadBackAudio.Instance != null)
                    {
                        float vol = Mathf.Lerp(0.46f, 0.14f, u);
                        RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.FootstepRockClip, posNow, vol, 26f, 0.78f);
                    }
                }

                if (!fadeCaptionShown && u >= 0.65f)
                {
                    fadeCaptionShown = true;
                    if (RoadBackState.Instance != null)
                    {
                        RoadBackState.Instance.AddCaption("[Heavy boots fade into the trees]");
                    }
                }
                yield return null;
            }

            if (anim != null)
            {
                anim.SetFloat("Speed", 0f);
                anim.SetFloat("MoveAnimSpeed", 1f);
            }
            distantGlimpseSilhouette.SetActive(false);
        }

        private static bool IsGamePaused() =>
            RoadBackState.Instance != null && RoadBackState.Instance.IsPaused;

        private static IEnumerator WaitPausable(float duration, Animator anim)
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

            float rayStart = Mathf.Max(worldPos.y, terrainY) + 1.2f;
            var hits = Physics.RaycastAll(new Vector3(worldPos.x, rayStart, worldPos.z), Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = terrainY;
            bool foundWalkable = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (ignoreRoot != null && (col.transform == ignoreRoot || col.transform.IsChildOf(ignoreRoot))) continue;
                if (col.GetComponentInParent<RoadBackPlayerController>() != null) continue;
                if (col.GetComponentInParent<StalkerController>() != null) continue;

                bool walkable = col is TerrainCollider ||
                    col.name.IndexOf("Ramp", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    col.name.IndexOf("Pad", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    col.name.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    col.name.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!walkable) continue;
                if (hits[i].point.y > terrainY + 1.2f) continue;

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
