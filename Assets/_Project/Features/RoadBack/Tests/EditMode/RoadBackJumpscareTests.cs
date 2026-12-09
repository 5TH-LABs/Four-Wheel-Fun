using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests
{
    /// <summary>
    /// The scare beats' placement and the lightning safety cap, checked without a scene.
    /// See GDD D-042 for the design rules these enforce.
    /// </summary>
    public class RoadBackJumpscareTests
    {
        // Pack28_Crouch_Only_Blockade, from its renderer bounds in RoadBack_Graybox.
        private const float BlockadeZ = 43.03f;
        private const float BlockadeX = 44.74f;

        /// <summary>
        /// The startle has to land as the player clears the gap, not as they enter it: on the
        /// way in they can still back out, on the way out they are committed and slow.
        /// </summary>
        [Test]
        public void TheCrouchGapBeatSitsOnTheFarSideOfTheBlockade()
        {
            Vector3 trigger = RoadBackJumpscares.CrouchGapTrigger;

            Assert.Greater(trigger.z, BlockadeZ,
                "The beat must sit north of the blockade — the mouth the player exits by.");
            Assert.Less(trigger.z - BlockadeZ, 4f,
                "But close enough that it fires while they are still in the gap, not later.");
            Assert.AreEqual(BlockadeX, trigger.x, 1.5f,
                "It should sit on the crouch gap itself, not off at the end of the wall.");
        }

        /// <summary>
        /// The gate beat only works if the shape is inside the fog the player cannot see
        /// through, and further down the road than the trigger that arms it.
        /// </summary>
        [Test]
        public void TheGateSilhouetteStandsInsideTheCompoundFog()
        {
            Vector3 center = RoadBackCompoundFog.DefaultConcealCenter;
            Vector3 size = RoadBackCompoundFog.DefaultConcealSize;
            Vector3 shape = RoadBackJumpscares.GateSilhouette;

            // Compare on the ground plane: the post is placed by terrain height at runtime, so
            // only its footprint has to sit inside the concealing volume.
            var footprint = new Bounds(
                new Vector3(center.x, 0f, center.z),
                new Vector3(size.x, 1f, size.z));

            Assert.IsTrue(footprint.Contains(new Vector3(shape.x, 0f, shape.z)),
                "The silhouette must stand inside the concealing fog, or there is nothing "
                + "for the flash to print it on.");

            Assert.Greater(shape.z, RoadBackJumpscares.GateTrigger.z,
                "The shape must be beyond the trigger, so it is ahead of the player.");
        }

        /// <summary>
        /// D-015 bars flashing outright, and the standard written into the lookout lamp dip is
        /// 1.2 Hz. This is the constant the strike loop is held to.
        /// </summary>
        [Test]
        public void TheLightningPulseGapRespectsTheEpilepsySafetyCap()
        {
            Assert.GreaterOrEqual(RoadBackStorm.MinPulseGapSeconds, 1f / 1.2f,
                "Two pulses closer than 1/1.2 s is a strobe, which D-015 does not allow.");
        }

        /// <summary>
        /// The two road beats are the world, not the Butcher: GDD line 101 keeps him on the
        /// ravine and the station, and both of these fire far west of there.
        /// </summary>
        [Test]
        public void TheRoadBeatsStayOutOfTheButchersTerritory()
        {
            // StalkerController ignores noise below X=68 and suppresses detection below X=66.
            const float butcherTerritoryX = 66f;

            Assert.Less(RoadBackJumpscares.CrouchGapTrigger.x, butcherTerritoryX);
            Assert.Less(RoadBackJumpscares.GateTrigger.x, butcherTerritoryX);
            Assert.Less(RoadBackJumpscares.GateSilhouette.x, butcherTerritoryX,
                "A shape standing in his territory would imply he is in two places at once.");
        }
    }
}
