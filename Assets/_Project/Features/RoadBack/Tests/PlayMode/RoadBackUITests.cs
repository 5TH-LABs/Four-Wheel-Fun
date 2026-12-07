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

        private bool hadSafety;
        private int safetyValue;

        [SetUp]
        public void Remember()
        {
            hadSafety = PlayerPrefs.HasKey(RoadBackState.SafetyNoticeAcceptedKey);
            safetyValue = PlayerPrefs.GetInt(RoadBackState.SafetyNoticeAcceptedKey);
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            Time.timeScale = 1f;
            if (hadSafety) PlayerPrefs.SetInt(RoadBackState.SafetyNoticeAcceptedKey, safetyValue);
            else PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
        }

        [UnityTest]
        public IEnumerator FrontEnd_SafetyThenTitleThenPlay()
        {
            PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
            yield return Load(false);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsTrue(Visible(hud, "safety"));
            Assert.IsTrue(RoadBackState.Instance.IsInStartFlow, "Game must wait behind the menus.");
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
            Assert.IsFalse(RoadBackState.Instance.IsInStartFlow);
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

        [UnityTest]
        public IEnumerator Settings_ControlsShareOneLeftEdgePerColumn()
        {
            yield return Load(true);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Press(hud, "title-settings");
            yield return null;
            yield return null;

            float Left(string name) => hud.Root.Q(name).Q(className: "unity-base-field__input").worldBound.x;
            float game = Left("volume");
            Assert.Greater(game, 0f, "layout did not run");
            foreach (var name in new[] { "sensitivity", "fov", "captions-toggle", "effects-toggle", "fps-toggle" })
                Assert.AreEqual(game, Left(name), 1f, name);

            float graphics = hud.Root.Q("preset-low").worldBound.x;
            foreach (var name in new[] { "gfx-sun-shadows", "gfx-lamp-shadows", "gfx-grass", "gfx-rain", "gfx-near-plants" })
                Assert.AreEqual(graphics, Left(name), 1f, name);

            Assert.AreEqual(hud.Root.Q("preset-low").worldBound.y, hud.Root.Q("preset-high").worldBound.y, 1f,
                "preset buttons wrapped");
        }

        [UnityTest]
        public IEnumerator Settings_GraphicsPresetAndRainToggleReachGraphicsSettings()
        {
            yield return Load(true);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var options = hud.GraphicsOptions;
            // Graphics choices are saved in PlayerPrefs; put them back afterwards.
            string[] keys = { RoadBackGraphicsSettings.PreferenceKey, RoadBackGraphicsSettings.PresetPreferenceKey };
            var saved = new (bool has, int value)[keys.Length];
            for (int i = 0; i < keys.Length; i++) saved[i] = (PlayerPrefs.HasKey(keys[i]), PlayerPrefs.GetInt(keys[i]));
            try
            {
                Press(hud, "preset-low");
                yield return null;
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.Low, options.CurrentPreset);
                var rain = hud.Root.Q<Toggle>("gfx-rain");
                rain.value = !rain.value;
                yield return null;
                Assert.AreEqual(rain.value, options.IsEnabled(RoadBackGraphicsSettings.Option.Rain));
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (saved[i].has) PlayerPrefs.SetInt(keys[i], saved[i].value);
                    else PlayerPrefs.DeleteKey(keys[i]);
                }
            }
        }
    }
}
