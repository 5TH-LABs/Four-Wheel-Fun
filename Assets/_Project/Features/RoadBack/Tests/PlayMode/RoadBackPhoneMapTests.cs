using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackPhoneMapTests
    {
        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Phone_RaisesHidesWhenPausedAndLeavesTorchOn()
        {
            RoadBackHUD.SkipFrontEnd = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 4; i++) yield return null;

            var map = Object.FindAnyObjectByType<RoadBackPhoneMap>();
            var kit = map.GetComponent<RoadBackFieldKit>();
            Assert.IsFalse(map.Shown);
            Assert.AreEqual(440, map.Map.width);

            map.Toggle();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(map.Shown);
            var words = map.GetComponentsInChildren<TextMesh>();
            Assert.AreEqual(1, words.Length, "No place names on the phone.");
            Assert.AreEqual("NO SIGNAL", words[0].text);
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool);
            Assert.IsTrue(kit.TorchOn);

            RoadBackState.Instance.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(map.Shown, "Put away behind the pause menu.");

            RoadBackState.Instance.SetPaused(false);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(map.Shown, "Comes back after resuming.");

            map.Toggle();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(map.Shown);
        }

        [UnityTest]
        public IEnumerator Phone_FindsAWeakSignalAfterTheSosAndMoreFromTheMainland()
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true; // the mainland reply only exists in the last-signal loop
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;

            var map = Object.FindAnyObjectByType<RoadBackPhoneMap>();
            var state = RoadBackState.Instance;
            map.Toggle();
            yield return new WaitForSecondsRealtime(0.4f);
            var words = map.GetComponentInChildren<TextMesh>();
            Assert.AreEqual(0, map.SignalBars);
            Assert.AreEqual("NO SIGNAL", words.text);

            RoadBackLastSignalTests.RecoverJeepRadioAndInstallGeneratorParts(state);
            Assert.IsTrue(state.StartGenerator());
            Assert.IsTrue(state.LatchRadioRoom());
            Assert.IsTrue(state.AcknowledgeSos());
            yield return null;
            Assert.That(map.SignalBars, Is.InRange(1, 2), "Low signal once the SOS is answered.");
            Assert.AreEqual("SIGNAL FOUND", words.text);

            map.Toggle(); // put it away: the mainland reply brings it up by itself
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(map.Shown);
            var puzzle = Object.FindAnyObjectByType<TowerRelayPuzzle>();
            puzzle.Flip(0);
            puzzle.Flip(1);
            Assert.IsTrue(state.TransmitToMainland());
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(map.Shown);
            Assert.That(map.SignalBars, Is.InRange(2, 3), "Low to mid signal when the mainland answers.");
        }

        [UnityTest]
        public IEnumerator ScreenEffects_ShowHitAndCheckpoint()
        {
            RoadBackHUD.SkipFrontEnd = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 4; i++) yield return null;

            var effects = Object.FindAnyObjectByType<RoadBackScreenEffects>();
            Assert.IsNotNull(effects);
            Assert.IsNotNull(effects.Eyes, "Rain in the eyes is on the player camera.");
            Assert.AreEqual(0f, effects.HurtAmount);
            Assert.IsNull(effects.CheckpointNote);

            Assert.IsTrue(RoadBackState.Instance.TakeDamage());
            yield return null;
            Assert.Greater(effects.HurtAmount, 0.5f);

            RoadBackState.Instance.CollectCable();
            yield return null;
            Assert.AreEqual("Checkpoint saved", effects.CheckpointNote);
        }
    }
}
