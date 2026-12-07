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
                    StartCoroutine(PlayCampGlimpseRoutine(soundPos));
                    break;

                case AmbientCueKind.LookoutFirstArrival:
                    var rain = FindAnyObjectByType<RainCycleController>();
                    if (rain != null) rain.TriggerLookoutFirstArrival();
                    if (hud != null)
                    {
                        hud.ShowToast("Lookout reached. Hold Q at the rail to sketch the stalker, or pick the bridge in heavy rain vs. the sheltered ledge.", 5.2f);
                    }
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
                    hud.ShowToast("Hint: Check the maintenance tag by the camp shelter entry and match its symbol to a crate lid.", 5.5f);
                }
            }
        }

        private IEnumerator PlayCampGlimpseRoutine(Vector3 pos)
        {
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Distant steps beyond the ravine fence]");
            }
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, pos, 0.45f, 26f, 0.85f);
            }
            if (distantGlimpseSilhouette != null)
            {
                distantGlimpseSilhouette.SetActive(true);
                Vector3 start = distantGlimpseSilhouette.transform.position;
                Vector3 end = start + new Vector3(0f, 0f, 6f);
                float t = 0f;
                while (t < 2.2f)
                {
                    t += Time.deltaTime;
                    distantGlimpseSilhouette.transform.position = Vector3.Lerp(start, end, t / 2.2f);
                    yield return null;
                }
                distantGlimpseSilhouette.SetActive(false);
            }
        }
    }
}
