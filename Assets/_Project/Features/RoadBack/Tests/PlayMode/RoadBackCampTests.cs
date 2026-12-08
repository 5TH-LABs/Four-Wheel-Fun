using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackCampTests
    {
        private static IEnumerator Load()
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Crates_OnlyOneMatchesBothTheTagAndTheRealVoice()
        {
            yield return Load();
            var crates = Object.FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Include);
            Assert.AreEqual(3, crates.Length);

            // The tag says "top"; the static-ridden voice says "blue"; the clean mimic says "red".
            var tag = crates.Where(c => c.Prompt.Contains("broken at the top")).ToArray();
            var truth = crates.Where(c => c.Prompt.Contains("blue strap")).ToArray();
            Assert.AreEqual(2, tag.Length, "The tag alone must not solve it.");
            Assert.AreEqual(2, truth.Length, "The walkie alone must not solve it.");
            Assert.IsTrue(tag.Intersect(truth).Single().IsCorrectCrate);
            Assert.IsFalse(tag.Single(c => c.Prompt.Contains("red strap")).IsCorrectCrate, "The mimic's pick is a trap.");
            foreach (var crate in crates)
                StringAssert.StartsWith("Open the crate (", crate.Prompt, "The wording must not give the answer away.");
        }

        [UnityTest]
        public IEnumerator Axe_BreaksTheYardChainInThreeBlowsAndTheGateStaysOpen()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var chain = Object.FindAnyObjectByType<YardChainInteractable>();
            var pickup = Object.FindAnyObjectByType<AxePickupInteractable>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var body = player.GetComponent<CharacterController>();
            var beam = GameObject.Find("PlayerFlashlight").GetComponent<Light>();
            int noises = 0;
            state.NoiseEmitted += pulse => { if (pulse.SourceLabel == "Axe on the chain") noises++; };

            Assert.IsFalse(kit.SwingAxe(), "Nothing to swing yet.");
            Vector3 inside = new Vector3(47f, chain.transform.position.y, chain.transform.position.z + 1.3f);
            Assert.IsTrue(GateBlocked(inside), "Chained: the gateway is solid.");

            pickup.Interact(player);
            Assert.AreEqual(HeldTool.Axe, kit.ActiveTool);
            Assert.IsTrue(beam.enabled, "The light stays on for the work.");
            Assert.IsTrue(Camera.main.transform.Find("Held forestry axe").gameObject.activeSelf);

            body.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(47f, 3.1f, chain.transform.position.z + 1.3f), Quaternion.Euler(0f, 180f, 0f));
            body.enabled = true;
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(chain.InReach(Camera.main.transform), "The chain is reachable from inside.");

            for (int blow = 1; blow <= YardChainInteractable.StrikesNeeded; blow++)
            {
                Assert.IsTrue(kit.SwingAxe());
                yield return new WaitForSeconds(0.7f);
                Assert.AreEqual(blow, chain.Strikes);
            }
            Assert.AreEqual(3, noises, "Every blow is heard.");
            Assert.IsTrue(chain.IsOpen);
            Assert.IsTrue(kit.YardGateOpened);
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool);
            yield return new WaitForSeconds(0.9f);
            Assert.IsFalse(GateBlocked(inside), "The gateway is a way out now.");

            kit.RestoreCheckpointSnapshot();
            Assert.IsTrue(chain.IsOpen, "A checkpoint retry keeps the gate open.");
            Assert.IsTrue(kit.HasAxe);
        }

        // A person-sized sweep from the yard out through the gateway.
        private static bool GateBlocked(Vector3 inside)
        {
            Physics.SyncTransforms();
            var feet = new Vector3(inside.x, 3.5f, inside.z);
            var hits = Physics.CapsuleCastAll(feet, feet + Vector3.up * 1.2f, 0.3f, Vector3.back, 3f, ~0, QueryTriggerInteraction.Ignore);
            return hits.Any(h => !(h.collider is CharacterController) && !(h.collider is TerrainCollider) && h.distance > 0f);
        }
    }
}
