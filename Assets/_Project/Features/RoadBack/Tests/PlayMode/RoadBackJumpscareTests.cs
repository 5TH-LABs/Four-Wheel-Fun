using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The scare beats in the real scene: they place themselves without a scene edit, the gate
    /// shape is scenery the player can walk through and inspect, and firing one costs no health.
    /// See GDD D-046.
    /// </summary>
    public class RoadBackJumpscareTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator BeatsBootstrapThemselvesIntoTheScene()
        {
            yield return LoadGrayboxScene();

            var scares = Object.FindAnyObjectByType<RoadBackJumpscares>();
            Assert.IsNotNull(scares, "RoadBackJumpscares should place itself on scene load.");
            Assert.AreEqual(2, scares.Beats.Length, "Both road beats should be placed.");

            foreach (var beat in scares.Beats)
            {
                Assert.IsNotNull(beat, "Every placed beat should exist.");
                Assert.IsFalse(beat.HasFired, "Nothing should have fired before the player moves.");
                Assert.IsNotEmpty(beat.Caption, "Every sting needs a caption — captions are on by default.");

                var box = beat.GetComponent<BoxCollider>();
                Assert.IsNotNull(box, "A beat needs a trigger box.");
                Assert.IsTrue(box.isTrigger, "It must be a trigger, never a wall.");
            }
        }

        /// <summary>
        /// The gate shape has to be real and reachable. If the game hid it after the flash, or
        /// blocked the player from walking up to it, the scare would be a lie.
        /// </summary>
        [UnityTest]
        public IEnumerator TheGateShapeIsRealSceneryThePlayerCanWalkThrough()
        {
            yield return LoadGrayboxScene();

            var scares = Object.FindAnyObjectByType<RoadBackJumpscares>();
            ScareBeatTrigger gate = null;
            foreach (var beat in scares.Beats)
                if (beat.Beat == ScareBeat.GateFlashSilhouette) gate = beat;

            Assert.IsNotNull(gate, "The gate beat should be among the placed beats.");
            Assert.IsNotNull(gate.Silhouette, "The gate beat needs a shape to light.");
            Assert.IsTrue(gate.Silhouette.activeInHierarchy,
                "The shape stays in the world: it is a post, and the player may go and check.");

            Assert.Greater(gate.Silhouette.GetComponentsInChildren<MeshRenderer>().Length, 0,
                "It has to be visible to be a silhouette at all.");
            Assert.AreEqual(0, gate.Silhouette.GetComponentsInChildren<Collider>().Length,
                "It is scenery, so it must never block the player who walks over to look.");
        }

        /// <summary>
        /// Health is three named causes (GDD section 5). A surprise that takes a hit breaks
        /// that contract, so walking into a beat must leave health exactly where it was.
        /// </summary>
        [UnityTest]
        public IEnumerator FiringABeatCostsNoHealth()
        {
            yield return LoadGrayboxScene();

            var scares = Object.FindAnyObjectByType<RoadBackJumpscares>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var state = RoadBackState.Instance;

            Assert.IsNotNull(player, "The scene should have a player to walk into the beat.");
            Assert.IsNotNull(state, "The scene should have game state.");

            ScareBeatTrigger gap = null;
            foreach (var beat in scares.Beats)
                if (beat.Beat == ScareBeat.CrouchGapSettle) gap = beat;
            Assert.IsNotNull(gap);

            int healthBefore = state.Health;

            // Walk the player into the box and let physics notice.
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            player.transform.position = gap.transform.position;
            if (controller != null) controller.enabled = true;

            for (int i = 0; i < 30 && !gap.HasFired; i++) yield return new WaitForFixedUpdate(); // triggers need physics ticks

            Assert.IsTrue(gap.HasFired, "Standing in the box should have fired the beat.");
            Assert.AreEqual(healthBefore, state.Health, "A scare must never cost health.");

            // And it must not fire a second time on a walk-back.
            yield return new WaitForSeconds(0.9f);
            Assert.IsTrue(gap.HasFired, "It stays fired; it never re-arms.");
            Assert.AreEqual(healthBefore, state.Health, "Still no health cost after it settles.");
        }

        /// <summary>
        /// The gap beat has to be seen, not only heard: the player is looking forward out of a
        /// crouch tunnel. So it spills debris through their eyeline — which must be visible, and
        /// must never have a collider, or it could shove or trap a crouched player.
        /// </summary>
        [UnityTest]
        public IEnumerator TheGapBeatSpillsDebrisThePlayerCanSeeButNeverCollidesWith()
        {
            yield return LoadGrayboxScene();

            var scares = Object.FindAnyObjectByType<RoadBackJumpscares>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            ScareBeatTrigger gap = null;
            foreach (var beat in scares.Beats)
                if (beat.Beat == ScareBeat.CrouchGapSettle) gap = beat;
            Assert.IsNotNull(gap);

            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            player.transform.position = gap.transform.position;
            if (controller != null) controller.enabled = true;

            for (int i = 0; i < 30 && !gap.HasFired; i++) yield return new WaitForFixedUpdate(); // triggers need physics ticks
            Assert.IsTrue(gap.HasFired, "Standing in the box should have fired the beat.");

            GameObject debris = null;
            for (int i = 0; i < 30 && debris == null; i++)
            {
                debris = GameObject.Find("CrouchGapDebris");
                if (debris == null) yield return null;
            }

            Assert.IsNotNull(debris, "The beat should have spilled debris into the world.");
            yield return null; // the chunks' colliders are Destroyed, which lands at the end of the frame
            Assert.Greater(debris.GetComponentsInChildren<MeshRenderer>().Length, 0,
                "Debris you cannot see does not make the beat any more noticeable.");
            Assert.AreEqual(0, debris.GetComponentsInChildren<Collider>().Length,
                "No colliders: it must never shove or trap a player crouched in the gap.");

            // It falls. Averaged over every chunk and given a few frames, so a chunk that has
            // already landed by the time we look cannot make this flaky.
            var chunks = debris.GetComponentsInChildren<MeshRenderer>();
            float MeanY()
            {
                float sum = 0f;
                foreach (var c in chunks) sum += c.transform.position.y;
                return sum / chunks.Length;
            }

            // Wall clock, not a frame count: batchmode renders nothing, so twenty frames can be
            // twenty milliseconds of game time, in which gravity moves a chunk two millimetres.
            // Half a second of falling is about 1.2 m, well clear of the threshold either way.
            float startMean = MeanY();
            float deadline = Time.time + 0.5f;
            bool fell = false;
            while (Time.time < deadline && !fell)
            {
                yield return null;
                fell = MeanY() < startMean - 0.05f;
            }

            Assert.IsTrue(fell,
                "The debris should be falling past the player, not hanging in the air.");
        }
    }
}
