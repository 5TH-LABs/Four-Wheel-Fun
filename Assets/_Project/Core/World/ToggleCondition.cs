namespace FWF.Core
{
    /// <summary>A switch: call Toggle from a lever's Interacted event.</summary>
    public class ToggleCondition : Condition
    {
        public void Toggle() => SetMet(!IsMet);
    }
}
