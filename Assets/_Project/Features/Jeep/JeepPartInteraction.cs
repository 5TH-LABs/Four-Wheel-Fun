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

        private RoadBackState state;
        public PartAction Action => action;
        public bool CabLit => cabLight != null && cabLight.enabled;
        public bool RadioPowered => powerIndicator != null && powerIndicator.activeSelf;

        private bool InThisLoop => loops == LoopFilter.Both ||
            (loops == LoopFilter.LastSignalOnly) == RoadBackState.IsLastSignalLoop;

        private void Start()
        {
            state = RoadBackState.Instance;
            if (fieldKit == null && action == PartAction.RemoveRadio)
                fieldKit = FindAnyObjectByType<RoadBackFieldKit>();
            if (state != null) state.StateChanged += RefreshOnPartsChange;
            RefreshVisuals();
        }

        private void OnDestroy()
        {
            if (state != null) state.StateChanged -= RefreshOnPartsChange;
        }

        public override string Prompt => action switch
        {
            PartAction.TakeBattery => RoadBackState.IsLastSignalLoop ? "Take spare battery" : "Take the car battery",
            PartAction.FitBattery => "Fit the battery",
            _ => "Remove the Jeep radio"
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
                        state.AddCaption(RoadBackState.IsLastSignalLoop
                            ? "[Spare battery picked up.]"
                            : "[Car battery, heavy and cold. The wreck on the shore road is the only car on the island.]");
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
