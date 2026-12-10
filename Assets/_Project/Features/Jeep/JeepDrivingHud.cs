using System;
using FWF.RoadBack;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FWF.Jeep
{
    public sealed class JeepDrivingHud : MonoBehaviour
    {
        [SerializeField] private RoadBackHUD roadBackHud;
        [SerializeField, Min(0.1f)] private float brakeCueSeconds = 1f;

        private RoadBackState state;
        private JeepSpeedometer view;
        private Func<float> readSpeedKmh;
        private bool brakeCue;
        private float brakeCueTime;
        private bool brakeFailed;

        private RoadBackState listening;

        public bool IsDriving => readSpeedKmh != null;
        public bool BrakeFailed => brakeFailed;

        /// <summary>Shows the speedometer for a speed source. Only the rail drive advances the crash.</summary>
        public void BeginDrive(Func<float> speedKmh)
        {
            EndDrive();
            state = RoadBackState.Instance;
            if (roadBackHud == null) roadBackHud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null || roadBackHud == null || speedKmh == null || !isActiveAndEnabled) return;

            view ??= new JeepSpeedometer();
            view.SetBrake(false, false, 0f, state.ReduceCameraMotion);
            view.SetSpeed(speedKmh(), true);
            roadBackHud.AttachJeepDriveOverlay(view);
            readSpeedKmh = speedKmh;
            state.SetJeepDriving(true);
            state.EndingTriggered += EndDrive;
            state.CheckpointRestored += EndDrive;
            state.Died += EndDrive;
        }

        // The rail drive only talks to RoadBackState, so the overlay follows the state.
        private void Start()
        {
            listening = RoadBackState.Instance;
            if (listening != null) listening.StateChanged += FollowDrive;
        }

        private void OnDestroy()
        {
            if (listening != null) listening.StateChanged -= FollowDrive;
        }

        private void FollowDrive(string change)
        {
            if (change == nameof(RoadBackState.JeepBrakesFailed)) ShowBrakeCue();
            if (change != nameof(RoadBackState.JeepDriving)) return;
            if (!listening.JeepDriving) EndDrive();
            else if (!IsDriving) BeginDrive(() => listening.JeepSpeedKmh);
        }

        public void ShowBrakeCue()
        {
            if (!IsDriving || brakeCue || brakeFailed) return;
            brakeCue = true;
            view.SetBrake(true, false, 0f, state != null && state.ReduceCameraMotion);
        }

        public void EndDrive()
        {
            if (!IsDriving) return;
            readSpeedKmh = null;
            brakeCue = false;
            brakeFailed = false;
            brakeCueTime = 0f;
            view.RemoveFromHierarchy();

            if (state == null) return;
            state.SetJeepDriving(false);
            state.EndingTriggered -= EndDrive;
            state.CheckpointRestored -= EndDrive;
            state.Died -= EndDrive;
        }

        private void Update()
        {
            if (!IsDriving || state == null || state.IsPaused) return;

            if (brakeCue && !brakeFailed)
            {
                brakeCueTime += Time.deltaTime;
                if (Keyboard.current?.spaceKey.wasPressedThisFrame == true || brakeCueTime >= brakeCueSeconds)
                {
                    brakeFailed = true;
                    brakeCueTime = 0f;
                }
            }

            if (brakeFailed)
            {
                brakeCueTime += Time.deltaTime;
                float pedal = state.ReduceCameraMotion ? 1f : Mathf.Clamp01(brakeCueTime / 0.15f);
                view.SetBrake(false, true, pedal, state.ReduceCameraMotion);
            }

            view.SetSpeed(readSpeedKmh(), state.ReduceCameraMotion);
        }

        private void OnDisable() => EndDrive();
    }
}
