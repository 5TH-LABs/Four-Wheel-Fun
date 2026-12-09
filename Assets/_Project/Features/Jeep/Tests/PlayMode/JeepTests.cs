#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using FWF.RoadBack;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.Jeep.Tests
{
    public sealed class JeepTests
    {
        private const string TestScene = "Assets/_Project/Features/Jeep/Scenes/JeepTest.unity";
        private Keyboard keyboard;
        private InputSettings previousInputSettings;
        private bool previousRunInBackground;

        private static IEnumerator Load(int wakes, bool rescueCompleted)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = wakes;
            RoadBackState.RescueLoopCompleted = rescueCompleted;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(TestScene, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 4; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (previousInputSettings != null)
            {
                var testSettings = InputSystem.settings;
                InputSystem.settings = previousInputSettings;
                previousInputSettings = null;
                Application.runInBackground = previousRunInBackground;
                Object.Destroy(testSettings);
            }
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator LoopOneRejectsEveryPartsActionEvenAfterDeath()
        {
            yield return Load(0, false);
            AssertAllPartsRejected();
            yield return Load(1, false); // The ordinary death reload also increments the wake counter.
            AssertAllPartsRejected();
            yield return Load(0, true); // A completion flag alone cannot unlock the parts.
            AssertAllPartsRejected();
        }

        private static void AssertAllPartsRejected()
        {
            var state = RoadBackState.Instance;
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var parts = Object.FindObjectsByType<JeepPartInteraction>();
            Assert.That(parts.Length, Is.EqualTo(3));
            foreach (var part in parts)
            {
                Assert.IsFalse(part.CanInteract, part.Prompt);
                part.Interact(null);
            }
            Assert.IsFalse(state.TryTakeJeepBattery());
            Assert.IsFalse(state.TryFitJeepBattery());
            Assert.IsFalse(state.TryRemoveJeepRadio(kit));
            Assert.IsFalse(kit.HasHandset);
            Assert.That(state.JeepParts, Is.EqualTo(JeepPartsStage.AtTarp));
        }

        [UnityTest]
        public IEnumerator LoopTwoCarriesJeepRadioToDispatchAndRequiresAllRelays()
        {
            yield return Load(1, true);
            var state = RoadBackState.Instance;
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var wreck = Object.FindAnyObjectByType<WreckAmbience>();
            var take = Part(JeepPartInteraction.PartAction.TakeBattery);
            var fit = Part(JeepPartInteraction.PartAction.FitBattery);
            var remove = Part(JeepPartInteraction.PartAction.RemoveRadio);
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            Assert.IsFalse(kit.HasHandset);
            Assert.IsFalse(kit.TakeHandset());
            Assert.IsFalse(wreck.CabRadioOn);
            Assert.IsEmpty(state.DiscoveredClues, "A missed station note cannot block the route.");
            Assert.IsFalse(state.FuseCollected || state.CableCollected);
            StringAssert.Contains("tarp by the wreck", state.CurrentObjective);
            state.MarkWreckReached();
            state.MarkWashoutReached();
            state.MarkRoadReturned();
            StringAssert.Contains("tarp by the wreck", state.CurrentObjective);
            desk.Transmit();
            StringAssert.Contains("Bring the Jeep radio", desk.StatusMessage);

            fit.Interact(null);
            remove.Interact(null);
            Assert.That(state.JeepParts, Is.EqualTo(JeepPartsStage.AtTarp));
            Assert.IsTrue(take.CanInteract);
            take.Interact(null);
            state.NotifyCheckpointRestored();
            Assert.IsFalse(take.CanInteract);
            Assert.IsTrue(fit.CanInteract);
            Assert.IsFalse(remove.CanInteract);

            fit.Interact(null);
            Assert.IsTrue(remove.CabLit && remove.RadioPowered && wreck.CabRadioOn);
            state.NotifyCheckpointRestored();
            Assert.IsTrue(remove.CanInteract);
            remove.Interact(null);
            Assert.IsFalse(remove.CanInteract);
            Assert.IsTrue(remove.CabLit);
            Assert.IsFalse(remove.RadioPowered || wreck.CabRadioOn);
            state.NotifyCheckpointRestored();
            Assert.IsTrue(kit.HasHandset && state.HasJeepRadio);
            Assert.IsFalse(kit.Entered || kit.ClearedCulvert, "The radio replaces the handset step.");

            Object.FindAnyObjectByType<PickupItemInteractable>().Interact(null);
            Assert.IsTrue(state.CollectCable()); // This isolated station fixture starts beyond the culvert.
            var generator = Object.FindAnyObjectByType<GeneratorPanelController>();
            generator.TryInstallFuse();
            generator.TryInstallCable();
            generator.ToggleCircuit(GeneratorInteractKind.YardBreaker);
            generator.ToggleCircuit(GeneratorInteractKind.RouteSelector);
            generator.TryPullLever();
            Assert.IsTrue(state.GeneratorRunning);
            var latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            latch.Interact(null);
            Assert.IsTrue(state.RadioRoomLatched);

            desk.Interact(null);
            desk.SetFrequency(RadioStations.RescueFrequency);
            desk.Tick(RadioDeskInteractable.LockSeconds, 0f);
            Assert.IsTrue(desk.Locked);
            desk.Transmit();
            yield return new WaitForSeconds(3.2f);
            Assert.IsTrue(state.SosAcknowledged && latch.IsEastUnlocked);
            Assert.IsFalse(state.ActivateBeacon());

            var puzzle = Object.FindAnyObjectByType<TowerRelayPuzzle>();
            var transmitter = Object.FindAnyObjectByType<TowerRelayTransmitter>();
            var switches = Object.FindObjectsByType<TowerRelaySwitch>();
            switches.Single(relay => relay.Prompt == "Throw relay 1").Interact(null);
            Assert.That(Enumerable.Range(0, 3).Count(puzzle.IsLampOn), Is.LessThan(3));
            transmitter.Interact(null);
            Assert.IsFalse(state.TransmitToMainland());
            Assert.That(state.Ending, Is.EqualTo(RoadBackEnding.None));

            switches.Single(relay => relay.Prompt == "Throw relay 2").Interact(null);
            Assert.IsTrue(Enumerable.Range(0, 3).All(puzzle.IsLampOn));
            transmitter.Interact(null);
            Assert.That(state.Ending, Is.EqualTo(RoadBackEnding.SignalReceived));
        }

        [UnityTest]
        public IEnumerator BrakeInputDoesNotChangeSpeedAndCheckpointClearsDriveState()
        {
            yield return Load(0, false);
            previousInputSettings = InputSystem.settings;
            previousRunInBackground = Application.runInBackground;
            var testSettings = Object.Instantiate(previousInputSettings);
            // Batchmode has no focused Game view. Route the synthetic keyboard to the player anyway.
            testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            testSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            Application.runInBackground = true;
            InputSystem.settings = testSettings;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var controller = Object.FindAnyObjectByType<JeepDrivingHud>();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>().Root;
            var state = RoadBackState.Instance;
            float speed = 58f;
            controller.BeginDrive(() => speed);
            state.AddCaption("Engine rising");
            yield return null;
            Assert.IsTrue(state.IsTransitioning);
            Assert.IsTrue(hud.Q("hud").ClassListContains("hud-driving"));
            Assert.IsTrue(hud.Q("captions").Children().OfType<Label>().Any(label => label.text == "Engine rising"));

            controller.ShowBrakeCue();
            Assert.AreEqual("Brake [Space]", hud.Q<Label>("jeep-brake-text").text);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            speed = 116f;
            yield return null;
            yield return null;
            Assert.IsTrue(controller.BrakeFailed);
            Assert.AreEqual("BRAKES", hud.Q<Label>("jeep-brake-text").text);
            Assert.AreEqual("116", hud.Q<Label>("jeep-speed").text);

            state.NotifyCheckpointRestored();
            yield return null;
            Assert.IsFalse(controller.IsDriving || controller.BrakeFailed || state.IsTransitioning);
            Assert.IsNull(hud.Q("jeep-drive-hud"));
            Assert.IsFalse(hud.Q("hud").ClassListContains("hud-driving"));
        }

        [UnityTest]
        public IEnumerator DriveClearsAtCrashWithoutBrakeInput()
        {
            yield return Load(0, false);
            var state = RoadBackState.Instance;
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            state.AcknowledgeSos();
            Assert.IsTrue(state.ActivateBeacon());
            var controller = Object.FindAnyObjectByType<JeepDrivingHud>();
            controller.BeginDrive(() => 123f);
            controller.ShowBrakeCue();
            yield return new WaitForSeconds(2.7f);
            Assert.IsTrue(controller.BrakeFailed);
            Assert.IsTrue(state.TriggerEnding());
            Assert.IsFalse(controller.IsDriving || controller.BrakeFailed);
            Assert.That(state.Ending, Is.EqualTo(RoadBackEnding.LoopReset));
        }

        private static JeepPartInteraction Part(JeepPartInteraction.PartAction action) =>
            Object.FindObjectsByType<JeepPartInteraction>().Single(part => part.Action == action);
    }
}
#endif
