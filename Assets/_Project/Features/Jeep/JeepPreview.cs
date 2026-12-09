#if UNITY_EDITOR
using FWF.RoadBack;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.Jeep
{
    // Only the Jeep test scene has this component. F6 starts or clears the demonstration.
    [DefaultExecutionOrder(-100)]
    public sealed class JeepPreview : MonoBehaviour
    {
        [SerializeField] private JeepDrivingHud drivingHud;
        private float elapsed;
        private bool cueSent;
        private float SpeedKmh => Mathf.Lerp(22f, 135f, elapsed / 12f);

        private void Awake()
        {
            if (RoadBackHUD.SkipFrontEnd) return; // Test Runner supplies its own story flags.
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
        }

        public void StartDrive()
        {
            elapsed = 0f;
            cueSent = false;
            drivingHud.BeginDrive(() => SpeedKmh);
            RoadBackState.Instance.AddCaption("[The engine climbs in pitch.]", 4f);
        }

        private void Update()
        {
            if (Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                if (drivingHud.IsDriving) drivingHud.EndDrive();
                else StartDrive();
            }

            if (!drivingHud.IsDriving) return;
            elapsed += Time.deltaTime;
            if (!cueSent && elapsed >= 5f)
            {
                cueSent = true;
                drivingHud.ShowBrakeCue();
                RoadBackState.Instance.AddCaption("[The road tightens ahead.]", 5f);
            }
            if (elapsed >= 12f)
            {
                drivingHud.EndDrive();
                RoadBackState.Instance.AddCaption("[Test drive ended. Press F6 to drive again.]");
            }
        }
    }
}
#endif
