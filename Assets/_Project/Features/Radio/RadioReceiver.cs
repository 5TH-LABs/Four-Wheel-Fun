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

        private TraceMeter trace;
        private float threshold;

        public bool Powered { get; private set; }
        public float Strength { get; private set; }
        public float Trace => trace.Value;
        public bool IsTracePending => trace.IsPending;
        public int Alert { get; private set; }

        private void Awake()
        {
            if (listener == null) listener = transform;
            trace = new TraceMeter(tuning);
            threshold = tuning.RollThreshold();
        }

        private void Update()
        {
            if (!Application.isFocused || Time.timeScale <= 0f) return;
            if (Keyboard.current?.qKey.wasPressedThisFrame == true
                || Mouse.current?.rightButton.wasPressedThisFrame == true
                || Gamepad.current?.leftTrigger.wasPressedThisFrame == true)
                SetPowered(!Powered);
            Advance(Time.deltaTime);
        }

        public void SetPowered(bool powered)
        {
            Powered = powered;
            if (!powered) Strength = 0f;
        }

        public void ResetTrial()
        {
            SetPowered(false);
            trace.Reset();
            threshold = tuning.RollThreshold();
            Alert = 0;
            var events = GameState.Instance?.Events;
            events?.RaiseTraceChanged(0f);
            events?.RaiseAlertChanged(0);
        }

        public void Advance(float seconds)
        {
            Strength = Powered && source != null && source is ISignalSource available && available.IsAvailable
                ? MeasureSignal(listener.position, listener.forward, available.Position, tuning.Range)
                : 0f;

            float before = trace.Value;
            TraceStep step = trace.Advance(seconds, Powered, Strength, threshold);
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
            int previousAlert = Alert;
            Alert = Mathf.Min(Alert + 1, 3);
            if (Alert != previousAlert) events?.RaiseAlertChanged(Alert);
            Vector2 error = Random.insideUnitCircle * tuning.InvestigationRadius;
            Vector3 position = listener.position + new Vector3(error.x, 0f, error.y);
            events?.RaiseTraceTriggered(position);
        }

        public static float MeasureSignal(Vector3 position, Vector3 forward, Vector3 target, float range)
        {
            Vector3 offset = target - position;
            float strength = Mathf.Clamp01(1f - offset.magnitude / range);
            return Vector3.Dot(offset, forward) < 0f ? strength * 0.5f : strength;
        }
    }
}
