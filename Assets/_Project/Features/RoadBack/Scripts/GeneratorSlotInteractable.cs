using UnityEngine;

namespace FWF.RoadBack
{
    public enum GeneratorInteractKind
    {
        FuseSlot,
        CableSocket,
        StartLever,
        YardBreaker,
        RouteSelector,
        BreakerBoard
    }

    /// <summary>
    /// Individual E-interactable slot or lever wired to GeneratorPanelController.
    /// </summary>
    public class GeneratorSlotInteractable : RoadBackInteractable
    {
        [SerializeField] private GeneratorPanelController panel;
        [SerializeField] private GeneratorInteractKind kind;

        public GeneratorInteractKind Kind => kind;

        public void Configure(GeneratorPanelController controller, GeneratorInteractKind interactKind)
        {
            panel = controller;
            kind = interactKind;
        }

        public override string Prompt
        {
            get
            {
                var state = RoadBackState.Instance;
                switch (kind)
                {
                    case GeneratorInteractKind.FuseSlot:
                        if (state != null && state.FuseInstalled) return "Fuse installed";
                        return state != null && state.FuseCollected ? "Install Fuse" : "Fuse Slot (needs Camp Fuse)";
                    case GeneratorInteractKind.CableSocket:
                        if (state != null && state.CableInstalled) return "Power cable connected";
                        return state != null && state.CableCollected ? "Connect Power Cable" : "Cable Socket (needs Shed Cable)";
                    case GeneratorInteractKind.YardBreaker:
                        if (panel == null) return "Yard breaker";
                        return panel.YardOpen ? "Yard breaker OPEN (close)" : "Yard FAULT (open breaker)";
                    case GeneratorInteractKind.RouteSelector:
                        if (panel == null) return "Feed selector";
                        return panel.DispatchSelected ? "Dispatch feed active (switch to yard)" : "Yard feed active (switch to Dispatch)";
                    case GeneratorInteractKind.BreakerBoard:
                        if (panel == null) return "Load breaker panel";
                        return panel.Breakers.IsBalanced
                            ? $"Load balanced ({panel.Breakers.CurrentAmps}A / {GeneratorBreakerLogic.TargetAmps}A)"
                            : $"Balance Load Panel ({panel.Breakers.CurrentAmps}A / {GeneratorBreakerLogic.TargetAmps}A)";
                    default:
                        if (state != null && state.GeneratorRunning) return "Generator running";
                        if (state != null && state.FuseInstalled && state.CableInstalled) return "Pull Lever: Start Generator";
                        return "Generator Lever (install Fuse & Cable first)";
                }
            }
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract || panel == null) return false;
                var state = RoadBackState.Instance;
                if (state == null) return true;
                if (kind == GeneratorInteractKind.FuseSlot && state.FuseInstalled) return false;
                if (kind == GeneratorInteractKind.CableSocket && state.CableInstalled) return false;
                if ((kind == GeneratorInteractKind.YardBreaker || kind == GeneratorInteractKind.RouteSelector || kind == GeneratorInteractKind.BreakerBoard)
                    && (state.GeneratorRunning || state.RadioRoomLatched)) return false;
                if (kind == GeneratorInteractKind.StartLever && state.GeneratorRunning) return false;
                return true;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (panel == null) return;
            switch (kind)
            {
                case GeneratorInteractKind.FuseSlot:
                    panel.TryInstallFuse();
                    break;
                case GeneratorInteractKind.CableSocket:
                    panel.TryInstallCable();
                    break;
                case GeneratorInteractKind.YardBreaker:
                case GeneratorInteractKind.RouteSelector:
                    panel.ToggleCircuit(kind);
                    break;
                case GeneratorInteractKind.BreakerBoard:
                    panel.OpenBreakerBoard();
                    break;
                case GeneratorInteractKind.StartLever:
                    panel.TryPullLever();
                    break;
            }
        }
    }
}
