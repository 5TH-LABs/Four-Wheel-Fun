namespace FWF.Core
{
    /// <summary>Anything the player can use with E: parts, dials, levers, notes.</summary>
    public interface IInteractable
    {
        /// <summary>Short text shown to the player, for example "Take coil".</summary>
        string Prompt { get; }

        /// <summary>Seconds E must be held. 0 means a single tap.</summary>
        float HoldSeconds { get; }

        /// <summary>False hides the prompt and blocks interaction.</summary>
        bool CanInteract { get; }

        void Interact();
    }
}
