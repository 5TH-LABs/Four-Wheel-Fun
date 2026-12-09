using System.Collections;
using FWF.RoadBack;
using UnityEngine;
using UnityEngine.UI;

namespace FWF.Jeep
{
    /// <summary>Engine note, impact, headlights left shining out to sea, fade to black, then the ending.</summary>
    public class JeepCrashFx : MonoBehaviour
    {
        [Tooltip("Optional: where the wreck's nose should point when it stops (out to sea).")]
        [SerializeField] private Transform seaLookTarget;
        [Tooltip("Seconds the wreck sits with its lights on before the fade.")]
        [SerializeField] private float holdOnWreck = 2.2f;
        [SerializeField] private float fadeSeconds = 1f;

        private Transform jeep;
        private const float EngineVolume = 0.8f;
        private AudioSource engine;
        private GameObject fadeRoot;
        private Image black;

        public void Configure(Transform sea, float hold, float fade)
        {
            seaLookTarget = sea;
            holdOnWreck = hold;
            fadeSeconds = fade;
        }

        public void BeginDrive(Transform target)
        {
            jeep = target;
            // Only a bare model gets our headlights, and only once.
            if (jeep.GetComponentInChildren<Light>() == null)
            {
                AddHeadlight(-0.7f);
                AddHeadlight(0.7f);
            }
            var audio = RoadBackAudio.Instance;
            if (audio == null) return;
            if (engine == null) engine = jeep.gameObject.AddComponent<AudioSource>();
            engine.clip = audio.TruckIdleLoop;
            engine.loop = true;
            engine.volume = EngineVolume * RoadBackAudio.SfxVolume;
            engine.Play();
        }

        public void SetEngine(float kmh)
        {
            if (engine != null) engine.pitch = 0.9f + kmh / 100f;
        }

        public void StopEngine()
        {
            if (engine != null) engine.Stop();
        }

        public void Crash(JeepChaseCamera chase, RoadBackState state, Vector3 homePosition, Quaternion homeRotation) =>
            StartCoroutine(CrashRoutine(chase, state, homePosition, homeRotation));

        private void Update()
        {
            // AudioSources ignore timeScale, so the engine has to be paused by hand.
            if (engine == null) return;
            engine.volume = EngineVolume * RoadBackAudio.SfxVolume;
            var state = RoadBackState.Instance;
            if (state != null && state.IsPaused) engine.Pause();
            else engine.UnPause();
        }

        private IEnumerator CrashRoutine(JeepChaseCamera chase, RoadBackState state, Vector3 homePosition, Quaternion homeRotation)
        {
            if (engine != null) engine.Stop();
            var audio = RoadBackAudio.Instance;
            if (audio != null)
            {
                audio.PlayUi(audio.GateSlamClip, 1f, 0.6f);
                audio.PlayUi(audio.DoorThudClip, 1f, 0.5f);
                audio.PlayUi(audio.BranchSnapClip, 0.8f, 0.7f);
            }
            chase.Shake(0.6f, 0.35f);

            // It stops exactly where the wreck was found, nose to the sea, lights still on.
            jeep.SetPositionAndRotation(homePosition, homeRotation);

            yield return new WaitForSeconds(holdOnWreck);

            yield return Fade(0f, 1f, fadeSeconds);

            // Remove our black before the ending, so it cannot cover the twist card.
            Destroy(fadeRoot);
            state.NotifyJeepCrashed();
        }

        /// <summary>Fades the black overlay on scaled time. A fade to clear removes it.</summary>
        public IEnumerator Fade(float from, float to, float seconds)
        {
            if (fadeRoot == null) CreateFade();
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            black.color = new Color(0f, 0f, 0f, to);
            if (to > 0f) yield break;
            Destroy(fadeRoot);
            fadeRoot = null;
            black = null;
        }

        private void AddHeadlight(float side)
        {
            var lamp = new GameObject("Headlight").AddComponent<Light>();
            lamp.transform.SetParent(jeep, false);
            lamp.transform.localPosition = new Vector3(side, 1f, 2.1f);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 55f;
            lamp.range = 45f;
            lamp.intensity = 60f;
            lamp.color = new Color(1f, 0.93f, 0.75f);
        }

        private void CreateFade()
        {
            fadeRoot = new GameObject("JeepFade", typeof(Canvas));
            var canvas = fadeRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            black = new GameObject("Black").AddComponent<Image>();
            black.transform.SetParent(fadeRoot.transform, false);
            black.rectTransform.anchorMin = Vector2.zero;
            black.rectTransform.anchorMax = Vector2.one;
            black.rectTransform.sizeDelta = Vector2.zero;
        }
    }
}
