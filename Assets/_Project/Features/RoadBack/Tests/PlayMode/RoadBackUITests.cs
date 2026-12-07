using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackUITests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static IEnumerator Load(bool skipFrontEnd)
        {
            RoadBackHUD.SkipFrontEnd = skipFrontEnd;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 4; i++) yield return null;
        }

        private static bool Visible(RoadBackHUD hud, string name) => hud.Root.Q(name).resolvedStyle.display == DisplayStyle.Flex;

        private static void Press(RoadBackHUD hud, string button)
        {
            var element = hud.Root.Q<Button>(button);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = element;
            element.SendEvent(submit);
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator FrontEnd_SafetyThenTitleThenPlay()
        {
            yield return Load(false);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsTrue(Visible(hud, "safety"));
            Assert.AreEqual(0f, Time.timeScale, "Game must wait behind the menus.");
            Assert.IsTrue(hud.TryCloseOpenPanel(), "Esc must not open pause over the menus.");

            Press(hud, "safety-ok");
            yield return null;
            Assert.IsTrue(Visible(hud, "title"));

            Press(hud, "play");
            yield return null;
            Assert.IsTrue(Visible(hud, "comic"), "First play shows the comic intro.");
            for (int i = 0; i < 4; i++)
            {
                Press(hud, "comic-next");
                yield return null;
            }
            yield return null;
            Assert.IsFalse(Visible(hud, "title"));
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Visible(hud, "hud"));
        }

        [UnityTest]
        public IEnumerator Panels_OpenAndCloseWithEsc()
        {
            yield return Load(true);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            hud.OpenNotePanel("Title", "Body");
            yield return null;
            Assert.IsTrue(Visible(hud, "note"));
            Assert.IsTrue(RoadBackState.Instance.IsInModalPanel);
            Assert.IsTrue(hud.TryCloseOpenPanel());
            yield return null;
            Assert.IsFalse(Visible(hud, "note"));

            RoadBackState.Instance.SetPaused(true);
            yield return null;
            yield return null;
            Assert.IsTrue(Visible(hud, "pause"));
            Press(hud, "resume");
            yield return null;
            Assert.IsFalse(RoadBackState.Instance.IsPaused);
        }
    }
}
