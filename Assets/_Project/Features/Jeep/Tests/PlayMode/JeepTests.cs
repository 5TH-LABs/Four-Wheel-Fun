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
            var driveHud = hud.Q("jeep-drive-hud");
            Assert.IsNotNull(driveHud);
            Assert.IsTrue(driveHud.ClassListContains("jeep-hud"));
            Assert.IsFalse(driveHud.ClassListContains("card"));
            Assert.AreEqual("STATION 3 · JEEP", hud.Q<Label>("jeep-header-tab").text);
            Assert.AreEqual("BRK", hud.Q<Label>("jeep-brk-lamp").text);

            controller.ShowBrakeCue();
            Assert.AreEqual("Brake [Space]", hud.Q<Label>("jeep-brake-text").text);
            Assert.AreEqual("● BRAKE", hud.Q<Label>("jeep-brk-lamp").text);
            Assert.AreEqual(DisplayStyle.Flex, hud.Q("jeep-space-key").style.display.value);
            Assert.AreEqual(DisplayStyle.None, hud.Q("jeep-hazard-icon").style.display.value);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            speed = 116f;
            yield return null;
            yield return null;
            Assert.IsTrue(controller.BrakeFailed);
            Assert.AreEqual("BRAKES", hud.Q<Label>("jeep-brake-text").text);
            Assert.AreEqual("116", hud.Q<Label>("jeep-speed").text);
            Assert.AreEqual("FAULT · BRAKES", hud.Q<Label>("jeep-header-tab").text);
            Assert.AreEqual("! BRK ERR", hud.Q<Label>("jeep-brk-lamp").text);
            Assert.AreEqual(DisplayStyle.Flex, hud.Q("jeep-hazard-icon").style.display.value);
            Assert.AreEqual(DisplayStyle.None, hud.Q("jeep-space-key").style.display.value);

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
            state.TryTakeJeepBattery();
            state.TryFitJeepBattery();
            state.NotifyJeepParked();
            state.TryRemoveJeepRadio(null);
            state.TryInstallJeepRadio();
            Assert.IsTrue(state.AcknowledgeSos());
            var controller = Object.FindAnyObjectByType<JeepDrivingHud>();
            controller.BeginDrive(() => 123f);
            controller.ShowBrakeCue();
            yield return new WaitForSeconds(2.7f);
            Assert.IsTrue(controller.BrakeFailed);
            Assert.IsTrue(state.TriggerEnding());
            Assert.IsFalse(controller.IsDriving || controller.BrakeFailed);
            Assert.That(state.Ending, Is.EqualTo(RoadBackEnding.LoopReset));
        }
    }
}
#endif
