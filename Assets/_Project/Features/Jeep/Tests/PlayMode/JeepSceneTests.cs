#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using FWF.RoadBack;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.Jeep.Tests.PlayMode
{
    /// <summary>The Jeep parts and speedometer as placed in the real game scene.</summary>
    public class JeepSceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static IEnumerator Load(int wakes, bool rescueCompleted)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = wakes;
            RoadBackState.RescueLoopCompleted = rescueCompleted;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            RoadBackHUD.SkipFrontEnd = false;
            Time.timeScale = 1f;
        }

        /// <summary>
        /// Is there somewhere to stand from which looking at the target selects it? Same rule as the
        /// player's interaction ray: the nearest usable target, with nothing solid in front of it.
        /// </summary>
        private static bool CanBeAimedAt(RoadBackInteractable target, RoadBackPlayerController player)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(RoadBackPlayerController);
            float range = (float)type.GetField("interactRange", flags).GetValue(player);
            var eyes = (Transform)type.GetField("cameraRoot", flags).GetValue(player);
            float eyeHeight = eyes.position.y - player.transform.position.y + player.GetComponent<CharacterController>().height * 0.5f
                - player.GetComponent<CharacterController>().center.y;
            Vector3 aim = target.GetComponent<Collider>().bounds.center;

            for (int angle = 0; angle < 360; angle += 10)
                for (float distance = 0.8f; distance <= 2.2f; distance += 0.2f)
                {
                    Vector3 stand = aim + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                    var floor = Physics.RaycastAll(new Vector3(stand.x, aim.y + 0.5f, stand.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.transform.IsChildOf(player.transform)).OrderBy(h => h.distance).ToArray();
                    if (floor.Length == 0) continue;
                    Vector3 eye = new Vector3(stand.x, floor[0].point.y + eyeHeight, stand.z);
                    float solid = range, best = float.PositiveInfinity;
                    RoadBackInteractable picked = null;
                    foreach (var hit in Physics.RaycastAll(eye, (aim - eye).normalized, range, ~0, QueryTriggerInteraction.Collide))
                    {
                        if (hit.transform.IsChildOf(player.transform)) continue;
                        if (!hit.collider.isTrigger) solid = Mathf.Min(solid, hit.distance);
                        if (hit.distance >= best) continue;
                        var found = hit.collider.GetComponentInParent<RoadBackInteractable>();
                        if (found && found.CanInteract && hit.distance <= found.MaxUseDistance) { picked = found; best = hit.distance; }
                    }
                    if (picked == target && best <= solid + 0.015f) return true;
                }
            return false;
        }

        private static void AssertAimable(RoadBackInteractable target, RoadBackPlayerController player, string what)
        {
            Assert.IsTrue(target.CanInteract, what + " is the next step.");
            Physics.SyncTransforms();
            Assert.IsTrue(CanBeAimedAt(target, player), what + " can be aimed at from where the player can stand.");
        }

        private static IEnumerator DriveUp(RoadBackState state)
        {
            Assert.IsTrue(state.RequestJeepDrive());
            Time.timeScale = 8f;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (state.JeepDriving && Time.realtimeSinceStartup < deadline) yield return null;
            for (int i = 0; i < 90; i++) yield return null; // the fade back in
            Time.timeScale = 1f;
            Assert.AreEqual(JeepPartsStage.Parked, state.JeepParts, "The Jeep parked.");
        }

        [UnityTest]
        public IEnumerator LoopTwo_EveryStepOfTheErrandCanBeReachedInOrder()
        {
            yield return Load(1, true);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            var spare = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.name == "Jeep Spare Battery");
            AssertAimable(spare, player, "Spare battery");
            spare.Interact(player);
            var bay = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.Action == JeepPartInteraction.PartAction.FitBattery);
            AssertAimable(bay, player, "Battery bay");
            // A null player skips the 3D wiring/bolt mini-game (covered in RoadBack3DMiniGamesTests); AssertAimable proves reach.
            bay.Interact(null);

            yield return DriveUp(state);
            var radio = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.Action == JeepPartInteraction.PartAction.RemoveRadio);
            AssertAimable(radio, player, "Cab radio at the parking spot");
            // A null player skips the 3D wiring/bolt mini-game (covered in RoadBack3DMiniGamesTests); AssertAimable proves reach.
            radio.Interact(null);
            Assert.IsTrue(state.HasJeepRadio);

            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            AssertAimable(desk, player, "Desk radio");
            desk.Interact(player);
            Assert.IsFalse(state.NeedsJeepRadio, "The radio is fitted and powered from the Jeep.");
        }

        [UnityTest]
        public IEnumerator LoopOne_ButcherStaysOutsideTheLatchedDoor_UntilTheBatteryIsTaken()
        {
            yield return Load(0, false);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var butcher = StalkerController.FindMain();
            var latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            Time.timeScale = 4f;
            butcher.OnRadioRoomLatched(latch.transform.position, player);

            yield return new WaitForSeconds(10f);
            Assert.IsTrue(butcher.gameObject.activeSelf, "He is still outside after the door slam.");

            Assert.IsTrue(state.TryTakeJeepBattery());
            yield return new WaitForSeconds(6f); // he walks off down the ramp first
            Assert.IsFalse(butcher.gameObject.activeSelf, "Taking the battery sends him away.");
        }

        [UnityTest]
        public IEnumerator LoopOne_StationBattery_DriveUp_And_DriveDownDoorCanBeReached()
        {
            yield return Load(0, false);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            var battery = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.name == "Jeep Station Battery");
            Assert.IsFalse(battery.CanInteract, "Not before the radio room is latched.");
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            AssertAimable(battery, player, "Station battery");
            Assert.IsTrue(battery.GetComponentsInChildren<Transform>(true).Any(t => t.name == JeepPartInteraction.BatteryModelName),
                "The station battery shows the battery model, not a box.");
            battery.Interact(player);
            var bay = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.Action == JeepPartInteraction.PartAction.FitBattery);
            AssertAimable(bay, player, "Battery bay");
            // A null player skips the 3D wiring/bolt mini-game (covered in RoadBack3DMiniGamesTests); AssertAimable proves reach.
            bay.Interact(null);

            yield return DriveUp(state);
            var radio = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.Action == JeepPartInteraction.PartAction.RemoveRadio);
            // The foot of the switchback descent, where it meets RescueRoad.
            Assert.Less(Vector2.Distance(new Vector2(radio.transform.position.x, radio.transform.position.z), new Vector2(155f, 38f)), 6f,
                "The Jeep parks at the foot of the descent.");
            Assert.IsTrue(Object.FindAnyObjectByType<RadioRoomDoorLatch>().IsEastUnlocked, "The way up into the station is open.");
            AssertAimable(radio, player, "Cab radio at the parking spot");
            // A null player skips the 3D wiring/bolt mini-game (covered in RoadBack3DMiniGamesTests); AssertAimable proves reach.
            radio.Interact(null);
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            AssertAimable(desk, player, "Desk radio");
            desk.Interact(player);
            Assert.IsTrue(state.AcknowledgeSos());

            var door = Object.FindAnyObjectByType<RescueTruckInteractable>();
            AssertAimable(door, player, "The Jeep's door at the parking spot");
        }

        [UnityTest]
        public IEnumerator Handset_CanBeAimedAtOnTheBench_AndIsExaminedWhenTaken()
        {
            yield return Load(0, false);
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            typeof(RoadBackFieldKit).GetProperty("Entered").SetValue(kit, true); // as if the ladder had been climbed
            var handset = Object.FindObjectsByType<RoadBackYardInteraction>().Single(y => y.Action == YardAction.Handset);
            AssertAimable(handset, player, "Handset on the bench");

            handset.Interact(player);
            Assert.IsTrue(kit.HasHandset);
            Assert.IsTrue(kit.Examining, "The new handset is turned over before it is put away.");
            float deadline = Time.realtimeSinceStartup + 10f;
            while (kit.Examining && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(kit.Examining);
        }

        [UnityTest]
        public IEnumerator Wreck_FirstVisitOffersThePhone()
        {
            yield return Load(0, false);
            var wreck = Object.FindAnyObjectByType<WreckAmbience>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var hull = wreck.transform.Find("WreckCollider");
            player.TeleportTo(hull.position + new Vector3(0f, 0f, -3f), 0f, true);
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!wreck.PhoneHintShown && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(wreck.PhoneHintShown);
        }

        /// <summary>
        /// Regression: the station battery was once placed by a ray from above and ended up on the roof
        /// (y 11.6), where nobody could find it. The radio room is x 145-153, z 73-81 with its floor at y 8.
        /// </summary>
        [UnityTest]
        public IEnumerator LoopOne_StationBattery_LiesOnTheFloorInsideTheRadioRoom()
        {
            yield return Load(0, false);
            var battery = Object.FindObjectsByType<JeepPartInteraction>().Single(p => p.name == "Jeep Station Battery");
            Vector3 p = battery.transform.position;
            Assert.That(p.x, Is.InRange(145.6f, 152.4f), "Inside the radio room (x).");
            Assert.That(p.z, Is.InRange(73.6f, 80.4f), "Inside the radio room (z).");
            Assert.That(p.y, Is.InRange(7.9f, 8.6f), "On the floor, not on the roof.");
        }

        /// <summary>
        /// Regression: latching the west door trapped the player inside. The latch now unbolts both
        /// doors from inside, so the battery can be carried back to the Jeep.
        /// </summary>
        [UnityTest]
        public IEnumerator LoopOne_LatchedRoom_CanBeUnboltedFromInside_BothDoorsOpen()
        {
            yield return Load(0, false);
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();

            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = new Vector3(147.2f, 8.1f, 76f);
            controller.enabled = true;
            Physics.SyncTransforms();

            latch.Interact(player);
            Assert.IsTrue(latch.IsWestLatched, "The door latches behind the player.");
            Assert.IsFalse(latch.IsEastUnlocked);
            Assert.IsTrue(latch.CanInteract, "A latched room can still be unbolted from inside.");
            StringAssert.Contains("Unbolt", latch.Prompt);
            AssertAimable(latch, player, "The door latch from inside the room");

            latch.Interact(player);
            Assert.IsFalse(latch.IsWestLatched, "The west door opens again.");
            Assert.IsTrue(latch.IsEastUnlocked, "The east exit opens too.");
            Assert.IsFalse(latch.CanInteract, "Nothing left to unbolt.");
            var westBlocker = (Collider)typeof(RadioRoomDoorLatch)
                .GetField("westDoorBlocker", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(latch);
            Assert.IsFalse(westBlocker.enabled, "Nothing blocks the west doorway.");
            Assert.IsTrue(state.RadioRoomLatched, "The Butcher stays away: the story state is unchanged.");
        }

        [UnityTest]
        public IEnumerator Drive_ShowsTheSpeedometerAndBrakeCue()
        {
            yield return Load(0, false);
            var state = RoadBackState.Instance;
            var root = Object.FindAnyObjectByType<RoadBackHUD>().Root;

            state.SetJeepDriving(true);
            state.SetJeepSpeed(80f);
            yield return null;
            yield return null;
            Assert.IsNotNull(root.Q("jeep-drive-hud"), "The speedometer follows the drive.");
            Assert.AreEqual("80", root.Q<Label>("jeep-speed").text);

            state.MarkBrakesFailed();
            Assert.AreEqual("Brake [Space]", root.Q<Label>("jeep-brake-text").text);

            state.SetJeepDriving(false);
            Assert.IsNull(root.Q("jeep-drive-hud"));
        }
    }
}
#endif
