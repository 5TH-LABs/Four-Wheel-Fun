using FWF.Radio;
using NUnit.Framework;
using UnityEngine;

namespace FWF.Tests.EditMode
{
    public sealed class RadioTests
    {
        [TestCase(0f, 1f, 1f)]
        [TestCase(40f, 1f, 0.5f)]
        [TestCase(40f, -1f, 0.25f)]
        [TestCase(80f, 1f, 0f)]
        [TestCase(120f, 1f, 0f)]
        public void StrengthFollowsDistanceAndDirection(float distance, float facing, float expected)
        {
            float strength = RadioReceiver.MeasureSignal(Vector3.zero, Vector3.forward * facing,
                Vector3.forward * distance, 80f);
            Assert.That(strength, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void TraceChargesAtSignalRateAndDrainsAfterOneSecondOff()
        {
            var tuning = ScriptableObject.CreateInstance<RadioTuning>();
            try
            {
                var meter = new TraceMeter(tuning);
                meter.Advance(2f, true, 1f, 70f);
                meter.Advance(1f, true, 0f, 70f);
                Assert.That(meter.Value, Is.EqualTo(27f));
                meter.Advance(0.75f, false, 0f, 70f);
                Assert.That(meter.Value, Is.EqualTo(27f));
                meter.Advance(0.75f, false, 0f, 70f);
                Assert.That(meter.Value, Is.EqualTo(22f));
                meter.Advance(3f, false, 0f, 70f);
                Assert.That(meter.Value, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }

        [Test]
        public void WarningStartsOnCrossingAndResolvesOnlyOnce()
        {
            var tuning = ScriptableObject.CreateInstance<RadioTuning>();
            try
            {
                var meter = new TraceMeter(tuning);
                Assert.That(meter.Advance(2.1f, true, 1f, 72f), Is.EqualTo(TraceStep.Broken));
                Assert.That(meter.Advance(2.1f, true, 1f, 72f), Is.EqualTo(TraceStep.Partial));
                Assert.That(meter.Advance(2f, true, 1f, 72f), Is.EqualTo(TraceStep.Warning));
                Assert.That(meter.Advance(1.5f, false, 0f, 72f), Is.EqualTo(TraceStep.None));
                Assert.That(meter.IsPending, Is.True);
                Assert.That(meter.Advance(0.5f, false, 0f, 72f), Is.EqualTo(TraceStep.Triggered));
                Assert.That(meter.Value, Is.EqualTo(40f));
                Assert.That(meter.Advance(0.5f, false, 0f, 72f), Is.EqualTo(TraceStep.None));
            }
            finally
            {
                Object.DestroyImmediate(tuning);
            }
        }
    }
}
