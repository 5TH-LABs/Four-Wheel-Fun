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
        public GeneratorBreakerLogic Breakers { get; } = new GeneratorBreakerLogic();

        // In-world weathered 3D GeneratorBreakerBox.fbx visuals synced live on the station panel
        private GameObject worldBreakerBox;
        private Transform worldAmmeterNeedle;
        private Transform worldYardBreaker;
        private Transform worldDispatchBreaker;
        private readonly Transform[] worldLoadBreakers = new Transform[5];
        private Quaternion worldAmmeterBaseRot = Quaternion.identity;
        private Quaternion worldYardBaseRot = Quaternion.identity;
        private Quaternion worldDispatchBaseRot = Quaternion.identity;
        private readonly Quaternion[] worldLoadBaseRots = new Quaternion[5];
        private Quaternion worldStartBaseRot = Quaternion.identity;
        private readonly Renderer[] worldLoadLamps = new Renderer[5];
        private Renderer worldYardLamp;
        private Renderer worldDispatchLamp;
        private Transform worldStartLever;
        private float worldAmmeterDeg = 56f;

        public bool YardOpen { get; private set; }
        public bool DispatchSelected { get; private set; }
        public string CircuitStatus => !YardOpen ? "Open faulted yard breaker" :
            !DispatchSelected ? "Select Dispatch feed" :
            !Breakers.IsBalanced ? $"Balance dispatch load to {GeneratorBreakerLogic.TargetAmps}A (now {Breakers.CurrentAmps}A)" :
            "Dispatch ready";

        private void Start()
        {
            if (!installedFuseVisual || !installedCableVisual) return;
            AddControl(installedFuseVisual, GeneratorInteractKind.YardBreaker, "YARD FAULT");
            AddControl(installedCableVisual, GeneratorInteractKind.RouteSelector, "DISPATCH FEED");
            AddControl(installedFuseVisual, GeneratorInteractKind.BreakerBoard, "LOAD 12A", new Vector3(0.45f, 0.86f, 0.05f));
            FixCircuitPlateWorldLabel();
            Mount3DBreakerCabinet();
        }

        /// <summary>Orients the scene's CIRCUIT PLATE label so it reads left-to-right from the +Z pump yard and adds an opaque backplate (M-9).</summary>
        private static void FixCircuitPlateWorldLabel()
        {
            foreach (var tm in FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            {
                if (tm == null || string.IsNullOrEmpty(tm.text)) continue;
                if (string.Equals(tm.text.Trim(), "CIRCUIT PLATE", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (Vector3.Dot(-tm.transform.forward, Vector3.forward) < 0.5f)
                        tm.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    AttachLabelBackplate(tm.transform, new Vector3(1.10f, 0.20f, 0.015f));
                }
            }
        }

        private static void AttachLabelBackplate(Transform labelTransform, Vector3 size)
        {
            if (labelTransform == null || labelTransform.Find("OpaqueBackplate") != null) return;
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "OpaqueBackplate";
            Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(labelTransform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.014f);
            back.transform.localRotation = Quaternion.identity;
            back.transform.localScale = size;
            var r = back.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = RoadBackPropVisuals.DarkMetalMat;
        }

        private void Mount3DBreakerCabinet()
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("GeneratorBreakerBox");
            if (prefab == null || installedFuseVisual == null) return;

            worldBreakerBox = Instantiate(prefab, transform);
            worldBreakerBox.name = "GeneratorBreakerBox3D";
            RoadBackPropVisuals.ApplyPbrMaterials(worldBreakerBox);

            // Mount cleanly above the fuse/cable slots facing +Z (toward player in pump yard!)
            worldBreakerBox.transform.position = installedFuseVisual.transform.position + new Vector3(0.45f, 0.86f, 0.14f);
            worldBreakerBox.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            worldBreakerBox.transform.localScale = Vector3.one * 0.92f;

            worldAmmeterNeedle = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Ammeter_Needle");
            worldYardBreaker = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Breaker_YardFault");
            worldDispatchBreaker = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Breaker_DispatchRoute");
            worldYardLamp = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Lamp_YardFault")?.GetComponent<Renderer>();
            worldDispatchLamp = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Lamp_DispatchRoute")?.GetComponent<Renderer>();
            worldStartLever = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Start_Lever_Handle");

            if (worldAmmeterNeedle != null) worldAmmeterBaseRot = worldAmmeterNeedle.localRotation;
            if (worldYardBreaker != null) worldYardBaseRot = worldYardBreaker.localRotation;
            if (worldDispatchBreaker != null) worldDispatchBaseRot = worldDispatchBreaker.localRotation;
            if (worldStartLever != null) worldStartBaseRot = worldStartLever.localRotation;

            string[] loadNames = { "Load_2A", "Load_3A", "Load_4A", "Load_5A", "Load_7A" };
            for (int i = 0; i < loadNames.Length; i++)
            {
                worldLoadBreakers[i] = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Breaker_" + loadNames[i]);
                worldLoadBaseRots[i] = worldLoadBreakers[i] != null ? worldLoadBreakers[i].localRotation : Quaternion.identity;
                worldLoadLamps[i] = RoadBackPropVisuals.FindChildDeep(worldBreakerBox.transform, "Lamp_" + loadNames[i])?.GetComponent<Renderer>();
            }
            SyncWorldBreakerBox(instant: true);
        }

        private void SyncWorldBreakerBox(bool instant)
        {
            if (worldBreakerBox == null) return;
            float targetDeg = Mathf.Lerp(56f, -56f, Mathf.Clamp(Breakers.CurrentAmps, 0, 20) / 20f);
            worldAmmeterDeg = instant ? targetDeg : Mathf.Lerp(worldAmmeterDeg, targetDeg, Time.deltaTime * 10f);
            if (worldAmmeterNeedle != null) worldAmmeterNeedle.localRotation = Quaternion.Euler(0f, 0f, worldAmmeterDeg) * worldAmmeterBaseRot;

            ApplyWorldToggle(worldYardBreaker, worldYardBaseRot, worldYardLamp, YardOpen, false);
            ApplyWorldToggle(worldDispatchBreaker, worldDispatchBaseRot, worldDispatchLamp, DispatchSelected, false);
            for (int i = 0; i < worldLoadBreakers.Length && i < Breakers.Count; i++)
            {
                ApplyWorldToggle(worldLoadBreakers[i], worldLoadBaseRots[i], worldLoadLamps[i], Breakers.IsOn(i), Breakers.Spec(i).IsShorted);
            }
            if (worldStartLever != null)
            {
                worldStartLever.localRotation = Quaternion.Euler(leverPulled ? 52f : 0f, 0f, 0f) * worldStartBaseRot;
            }
        }

        private static void ApplyWorldToggle(Transform lever, Quaternion baseRot, Renderer lamp, bool on, bool isShorted)
        {
            if (lever != null) lever.localRotation = Quaternion.Euler(on ? -34f : 34f, 0f, 0f) * baseRot;
            if (lamp != null)
            {
                if (isShorted)
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.95f, 0.14f, 0.10f), new Color(1f, 0.16f, 0.10f) * 1.6f);
                else if (on)
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.28f, 0.92f, 0.42f), new Color(0.25f, 0.95f, 0.38f) * 2.0f);
                else
                    RoadBackPropVisuals.SetRendererGlow(lamp, new Color(0.14f, 0.12f, 0.10f), Color.black);
            }
        }

        private void AddControl(GameObject slot, GeneratorInteractKind kind, string label, Vector3? customOffset = null)
        {
            var offset = customOffset ?? new Vector3(0f, 0.44f, 0.05f);
            // RB-13: Distinct dark industrial switch housing + protruding metallic toggle stalk + circular indicator lamp
            // so players can tell controls from status lights at a glance!
            var control = EncounterFixture.Part(transform, label, PrimitiveType.Cube,
                slot.transform.position + offset, new Vector3(0.36f, 0.24f, 0.14f),
                RoadBackPropVisuals.DarkMetalMat, true);
            control.AddComponent<GeneratorSlotInteractable>().Configure(this, kind);

            // Protruding metallic toggle switch stalk on the front (+Z) face
            var stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stalk.name = label + "_ToggleStalk";
            Destroy(stalk.GetComponent<Collider>());
            stalk.transform.SetParent(control.transform, false);
            stalk.transform.localPosition = new Vector3(0f, -0.08f, 0.72f);
            stalk.transform.localRotation = Quaternion.Euler(58f, 0f, 0f);
            stalk.transform.localScale = new Vector3(0.14f, 0.52f, 0.24f);
            var sr = stalk.GetComponent<Renderer>();
            if (sr != null) sr.sharedMaterial = RoadBackPropVisuals.BrassMat;

            // Circular indicator lens recessed above the stalk (visually distinct from rectangular housing)
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = label + "_IndicatorLens";
            Destroy(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(control.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 0.30f, 0.56f);
            lamp.transform.localScale = new Vector3(0.18f, 0.24f, 0.18f);
            var lr = lamp.GetComponent<Renderer>();
            if (lr != null) lr.sharedMaterial = slot.GetComponent<Renderer>().sharedMaterial;

            var plate = new GameObject(label).AddComponent<TextMesh>();
            plate.transform.SetParent(transform, false);
            plate.transform.position = control.transform.position + new Vector3(0f, 0.24f, 0.12f);
            // Unity TextMesh reads left-to-right from its -Z side, so rotate 180 deg Y so -forward faces +Z (pump yard player side)
            // and mount an opaque dark steel backplate behind it so reverse text never bleeds through (M-9).
            plate.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            plate.text = label.Replace(" ", "\n");
            plate.anchor = TextAnchor.MiddleCenter;
            plate.characterSize = 0.025f;
            plate.fontSize = 32;
            plate.alignment = TextAlignment.Center;
            AttachLabelBackplate(plate.transform, new Vector3(0.46f, 0.22f, 0.014f));
        }

        public void OpenBreakerBoard()
        {
            var state = RoadBackState.Instance;
            if (!state || state.GeneratorRunning || state.RadioRoomLatched) return;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            hud?.OpenGeneratorBreakerPanel(this);
        }

        public BreakerToggleResult ToggleLoadBreaker(int index)
        {
            var state = RoadBackState.Instance;
            var result = Breakers.Toggle(index);
            var audio = RoadBackAudio.Instance;
            if (result == BreakerToggleResult.ShortedTrip || result == BreakerToggleResult.OverloadTrip)
            {
                Vector3 sparkOrigin = worldBreakerBox != null ? worldBreakerBox.transform.position : transform.position + Vector3.up * 0.8f;
                RoadBackPropVisuals.SpawnSparks(sparkOrigin, new Color(0.42f, 0.78f, 1.0f), 26, 2.8f, 0.016f);
                if (audio != null)
                {
                    audio.PlayAtPoint(audio.GateSlamClip, transform.position, 0.9f, 24f, 1.4f);
                    audio.PlayAtPoint(audio.TinTagRattleClip, transform.position, 0.85f, 24f, 0.7f);
                }
                string msg = result == BreakerToggleResult.ShortedTrip
                    ? "[ARC! Shorted relay breaker tripped the entire board!]"
                    : "[OVERLOAD (>12A)! Main breaker tripped loudly!]";
                state?.AddCaption(msg, 3.5f);
                state?.EmitNoise(transform.position, 35f, "Generator breaker arc");
            }
            else
            {
                if (audio != null) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.55f, 10f, result == BreakerToggleResult.Ready ? 1.25f : 0.95f);
                if (result == BreakerToggleResult.Ready)
                    state?.AddCaption("[Load balanced at 12A. Dispatch bus ready!]", 3.0f);
            }
            UpdateStatusLamp(state);
            SyncGeneratorObjective(state);
            return result;
        }

        public void ToggleCircuit(GeneratorInteractKind kind)
        {
            var state = RoadBackState.Instance;
            if (!state || state.GeneratorRunning || state.RadioRoomLatched) return;
            if (kind == GeneratorInteractKind.YardBreaker) YardOpen = !YardOpen;
            else if (kind == GeneratorInteractKind.RouteSelector) DispatchSelected = !DispatchSelected;
            state.AddCaption(CircuitStatus);
            UpdateStatusLamp(state);
            SyncGeneratorObjective(state);
        }

        private void SyncGeneratorObjective(RoadBackState state)
        {
            if (state == null || state.GeneratorRunning || state.RadioRoomLatched || RoadBackState.IsLastSignalLoop) return;
            if (!state.FuseInstalled || !state.CableInstalled) return;
            // RB-12: Clear step-by-step generator progression instead of one vague broad line.
            if (!YardOpen)
                state.SetObjective("Generator: open Yard Fault breaker.");
            else if (!DispatchSelected)
                state.SetObjective("Generator: switch feed to Dispatch.");
            else if (!Breakers.IsBalanced)
                state.SetObjective($"Generator: balance load to {GeneratorBreakerLogic.TargetAmps}A ({Breakers.CurrentAmps}A).");
            else
                state.SetObjective("Generator ready! Pull the start lever.");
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
                if (hud != null) hud.ShowToast("Missing Power Cable. Collect the reel at the Cable Shed across the ravine.");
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

            if (!YardOpen || !DispatchSelected || !Breakers.IsBalanced)
            {
                var audio = RoadBackAudio.Instance;
                if (audio) audio.PlayAtPoint(audio.DoorLatchClip, transform.position, 0.45f, 8f);
                hud?.ShowToast(CircuitStatus);
                state.AddCaption(CircuitStatus);
                if (YardOpen && DispatchSelected && !Breakers.IsBalanced)
                    hud?.OpenGeneratorBreakerPanel(this);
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

            state.AddCaption("[Generator roaring! Radio door lit, footsteps approaching from the west.]");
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
            SyncWorldBreakerBox(instant: false);
            if (generatorAudio == null || !generatorAudio.isPlaying) return;
            float target = leverPulled ? 0.12f * RoadBackGraphicsSettings.CurrentSfxVolume : 0f;
            generatorAudio.volume = Mathf.MoveTowards(generatorAudio.volume, target, 0.2f * Time.deltaTime);
            if (!leverPulled && generatorAudio.volume == 0f) generatorAudio.Stop();
        }

        private void UpdateStatusLamp(RoadBackState state)
        {
            if (generatorStatusLight == null || state == null) return;
            generatorStatusLight.color = state.FuseInstalled && state.CableInstalled && YardOpen && DispatchSelected && Breakers.IsBalanced
                ? new Color(0.95f, 0.72f, 0.18f) : new Color(0.9f, 0.25f, 0.15f);
        }
    }
}
