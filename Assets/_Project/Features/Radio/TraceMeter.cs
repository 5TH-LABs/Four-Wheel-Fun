using System;
using UnityEngine;

namespace FWF.Radio
{
    [Flags]
    public enum TraceStep
    {
        None = 0,
        Broken = 1,
        Partial = 2,
        Warning = 4,
        Triggered = 8
    }

    public sealed class TraceMeter
    {
        private readonly RadioTuning tuning;
        private float offSeconds;
        private float warningRemaining;

        public TraceMeter(RadioTuning tuning) => this.tuning = tuning;

        public float Value { get; private set; }
        public bool IsPending => warningRemaining > 0f;
        public void SetValue(float value) => Value = Mathf.Clamp(value, 0f, 100f);

        public void Reset()
        {
            Value = 0f;
            warningRemaining = 0f;
            offSeconds = 0f;
        }

        public TraceStep Advance(float seconds, bool powered, float strength, float threshold)
        {
            if (seconds <= 0f) return TraceStep.None;

            float previousOffSeconds = offSeconds;
            offSeconds = powered ? 0f : offSeconds + seconds;

            // Once the warning starts, the scan has committed. Hold the meter until it resolves.
            if (IsPending)
            {
                warningRemaining = Mathf.Max(0f, warningRemaining - seconds);
                if (IsPending) return TraceStep.None;
                Value = 40f;
                return TraceStep.Triggered;
            }

            if (!powered)
            {
                float draining = Mathf.Max(0f, offSeconds - tuning.DrainDelay)
                    - Mathf.Max(0f, previousOffSeconds - tuning.DrainDelay);
                Value = Mathf.Max(0f, Value - tuning.DrainRate * draining);
                return TraceStep.None;
            }

            float before = Value;
            Value = Mathf.Min(threshold, Value + (tuning.BaseTraceRate + tuning.SignalTraceRate * Mathf.Clamp01(strength)) * seconds);
            TraceStep result = TraceStep.None;
            if (before < 25f && Value >= 25f) result |= TraceStep.Broken;
            if (before < 50f && Value >= 50f) result |= TraceStep.Partial;
            if (Value >= threshold)
            {
                warningRemaining = tuning.WarningDuration;
                result |= TraceStep.Warning;
            }
            return result;
        }
    }
}
