using System;
using UnityEngine;

namespace FWF.Core
{
    /// <summary>
    /// The one place features talk to each other. Get it from GameState.Instance.Events.
    /// Subscribe in OnEnable, unsubscribe in OnDisable, and send with the Raise methods.
    /// </summary>
    public class GameEvents
    {
        public event Action<NoiseEvent> NoiseEmitted;
        public event Action<float> TraceChanged;
        public event Action<Vector3> TraceTriggered;
        public event Action<int> AlertChanged;
        public event Action<CreatureState, Vector3> CreatureStateChanged;
        public event Action<string> PartCollected;
        public event Action<MessageRequest> MessageRequested;
        public event Action PlayerHit;
        public event Action PlayerDowned;
        public event Action GameWon;
        /// <summary>Prompt of the object the player can use (null when none) and hold progress from 0 to 1.</summary>
        public event Action<string, float> InteractionChanged;

        public void RaiseNoise(NoiseEvent noise) => NoiseEmitted?.Invoke(noise);
        public void RaiseTraceChanged(float trace) => TraceChanged?.Invoke(trace);
        public void RaiseTraceTriggered(Vector3 position) => TraceTriggered?.Invoke(position);
        public void RaiseAlertChanged(int level) => AlertChanged?.Invoke(level);
        public void RaiseCreatureStateChanged(CreatureState state, Vector3 position) => CreatureStateChanged?.Invoke(state, position);
        public void RaisePartCollected(string partId) => PartCollected?.Invoke(partId);
        public void RaiseMessageRequested(MessageRequest message) => MessageRequested?.Invoke(message);
        public void RaisePlayerHit() => PlayerHit?.Invoke();
        public void RaisePlayerDowned() => PlayerDowned?.Invoke();
        public void RaiseGameWon() => GameWon?.Invoke();
        public void RaiseInteractionChanged(string prompt, float holdProgress) => InteractionChanged?.Invoke(prompt, holdProgress);
    }
}
