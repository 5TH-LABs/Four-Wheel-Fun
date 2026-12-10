using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// The heartbeat's fade, with no scene in the way: it rises while the Butcher is chasing,
    /// falls once he is not, and never leaves the 0..1 range however long the frame was.
    /// </summary>
    public class RoadBackHeartbeatTests
    {
        private const float Frame = 1f / 60f;

        /// <summary>Runs the ramp for a while and hands back where it got to.</summary>
        private static float Run(float level, bool chasing, float seconds, float frame = Frame)
        {
            for (float t = 0f; t < seconds; t += frame)
                level = RoadBackHeartbeat.Step(level, chasing, frame);
            return level;
        }

        [Test]
        public void Silent_UntilTheChaseStarts()
        {
            Assert.AreEqual(0f, Run(0f, false, 5f), 0.0001f, "A quiet walk should never start the heart.");
        }

        [Test]
        public void FadesIn_RatherThanSnappingOn()
        {
            float afterOneFrame = RoadBackHeartbeat.Step(0f, true, Frame);
            Assert.Greater(afterOneFrame, 0f, "The chase should start the beat.");
            Assert.Less(afterOneFrame, 0.25f, "It should fade in, not snap to full volume in a frame.");
        }

        [Test]
        public void ReachesFullVolume_WithinTheFadeInTime()
        {
            Assert.AreEqual(1f, Run(0f, true, RoadBackHeartbeat.FadeInSeconds + Frame), 0.0001f,
                "The beat should be at full volume once the fade-in time has passed.");
            Assert.Less(Run(0f, true, RoadBackHeartbeat.FadeInSeconds * 0.5f), 0.9f,
                "Halfway through the fade it should still be climbing.");
        }

        [Test]
        public void FadesOut_WhenTheChaseEnds()
        {
            float level = Run(0f, true, RoadBackHeartbeat.FadeInSeconds + Frame);
            Assert.AreEqual(1f, level, 0.0001f);

            float afterOneFrame = RoadBackHeartbeat.Step(level, false, Frame);
            Assert.Less(afterOneFrame, level, "Losing the player should start the beat fading.");
            Assert.Greater(afterOneFrame, 0.9f, "It should fade away, not cut out in a frame.");

            Assert.AreEqual(0f, Run(level, false, RoadBackHeartbeat.FadeOutSeconds + Frame), 0.0001f,
                "The beat should be gone once the fade-out time has passed.");
        }

        [Test]
        public void FadeOut_IsGentlerThanFadeIn()
        {
            Assert.Greater(RoadBackHeartbeat.FadeOutSeconds, RoadBackHeartbeat.FadeInSeconds,
                "The jolt lands with the chase; the calm afterwards is allowed to take its time.");
        }

        [Test]
        public void StaysInRange_HoweverLongTheFrameWas()
        {
            Assert.AreEqual(1f, RoadBackHeartbeat.Step(0.5f, true, 10f), 0.0001f, "A long frame must not overshoot.");
            Assert.AreEqual(0f, RoadBackHeartbeat.Step(0.5f, false, 10f), 0.0001f, "A long frame must not go negative.");
            Assert.AreEqual(0.5f, RoadBackHeartbeat.Step(0.5f, true, 0f), 0.0001f, "A zero-length frame changes nothing.");
            Assert.AreEqual(0.5f, RoadBackHeartbeat.Step(0.5f, false, -1f), 0.0001f, "A negative frame changes nothing.");
        }

        [Test]
        public void ARetriggeredChase_PicksUpFromWhereItHadFadedTo()
        {
            float level = Run(0f, true, RoadBackHeartbeat.FadeInSeconds + Frame);
            float halfFaded = Run(level, false, RoadBackHeartbeat.FadeOutSeconds * 0.4f);
            Assert.Greater(halfFaded, 0f, "It should still be audible partway through the fade.");

            float back = RoadBackHeartbeat.Step(halfFaded, true, Frame);
            Assert.Greater(back, halfFaded, "Being found again should pull the beat back up from where it was.");
        }

        [Test]
        public void TheBeatPlaysAtTheClipsOwnRate()
        {
            Assert.AreEqual(1f, RoadBackHeartbeat.BeatPitch, 0.0001f,
                "The lub-dub is looped as supplied; changing this is a deliberate re-tune, not a drift.");
            Assert.Greater(RoadBackHeartbeat.ChaseVolume, 0f);
            Assert.LessOrEqual(RoadBackHeartbeat.ChaseVolume, 1f);
        }
    }
}
