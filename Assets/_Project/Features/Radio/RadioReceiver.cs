using FWF.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.Radio
{
    public sealed class RadioReceiver : MonoBehaviour
    {
        [SerializeField] private RadioTuning tuning;
        [SerializeField] private Transform listener;
        [SerializeField] private MonoBehaviour source;
        [SerializeField] private MonoBehaviour[] otherParts;
        [SerializeField] private MonoBehaviour towerSource;
        [SerializeField] private RadioPower power;
        [SerializeField] private bool handleRadioInput = true;

        private TraceMeter trace;
        private float threshold;

        public bool Powered { get; private set; }
        public float Strength { get; private set; }
        public bool IsReady => trace != null;
        public float Trace => trace?.Value ?? 0f;
        public bool IsTracePending => trace?.IsPending ?? false;
        public int Alert { get; private set; }
        public float? RemainingPowerSeconds => power == null ? null : power.RemainingSeconds;

        private void Awake()
        {
            if (listener == null) listener = transform;
            trace = new TraceMeter(tuning);
            threshold = tuning.RollThreshold();
        }

        private void Update()
        {
            if (!Application.isFocused || Time.timeScale <= 0f) return;
            if (handleRadioInput && (Keyboard.current?.qKey.wasPressedThisFrame == true
                || Mouse.current?.rightButton.wasPressedThisFrame == true
                || Gamepad.current?.leftTrigger.wasPressedThisFrame == true))
                SetPowered(!Powered);
            Advance(Time.deltaTime);
        }

        public void SetPowered(bool powered)
        {
            Powered = IsReady && powered && (power == null || power.RemainingSeconds > 0f);
            if (!Powered) Strength = 0f;
        }

        public void ResetTrial()
        {
            if (!IsReady) return;
            SetPowered(false);
            if (power != null) power.ResetCharge();
            trace.Reset();
            threshold = tuning.RollThreshold();
            Alert = 0;
            var events = GameState.Instance?.Events;
            events?.RaiseTraceChanged(0f);
            events?.RaiseAlertChanged(0);
        }

        public void ApplyCipherRejection()
        {
            if (!IsReady) return;
            trace.SetValue(50f);
            GameState.Instance?.Events.RaiseTraceChanged(50f);
            SetAlert(Alert + 1);
        }

        public void SetAlert(int level)
        {
            int previousAlert = Alert;
            Alert = Mathf.Clamp(level, 0, 3);
            if (Alert != previousAlert) GameState.Instance?.Events.RaiseAlertChanged(Alert);
        }

        public void Advance(float seconds)
        {
            if (!IsReady) return;
            ISignalSource target = Powered ? SelectSource(listener.position, source, otherParts, towerSource) : null;
            Strength = target == null ? 0f : MeasureSignal(listener.position, listener.forward, target.Position, tuning.Range);

            if (Powered && power != null)
            {
                float poweredSeconds = power.Consume(seconds);
                AdvanceTrace(poweredSeconds, true);
                if (power.RemainingSeconds <= 0f)
                {
                    SetPowered(false);
                    AdvanceTrace(seconds - poweredSeconds, false);
                }
                return;
            }
            AdvanceTrace(seconds, Powered);
        }

        private void AdvanceTrace(float seconds, bool powered)
        {
            float before = trace.Value;
            TraceStep step = trace.Advance(seconds, powered, Strength, threshold);
            var events = GameState.Instance?.Events;
            if (trace.Value != before) events?.RaiseTraceChanged(trace.Value);
            if ((step & TraceStep.Broken) != 0)
                events?.RaiseMessageRequested(new MessageRequest("S…gnal det…cted", MessageLevel.Broken));
            if ((step & TraceStep.Partial) != 0)
                events?.RaiseMessageRequested(new MessageRequest("…scanning your area…", MessageLevel.Partial));
            if ((step & TraceStep.Warning) != 0)
                events?.RaiseMessageRequested(new MessageRequest("Target located.", MessageLevel.Clear));
            if ((step & TraceStep.Triggered) == 0) return;

            threshold = tuning.RollThreshold();
            SetAlert(Alert + 1);
            Vector2 error = Random.insideUnitCircle * tuning.InvestigationRadius;
            Vector3 position = listener.position + new Vector3(error.x, 0f, error.y);
            events?.RaiseTraceTriggered(position);
        }

        // The relay is the tutorial target. Once it is taken, use proximity to select the next part.
        public static ISignalSource SelectSource(Vector3 position, MonoBehaviour relay,
            MonoBehaviour[] parts, MonoBehaviour tower)
        {
            var first = Available(relay);
            if (first != null) return first;

            ISignalSource nearest = null;
            float closest = float.PositiveInfinity;
            if (parts != null)
            {
                foreach (var entry in parts)
                {
                    var part = Available(entry);
                    if (part == null) continue;
                    float distance = (part.Position - position).sqrMagnitude;
                    if (distance >= closest) continue;
                    closest = distance;
                    nearest = part;
                }
            }
            return nearest ?? Available(tower);
        }

        private static ISignalSource Available(MonoBehaviour candidate) =>
            candidate != null && candidate is ISignalSource s && s.IsAvailable ? s : null;

        public static float MeasureSignal(Vector3 position, Vector3 forward, Vector3 target, float range)
        {
            Vector3 offset = target - position;
            float strength = Mathf.Clamp01(1f - offset.magnitude / range);
            return Vector3.Dot(offset, forward) < 0f ? strength * 0.5f : strength;
        }
    }
}
