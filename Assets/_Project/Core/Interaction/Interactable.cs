using UnityEngine;
using UnityEngine.Events;

namespace FWF.Core
{
    /// <summary>
    /// Ready-made "press or hold E" object (GDD 13.1): levers, parts, notes. Needs a collider the player
    /// can look at. Wire what happens to the Interacted event in the Inspector.
    /// </summary>
    public class Interactable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Use";
        [Tooltip("Seconds E must be held. 0 means a single tap.")]
        [SerializeField, Min(0f)] private float holdSeconds;
        [SerializeField] private bool available = true;
        [SerializeField] private UnityEvent interacted = new UnityEvent();

        public string Prompt => prompt;
        public float HoldSeconds => holdSeconds;
        public bool CanInteract => available && isActiveAndEnabled;
        public UnityEvent Interacted => interacted;

        /// <summary>For objects built from code.</summary>
        public void Configure(string newPrompt, float newHoldSeconds)
        {
            prompt = newPrompt;
            holdSeconds = Mathf.Max(0f, newHoldSeconds);
        }

        public void SetAvailable(bool value) => available = value;

        public void Interact()
        {
            if (CanInteract) interacted.Invoke();
        }
    }
}
