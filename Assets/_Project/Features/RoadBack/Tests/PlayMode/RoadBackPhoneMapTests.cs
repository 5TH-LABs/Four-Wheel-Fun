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
    }
}
