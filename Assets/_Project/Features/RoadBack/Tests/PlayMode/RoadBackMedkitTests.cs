using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The medic packs and the run/loop rule they feed (D-049): a hit costs one health and leaves
    /// the player where they are, an empty bar ends the run at the last checkpoint, and three
    /// spent runs end the loop. A pack fills the bar again.
    /// </summary>
    public class RoadBackMedkitTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [TearDown]
        public void Restore() => RoadBackState.SkipStartFlowOnNextLoad = false;

        [UnityTest]
        public IEnumerator DyingInsideAMiniGame_ClosesItAndRestartsTheRun()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            hud.OpenJeepBatteryWiring(Camera.main.transform.position + Camera.main.transform.forward, () => { });
            yield return null;
            var overlay = hud.GetComponent<RoadBackMiniGameOverlay>();
            Assert.IsTrue(overlay.IsOpen, "The battery mini-game should be up.");

            state.TakeDamage();
            yield return null;
            yield return null;
            Assert.AreEqual(28f, hud.Root.Q<Label>("health").style.fontSize.value.value,
                "The hurt effect still finds the health readout inside the new gauge.");

            while (state.TakeDamage()) { }
            yield return new WaitForSecondsRealtime(4f);

            Assert.IsFalse(overlay.IsOpen, "The mini-game must not survive the restart.");
            Assert.IsFalse(state.IsInModalPanel, "The player must be able to move again.");
            Assert.IsFalse(state.IsTransitioning);
            Assert.AreEqual(RoadBackState.MaxHealth, state.Health);
        }

        [UnityTest]
        public IEnumerator FourPacks_AreLaidOutWithOneBesideTheWreck()
        {
            yield return Load();
            var medkits = Object.FindAnyObjectByType<RoadBackMedkits>();
            Assert.IsNotNull(medkits, "The medic packs should lay themselves out at load.");
            Assert.AreEqual(4, RoadBackMedkits.Spots.Length, "The route is planned around four packs.");
            Assert.AreEqual(4, medkits.Packs.Count, "Every planned spot should hold a pack.");

            var state = RoadBackState.Instance;
            Assert.AreEqual(RoadBackCheckpoint.Wreck, RoadBackMedkits.Spots[0].At,
                "The first pack is the one beside the Jeep at the start.");

            // Every pack sits a couple of steps from the checkpoint it belongs to, so a run that
            // begins there always has something to patch up with.
            foreach (var spot in RoadBackMedkits.Spots)
            {
                state.GetCheckpointSpawn(spot.At, out Vector3 spawn, out float yaw);
                var pack = medkits.Packs.Single(p => p.name == "Medkit_" + spot.At);
                float flat = Vector2.Distance(
                    new Vector2(pack.transform.position.x, pack.transform.position.z),
                    new Vector2(spawn.x, spawn.z));
                Assert.Less(flat, 6f, $"The {spot.At} pack should be within a few steps of its checkpoint.");
                Assert.Greater(flat, 0.5f, $"The {spot.At} pack should not be standing inside the player.");

                if (spot.Pinned != RoadBackMedkits.NotPinned)
                {
                    // A spot someone placed by hand is used exactly as given, not dropped again.
                    Assert.AreEqual(spot.Pinned, pack.transform.position,
                        $"The {spot.At} pack should stand where it was placed by hand.");
                    Assert.AreEqual(spot.PinnedYaw, pack.transform.eulerAngles.y, 0.01f,
                        $"The {spot.At} pack should face the way it was placed.");
                    continue;
                }

                Assert.AreEqual(RoadBackMedkits.SpotFor(spawn, yaw, spot.Forward, spot.Side).y,
                    pack.transform.position.y, 0.01f,
                    $"The {spot.At} pack should be grounded where its spot lands.");
            }

            foreach (var pack in medkits.Packs)
            {
                Assert.IsFalse(pack.IsTaken);
                Assert.IsNotNull(pack.GetComponent<Collider>(), "A pack needs a trigger the interact ray can find.");
                Assert.Greater(pack.transform.position.y, -50f, "A pack should not fall through the world.");

                // Standing on a surface is not the same as standing in the open: a pack inside a
                // rock or a crate is grounded, invisible and impossible to pick up.
                Assert.IsTrue(RoadBackMedkits.IsClear(pack.transform.position),
                    $"{pack.name} at {pack.transform.position} is buried in scenery, so the player cannot reach it.");
            }
        }

        [UnityTest]
        public IEnumerator EveryPack_IsLitUntilItIsTaken()
        {
            yield return Load();
            var medkits = Object.FindAnyObjectByType<RoadBackMedkits>();

            foreach (var pack in medkits.Packs)
            {
                var glow = pack.GetComponent<MedkitGlow>();
                Assert.IsNotNull(glow, $"{pack.name} should carry a glow so it can be found in the dark.");
                Assert.IsTrue(glow.Lit, $"{pack.name} should be lit while it is lying in the road.");
                Assert.IsNotNull(glow.Glow, "The glow should be a real light, since the scene's bloom is off.");
                Assert.AreEqual(LightShadows.None, glow.Glow.shadows,
                    "Four pickup lights should not each be casting shadows.");
                Assert.Less(glow.Glow.range, 4f, "The glow should pick the case out, not light the road.");
            }

            // D-015: it breathes slowly rather than flashing.
            Assert.Less(MedkitGlow.PulseHz, 1.2f, "The glow must stay well under the flashing ceiling.");
            Assert.Greater(MedkitGlow.DimIntensity, 0f, "The glow should never go dark on the way round.");
            Assert.Greater(MedkitGlow.BrightIntensity, MedkitGlow.DimIntensity);
        }

        [UnityTest]
        public IEnumerator TakingAPack_PutsItsGlowOut()
        {
            yield return Load();
            var medkits = Object.FindAnyObjectByType<RoadBackMedkits>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var pack = medkits.Packs[0];
            var glow = pack.GetComponent<MedkitGlow>();

            Assert.IsTrue(glow.Lit, "It should be lit before it is picked up.");

            pack.Interact(player);
            yield return null;

            Assert.IsTrue(pack.IsTaken, "The pack should have been taken.");
            Assert.IsFalse(glow.Lit, "The glow should go out once the pack is in the bag.");
            Assert.IsFalse(pack.gameObject.activeSelf, "And the pack itself should leave the road.");
        }

        [UnityTest]
        public IEnumerator TakingAPack_FillsTheKitAndClearsItFromTheWorld()
        {
            yield return Load();
            var medkits = Object.FindAnyObjectByType<RoadBackMedkits>();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            int before = kit.Medkits;

            var pack = medkits.Packs[0];
            pack.Interact(player);
            yield return null;

            Assert.IsTrue(pack.IsTaken);
            Assert.IsFalse(pack.gameObject.activeSelf, "A taken pack leaves the world.");
            Assert.AreEqual(before + 1, kit.Medkits);
        }

        [UnityTest]
        public IEnumerator UsingAPack_FillsTheBarAndSpendsOnlyOne()
        {
            yield return Load();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var state = RoadBackState.Instance;
            var medkits = Object.FindAnyObjectByType<RoadBackMedkits>();

            medkits.Packs[0].Interact(player);
            medkits.Packs[1].Interact(player);
            yield return null;
            Assert.AreEqual(2, kit.Medkits);

            Assert.IsFalse(kit.UseMedkit(), "At full health a pack must not be wasted.");
            Assert.AreEqual(2, kit.Medkits);

            state.TakeDamage();
            Assert.AreEqual(RoadBackState.MaxHealth - 1, state.Health);

            Assert.IsTrue(kit.UseMedkit());
            Assert.AreEqual(RoadBackState.MaxHealth, state.Health, "A pack fills the whole bar.");
            Assert.AreEqual(1, kit.Medkits, "Only one pack is spent.");
        }

        [UnityTest]
        public IEnumerator AHit_CostsOneHealthAndLeavesThePlayerWhereTheyAre()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Vector3 before = player.transform.position;

            Assert.IsTrue(state.TakeDamage("test"), "The first hit must not end the run.");
            Assert.AreEqual(RoadBackState.MaxHealth - 1, state.Health);
            Assert.AreEqual(0, state.RunsEndedThisLoop);
            yield return null;
            Assert.IsFalse(state.IsTransitioning, "A survivable hit must not start a checkpoint reset.");
            Assert.Less(Vector3.Distance(player.transform.position, before), 1f,
                "A survivable hit leaves the player standing where they were.");
        }

        [UnityTest]
        public IEnumerator StalkerHits_AreGracedSoOnePounceCannotSpendTheWholeBar()
        {
            yield return Load();
            var state = RoadBackState.Instance;

            Assert.IsTrue(state.NotifyCaptured("first"));
            Assert.AreEqual(RoadBackState.MaxHealth - 1, state.Health);

            // Everything inside the grace window is shrugged off.
            Assert.IsTrue(state.InCaptureGrace);
            Assert.IsTrue(state.NotifyCaptured("second"));
            Assert.IsTrue(state.NotifyCaptured("third"));
            Assert.AreEqual(RoadBackState.MaxHealth - 1, state.Health,
                "One pounce must cost one point of health, not the bar.");

            // The grace covers stalkers only; the world still hurts.
            Assert.IsTrue(state.TakeDamage("ravine"));
            Assert.AreEqual(RoadBackState.MaxHealth - 2, state.Health);
        }
    }
}
