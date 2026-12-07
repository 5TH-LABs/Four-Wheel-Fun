using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Station yard repair panel & generator at (131,8,59) / (133,8,61).
    /// Installs Fuse and Cable in either order, enables Lever, lights the Radio Room door,
    /// saves the Generator checkpoint, and sends the loud sound event that triggers the Stalker chase.
    /// </summary>
    public class GeneratorPanelController : MonoBehaviour
    {
        [SerializeField] private GameObject installedFuseVisual;
        [SerializeField] private GameObject installedCableVisual;
        [SerializeField] private Transform leverPivot;
        [SerializeField] private Light generatorStatusLight;
        [SerializeField] private Light radioDoorBeaconLight;
        [SerializeField] private Light pumpRoomExitLight;
        [SerializeField] private AudioSource generatorAudio;

        private bool leverPulled;

        public bool IsRunning => leverPulled;

        public void Configure(
            GameObject fuseVisual,
            GameObject cableVisual,
            Transform lever,
            Light genLight,
            Light radioBeacon,
            Light pumpExitLight,
            AudioSource genAudio)
        {
            installedFuseVisual = fuseVisual;
            installedCableVisual = cableVisual;
            leverPivot = lever;
            generatorStatusLight = genLight;
            radioDoorBeaconLight = radioBeacon;
            pumpRoomExitLight = pumpExitLight;
            generatorAudio = genAudio;

            if (installedFuseVisual != null) installedFuseVisual.SetActive(false);
            if (installedCableVisual != null) installedCableVisual.SetActive(false);
            if (generatorStatusLight != null) generatorStatusLight.color = new Color(0.9f, 0.25f, 0.15f);
            if (radioDoorBeaconLight != null) radioDoorBeaconLight.enabled = false;
        }

        public void TryInstallFuse()
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null) return;

            if (state.FuseInstalled)
            {
                if (hud != null) hud.ShowToast("Fuse installed.");
                return;
            }

            if (!state.FuseCollected)
            {
                if (hud != null) hud.ShowToast("Missing Fuse — match the broken-circle crate back at Camp.");
                return;
            }

            if (state.InstallFuse())
            {
                if (installedFuseVisual != null) installedFuseVisual.SetActive(true);
                if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.7f, 16f);
                if (hud != null) hud.ShowToast("Fuse installed.");
                UpdateStatusLamp(state);
            }
        }

        public void TryInstallCable()
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null) return;

            if (state.CableInstalled)
            {
                if (hud != null) hud.ShowToast("Power cable connected.");
                return;
            }

            if (!state.CableCollected)
            {
                if (hud != null) hud.ShowToast("Missing Power Cable — collect the reel at the Cable Shed across the ravine.");
                return;
            }

            if (state.InstallCable())
            {
                if (installedCableVisual != null) installedCableVisual.SetActive(true);
                if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.7f, 16f, 0.85f);
                if (hud != null) hud.ShowToast("Power cable connected.");
                UpdateStatusLamp(state);
            }
        }

        public void TryPullLever()
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null) return;

            if (state.RadioRoomLatched)
            {
                if (hud != null) hud.ShowToast("Generator is already powering the radio room.");
                return;
            }

            if (!state.FuseInstalled || !state.CableInstalled)
            {
                if (hud != null) hud.ShowToast("Install both the Fuse and Power Cable before starting the generator.");
                return;
            }

            if (!state.StartGenerator()) return;

            leverPulled = true;
            if (leverPivot != null) leverPivot.localRotation = Quaternion.Euler(52f, 0f, 0f);
            if (generatorStatusLight != null) generatorStatusLight.color = new Color(0.25f, 0.92f, 0.42f);
            if (radioDoorBeaconLight != null) radioDoorBeaconLight.enabled = true;
            if (pumpRoomExitLight != null) pumpRoomExitLight.enabled = true;

            if (generatorAudio != null && RoadBackAudio.Instance != null)
            {
                generatorAudio.clip = RoadBackAudio.Instance.GeneratorLoop;
                generatorAudio.loop = true;
                generatorAudio.volume = 0.65f;
                generatorAudio.Play();
            }

            state.AddCaption("[Generator roaring — radio door lit! Footsteps approaching from the west!]");
            // Noise event (isGeneratorEvent: true) triggers StalkerController.BeginStationChaseApproach once cleanly.
            state.EmitNoise(transform.position, 60f, "Station generator startup", true);
        }

        public void RearmAfterCapture()
        {
            leverPulled = false;
            if (leverPivot != null) leverPivot.localRotation = Quaternion.identity;
            if (generatorAudio != null && generatorAudio.isPlaying) generatorAudio.Stop();
            if (radioDoorBeaconLight != null) radioDoorBeaconLight.enabled = false;
            if (pumpRoomExitLight != null) pumpRoomExitLight.enabled = false;
            if (generatorStatusLight != null) generatorStatusLight.color = new Color(0.95f, 0.72f, 0.18f);
        }

        private void UpdateStatusLamp(RoadBackState state)
        {
            if (generatorStatusLight == null) return;
            if (state.FuseInstalled && state.CableInstalled)
            {
                generatorStatusLight.color = new Color(0.95f, 0.72f, 0.18f);
            }
        }
    }
}
