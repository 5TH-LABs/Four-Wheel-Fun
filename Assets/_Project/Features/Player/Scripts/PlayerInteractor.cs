using UnityEngine;
using UnityEngine.InputSystem;
using FWF.Core;

namespace FWF.Player
{
    /// <summary>
    /// Looks ahead from the camera and uses what it finds with E or gamepad A, tap or hold (GDD 5, 6).
    /// The HUD listens to GameEvents.InteractionChanged for the prompt and the hold bar.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerInteractor : MonoBehaviour
    {
        // A resumed browser tab must not finish a hold in a single frame.
        const float LongestStep = 0.1f;

        [SerializeField] private PlayerTuning tuning;

        /// <summary>Same as holding E; for tests and on-screen buttons.</summary>
        [System.NonSerialized] public bool externalInteract;

        readonly InteractHighlight highlight = new InteractHighlight();
        FirstPersonController controller;
        PlayerHealth health;
        Collider seen;
        IInteractable target;
        IInteractable found;
        bool wasDown;
        bool holding;
        bool focused = true;
        float held;
        string shownPrompt;
        float shownProgress;

        void Awake()
        {
            controller = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            bool down = externalInteract
                || (Keyboard.current != null && Keyboard.current.eKey.isPressed)
                || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
            bool pressed = down && !wasDown;
            wasDown = down;

            bool able = focused && Time.timeScale > 0f && (health == null || !health.IsDown);
            var next = able ? Look() : null;
            if (next != target)
            {
                target = next;
                StopHolding();
            }

            if (!down) StopHolding();
            if (target != null && pressed)
            {
                if (target.HoldSeconds <= 0f) target.Interact();
                else holding = true;
            }

            float progress = 0f;
            if (target != null && holding)
            {
                held += Mathf.Min(Time.deltaTime, LongestStep);
                progress = Mathf.Clamp01(held / target.HoldSeconds);
                if (progress >= 1f)
                {
                    StopHolding(); // E has to be pressed again for another go
                    progress = 0f;
                    target.Interact();
                }
            }

            // Using it may have removed it or switched it off.
            if (!Usable(target)) target = null;
            highlight.Show(target as Component);
            Show(target != null ? target.Prompt : null, target != null ? progress : 0f);
        }

        void OnDisable()
        {
            target = null;
            seen = null;
            wasDown = false;
            StopHolding();
            highlight.Show(null);
            Show(null, 0f);
        }

        void OnApplicationFocus(bool hasFocus) => focused = hasFocus;

        IInteractable Look()
        {
            var eye = controller.playerCamera.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, tuning.interactReach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                seen = null;
                return null;
            }

            // Search the hit object only when it changes, or when what was found there has gone.
            if (hit.collider != seen || (found != null && !Alive(found)))
            {
                seen = hit.collider;
                found = seen.GetComponentInParent<IInteractable>();
            }
            return Usable(found) ? found : null;
        }

        // A destroyed component is not null through its interface, so ask Unity.
        static bool Alive(IInteractable item) => item is Object unityObject ? unityObject != null : item != null;

        static bool Usable(IInteractable item) =>
            Alive(item) && (!(item is Behaviour behaviour) || behaviour.isActiveAndEnabled) && item.CanInteract;

        void StopHolding()
        {
            holding = false;
            held = 0f;
        }

        void Show(string prompt, float progress)
        {
            if (prompt == shownPrompt && Mathf.Approximately(progress, shownProgress)) return;
            shownPrompt = prompt;
            shownProgress = progress;
            if (GameState.Instance != null) GameState.Instance.Events.RaiseInteractionChanged(prompt, progress);
        }
    }
}
