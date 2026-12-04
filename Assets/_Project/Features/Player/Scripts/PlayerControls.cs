using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.Player
{
    /// <summary>
    /// What the controller does not handle itself: gamepad (GDD 6; the left stick already works),
    /// stopping when the window loses focus, and no looking around while paused.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController), typeof(Rigidbody))]
    public class PlayerControls : MonoBehaviour
    {
        [SerializeField] private PlayerTuning tuning;

        FirstPersonController controller;
        PlayerHealth health;
        Rigidbody body;
        bool focused = true;
        bool stickSprint;

        /// <summary>False while the window is in the background.</summary>
        public bool Focused => focused;

        void Awake()
        {
            controller = GetComponent<FirstPersonController>();
            body = GetComponent<Rigidbody>();
            health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            controller.cameraCanMove = focused && Time.timeScale > 0f;

            var pad = Gamepad.current;
            if (pad == null || !controller.cameraCanMove)
            {
                SetStickSprint(false);
                return;
            }

            Vector2 look = pad.rightStick.ReadValue() * (tuning.stickLookSpeed * Time.deltaTime);
            if (look != Vector2.zero) controller.AddLook(look.x, -look.y);

            // L3 starts a sprint that lasts until the stick is released.
            if (pad.leftStickButton.wasPressedThisFrame) SetStickSprint(true);
            if (pad.leftStick.ReadValue() == Vector2.zero) SetStickSprint(false);

            if (pad.buttonEast.wasPressedThisFrame) controller.Crouch();
        }

        // Writes only on a change, so other users of externalSprint are left alone.
        void SetStickSprint(bool on)
        {
            if (on == stickSprint) return;
            stickSprint = on;
            controller.externalSprint = on;
        }

        void LateUpdate()
        {
            // Also covers the frame in which the game is paused.
            if (Time.timeScale == 0f) controller.cameraCanMove = false;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            controller.playerCanMove = hasFocus && (health == null || !health.IsDown);
            controller.cameraCanMove = hasFocus && Time.timeScale > 0f;
            if (!hasFocus) body.linearVelocity = new Vector3(0f, body.linearVelocity.y, 0f);
        }
    }
}
