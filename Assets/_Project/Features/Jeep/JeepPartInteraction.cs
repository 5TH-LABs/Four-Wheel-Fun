using FWF.RoadBack;
using UnityEngine;

namespace FWF.Jeep
{
    [RequireComponent(typeof(Collider))]
    public sealed class JeepPartInteraction : RoadBackInteractable
    {
        public enum PartAction { TakeBattery, FitBattery, RemoveRadio }

        /// <summary>The station battery exists in loop one, the tarp battery in loop two.</summary>
        public enum LoopFilter { Both, FirstLoopOnly, LastSignalOnly }

        [SerializeField] private PartAction action;
        [SerializeField] private LoopFilter loops = LoopFilter.Both;
        [SerializeField] private GameObject partVisual;
        [SerializeField] private Light cabLight;
        [SerializeField] private GameObject powerIndicator;
        [SerializeField] private RoadBackFieldKit fieldKit;

        public const string BatteryModelName = "CarBatteryModel";
        public const string BatteryGlowName = "BatteryGlow";
        private const float BatteryWidth = 0.46f;
        private const float TarpPeek = 0.42f;

        private RoadBackState state;
        private Light hoodCueLight;
        public PartAction Action => action;
        public bool CabLit => cabLight != null && cabLight.enabled;
        public bool RadioPowered => powerIndicator != null && powerIndicator.activeSelf;

        private bool InThisLoop => loops == LoopFilter.Both ||
            (loops == LoopFilter.LastSignalOnly) == RoadBackState.IsLastSignalLoop;

        private void Start()
        {
            state = RoadBackState.Instance;
            MountBatteryModel();
            if (fieldKit == null && action == PartAction.RemoveRadio)
                fieldKit = FindAnyObjectByType<RoadBackFieldKit>();

            // RB-17: Hide the outdoor teal tarp mesh on the indoor Loop 1 station battery so no stray slab stays in the Radio Room.
            if (action == PartAction.TakeBattery && loops == LoopFilter.FirstLoopOnly)
            {
                HideIndoorTarpMesh();
            }

            // RB-23: Widen the Jeep front-hood battery fitting collider so players can reach it cleanly from the front or either roadside,
            // and add a subtle warm amber under-hood inspection glow while the player is carrying the battery.
            if (action == PartAction.FitBattery)
            {
                EnsureAccessibleHoodBay();
            }

            if (state != null) state.StateChanged += RefreshOnPartsChange;
            RefreshVisuals();
        }

        private void HideIndoorTarpMesh()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (partVisual != null && (r.transform == partVisual.transform || r.transform.IsChildOf(partVisual.transform)))
                    continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("tarp") || n.Contains("sheet") || n.Contains("cover") || n.Contains("slab") || n.Contains("cloth"))
                    r.gameObject.SetActive(false);
            }
            if (transform.parent != null && transform.parent.name.IndexOf("Station Battery", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreach (var r in transform.parent.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (partVisual != null && (r.transform == partVisual.transform || r.transform.IsChildOf(partVisual.transform)))
                        continue;
                    if (r.name.IndexOf("tarp", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        r.gameObject.SetActive(false);
                }
            }
        }

        private void EnsureAccessibleHoodBay()
        {
            // Center the trigger across the entire Jeep front nose/hood apron so both road sides & front hit it cleanly.
            transform.localPosition = new Vector3(0f, 0.96f, 1.55f);
            if (GetComponent<Collider>() is BoxCollider box)
            {
                box.center = Vector3.zero;
                box.size = new Vector3(
                    Mathf.Max(box.size.x, 2.35f),
                    Mathf.Max(box.size.y, 1.35f),
                    Mathf.Max(box.size.z, 1.85f));
            }

            var cueObj = new GameObject("HoodBatteryFitGlow");
            cueObj.transform.SetParent(transform, false);
            cueObj.transform.localPosition = new Vector3(0f, 0.35f, 0.2f);
            hoodCueLight = cueObj.AddComponent<Light>();
            hoodCueLight.type = LightType.Point;
            hoodCueLight.color = new Color(1f, 0.68f, 0.24f);
            hoodCueLight.intensity = 2.4f;
            hoodCueLight.range = 4.2f;
            hoodCueLight.shadows = LightShadows.None;
            hoodCueLight.enabled = false;
        }

        // The prefabs hold a plain box where a battery lies: swap its mesh for the workbench's battery model.
        private void MountBatteryModel()
        {
            if (action == PartAction.RemoveRadio || partVisual == null) return;
            var box = partVisual.GetComponent<MeshRenderer>();
            var prefab = RoadBackPropVisuals.LoadPropPrefab("CarBatteryAndClamps");
            if (box == null || prefab == null) return;

            // The mount cancels the box's uneven scale, so the model keeps its proportions.
            var mount = new GameObject(BatteryModelName).transform;
            mount.SetParent(partVisual.transform, false);
            Vector3 size = partVisual.transform.localScale;
            mount.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);

            var model = Instantiate(prefab, mount);
            RoadBackPropVisuals.ApplyPbrMaterials(model);
            // The workbench case is near black, which vanishes on wet road at night: paint the pickup yellow.
            var paint = RoadBackPropVisuals.GetEmissiveMaterial("PickupBatteryCase",
                new Color(0.80f, 0.58f, 0.08f), new Color(0.22f, 0.15f, 0.01f), 0.45f);
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
                if (part.name.Contains("Battery_Case")) part.sharedMaterial = paint;

            // Measured from the meshes, because the box may still be inactive (renderer bounds are empty then).
            var bounds = MeshBounds(mount, model);
            float scale = BatteryWidth / Mathf.Max(bounds.size.x, bounds.size.z, 0.001f);
            model.transform.localScale *= scale;
            model.transform.localPosition *= scale;
            bounds = MeshBounds(mount, model);
            // Centred where the box was, resting on the same surface.
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y + size.y * 0.5f, bounds.center.z);
            box.enabled = false;

            // A small warm glint so the pickup reads from across the room. It hides with the battery.
            var glow = new GameObject(BatteryGlowName).AddComponent<Light>();
            glow.transform.SetParent(mount, false);
            glow.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.74f, 0.32f);
            glow.range = 1.6f;
            glow.intensity = 0.9f;

            // Only the shore battery was left under a tarp: slide it out far enough to be seen.
            if (loops == LoopFilter.LastSignalOnly)
                mount.localPosition = new Vector3(0f, 0f, -TarpPeek / size.z);
            // In the radio room the tarp would just hide it.
            if (loops != LoopFilter.FirstLoopOnly) return;
            foreach (var part in GetComponentsInChildren<Renderer>(true))
                if (part.name.StartsWith("Tarp")) part.enabled = false;
        }

        private static Bounds MeshBounds(Transform space, GameObject model)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh.bounds;
                var matrix = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mesh.center + Vector3.Scale(mesh.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var point = matrix.MultiplyPoint3x4(corner);
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        private void OnDestroy()
        {
            if (state != null) state.StateChanged -= RefreshOnPartsChange;
        }

        public override string Prompt => action switch
        {
            PartAction.TakeBattery => RoadBackState.IsLastSignalLoop ? "Take spare battery" : "Take car battery",
            PartAction.FitBattery => "Fit battery under Jeep hood",
            _ => "Unbolt Jeep cab radio"
        };

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract || state == null || !InThisLoop) return false;
                return action switch
                {
                    PartAction.TakeBattery => state.CanTakeJeepBattery,
                    PartAction.FitBattery => state.CanFitJeepBattery,
                    _ => state.CanRemoveJeepRadio
                };
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            switch (action)
            {
                case PartAction.TakeBattery:
                    if (state.TryTakeJeepBattery())
                    {
                        RoadBackAudio.Instance?.PlayEquip();
                        var takeHud = FindAnyObjectByType<RoadBackHUD>();
                        if (takeHud != null)
                        {
                            takeHud.ShowToast(RoadBackState.IsLastSignalLoop
                                ? "Spare battery added to Field Kit. Fit it under the Jeep hood."
                                : "Car battery added to Field Kit. Take it down to the Jeep wreck.", 4.2f);
                        }
                        state.AddCaption(RoadBackState.IsLastSignalLoop
                            ? "[Spare battery added to Field Kit.]"
                            : "[Car battery added to Field Kit.]");
                    }
                    break;
                case PartAction.FitBattery:
                    if (player != null)
                    {
                        var hud = FindAnyObjectByType<RoadBackHUD>();
                        if (hud != null)
                        {
                            hud.OpenJeepBatteryWiring(transform.position, CompleteFitBattery);
                            return;
                        }
                    }
                    CompleteFitBattery();
                    break;
                case PartAction.RemoveRadio:
                    if (player != null)
                    {
                        var hud = FindAnyObjectByType<RoadBackHUD>();
                        if (hud != null)
                        {
                            hud.OpenJeepRadioBolts(transform.position, CompleteRemoveRadio);
                            return;
                        }
                    }
                    CompleteRemoveRadio();
                    break;
            }
        }

        private void CompleteFitBattery()
        {
            if (state != null && state.TryFitJeepBattery())
            {
                RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);
                state.AddCaption("[The cab lights come on. The radio crackles to life.]");
            }
        }

        private void CompleteRemoveRadio()
        {
            if (state != null && state.TryRemoveJeepRadio(fieldKit))
            {
                RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);
                state.AddCaption("[Jeep radio recovered. It can receive the handset calls.]");
            }
        }

        private void RefreshOnPartsChange(string change)
        {
            if (change == nameof(RoadBackState.JeepParts)) RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            if (state == null) return;
            bool here = InThisLoop;
            bool fitted = here && state.JeepParts >= JeepPartsStage.BatteryFitted;
            bool removed = state.HasJeepRadio;
            if (cabLight != null) cabLight.enabled = fitted;
            if (hoodCueLight != null) hoodCueLight.enabled = here && action == PartAction.FitBattery && state.CanFitJeepBattery;
            if (powerIndicator != null) powerIndicator.SetActive(fitted && !removed);
            if (partVisual != null)
            {
                bool visible = action switch
                {
                    PartAction.TakeBattery => here && state.JeepParts == JeepPartsStage.NoBattery,
                    PartAction.FitBattery => fitted,
                    _ => !removed
                };
                partVisual.SetActive(visible);
            }
        }
    }
}
