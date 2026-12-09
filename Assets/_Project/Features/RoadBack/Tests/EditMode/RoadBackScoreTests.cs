using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests
{
    public sealed class RoadBackScoreTests
    {
        [TestCase(false, true, true, false, false, false, RoadBackScore.Cue.Silence)]
        [TestCase(true, true, false, false, false, false, RoadBackScore.Cue.Silence)]
        [TestCase(true, true, true, false, false, false, RoadBackScore.Cue.Menu)]
        [TestCase(true, true, true, true, false, false, RoadBackScore.Cue.Game)]
        [TestCase(true, false, false, false, false, false, RoadBackScore.Cue.Game)]
        [TestCase(true, false, false, false, true, false, RoadBackScore.Cue.Butcher)]
        [TestCase(true, false, false, false, true, true, RoadBackScore.Cue.Ending)]
        public void ScoreFollowsStory(bool input, bool frontEnd, bool menu, bool opening, bool chase, bool rescue,
            RoadBackScore.Cue expected)
        {
            Assert.That(RoadBackScore.SelectCue(input, frontEnd, menu, opening, chase, rescue), Is.EqualTo(expected));
        }

        [TestCase("Menu")]
        [TestCase("Game")]
        [TestCase("Butcher")]
        [TestCase("Ending")]
        [TestCase("Equip")]
        [TestCase("PlaceEquipment")]
        [TestCase("MetalDoor")]
        [TestCase("Generator")]
        [TestCase("Helicopter")]
        public void MixClipIsAvailableInResources(string name)
        {
            Assert.IsNotNull(Resources.Load<AudioClip>("RoadBack/Mix/" + name));
        }
    }
}
