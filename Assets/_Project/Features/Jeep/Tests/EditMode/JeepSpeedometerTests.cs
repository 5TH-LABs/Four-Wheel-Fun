using NUnit.Framework;

namespace FWF.Jeep.Tests
{
    public sealed class JeepSpeedometerTests
    {
        [TestCase(-12f, -135f)]
        [TestCase(0f, -135f)]
        [TestCase(35f, -67.5f)]
        [TestCase(70f, 0f)]
        [TestCase(105f, 67.5f)]
        [TestCase(140f, 135f)]
        [TestCase(190f, 135f)]
        [TestCase(float.NaN, -135f)]
        public void NeedleSweepsClockwiseAndClamps(float speed, float expected)
        {
            Assert.That(JeepSpeedometer.SpeedToNeedleAngle(speed), Is.EqualTo(expected).Within(0.001f));
        }
    }
}
