using UnityEngine;

namespace FWF.Player
{
    /// <summary>Copies PlayerTuning into the first-person controller before the controller wakes up.</summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerSetup : MonoBehaviour
    {
        [SerializeField] private PlayerTuning tuning;

        void Awake()
        {
            var controller = GetComponent<FirstPersonController>();

            controller.walkSpeed = tuning.walkSpeed;
            controller.sprintSpeed = tuning.sprintSpeed;
            controller.speedReduction = tuning.crouchSpeed / tuning.walkSpeed;
            // Largest speed change per physics step that still reaches sprint speed in time.
            controller.maxVelocityChange = tuning.sprintSpeed * Time.fixedDeltaTime / tuning.accelerationSeconds;

            controller.unlimitedSprint = false; // the vendor prefab ships with endless sprint
            controller.sprintDuration = tuning.sprintSeconds;
            controller.sprintRefillSeconds = tuning.refillSeconds;
            controller.sprintCooldown = tuning.exhaustedSeconds;

            controller.fov = tuning.fieldOfView;
            controller.sprintFOV = tuning.fieldOfView; // no zoom kick: the controller cannot ease back without zoom
            controller.maxLookAngle = tuning.maxLookAngle;
        }
    }
}
