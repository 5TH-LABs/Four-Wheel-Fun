#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>The player must be able to pause while the Jeep drives itself.</summary>
    public class RoadBackJeepPauseTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        private Keyboard keyboard;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorInput;

        [SetUp]
        public void SetUp()
        {
            // A headless run has no focused window, so Unity would drop the simulated key.
            background = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
        }

        private IEnumerator PressEscape()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator Escape_PausesAndResumes_DuringTheDrive()
        {
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
            var state = RoadBackState.Instance;
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();

            // Control: proves the simulated key reaches the game at all.
            yield return PressEscape();
            Assert.IsTrue(state.IsPaused, "Escape pauses on foot.");
            yield return PressEscape();
            Assert.IsFalse(state.IsPaused, "Escape resumes on foot.");

            state.SetJeepDriving(true);

            yield return PressEscape();
            Assert.IsTrue(state.IsPaused, "Escape pauses mid-drive.");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(DisplayStyle.Flex, hud.Root.Q("pause").resolvedStyle.display, "The pause menu is visible.");
            Assert.IsTrue(state.IsTransitioning, "Walkie calls and the shed bell wait while driving.");

            yield return PressEscape();
            Assert.IsFalse(state.IsPaused, "Escape resumes.");
            Assert.AreEqual(1f, Time.timeScale);

            state.SetJeepDriving(false);
            Assert.IsFalse(state.IsTransitioning, "Control returns after the drive.");
        }
    }
}
#endif
