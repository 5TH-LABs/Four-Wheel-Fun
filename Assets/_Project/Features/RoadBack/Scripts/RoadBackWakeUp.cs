using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Waking up after the wreck: eyes blink open while you lie on your back in the rain, then you sit up and get to
    /// your feet. Plays when Play leaves the intro cards and on every reload that wakes you (death, loop end,
    /// restart). Owns the camera while it plays; the player controller ignores input until it ends.
    /// Reduce camera motion: the blink only, already standing. The HUD draws the eyelids from <see cref="Openness"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class RoadBackWakeUp : MonoBehaviour
    {
        public static RoadBackWakeUp Current { get; private set; }
        /// <summary>True while the player is waking up: no HUD prompts, field kit or control yet.</summary>
        public static bool IsWaking => Current != null && Current.IsPlaying;

        public bool IsPlaying { get; private set; }
        /// <summary>0 eyes shut, 1 fully open.</summary>
        public float Openness { get; private set; } = 1f;
        public float Duration => reduceMotion ? BlinkOnlyDuration : FullDuration;

        // Timeline (seconds). Eyes: shut, a heavy half-open look at the sky, shut, open, a last blink, open.
        private static readonly Vector2[] EyeKeys =
        {
            new Vector2(0.0f, 0f), new Vector2(0.7f, 0f), new Vector2(1.2f, 0.38f), new Vector2(1.45f, 0.05f),
            new Vector2(2.05f, 0.75f), new Vector2(2.3f, 0.35f), new Vector2(2.8f, 1f),
        };
        private const float FullDuration = 4.4f;
        private const float BlinkOnlyDuration = 2.9f;
        private const float SitUpStart = 1.7f, SitUpEnd = 2.8f, StandEnd = 4.3f;

        // Lying on your back, looking up into the rain, head tipped to one side.
        private const float LyingEye = 0.28f, SittingEye = 0.92f;
        private const float LyingPitch = -72f, SittingPitch = -8f;
        private const float LyingRoll = 14f, SittingRoll = 5f;

        private RoadBackPlayerController player;
        private RoadBackState subscribed;
        private float elapsed;
        private bool reduceMotion;
        private bool pendingFromLoad;

        private void Awake()
        {
            player = GetComponent<RoadBackPlayerController>();
            Current = this;
            // A reload that wakes you: hold the eyes shut from the first frame so no standing frame shows.
            pendingFromLoad = RoadBackState.WakeOnNextLoad;
            RoadBackState.WakeOnNextLoad = false;
            if (pendingFromLoad) { IsPlaying = true; Openness = 0f; }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (subscribed != null) subscribed.PlayStarted -= Play;
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (subscribed == null && state != null)
            {
                subscribed = state;
                state.PlayStarted += Play;
            }
            if (pendingFromLoad && state != null && !state.IsInStartFlow)
            {
                pendingFromLoad = false;
                Play();
            }
        }

        /// <summary>Starts the wake-up from the beginning (eyes shut, lying down).</summary>
        public void Play()
        {
            var state = RoadBackState.Instance;
            reduceMotion = state != null && state.ReduceCameraMotion;
            elapsed = 0f;
            Openness = 0f;
            IsPlaying = true;
            Apply();
        }

        /// <summary>Ends at once, standing with eyes open (used if something takes over the camera).</summary>
        public void Finish()
        {
            if (!IsPlaying) return;
            elapsed = Duration;
            Apply();
            IsPlaying = false;
            Openness = 1f;
        }

        private void LateUpdate()
        {
            if (!IsPlaying || pendingFromLoad) return;
            var state = RoadBackState.Instance;
            if (state != null && (state.IsPaused || state.EndingPlayed)) return;
            if (player != null && player.IsOnWreckBonnet) { Finish(); return; }

            elapsed += Time.deltaTime;
            Apply();
            if (elapsed >= Duration)
            {
                IsPlaying = false;
                Openness = 1f;
            }
        }

        private void Apply()
        {
            Openness = Eyes(elapsed);
            var cam = player != null ? player.CameraRoot : null;
            if (cam == null) return;

            float standingEye = player.StandingEyeHeight;
            float endPitch = player.CameraPitch;
            if (reduceMotion)
            {
                cam.localPosition = Vector3.up * standingEye;
                cam.localRotation = Quaternion.Euler(endPitch, 0f, 0f);
                return;
            }

            float eye, pitch, roll;
            if (elapsed < SitUpStart)
            {
                // Lying still; slow breathing lifts the view a little.
                float breath = Mathf.Sin(elapsed * 2.4f) * 0.015f;
                eye = LyingEye + breath; pitch = LyingPitch; roll = LyingRoll;
            }
            else if (elapsed < SitUpEnd)
            {
                float t = Ease((elapsed - SitUpStart) / (SitUpEnd - SitUpStart));
                eye = Mathf.Lerp(LyingEye, SittingEye, t);
                pitch = Mathf.Lerp(LyingPitch, SittingPitch, t);
                roll = Mathf.Lerp(LyingRoll, SittingRoll, t);
            }
            else
            {
                // Push up off the sand: a short dip, then up to full height with a last sway.
                float t = Mathf.Clamp01((elapsed - SitUpEnd) / (StandEnd - SitUpEnd));
                float dip = Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI) * 0.12f;
                float e = Ease(t);
                eye = Mathf.Lerp(SittingEye, standingEye, e) - dip;
                pitch = Mathf.Lerp(SittingPitch, endPitch, e) + Mathf.Sin(t * Mathf.PI) * 6f;
                roll = Mathf.Lerp(SittingRoll, 0f, e) - Mathf.Sin(t * Mathf.PI * 2f) * 2.5f * (1f - t);
            }
            cam.localPosition = Vector3.up * eye;
            cam.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        private static float Eyes(float time)
        {
            if (time <= EyeKeys[0].x) return EyeKeys[0].y;
            for (int i = 1; i < EyeKeys.Length; i++)
            {
                if (time > EyeKeys[i].x) continue;
                float t = Mathf.InverseLerp(EyeKeys[i - 1].x, EyeKeys[i].x, time);
                return Mathf.Lerp(EyeKeys[i - 1].y, EyeKeys[i].y, Mathf.SmoothStep(0f, 1f, t));
            }
            return 1f;
        }
    }
}
