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

        public bool YardOpen { get; private set; }
        public bool DispatchSelected { get; private set; }
        public string CircuitStatus => !YardOpen ? "Open faulted yard breaker" :
            !DispatchSelected ? "Select Dispatch feed" : "Dispatch ready";

        private void Start()
        {
            if (!installedFuseVisual || !installedCableVisual) return;
            AddControl(installedFuseVisual, GeneratorInteractKind.YardBreaker, "YARD FAULT");
            AddControl(installedCableVisual, GeneratorInteractKind.RouteSelector, "DISPATCH FEED");
        }

        private void AddControl(GameObject slot, GeneratorInteractKind kind, string label)
        {
            var control = EncounterFixture.Part(transform, label, PrimitiveType.Cube,
                slot.transform.position + new Vector3(0f, 0.44f, 0.05f), new Vector3(0.36f, 0.25f, 0.18f),
                slot.GetComponent<Renderer>().sharedMaterial, true);
            control.AddComponent<GeneratorSlotInteractable>().Configure(this, kind);
            var plate = new GameObject(label).AddComponent<TextMesh>();
            plate.transform.SetParent(transform, false);
            plate.transform.position = control.transform.position + new Vector3(0f, 0.24f, 0.12f);
            // The panel face, its slots and the player all sit on the +Z side, so the
            // label must face +Z (TextMesh default) rather than into the housing.
            plate.transform.rotation = Quaternion.identity;
            plate.text = label.Replace(" ", "\n");
            plate.anchor = TextAnchor.MiddleCenter;
            plate.characterSize = 0.025f;
            plate.fontSize = 32;
            plate.alignment = TextAlignment.Center;
        }

        public void ToggleCircuit(GeneratorInteractKind kind)
        {
            var state = RoadBackState.Instance;
            if (!state || state.GeneratorRunning || state.RadioRoomLatched) return;
            if (kind == GeneratorInteractKind.YardBreaker) YardOpen = !YardOpen;
            else if (kind == GeneratorInteractKind.RouteSelector) DispatchSelected = !DispatchSelected;
            state.AddCaption(CircuitStatus);
            UpdateStatusLamp(state);
        }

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
                if (hud != null) hud.ShowToast("Missing Fuse: it is in one of the crates back at camp.");
                return;
            }

            if (state.InstallFuse())
            {
                if (installedFuseVisual != null) installedFuseVisual.SetActive(true);
                RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);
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
                RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);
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

            if (!YardOpen || !DispatchSelected)
            {
                var audio = RoadBackAudio.Instance;
                if (audio) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.45f, 8f);
                hud?.ShowToast(CircuitStatus);
                state.AddCaption(CircuitStatus);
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
                generatorAudio.spatialBlend = 1f;
                if (!generatorAudio.isPlaying)
                {
                    generatorAudio.volume = 0f;
                    generatorAudio.Play();
                }
            }

            state.AddCaption("[Generator roaring — radio door lit! Footsteps approaching from the west!]");
            // Noise event (isGeneratorEvent: true) triggers StalkerController.BeginStationChaseApproach once cleanly.
            state.EmitNoise(transform.position, 60f, "Station generator startup", true);
        }

        public void RearmAfterCapture()
        {
            leverPulled = false;
            if (leverPivot != null) leverPivot.localRotation = Quaternion.identity;
            if (radioDoorBeaconLight != null) radioDoorBeaconLight.enabled = false;
            if (pumpRoomExitLight != null) pumpRoomExitLight.enabled = false;
            if (generatorStatusLight != null) generatorStatusLight.color = new Color(0.95f, 0.72f, 0.18f);
        }

        private void Update()
        {
            if (generatorAudio == null || !generatorAudio.isPlaying) return;
            float target = leverPulled ? 0.12f * RoadBackGraphicsSettings.CurrentSfxVolume : 0f;
            generatorAudio.volume = Mathf.MoveTowards(generatorAudio.volume, target, 0.2f * Time.deltaTime);
            if (!leverPulled && generatorAudio.volume == 0f) generatorAudio.Stop();
        }

        private void UpdateStatusLamp(RoadBackState state)
        {
            if (generatorStatusLight == null) return;
            generatorStatusLight.color = state.FuseInstalled && state.CableInstalled && YardOpen && DispatchSelected
                ? new Color(0.95f, 0.72f, 0.18f) : new Color(0.9f, 0.25f, 0.15f);
        }
    }
}
