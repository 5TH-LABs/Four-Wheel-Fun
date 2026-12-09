using FWF.RoadBack;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FWF.Jeep
{
    /// <summary>Swaps the first-person camera for a third-person camera that follows the Jeep.</summary>
    public class JeepChaseCamera : MonoBehaviour
    {
        [SerializeField] private float distance = 7.5f;
        [SerializeField] private float height = 3f;
        [SerializeField] private float followSharpness = 6f;
        [SerializeField] private float fieldOfViewKick = 12f;

        private Camera chaseCamera;
        private Camera playerCamera;
        private Transform target;
        private Vector3 smoothed;
        private float baseFieldOfView = 70f;
        private float shakeTime;
        private float shakeSize;

        public Camera Camera => chaseCamera;

        public void Begin(Transform jeep)
        {
            target = jeep;
            var player = FindAnyObjectByType<RoadBackPlayerController>();
            Camera source = player != null ? player.PlayerCamera : Camera.main;
            playerCamera = source;

            chaseCamera = new GameObject("JeepChaseCamera").AddComponent<Camera>();
            if (source != null)
            {
                chaseCamera.CopyFrom(source);
                chaseCamera.GetUniversalAdditionalCameraData().renderPostProcessing =
                    source.GetUniversalAdditionalCameraData().renderPostProcessing;
                source.enabled = false;
                if (source.TryGetComponent(out AudioListener old)) old.enabled = false;
            }
            chaseCamera.tag = "MainCamera";
            chaseCamera.gameObject.AddComponent<AudioListener>();
            baseFieldOfView = chaseCamera.fieldOfView;
            smoothed = Goal();
            Place();
        }

        /// <summary>Gives the first-person view back and removes the chase camera.</summary>
        public void End()
        {
            if (chaseCamera != null) Destroy(chaseCamera.gameObject);
            chaseCamera = null;
            target = null;
            if (playerCamera == null) return;
            playerCamera.enabled = true;
            if (playerCamera.TryGetComponent(out AudioListener listener)) listener.enabled = true;
        }

        public void Shake(float duration, float size)
        {
            var state = RoadBackState.Instance;
            if (state != null && state.ReduceCameraMotion) return;
            shakeTime = duration;
            shakeSize = size;
        }

        private Vector3 Goal()
        {
            Vector3 back = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
            return target.position - back * distance + Vector3.up * height;
        }

        private void LateUpdate()
        {
            if (chaseCamera == null || target == null || Time.deltaTime <= 0f) return;
            var state = RoadBackState.Instance;
            bool calm = state != null && state.ReduceCameraMotion;
            smoothed = calm ? Goal() : Vector3.Lerp(smoothed, Goal(), 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
            float kick = calm || state == null ? 0f : fieldOfViewKick * Mathf.Clamp01(state.JeepSpeedKmh / 110f);
            chaseCamera.fieldOfView = baseFieldOfView + kick;
            Place();
        }

        private void Place()
        {
            Transform cam = chaseCamera.transform;
            cam.position = smoothed;
            cam.LookAt(target.position + Vector3.up * 1.2f);
            if (shakeTime <= 0f) return;
            shakeTime -= Time.deltaTime;
            cam.position += Random.insideUnitSphere * shakeSize;
        }
    }
}
