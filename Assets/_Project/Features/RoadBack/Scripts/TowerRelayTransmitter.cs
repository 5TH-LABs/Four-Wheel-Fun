namespace FWF.RoadBack
{
    /// <summary>The transmitter box beside the relays: sends the mayday to the mainland once all three lamps are lit.</summary>
    public class TowerRelayTransmitter : RoadBackInteractable
    {
        private TowerRelayPuzzle puzzle;

        public void Configure(TowerRelayPuzzle owner)
        {
            puzzle = owner;
            SetPrompt("Send the mayday to the mainland");
        }

        public override bool CanInteract => base.CanInteract && puzzle != null && puzzle.Solved &&
            RoadBackState.Instance != null && !RoadBackState.Instance.EndingPlayed;

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (!CanInteract || !state.TransmitToMainland()) return;
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.7f);
            state.AddCaption("You  ·  \"Mayday. Station Three. Small boat off the north reef. Don't let it steer for the cliff lights.\"", 6f);
        }
    }
}
