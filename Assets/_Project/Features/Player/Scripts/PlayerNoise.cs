using UnityEngine;
using FWF.Core;

namespace FWF.Player
{
    /// <summary>Tells creatures how loud the player is while moving (GDD 5).</summary>
    [RequireComponent(typeof(FirstPersonController), typeof(Rigidbody))]
    public class PlayerNoise : MonoBehaviour
    {
        const float MovingSpeed = 0.5f; // slower than this counts as standing still

        [SerializeField] private PlayerTuning tuning;

        FirstPersonController controller;
        Rigidbody body;
        float wait;

        void Awake()
        {
            controller = GetComponent<FirstPersonController>();
            body = GetComponent<Rigidbody>();
        }

        void Update()
        {
            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < MovingSpeed * MovingSpeed)
            {
                wait = 0f;
                return;
            }

            wait -= Time.deltaTime;
            if (wait > 0f || GameState.Instance == null) return;
            wait = tuning.noiseInterval;

            float radius = controller.IsCrouched ? tuning.crouchNoise
                : controller.IsSprinting ? tuning.sprintNoise
                : tuning.walkNoise;
            GameState.Instance.Events.RaiseNoise(new NoiseEvent(transform.position, radius));
        }
    }
}
