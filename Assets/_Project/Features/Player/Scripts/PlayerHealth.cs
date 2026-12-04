using UnityEngine;
using FWF.Core;

namespace FWF.Player
{
    /// <summary>
    /// Two hits (GDD 7.3): the first heals after resting at a lit fire, the second puts the player down,
    /// who then wakes beside the last fire visited. Creatures call Hit through IDamageable.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController), typeof(Rigidbody))]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] private PlayerTuning tuning;

        FirstPersonController controller;
        PlayerControls controls;
        Rigidbody body;
        Vector3 wakeAt;
        int hits;
        float rested;
        float downFor;

        public bool IsWounded => hits > 0;
        public bool IsDown { get; private set; }

        void Awake()
        {
            controller = GetComponent<FirstPersonController>();
            controls = GetComponent<PlayerControls>();
            body = GetComponent<Rigidbody>();
            wakeAt = transform.position; // until a fire is visited
        }

        public void Hit()
        {
            if (IsDown || !isActiveAndEnabled) return;
            hits++;
            rested = 0f;
            var events = GameState.Instance != null ? GameState.Instance.Events : null;
            if (hits < tuning.hitsToDown)
            {
                events?.RaisePlayerHit();
                return;
            }
            IsDown = true;
            downFor = 0f;
            Hold();
            events?.RaisePlayerDowned();
        }

        void Update()
        {
            if (IsDown)
            {
                Hold();
                downFor += Time.deltaTime;
                if (downFor >= tuning.respawnSeconds) Wake();
                return;
            }

            var fire = Checkpoint.LitAt(transform.position);
            if (fire == null)
            {
                rested = 0f;
                return;
            }
            wakeAt = fire.WakePosition;
            if (hits == 0) return;
            rested += Time.deltaTime;
            if (rested >= tuning.healSeconds) hits = 0;
        }

        void Hold()
        {
            controller.playerCanMove = false;
            body.linearVelocity = new Vector3(0f, body.linearVelocity.y, 0f);
        }

        void Wake()
        {
            body.linearVelocity = Vector3.zero;
            body.position = wakeAt;
            transform.position = wakeAt;
            hits = 0;
            rested = 0f;
            IsDown = false;
            controller.playerCanMove = controls == null || controls.Focused;
        }
    }
}
