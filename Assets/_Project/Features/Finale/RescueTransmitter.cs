using FWF.Core;
using UnityEngine;
using UnityEngine.Events;

namespace FWF.Finale
{
    public sealed class RescueTransmitter : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform player;
        [SerializeField, Min(0.01f)] private float duration = 90f;
        [SerializeField, Min(0.01f)] private float radius = 10f;
        [SerializeField, Min(0f)] private float noiseRadius = 60f;
        [SerializeField] private UnityEvent<bool> onBroadcastChanged = new UnityEvent<bool>();
        [SerializeField] private UnityEvent onFirstBroadcast = new UnityEvent();
        [SerializeField] private UnityEvent onRespawn = new UnityEvent();
        [SerializeField] private UnityEvent onRescue = new UnityEvent();

        private GameEvents events;
        private bool repaired;
        private bool powerRestored;
        private bool cipherAccepted;
        private bool started;

        public bool IsOn { get; private set; }
        public bool IsComplete { get; private set; }
        public float SentSeconds { get; private set; }
        public float Progress => SentSeconds / duration;
        public bool IsInRange => player != null && (player.position - transform.position).sqrMagnitude <= radius * radius;
        public bool CanInteract => repaired && powerRestored && cipherAccepted && !IsComplete;
        public string Prompt => IsOn ? "Stop transmission" : "Send rescue signal";
        public float HoldSeconds => 0f;
        public UnityEvent<bool> BroadcastChanged => onBroadcastChanged;
        public UnityEvent FirstBroadcast => onFirstBroadcast;
        public UnityEvent Respawn => onRespawn;

        private void OnEnable()
        {
            events = GameState.Instance?.Events;
            if (events != null) events.PlayerDowned += RecoverAfterHit;
        }

        private void OnDisable()
        {
            if (events != null) events.PlayerDowned -= RecoverAfterHit;
            SetBroadcast(false);
        }

        private void Update()
        {
            if (Application.isFocused) Advance(Time.deltaTime);
        }

        public void SetRepaired(bool value)
        {
            repaired = value;
            if (!value) SetBroadcast(false);
        }

        public void SetPowerRestored(bool value)
        {
            powerRestored = value;
            if (!value) SetBroadcast(false);
        }

        public void AuthorizeCipher() => cipherAccepted = true;

        public void Interact()
        {
            if (CanInteract) SetBroadcast(!IsOn);
        }

        public void Advance(float seconds)
        {
            if (!IsOn || !IsInRange || seconds <= 0f) return;
            SentSeconds = Mathf.Min(duration, SentSeconds + seconds);
            if (SentSeconds < duration) return;

            IsComplete = true;
            SetBroadcast(false);
            events?.RaiseMessageRequested(new MessageRequest("We hear you. Rescue is on the way.", MessageLevel.Clear));
            events?.RaiseGameWon();
            onRescue.Invoke();
        }

        private void RecoverAfterHit()
        {
            if (!started || IsComplete) return;
            SetBroadcast(false);
            SentSeconds *= 0.5f;
            onRespawn.Invoke();
        }

        private void SetBroadcast(bool value)
        {
            if (IsOn == value) return;
            IsOn = value;
            if (value)
            {
                if (!started)
                {
                    started = true;
                    onFirstBroadcast.Invoke();
                }
                events?.RaiseNoise(new NoiseEvent(transform.position, noiseRadius));
            }
            onBroadcastChanged.Invoke(value);
        }
    }
}
