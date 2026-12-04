using UnityEngine;

namespace FWF.Player
{
    /// <summary>Player numbers (GDD 5, 6). Edit the asset, not the code.</summary>
    [CreateAssetMenu(menuName = "FWF/Player Tuning", fileName = "PlayerTuning")]
    public class PlayerTuning : ScriptableObject
    {
        [Header("Speed (m/s)")]
        [Min(0.1f)] public float walkSpeed = 4f;
        [Min(0.1f)] public float sprintSpeed = 6.5f;
        [Min(0.1f)] public float crouchSpeed = 2f;
        [Tooltip("Seconds to reach full sprint speed.")]
        [Min(0.02f)] public float accelerationSeconds = 0.15f;

        [Header("Stamina (seconds)")]
        [Min(0.1f)] public float sprintSeconds = 5f;
        [Min(0.1f)] public float refillSeconds = 8f;
        [Tooltip("Pause before sprinting again after running out.")]
        [Min(0f)] public float exhaustedSeconds = 1.5f;

        [Header("View")]
        [Range(60f, 90f)] public float fieldOfView = 70f;
        [Range(40f, 89f)] public float maxLookAngle = 80f;
        [Tooltip("Right stick turn speed in degrees per second.")]
        public float stickLookSpeed = 150f;

        [Header("Health (GDD 7.3)")]
        [Min(1)] public int hitsToDown = 2;
        [Tooltip("Seconds at a lit fire that heal a wound.")]
        [Min(0f)] public float healSeconds = 5f;
        [Tooltip("Seconds from going down to waking at the fire. Under 5.")]
        [Range(0.5f, 4.5f)] public float respawnSeconds = 3f;

        [Header("Interaction")]
        [Tooltip("How far the player can use things, from the camera (m).")]
        [Min(0.5f)] public float interactReach = 2.5f;

        [Header("Noise radius (m)")]
        public float crouchNoise = 3f;
        public float walkNoise = 8f;
        public float sprintNoise = 18f;
        [Tooltip("Seconds between noises while moving.")]
        [Min(0.1f)] public float noiseInterval = 0.5f;
    }
}
