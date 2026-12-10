using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The first look at the handset: it is lifted into view, turned over, and put away,
    /// then the player is told which key brings it back. Visual only; the held tool does not change.
    /// </summary>
    public sealed partial class RoadBackFieldKit
    {
        internal const string WalkieHint = "Press R to raise the walkie. Tab opens your kit to answer it.";
        const float ExamineSeconds = 1.8f;
        bool examining;

        public bool Examining => examining;

        void StartExamine()
        {
            if (!handset || !isActiveAndEnabled || (State && State.ReduceCameraMotion))
            {
                ShowWalkieHint();
                return;
            }
            StartCoroutine(ExamineHandset());
        }

        IEnumerator ExamineHandset()
        {
            var item = handset.transform;
            Vector3 restPosition = item.localPosition;
            Quaternion restRotation = item.localRotation;
            Vector3 inView = restPosition + new Vector3(0.14f, 0.07f, 0f);
            examining = true;
            RefreshHands();

            // Raising the walkie or the phone cuts the look short.
            for (float t = 0f; t < ExamineSeconds && activeTool != HeldTool.Handset && !(phoneMap && phoneMap.Raised); t += Time.deltaTime)
            {
                float k = t / ExamineSeconds;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(k * 4f, (1f - k) * 4f));
                float turn = Mathf.Sin(k * Mathf.PI * 4f) * 28f * lift;
                item.localPosition = Vector3.Lerp(restPosition, inView, lift);
                item.localRotation = Quaternion.Euler(turn * 0.25f, turn, turn * 0.3f) * restRotation;
                yield return null;
            }

            item.localPosition = restPosition;
            item.localRotation = restRotation;
            examining = false;
            RefreshHands();
            ShowWalkieHint();
        }

        void ShowWalkieHint()
        {
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast(WalkieHint, 4.5f);
        }
    }
}
