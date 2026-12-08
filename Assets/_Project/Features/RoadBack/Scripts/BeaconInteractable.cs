namespace FWF.RoadBack
{
    /// <summary>The distress beacon at the top of the signal tower.</summary>
    public class BeaconInteractable : RoadBackInteractable
    {
        public override string Prompt => "Activate the distress beacon";

        public override bool CanInteract => base.CanInteract && RoadBackState.Instance != null &&
            RoadBackState.Instance.SosAcknowledged && !RoadBackState.Instance.BeaconActivated &&
            !RoadBackState.RescueLoopCompleted; // last-signal loop: the beacon stays dark

        public override void Interact(RoadBackPlayerController player)
        {
            if (RoadBackState.Instance == null || !RoadBackState.Instance.ActivateBeacon()) return;
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.7f);
        }
    }
}
