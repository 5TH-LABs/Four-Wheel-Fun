namespace FWF.RoadBack
{
    /// <summary>The walkie-talkie found in the camp shelter.</summary>
    public class WalkiePickupInteractable : RoadBackInteractable
    {
        public override string Prompt => "Pick up the walkie-talkie";

        public override void Interact(RoadBackPlayerController player)
        {
            if (RoadBackState.Instance == null) return;
            RoadBackState.Instance.CollectWalkie();
            gameObject.SetActive(false);
        }
    }
}
