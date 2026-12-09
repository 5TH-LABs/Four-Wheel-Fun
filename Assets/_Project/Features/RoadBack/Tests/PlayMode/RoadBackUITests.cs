using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        public IEnumerator FrontEnd_WarningStudioHomeMenuThenPlay()
        {
            PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
            yield return Load(false);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsTrue(Visible(hud, "safety"));
            var poster = hud.Root.Q(className: "warning-art");
            Assert.Greater(poster.worldBound.height, 0f);
            Assert.AreEqual("startup_warning", poster.resolvedStyle.backgroundImage.texture?.name);
            Assert.AreNotSame(hud.Root.Q("warning-skip"), hud.Root.focusController.focusedElement,
                "Enter must not skip the warning unless the player focuses Skip.");
            Assert.IsTrue(RoadBackState.Instance.IsInStartFlow, "Game must wait behind the menus.");
            Assert.IsTrue(hud.TryCloseOpenPanel(), "Esc must not open pause over the menus.");

            Press(hud, "warning-skip");
            yield return null;
            Assert.IsFalse(Visible(hud, "safety"));
            Assert.IsTrue(Visible(hud, "startup-logo"), "The studio logo follows the warning.");

            yield return Load(false);
            hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsTrue(Visible(hud, "safety"));
            yield return new WaitForSecondsRealtime(4f);
            Assert.IsTrue(Visible(hud, "safety"), "The warning must remain visible while its timer runs.");
            float warningDeadline = Time.realtimeSinceStartup + 3f;
            while (Visible(hud, "safety") && Time.realtimeSinceStartup < warningDeadline)
                yield return null;
            Assert.IsFalse(Visible(hud, "safety"), "The warning must advance without input.");
            yield return null;

            // 1.2 Studio logo, a video that finishes by itself.
            Assert.IsTrue(Visible(hud, "startup"));
            Assert.IsTrue(Visible(hud, "startup-logo"));
            Assert.IsFalse(Visible(hud, "home-enter"));
            Assert.IsFalse(Visible(hud, "title"));
            var video = hud.GetComponent<UnityEngine.Video.VideoPlayer>();
            Assert.IsNotNull(video, "The studio logo is a video.");
            StringAssert.EndsWith("/Startup/studio.webm", video.url);

            // 2. Press to start: the art with a blinking prompt; the whole screen is the button.
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!Visible(hud, "home-enter") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(Visible(hud, "home-enter"), "Press-to-start follows the logo.");
            Assert.IsFalse(Visible(hud, "startup-logo"));
            Assert.AreEqual("startup_home", hud.Root.Q("startup-poster").resolvedStyle.backgroundImage.texture?.name);
            Assert.IsTrue(Visible(hud, "start-prompt"));
            Assert.IsTrue(hud.GetComponent<UnityEngine.Video.VideoPlayer>() == null, "The logo video is released.");
            var enter = hud.Root.Q("home-enter");
            Assert.That(enter.worldBound.width, Is.EqualTo(hud.Root.worldBound.width).Within(2f));
            Assert.That(enter.worldBound.height, Is.EqualTo(hud.Root.worldBound.height).Within(2f));
            Assert.AreSame(hud.Root.Q("home-enter"), hud.Root.focusController.focusedElement);
            Press(hud, "home-enter");
            yield return null;
            Assert.IsFalse(Visible(hud, "startup"));
            Assert.IsTrue(Visible(hud, "title"));
            var score = Object.FindAnyObjectByType<RoadBackScore>();
            Assert.AreEqual(RoadBackScore.Cue.Menu, score.CurrentCue);
            var rainSources = Object.FindAnyObjectByType<RainCycleController>().GetComponentsInChildren<AudioSource>();
            Assert.IsTrue(System.Array.TrueForAll(rainSources, s => !s.isPlaying && s.volume == 0f), "Rain must be silent on the title menu.");
            yield return new WaitForSecondsRealtime(0.35f);

            Press(hud, "play");
            yield return null;
            Assert.IsTrue(Visible(hud, "comic"), "First play shows the comic intro.");
            Assert.AreEqual(RoadBackScore.Cue.Game, score.CurrentCue, "Gameplay music starts on the first comic card.");
            Assert.IsTrue(System.Array.TrueForAll(rainSources, s => !s.isPlaying && s.volume == 0f), "Rain must stay silent during the opening cutscene.");
            var sources = score.GetComponents<AudioSource>();
            Assert.That(System.Array.Find(sources, source => source.clip != null && source.clip.name == "Menu").volume, Is.GreaterThan(0f));
            Assert.That(System.Array.Find(sources, source => source.clip != null && source.clip.name == "Game").volume, Is.GreaterThan(0f));
            Press(hud, "comic-skip");
            yield return null;
            Assert.IsFalse(Visible(hud, "title"));
            Assert.IsFalse(RoadBackState.Instance.IsInStartFlow);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Visible(hud, "hud"));
            yield return null;
            Assert.IsTrue(System.Array.Exists(rainSources, s => s.isPlaying && s.volume > 0f), "Rain must start once gameplay begins.");

            // Then you wake: eyes shut at first, under the eyelids; captions stay, the objective waits.
            yield return null;
            var wake = RoadBackWakeUp.Current;
            Assert.IsTrue(wake.IsPlaying, "Leaving the intro cards starts the wake-up.");
            Assert.IsTrue(Visible(hud, "eyelids"));
            var objective = hud.Root.Q(className: "objective");
            Assert.AreEqual(DisplayStyle.None, objective.resolvedStyle.display, "No objective with your eyes shut.");
            Assert.AreEqual(DisplayStyle.Flex, hud.Root.Q("captions").resolvedStyle.display, "Captions stay readable.");
            yield return new WaitForSeconds(wake.Duration + 0.3f);
            Assert.IsFalse(Visible(hud, "eyelids"));
            Assert.AreEqual(DisplayStyle.Flex, objective.resolvedStyle.display);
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
            foreach (var name in new[] { "music-volume", "sfx-volume", "sensitivity", "fov", "captions-toggle", "effects-toggle", "fps-toggle" })
                Assert.AreEqual(game, Left(name), 1f, name);

            float graphics = hud.Root.Q("preset-low").worldBound.x;
            foreach (var name in new[] { "gfx-sun-shadows", "gfx-lamp-shadows", "gfx-grass", "gfx-rain", "gfx-near-plants" })
                Assert.AreEqual(graphics, Left(name), 1f, name);

            Assert.AreEqual(hud.Root.Q("preset-low").worldBound.y, hud.Root.Q("preset-high").worldBound.y, 1f,
                "preset buttons wrapped");
        }

        [UnityTest]
        public IEnumerator Settings_MusicAndSfxSlidersPersistAndUpdateVolume()
        {
            float prevMusic = PlayerPrefs.GetFloat(RoadBackGraphicsSettings.MusicVolumePreferenceKey, 1f);
            float prevSfx = PlayerPrefs.GetFloat(RoadBackGraphicsSettings.SfxVolumePreferenceKey, 1f);
            bool hadMusic = PlayerPrefs.HasKey(RoadBackGraphicsSettings.MusicVolumePreferenceKey);
            bool hadSfx = PlayerPrefs.HasKey(RoadBackGraphicsSettings.SfxVolumePreferenceKey);
            try
            {
                PlayerPrefs.DeleteKey(RoadBackGraphicsSettings.MusicVolumePreferenceKey);
                PlayerPrefs.DeleteKey(RoadBackGraphicsSettings.SfxVolumePreferenceKey);
                yield return Load(true);
                var hud = Object.FindAnyObjectByType<RoadBackHUD>();
                Press(hud, "title-settings");
                yield return null;

                var musicSlider = hud.Root.Q<Slider>("music-volume");
                var sfxSlider = hud.Root.Q<Slider>("sfx-volume");
                Assert.IsNotNull(musicSlider);
                Assert.IsNotNull(sfxSlider);
                musicSlider.value = 0.4f;
                sfxSlider.value = 0.65f;

                Assert.AreEqual(0.4f, RoadBackGraphicsSettings.CurrentMusicVolume, 0.001f);
                Assert.AreEqual(0.65f, RoadBackGraphicsSettings.CurrentSfxVolume, 0.001f);
                Assert.AreEqual(0.4f, PlayerPrefs.GetFloat(RoadBackGraphicsSettings.MusicVolumePreferenceKey), 0.001f);
                Assert.AreEqual(0.65f, PlayerPrefs.GetFloat(RoadBackGraphicsSettings.SfxVolumePreferenceKey), 0.001f);
            }
            finally
            {
                if (hadMusic) PlayerPrefs.SetFloat(RoadBackGraphicsSettings.MusicVolumePreferenceKey, prevMusic);
                else PlayerPrefs.DeleteKey(RoadBackGraphicsSettings.MusicVolumePreferenceKey);
                if (hadSfx) PlayerPrefs.SetFloat(RoadBackGraphicsSettings.SfxVolumePreferenceKey, prevSfx);
                else PlayerPrefs.DeleteKey(RoadBackGraphicsSettings.SfxVolumePreferenceKey);
                var options = Object.FindAnyObjectByType<RoadBackHUD>()?.GraphicsOptions;
                options?.SetMusicVolume(hadMusic ? prevMusic : 1f);
                options?.SetSfxVolume(hadSfx ? prevSfx : 1f);
            }
        }

        [Test]
        public void Upscaling_DlssUsesTheSameRenderScaleAsFsr()
        {
#if ENABLE_UPSCALER_FRAMEWORK && ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE
            var pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            RoadBackGraphicsSettings.AddDlssOptions(pipeline);
            var options = (DLSSOptions)pipeline.GetUpscalerOptions("Deep Learning Super Sampling 4");
            Assert.AreEqual(UpscalerResolutionMode.CustomScaling, options.resolutionMode);
            Object.DestroyImmediate(options);
            Object.DestroyImmediate(pipeline);
#else
            Assert.Ignore("DLSS is not compiled for this platform.");
#endif
        }

        [Test]
        public void Upscaling_FallsBackToWhatThisMachineCanRun()
        {
            var rtx = RoadBackGraphicsSettings.AvailableUpscalers(true, true);
            var other = RoadBackGraphicsSettings.AvailableUpscalers(false, true);
            var web = RoadBackGraphicsSettings.AvailableUpscalers(false, false);
            CollectionAssert.AreEqual(new[] { RoadBackGraphicsSettings.Upscaler.Dlss, RoadBackGraphicsSettings.Upscaler.Fsr }, rtx);
            CollectionAssert.AreEqual(new[] { RoadBackGraphicsSettings.Upscaler.Fsr }, other);
            CollectionAssert.AreEqual(new[] { RoadBackGraphicsSettings.Upscaler.Bilinear }, web);
            // A DLSS choice saved on an RTX machine must not stick on one without it.
            Assert.AreEqual(RoadBackGraphicsSettings.Upscaler.Fsr,
                RoadBackGraphicsSettings.ResolveUpscaler(RoadBackGraphicsSettings.Upscaler.Dlss, other));
            Assert.AreEqual(RoadBackGraphicsSettings.Upscaler.Fsr,
                RoadBackGraphicsSettings.ResolveUpscaler(RoadBackGraphicsSettings.Upscaler.Fsr, rtx));
        }

        [UnityTest]
        public IEnumerator Settings_UpscalingOnHighLowersResolutionButKeepsShadows()
        {
            yield return Load(true);
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var options = hud.GraphicsOptions;
            string[] keys = { RoadBackGraphicsSettings.PreferenceKey, RoadBackGraphicsSettings.PresetPreferenceKey,
                RoadBackGraphicsSettings.UpscalerPreferenceKey };
            var saved = new (bool has, int value)[keys.Length];
            for (int i = 0; i < keys.Length; i++) saved[i] = (PlayerPrefs.HasKey(keys[i]), PlayerPrefs.GetInt(keys[i]));
            try
            {
                Press(hud, "preset-high");
                yield return null;
                var full = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                float distance = full.shadowDistance;
                float scale = full.renderScale;

                Press(hud, "upscaling");
                yield return null;
                var scaled = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                Assert.IsFalse(options.IsEnabled(RoadBackGraphicsSettings.Option.FullRenderScale));
                Assert.Less(scaled.renderScale, scale);
                Assert.AreEqual(distance, scaled.shadowDistance);
                Assert.AreEqual(options.UpscalingLabel, hud.Root.Q<Button>("upscaling").text);

                // Cycling past the last choice returns to Off.
                for (int i = 0; i < 3 && options.UpscalingLabel != "Off"; i++) Press(hud, "upscaling");
                Assert.AreEqual("Off", options.UpscalingLabel);
            }
            finally
            {
                options.ApplyDefaults();
                for (int i = 0; i < keys.Length; i++)
                {
                    if (saved[i].has) PlayerPrefs.SetInt(keys[i], saved[i].value);
                    else PlayerPrefs.DeleteKey(keys[i]);
                }
            }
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
