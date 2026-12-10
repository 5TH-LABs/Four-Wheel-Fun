using NUnit.Framework;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// When the handset rings. The rule itself is a pure check, so it can be read here without a
    /// scene: a waiting call rings, and anything that has taken the player elsewhere silences it.
    /// </summary>
    public class RoadBackRingtoneTests
    {
        [Test]
        public void NoCallWaiting_NoRing()
        {
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(false, null),
                "With nothing to answer the handset should be quiet.");
        }

        [Test]
        public void NoState_NoRing()
        {
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(true, null),
                "Without a run in progress there is nothing to ring for.");
        }

        [Test]
        public void TheRingIsUnderTheSfxVolume()
        {
            Assert.Greater(RoadBackFieldKit.RingVolume, 0f);
            Assert.LessOrEqual(RoadBackFieldKit.RingVolume, 1f);
        }
    }
}
