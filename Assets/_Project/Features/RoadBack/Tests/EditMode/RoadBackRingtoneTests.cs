using NUnit.Framework;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// When the handset rings. The rule is a pure check, so it can be read here without a scene:
    /// a waiting call rings until it is answered, and only a pause stops it.
    /// </summary>
    public class RoadBackRingtoneTests
    {
        [Test]
        public void NoCallWaiting_NoRing()
        {
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(false, false, null),
                "With nothing to answer the handset should be quiet.");
        }

        [Test]
        public void AnsweredCall_StopsRinging()
        {
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(true, true, null),
                "Picking the call up should stop the ring.");
        }

        [Test]
        public void NoState_NoRing()
        {
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(true, false, null),
                "Without a run in progress there is nothing to ring for.");
        }

        [Test]
        public void TheRingIsUnderTheSfxVolume()
        {
            Assert.Greater(RoadBackFieldKit.RingVolume, 0f);
            Assert.LessOrEqual(RoadBackFieldKit.RingVolume, 1f);
        }

        [Test]
        public void DuckingQuietensTheRingWithoutSilencingIt()
        {
            // A voice line or the Butcher pushes the ring out of the way; it must not go to zero,
            // because a phone does not stop ringing while someone is talking.
            Assert.Greater(RoadBackFieldKit.RingDuck, 0f, "Ducking should not silence the ring.");
            Assert.Less(RoadBackFieldKit.RingDuck, 1f, "Ducking should actually lower it.");
        }

        [Test]
        public void PlaybackSkipsTheClipsOpeningSilence()
        {
            // The tone opens with about 1.4 s of dead air. Starting at zero every time is what
            // makes a ring that restarts often inaudible.
            Assert.Greater(RoadBackFieldKit.RingLeadIn, 1f,
                "The lead-in skip should clear the clip's opening silence.");
            Assert.Less(RoadBackFieldKit.RingLeadIn, 1.4f,
                "It should stop short of the first ring rather than clipping it.");
        }
    }
}
