using FWF.RoadBack;
using UnityEngine;

namespace FWF.Jeep
{
    [RequireComponent(typeof(Collider))]
    public sealed class JeepPartInteraction : RoadBackInteractable
    {
        public enum PartAction { TakeBattery, FitBattery, RemoveRadio }

        [SerializeField] private PartAction action;
        [SerializeField] private GameObject partVisual;
        [SerializeField] private Light cabLight;
        [SerializeField] private GameObject powerIndicator;
        [SerializeField] private RoadBackFieldKit fieldKit;

        private RoadBackState state;
        public PartAction Action => action;
        public bool CabLit => cabLight != null && cabLight.enabled;
        public bool RadioPowered => powerIndicator != null && powerIndicator.activeSelf;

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
            PartAction.TakeBattery => "Take spare battery",
            PartAction.FitBattery => "Fit spare battery",
            _ => "Remove Jeep radio"
        };

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract || state == null || !RoadBackState.IsLastSignalLoop) return false;
                return action switch
                {
                    PartAction.TakeBattery => state.CanTakeJeepBattery,
                    PartAction.FitBattery => state.CanFitJeepBattery,
                    _ => fieldKit != null && state.CanRemoveJeepRadio
                };
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            switch (action)
            {
                case PartAction.TakeBattery:
                    if (state.TryTakeJeepBattery()) state.AddCaption("[Spare battery picked up.]");
                    break;
                case PartAction.FitBattery:
                    if (state.TryFitJeepBattery())
                    {
                        RoadBackAudio.Instance?.PlayEquipmentPlacement(transform.position);
                        state.AddCaption("[The cab lights come on. The radio crackles to life.]");
                    }
                    break;
                case PartAction.RemoveRadio:
                    if (state.TryRemoveJeepRadio(fieldKit)) state.AddCaption("[Jeep radio recovered. It can receive the handset calls.]");
                    break;
            }
        }

        private void RefreshOnPartsChange(string change)
        {
            if (change == nameof(RoadBackState.JeepParts)) RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            bool lastSignal = RoadBackState.IsLastSignalLoop && state != null;
            bool fitted = lastSignal && state.JeepParts >= JeepPartsStage.BatteryFitted;
            bool removed = lastSignal && state.HasJeepRadio;
            if (cabLight != null) cabLight.enabled = fitted;
            if (powerIndicator != null) powerIndicator.SetActive(fitted && !removed);
            if (partVisual != null)
            {
                bool visible = action switch
                {
                    PartAction.TakeBattery => lastSignal && state.CanTakeJeepBattery,
                    PartAction.FitBattery => fitted,
                    _ => lastSignal && !removed
                };
                partVisual.SetActive(visible);
            }
        }
    }
}
