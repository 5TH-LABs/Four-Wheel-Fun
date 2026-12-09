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
            // Strictly one Butcher in the game: never leave a duplicate decoy rig active.
            if (distantGlimpseSilhouette != null)
            {
                distantGlimpseSilhouette.SetActive(false);
            }
        }

        private void Start()
        {
            // Remove duplicate decoy Butcher so only the single real Stalker exists in the scene.
            if (distantGlimpseSilhouette != null)
            {
                distantGlimpseSilhouette.SetActive(false);
                Destroy(distantGlimpseSilhouette);
                distantGlimpseSilhouette = null;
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
            // Strictly one real Butcher: stage the real Stalker across the ravine bridge so he threatens
            // and walks directly into live patrol without ever vanishing or duplicating.
            if (RoadBackState.Instance == null || !RoadBackState.Instance.ReduceCameraMotion)
            {
                StartCoroutine(PlaySingleLookoutLampDip());
            }

            var stalker = StalkerController.FindMain();
            if (stalker != null)
            {
                stalker.TriggerBridgeReveal(playerTransform);
                yield break;
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[A low growl and heavy steps echo beyond the ravine fence]");
            }
        }

        internal static bool IsGamePaused() =>
            RoadBackState.Instance != null && RoadBackState.Instance.IsPaused;

        internal static bool IsCameraLookingAt(Vector3 worldTarget, float minDot)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            Vector3 toTarget = worldTarget - cam.transform.position;
            if (toTarget.sqrMagnitude < 0.01f) return true;
            return Vector3.Dot(cam.transform.forward, toTarget.normalized) >= minDot;
        }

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
