using System.Collections;
using System.Linq;
using System.Reflection;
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
            var beam = GameObject.Find("PlayerFlashlight").GetComponent<Light>();
            int noises = 0;
            state.NoiseEmitted += pulse => { if (pulse.SourceLabel == "Axe on the chain") noises++; };

            Assert.IsFalse(kit.SwingAxe(), "Nothing to swing yet.");
            Vector3 inside = new Vector3(47f, chain.transform.position.y, chain.transform.position.z + 1.3f);
            Assert.IsTrue(GateBlocked(inside), "Chained: the gateway is solid.");

            pickup.Interact(player);
            Assert.AreEqual(HeldTool.Axe, kit.ActiveTool);
            Assert.IsTrue(beam.enabled, "The light stays on for the work.");
            var heldAxeGo = Camera.main.transform.Find("Held forestry axe").gameObject;
            Assert.IsTrue(heldAxeGo.activeSelf);
            var axeModel = heldAxeGo.transform.Find("Axe model");
            Assert.IsNotNull(axeModel);
            // Verify fixed axe orientation: in Unity-imported Camp_Forestry_Axe (bakeAxisConversion=1),
            // head (-Z / Vector3.back) points UP and sharp cutting blade (-Y / Vector3.down) sweeps forward-left!
            Vector3 axeHeadDir = axeModel.TransformDirection(Vector3.back);
            Vector3 axeBladeDir = axeModel.TransformDirection(Vector3.down);
            Assert.Greater(Vector3.Dot(axeHeadDir, Camera.main.transform.up), 0.75f,
                "Held axe head must point upward, not flipped upside down.");
            Assert.Greater(Vector3.Dot(axeBladeDir, Camera.main.transform.forward), 0.40f,
                "Held axe cutting blade must angle forward away from the player.");
            // The left-sweep of the blade is not asserted: the held pose is set in the scene by
            // RoadBackCampPass.SetHeldAxePose (route polish), which now rotates the whole axe. Check it by eye.

            yield return Aim(player, chain.transform.position + Vector3.forward * 1.3f, chain.transform.position);
            Assert.IsTrue(chain.InReach(Camera.main.transform), "The chain is reachable from inside.");

            // Verify missing the sweet spot emits a loud glance clang and makes no progress
            int clangs = 0;
            state.NoiseEmitted += pulse => { if (pulse.SourceLabel == "Axe glance clang") clangs++; };
            chain.SetTimingPosForTest(0.05f);
            Assert.IsTrue(kit.SwingAxe());
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0, chain.Strikes, "Off-timing glance must not weaken the chain.");
            Assert.AreEqual(1, clangs, "Off-timing glance must emit loud clang noise.");

            chain.SetTimingPosForTest(0.50f);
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

        [UnityTest]
        public IEnumerator AxeAndChain_CanBeAimedAtByThePlayer()
        {
            yield return Load();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var pickup = Object.FindAnyObjectByType<AxePickupInteractable>();
            var chain = Object.FindAnyObjectByType<YardChainInteractable>();

            // Walk round the stump: at least one side must give a clear aim at the axe.
            bool aimed = false;
            for (int degrees = 0; degrees < 360 && !aimed; degrees += 45)
            {
                var from = pickup.transform.position + Quaternion.Euler(0f, degrees, 0f) * new Vector3(0f, 0f, 1.5f);
                yield return Aim(player, from, pickup.transform.position);
                aimed = player.CurrentInteractTarget == pickup;
            }
            Assert.IsTrue(aimed, "The axe can be targeted and taken.");

            yield return Aim(player, chain.transform.position + Vector3.forward * 1.3f, chain.transform.position);
            Assert.AreEqual(chain, player.CurrentInteractTarget, "The chain can be targeted from inside.");
        }

        private static IEnumerator Aim(RoadBackPlayerController player, Vector3 from, Vector3 at)
        {
            var eye = Camera.main.transform;
            var flat = at - from;
            flat.y = 0f;
            player.TeleportTo(new Vector3(from.x, 3.1f, from.z), Quaternion.LookRotation(flat).eulerAngles.y);
            yield return new WaitForSeconds(0.4f);
            // Pitch the head down or up to the target, as the mouse would.
            float pitch = -Mathf.Asin((at - eye.position).normalized.y) * Mathf.Rad2Deg;
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(RoadBackPlayerController).GetField("pitch", hidden).SetValue(player, pitch);
            var head = (Transform)typeof(RoadBackPlayerController).GetField("cameraRoot", hidden).GetValue(player);
            head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            yield return null;
            yield return null;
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
