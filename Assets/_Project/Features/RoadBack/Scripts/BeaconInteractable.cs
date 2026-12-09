namespace FWF.RoadBack
{
    /// <summary>The distress beacon at the top of the signal tower.</summary>
    public class BeaconInteractable : RoadBackInteractable
    {
        public override string Prompt => "Light the beacon";

        public override bool CanInteract => base.CanInteract && RoadBackState.Instance != null &&
            RoadBackState.Instance.CanLightBeacon;

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (state == null || !state.TransmitToMainland()) return;
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.7f);
            state.AddCaption("You  ·  \"Mayday. Station Three. Small boat off the north reef. Don't let it steer for the cliff lights.\"", 6f);
        }
    }
}
