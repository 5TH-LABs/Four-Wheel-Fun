namespace FWF.RoadBack
{
    /// <summary>One relay switch of the tower puzzle.</summary>
    public class TowerRelaySwitch : RoadBackInteractable
    {
        private TowerRelayPuzzle puzzle;
        private int index;

        public void Configure(TowerRelayPuzzle owner, int switchIndex)
        {
            puzzle = owner;
            index = switchIndex;
            SetPrompt($"Throw relay {switchIndex + 1}");
        }

        public override bool CanInteract => base.CanInteract && puzzle != null && !puzzle.Solved;

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            puzzle.Flip(index);
            transform.localRotation = transform.localRotation * UnityEngine.Quaternion.Euler(0f, 0f, 180f);
        }
    }
}
