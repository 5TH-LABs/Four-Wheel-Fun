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
        public IEnumerator ScreenEffects_ShowHitAndCheckpoint()
        {
            RoadBackHUD.SkipFrontEnd = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 4; i++) yield return null;

            var effects = Object.FindAnyObjectByType<RoadBackScreenEffects>();
            Assert.IsNotNull(effects);
            Assert.AreEqual(0f, effects.HurtAmount);
            Assert.IsNull(effects.CheckpointNote);

            Assert.IsTrue(RoadBackState.Instance.TakeDamage());
            yield return null;
            Assert.Greater(effects.HurtAmount, 0.5f);

            RoadBackState.Instance.CollectCable();
            yield return null;
            Assert.AreEqual("Checkpoint saved", effects.CheckpointNote);
        }

        [Test]
        public void Wetness_BuildsInRainAndDriesUnderCover()
        {
            Assert.AreEqual(0f, RoadBackScreenEffects.StepWetness(0f, 0.2f, false, 10f), "Drizzle leaves the screen dry.");
            Assert.AreEqual(1f, RoadBackScreenEffects.StepWetness(0f, 1f, false, 10f), 0.001f);
            Assert.AreEqual(0f, RoadBackScreenEffects.StepWetness(1f, 1f, true, 10f), "A roof dries it.");
        }
    }
}
