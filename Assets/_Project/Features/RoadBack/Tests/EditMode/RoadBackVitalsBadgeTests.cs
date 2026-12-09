using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// The pure parts of the winged vitals badge: the compass sector mapping (including the
    /// wrap through 0/360), the percentage rounding, and the low-health warning colour, which
    /// decision D-015 requires to stay a slow pulse and to hold still under reduce-motion.
    /// </summary>
    public class RoadBackVitalsBadgeTests
    {
        [TestCase(0f, "N")]
        [TestCase(45f, "NE")]
        [TestCase(90f, "E")]
        [TestCase(135f, "SE")]
        [TestCase(180f, "S")]
        [TestCase(225f, "SW")]
        [TestCase(270f, "W")]
        [TestCase(315f, "NW")]
        public void Cardinal_NamesEachDirectionAtItsCentre(float degrees, string expected)
        {
            Assert.AreEqual(expected, RoadBackVitalsBadge.Cardinal(degrees));
        }

        // Each sector is 45 degrees wide and centred on its direction, so the boundaries sit at
        // 22.5, 67.5, 112.5 and so on. A heading exactly on a boundary reads as the next sector.
        [TestCase(22.4f, "N")]
        [TestCase(22.5f, "NE")]
        [TestCase(67.4f, "NE")]
        [TestCase(67.5f, "E")]
        [TestCase(112.5f, "SE")]
        [TestCase(157.5f, "S")]
        [TestCase(202.5f, "SW")]
        [TestCase(247.5f, "W")]
        [TestCase(292.5f, "NW")]
        [TestCase(337.5f, "N")]
        [TestCase(337.4f, "NW")]
        public void Cardinal_SwitchesAtTheSectorBoundaries(float degrees, string expected)
        {
            Assert.AreEqual(expected, RoadBackVitalsBadge.Cardinal(degrees));
        }

        [TestCase(359.9f, "N")]
        [TestCase(360f, "N")]
        [TestCase(361f, "N")]
        [TestCase(-1f, "N")]
        [TestCase(-22.6f, "NW")]
        [TestCase(-90f, "W")]
        [TestCase(720f + 90f, "E")]
        public void Cardinal_WrapsAroundZeroAndBeyondOneTurn(float degrees, string expected)
        {
            Assert.AreEqual(expected, RoadBackVitalsBadge.Cardinal(degrees));
        }

        [TestCase(0f, 0f)]
        [TestCase(360f, 0f)]
        [TestCase(-90f, 270f)]
        [TestCase(450f, 90f)]
        [TestCase(-450f, 270f)]
        public void NormalizeHeading_WrapsIntoZeroToThreeSixty(float degrees, float expected)
        {
            Assert.AreEqual(expected, RoadBackVitalsBadge.NormalizeHeading(degrees), 0.001f);
        }

        [Test]
        public void NormalizeHeading_NeverReturnsAFullTurn()
        {
            for (float degrees = -800f; degrees <= 800f; degrees += 7.3f)
            {
                float wrapped = RoadBackVitalsBadge.NormalizeHeading(degrees);
                Assert.GreaterOrEqual(wrapped, 0f, $"{degrees} wrapped below zero.");
                Assert.Less(wrapped, 360f, $"{degrees} wrapped to a full turn or more.");
            }
        }

        [TestCase(1f, "100%")]
        [TestCase(0.666f, "67%")]
        [TestCase(1f / 3f, "33%")]
        [TestCase(0f, "0%")]
        [TestCase(1.4f, "100%")]
        [TestCase(-0.2f, "0%")]
        public void Percent_RoundsAndClamps(float normalized, string expected)
        {
            Assert.AreEqual(expected, RoadBackVitalsBadge.Percent(normalized));
        }

        [Test]
        public void HealthWingColor_IsSteadyWhileHealthIsFine()
        {
            var a = RoadBackVitalsBadge.HealthWingColor(false, false, 0f);
            var b = RoadBackVitalsBadge.HealthWingColor(false, false, 0.7f);
            Assert.AreEqual(a, b, "The health wing must not move while health is fine.");
        }

        [Test]
        public void HealthWingColor_HoldsStillUnderReduceMotion()
        {
            var a = RoadBackVitalsBadge.HealthWingColor(true, true, 0f);
            var b = RoadBackVitalsBadge.HealthWingColor(true, true, 0.9f);
            Assert.AreEqual(a, b, "Reduce-motion must leave the low-health warning steady.");
        }

        [Test]
        public void LowHealthPulse_StaysWellUnderTheEpilepsyCeiling()
        {
            // Decision D-015: nothing in the HUD may flash. 1.2 Hz is the hard ceiling.
            Assert.LessOrEqual(RoadBackVitalsBadge.LowHealthPulseHz, 1.2f);
        }

        [Test]
        public void LowHealthPulse_IsAGradualFadeThatNeverGoesDark()
        {
            // Sample a whole cycle: the colour must change smoothly and stay a visible red,
            // so it reads as a warning rather than a strobe.
            const float period = 1f / RoadBackVitalsBadge.LowHealthPulseHz;
            Color previous = RoadBackVitalsBadge.HealthWingColor(true, false, 0f);
            bool moved = false;

            for (float t = 0.02f; t <= period; t += 0.02f)
            {
                Color current = RoadBackVitalsBadge.HealthWingColor(true, false, t);
                float step = Mathf.Abs(current.r - previous.r) + Mathf.Abs(current.g - previous.g) +
                             Mathf.Abs(current.b - previous.b);
                Assert.Less(step, 0.05f, $"The warning jumped at t={t}s; that would read as a flash.");
                Assert.Greater(current.r, 0.4f, $"The warning went dark at t={t}s.");
                Assert.AreEqual(1f, current.a, 0.001f, "The warning must never fade out.");
                if (step > 0.0001f) moved = true;
                previous = current;
            }

            Assert.IsTrue(moved, "With reduce-motion off the warning should pulse, not sit still.");
        }
    }
}
