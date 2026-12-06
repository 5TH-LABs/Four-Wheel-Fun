using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Base class for all E-interactable objects in the Road Back graybox.
    /// </summary>
    public abstract class RoadBackInteractable : MonoBehaviour
    {
        [SerializeField] private string promptText = "Interact";
        [SerializeField] private float maxUseDistance = 2.4f;

        public virtual string Prompt => promptText;
        public virtual bool CanInteract => isActiveAndEnabled;
        public float MaxUseDistance => maxUseDistance;

        public abstract void Interact(RoadBackPlayerController player);

        protected void SetPrompt(string value)
        {
            promptText = value;
        }
    }
}
