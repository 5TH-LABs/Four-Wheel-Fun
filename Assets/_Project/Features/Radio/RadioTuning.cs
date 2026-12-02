using UnityEngine;

namespace FWF.Radio
{
    public sealed class RadioTuning : ScriptableObject
    {
        [SerializeField, Min(1f)] private float range = 80f;
        [SerializeField, Min(0f)] private float baseTraceRate = 3f;
        [SerializeField, Min(0f)] private float signalTraceRate = 9f;
        [SerializeField, Min(0f)] private float drainDelay = 1f;
        [SerializeField, Min(0f)] private float drainRate = 10f;
        [SerializeField, Min(0.01f)] private float warningDuration = 2f;
        [SerializeField, Range(51f, 100f)] private float minThreshold = 70f;
        [SerializeField, Range(51f, 100f)] private float maxThreshold = 95f;
        [SerializeField, Min(0f)] private float investigationRadius = 10f;

        public float Range => range;
        public float BaseTraceRate => baseTraceRate;
        public float SignalTraceRate => signalTraceRate;
        public float DrainDelay => drainDelay;
        public float DrainRate => drainRate;
        public float WarningDuration => warningDuration;
        public float InvestigationRadius => investigationRadius;

        internal float RollThreshold() => Random.Range(minThreshold, Mathf.Max(minThreshold, maxThreshold));
    }
}
