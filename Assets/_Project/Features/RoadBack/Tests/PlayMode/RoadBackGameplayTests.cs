using System.Collections;
using System.Linq;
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
    /// End-to-end PlayMode verification of the Road Back graybox scene and all core mechanics.
    /// </summary>
    public class RoadBackGameplayTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator GrayboxScene_FullProgressionAndGates_WorkWithoutErrors()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var rain = Object.FindAnyObjectByType<RainCycleController>();
            var stalker = Object.FindAnyObjectByType<StalkerController>();
            Assert.IsNotNull(state);
            Assert.IsNotNull(player);
            Assert.IsNotNull(rain);
            Assert.IsNotNull(stalker);

            // 1. Rain multiplier check: Drizzle = 1.0x, Heavy = 0.45x
            rain.SetPhaseForTest(RainPhase.Drizzle);
            Assert.AreEqual(1.0f, state.GetCurrentNoiseMultiplier(), 0.01f);
            rain.SetPhaseForTest(RainPhase.Heavy);
            Assert.AreEqual(0.45f, state.GetCurrentNoiseMultiplier(), 0.01f);

            // 2. Road return triggers once
            var roadReturn = Object.FindAnyObjectByType<RoadReturnTrigger>();
            Assert.IsNotNull(roadReturn);
            player.TeleportTo(roadReturn.transform.position, 90);
            roadReturn.TriggerReturn(player);
            yield return null;
            Assert.IsFalse(state.RoadReturned, "The washout must leave the driver on the road.");
            Assert.Less(Vector3.Distance(player.transform.position, roadReturn.transform.position), 1.5f);
            player.TeleportTo(new Vector3(18, 2, 25), 90);
            yield return null;
            Assert.IsTrue(state.RoadReturned);

            var kit = player.GetComponent<RoadBackFieldKit>();
            var actions = Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsSortMode.None);
            var ladder = actions.Single(a => a.Action == YardAction.Ladder);
            var handset = actions.Single(a => a.Action == YardAction.Handset);
            Assert.IsFalse(ladder.CanInteract);
            Assert.IsFalse(handset.CanInteract);
            actions.Single(a => a.Action == YardAction.Gate).Interact(player);
            Assert.IsTrue(ladder.CanInteract);
            player.TeleportTo(ladder.transform.position + Vector3.back * .7f - Vector3.up, 0);
            ladder.Interact(player);
            Assert.IsTrue(kit.Climbing);
            yield return new WaitForSeconds(3.2f);
            Assert.IsFalse(kit.Climbing);
            Assert.IsFalse(kit.Entered, "Checkpoint must wait for the descent.");
            // Walk the actual controller off the crest and allow gravity to land inside.
            var motor = player.GetComponent<CharacterController>();
            for(float elapsed=0; elapsed<1.7f && !kit.Entered; elapsed+=Time.deltaTime) {
                motor.Move(Vector3.forward * (2.4f * Time.deltaTime));
                yield return null;
            }
            Assert.IsTrue(kit.Entered, "No grounded landing in the yard at " + player.transform.position);
            Assert.AreEqual(RoadBackCheckpoint.Camp,state.ActiveCheckpoint);
            handset.Interact(player);
            Assert.IsTrue(kit.HasHandset);
            Assert.IsFalse(handset.gameObject.activeSelf);
            Assert.IsTrue(kit.Answer());
            Assert.IsFalse(kit.Answer());
            Assert.AreEqual(1,kit.Answered);

            // 3. Camp crate puzzle: middle crate reveals Fuse & Warning; no duplicate pickup
            var crates = Object.FindObjectsByType<CampCrateInteractable>(FindObjectsSortMode.None);
            Assert.AreEqual(3, crates.Length, "Expected 3 camp crates.");
            var correctCrate = crates.First(c => c.IsCorrectCrate);
            correctCrate.Interact(player);
            yield return null;

            var pickups = Object.FindObjectsByType<PickupItemInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var fuse = pickups.First(p => p.PartType == RepairPartType.Fuse);
            var cable = pickups.First(p => p.PartType == RepairPartType.Cable);
            Assert.IsTrue(fuse.gameObject.activeSelf, "Correct crate should reveal Fuse.");

            fuse.Interact(player);
            Assert.IsTrue(state.FuseCollected);
            Assert.IsFalse(state.CollectFuse(), "Duplicate fuse collection must be blocked.");

            // 4. Cable pickup sets Cable Shed checkpoint
            Assert.IsFalse(cable.CanInteract, "The cable route must pass through the culvert.");
            player.TeleportTo(new Vector3(58.9f,3.02f,69.3f),90);
            for(float elapsed=0; elapsed<6f && !kit.ClearedCulvert; elapsed+=Time.deltaTime) {
                motor.Move(Vector3.right*(1.6f*Time.deltaTime));
                yield return null;
            }
            Assert.IsTrue(kit.ClearedCulvert, "Could not leave the tube at " + player.transform.position);
            cable.Interact(player);
            Assert.IsTrue(state.CableCollected);
            Assert.AreEqual(RoadBackCheckpoint.CableShed, state.ActiveCheckpoint);

            // 5. Tin tag can be tied off permanently
            var tinTag = Object.FindAnyObjectByType<HangingTinTag>();
            tinTag.Interact(player);
            Assert.IsTrue(tinTag.IsTiedOff);
            Assert.IsTrue(state.TinTagTied);

            // 6. Wind gate wedge locks gate open
            var wedge = Object.FindAnyObjectByType<WindGateWedgeInteractable>();
            var gate = Object.FindAnyObjectByType<WindGateController>();
            wedge.Interact(player);
            Assert.IsTrue(gate.IsWedged);
            Assert.IsTrue(state.GateWedged);

            // 7. Generator panel installs parts, starts generator, and launches chase
            var gen = Object.FindAnyObjectByType<GeneratorPanelController>();
            gen.TryInstallFuse();
            gen.TryInstallCable();
            Assert.IsTrue(state.FuseInstalled);
            Assert.IsTrue(state.CableInstalled);
            gen.TryPullLever();
            Assert.IsTrue(state.GeneratorRunning);
            Assert.IsTrue(state.ChaseActive);
            Assert.IsFalse(kit.Answer(), "Calls must wait until the chase ends.");
            Assert.AreEqual(RoadBackCheckpoint.Generator, state.ActiveCheckpoint);

            // 8. Radio room latch ends chase & enables radio tuning
            var latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            latch.Interact(player);
            Assert.IsTrue(state.RadioRoomLatched);
            Assert.AreEqual(4,kit.Available);
            Assert.IsTrue(kit.Pending, "Skipped calls must survive the chase.");
            Assert.IsFalse(state.ChaseActive);
            Assert.IsFalse(latch.IsEastUnlocked, "East exit must stay locked before SOS confirmation.");

            // 9. Radio tuning: wrong channel A gives no SOS; Channel C unlocks east exit & checkpoint barrier
            var radio = Object.FindAnyObjectByType<RadioDeskInteractable>();
            radio.SelectChannel(0);
            radio.TransmitCurrentChannel();
            Assert.IsFalse(state.SosAcknowledged);

            radio.SelectChannel(2);
            radio.TransmitCurrentChannel();
            yield return new WaitForSeconds(3.2f);
            Assert.IsTrue(state.SosAcknowledged, "Channel C should acknowledge SOS.");
            Assert.IsTrue(latch.IsEastUnlocked, "SOS confirmation must unlock east exit and checkpoint barrier.");

            // 10. Rescue truck finishes run once
            var truck = Object.FindAnyObjectByType<RescueTruckInteractable>();
            truck.Interact(player);
            Assert.IsTrue(state.EndingPlayed);
            Assert.IsFalse(state.TriggerEnding(), "Ending must not play twice.");

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Opening_StartsAfterTheCrash()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();
            var car=GameObject.Find("Vintage coupe").transform;
            var hull=GameObject.Find("WreckCollider").transform;
            var start=car.position;var heading=car.rotation;
            var hullStart=hull.position;
            Assert.IsNotNull(GameObject.Find("RoadClue_DeliverySlip"));
            Assert.IsNotNull(GameObject.Find("Detached bumper rail"));
            for(float end=Time.realtimeSinceStartup+2.2f;Time.realtimeSinceStartup<end;){
                Assert.Less(Vector3.Distance(start,car.position),.001f);
                Assert.Less(Quaternion.Angle(heading,car.rotation),.01f);
                Assert.Less(Vector3.Distance(hullStart,hull.position),.001f);
                yield return null;
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator PlayerClearance_PreventsStandingUnderFallenTree()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.IsNotNull(player);

            player.TeleportTo(new Vector3(45.0f, 2.6f, 43.0f), 0f, false);
            player.ApplyCrouchState(true);
            yield return null;

            bool stoodUp = player.TryStandUp();
            Assert.IsFalse(stoodUp, "Player must remain crouched under the 1.25m root gap.");
            Assert.IsTrue(player.IsCrouched);
            Assert.IsTrue(player.ShowLowClearanceHint, "Standing under low clearance must show the Low clearance hint.");

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }
    }
}
