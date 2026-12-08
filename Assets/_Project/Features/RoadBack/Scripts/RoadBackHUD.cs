using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace FWF.RoadBack
{
    /// <summary>
    /// All Road Back screens (UI Toolkit). Layout: UI/Resources/RoadBackUI.uxml, look: RoadBackUI.uss.
    /// Gameplay scripts only call the public methods; the screens read the rest from RoadBackState.
    /// </summary>
    public class RoadBackHUD : MonoBehaviour
    {
        /// <summary>
        /// True skips the safety notice and title on the next scene load (Restart and tests).
        /// Same flag as RoadBackState.SkipStartFlowOnNextLoad, which owns the start flow.
        /// </summary>
        public static bool SkipFrontEnd
        {
            get => RoadBackState.SkipStartFlowOnNextLoad;
            set => RoadBackState.SkipStartFlowOnNextLoad = value;
        }

        private RoadBackPlayerController player;
        private RoadBackGraphicsSettings graphicsSettings;
        private RainCycleController rain;
        private StalkerController stalker;
        private StalkerController[] allStalkers;

        private VisualElement root;
        private VisualElement hud, note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending;
        private Button bonnetExit;
        private VisualElement crosshair, stamina, staminaFill, sketch, sketchBar, sketchFill, captions, needle;
        private Label objective, fuseBadge, cableBadge, rainBadge, toast, prompt, posture, sketchText, debug,
            noteTitle, noteLeft, noteRight, lamp, radioCaption, radioStatus, fadeText, endingTitle, endingBody;
        private readonly Label[] captionLabels = new Label[4];
        private readonly Button[] channelButtons = new Button[3];

        private static bool startupCompleted;
        private VideoPlayer startupPlayer;
        private RenderTexture startupTexture;
        private bool homeActive;
        private float studioTimeout;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStartup() => startupCompleted = false;

        private float fadeAlpha;
        private string fadeMessage;
        private bool showEndingOverlay;
        private bool noteOpen, radioOpen, journalOpen;
        private int openedFrame = -1;
        private Action onNoteClosed;
        private RadioDeskInteractable activeRadioDesk;
        private VisualElement subScreen; // controls, settings or credits

        // Patrol mini-map: 5 patrol legs, each fades when it hasn't been watched for a while.
        private float sketchVisibleTimer;
        private float sketchFillProgress;
        private string sketchArrowLabel = "No leg observed yet";
        private bool sketchHasPauseDot;
        private bool sketchOffPatrol;
        private bool sketchSightLost;
        private readonly float[] legFreshness = new float[5];
        private int lastObservedLegIndex = -1;
        private float pauseMarkerFreshness;
        private const float ObservationFadeSeconds = 12f;
        private VisualElement sketchMap;
        private Label sketchPause;

        // FPS readout, refreshed 4 times a second.
        private Label fpsBadge;
        private float fpsAccumTime;
        private int fpsAccumFrames;
        private Coroutine warningTimer;
        private Label presetLabel;
        private readonly (RoadBackGraphicsSettings.Option option, Toggle toggle, bool inverted)[] graphicsToggles =
            new (RoadBackGraphicsSettings.Option, Toggle, bool)[5];
        private bool captureOrEndingActive;

        private float voiceTimer;
        private VisualElement voice, comic, comicImage;
        private Label voiceSpeaker, voiceText, health, comicText;
        private int comicPage;
        private float comicTimeRemaining;
        private const float ComicPageSeconds = 3.5f;

        private string toastText;
        private float toastTimer;

        /// <summary>Safety notice, title or comic is showing (RoadBackState's start flow).</summary>
        public bool FrontEndOpen => RoadBackState.Instance != null && RoadBackState.Instance.IsInStartFlow;
        public VisualElement Root => root;
        public bool IsNoteOpen => noteOpen;
        public bool IsRadioOpen => radioOpen;
        internal RoadBackGraphicsSettings GraphicsOptions => graphicsSettings;

        private void Awake()
        {
            var document = gameObject.GetComponent<UIDocument>();
            if (document == null) document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = Resources.Load<PanelSettings>("RoadBackPanel");
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("RoadBackUI");
            root = document.rootVisualElement;
            root.style.flexGrow = 1f;
            Bind();
        }

        private void Bind()
        {
            hud = root.Q("hud"); note = root.Q("note"); radio = root.Q("radio"); journal = root.Q("journal");
            bonnetExit = root.Q<Button>("bonnet-exit");
            pause = root.Q("pause"); safety = root.Q("safety"); title = root.Q("title"); controls = root.Q("controls");
            settings = root.Q("settings"); credits = root.Q("credits"); fade = root.Q("fade"); ending = root.Q("ending");
            crosshair = root.Q("crosshair"); stamina = root.Q("stamina"); staminaFill = root.Q("stamina-fill");
            sketch = root.Q("sketch"); sketchBar = root.Q("sketch-bar"); sketchFill = root.Q("sketch-fill");
            captions = root.Q("captions"); needle = root.Q("needle");
            voice = root.Q("voice"); comic = root.Q("comic"); comicImage = root.Q("comic-image");
            voiceSpeaker = root.Q<Label>("voice-speaker"); voiceText = root.Q<Label>("voice-text");
            health = root.Q<Label>("health"); comicText = root.Q<Label>("comic-text");

            objective = root.Q<Label>("objective-text"); fuseBadge = root.Q<Label>("fuse-badge");
            cableBadge = root.Q<Label>("cable-badge"); rainBadge = root.Q<Label>("rain-badge");
            toast = root.Q<Label>("toast"); prompt = root.Q<Label>("prompt"); posture = root.Q<Label>("posture");
            sketchText = root.Q<Label>("sketch-text"); debug = root.Q<Label>("debug");
            noteTitle = root.Q<Label>("note-title"); noteLeft = root.Q<Label>("note-left");
            noteRight = root.Q<Label>("note-right"); lamp = root.Q<Label>("lamp");
            radioCaption = root.Q<Label>("radio-caption"); radioStatus = root.Q<Label>("radio-status");
            fadeText = root.Q<Label>("fade-text"); endingTitle = root.Q<Label>("ending-title");
            endingBody = root.Q<Label>("ending-body");
            fpsBadge = root.Q<Label>("fps");
            presetLabel = root.Q<Label>("preset-label"); sketchPause = root.Q<Label>("sketch-pause");
            sketchMap = root.Q("sketch-map");
            sketchMap.generateVisualContent += DrawPatrolMap;

            for (int i = 0; i < captionLabels.Length; i++)
            {
                captionLabels[i] = new Label();
                captionLabels[i].AddToClassList("caption");
                captions.Add(captionLabels[i]);
            }

            for (int i = 0; i < channelButtons.Length; i++)
            {
                int channel = i;
                channelButtons[i] = root.Q<Button>("channel-" + i);
                channelButtons[i].clicked += () => activeRadioDesk?.SelectChannel(channel);
            }

            Click("note-close", CloseNotePanel);
            Click("bonnet-exit", () => player?.LeaveWreckBonnet());
            Click("radio-send", () => activeRadioDesk?.TransmitCurrentChannel());
            Click("radio-close", CloseRadioPanel);
            Click("journal-close", CloseJournal);
            Click("resume", () => RoadBackState.Instance?.SetPaused(false));
            Click("pause-controls", () => OpenSub(controls));
            Click("pause-settings", () => OpenSub(settings));
            Click("restart", () => RoadBackState.Instance?.RestartRun());
            Click("to-title", BackToTitle);
            Click("warning-skip", () => FinishWarning(true));
            Click("home-enter", EnterMenu);
            Click("play", PlayPressed);
            Click("comic-next", () => ShowComicPage(comicPage + 1));
            Click("comic-skip", StartGame);
            Click("title-controls", () => OpenSub(controls));
            Click("title-settings", () => OpenSub(settings));
            Click("title-credits", () => OpenSub(credits));
            Click("quit", Application.Quit);
            Click("controls-back", CloseSub);
            Click("settings-back", CloseSub);
            Click("credits-back", CloseSub);
            Click("ending-again", WakeUp);
            Show(root.Q("quit"), Application.platform != RuntimePlatform.WebGLPlayer);

            foreach (var screen in new[] { note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending, sketch, debug, comic, voice, fpsBadge, bonnetExit, root.Q("startup-video") })
                Show(screen, false);
        }

        private void Start()
        {
            if (!GetComponent<RoadBackScreenEffects>()) gameObject.AddComponent<RoadBackScreenEffects>();
            player = FindAnyObjectByType<RoadBackPlayerController>();
            rain = FindAnyObjectByType<RainCycleController>();
            stalker = StalkerController.FindMain();
            allStalkers = FindObjectsByType<StalkerController>();
            graphicsSettings = new RoadBackGraphicsSettings(gameObject.scene);

            var state = RoadBackState.Instance;
            if (state != null)
            {
                state.CaptureTriggered += HandleCapture;
                state.EndingTriggered += HandleEnding;
                state.Died += HandleDeath;
            }
            RoadBackSettings.Apply(state);
            BindSettings(state);

            // RoadBackState decides whether this load starts on the safety notice, the title, or in the game.
            if (state != null && state.IsInStartFlow && !startupCompleted)
            {
                Show(safety, true);
                warningTimer = StartCoroutine(AdvanceWarning());
            }
            else if (state != null && state.IsOnTitleScreen)
            {
                ShowTitle();
            }
        }

        private void BindSettings(RoadBackState state)
        {
            var volume = root.Q<Slider>("volume");
            var sensitivity = root.Q<Slider>("sensitivity");
            var fov = root.Q<Slider>("fov");
            var captionsToggle = root.Q<Toggle>("captions-toggle");
            var effects = root.Q<Toggle>("effects-toggle");
            var showFps = root.Q<Toggle>("fps-toggle");
            volume.SetValueWithoutNotify(graphicsSettings.MasterVolume);
            sensitivity.SetValueWithoutNotify(RoadBackSettings.Sensitivity);
            captionsToggle.SetValueWithoutNotify(RoadBackSettings.Captions);
            if (state != null)
            {
                effects.SetValueWithoutNotify(state.ReduceCameraMotion);
                fov.SetValueWithoutNotify(state.FieldOfView);
            }
            showFps.SetValueWithoutNotify(graphicsSettings.ShowFpsCounter);
            volume.RegisterValueChangedCallback(e => graphicsSettings.SetMasterVolume(e.newValue));
            sensitivity.RegisterValueChangedCallback(e => { RoadBackSettings.Sensitivity = e.newValue; RoadBackSettings.Apply(state); });
            captionsToggle.RegisterValueChangedCallback(e => { RoadBackSettings.Captions = e.newValue; RoadBackSettings.Apply(state); });
            effects.RegisterValueChangedCallback(e => { if (state != null) state.ReduceCameraMotion = e.newValue; });
            fov.RegisterValueChangedCallback(e => { if (state != null) state.FieldOfView = e.newValue; });
            showFps.RegisterValueChangedCallback(e => graphicsSettings.SetShowFpsCounter(e.newValue));
            ShowValue(volume, v => Mathf.RoundToInt(v * 100f) + "%");
            ShowValue(sensitivity, v => Mathf.RoundToInt(v * 100f).ToString());
            ShowValue(fov, v => Mathf.RoundToInt(v) + "\u00b0");

            // Graphics presets and options (logic lives in RoadBackGraphicsSettings).
            Click("preset-low", () => ApplyPreset(RoadBackGraphicsSettings.Preset.Low));
            Click("preset-medium", () => ApplyPreset(RoadBackGraphicsSettings.Preset.Medium));
            Click("preset-high", () => ApplyPreset(RoadBackGraphicsSettings.Preset.High));
            BindGraphicsToggle(0, "gfx-sun-shadows", RoadBackGraphicsSettings.Option.DirectionalShadows, false);
            BindGraphicsToggle(1, "gfx-lamp-shadows", RoadBackGraphicsSettings.Option.LocalShadows, false);
            BindGraphicsToggle(2, "gfx-grass", RoadBackGraphicsSettings.Option.Grass, false);
            BindGraphicsToggle(3, "gfx-rain", RoadBackGraphicsSettings.Option.Rain, false);
            Click("upscaling", () => { graphicsSettings.CycleUpscaling(); SyncGraphicsControls(); });
            BindGraphicsToggle(4, "gfx-near-plants", RoadBackGraphicsSettings.Option.FullVegetationDistance, true);
            SyncGraphicsControls();
        }

        // The same read-out beside every slider. Call after the slider has its starting value.
        private static void ShowValue(Slider slider, System.Func<float, string> format)
        {
            var readout = new Label(format(slider.value)) { name = slider.name + "-value" };
            readout.AddToClassList("slider-value");
            slider.Add(readout);
            slider.RegisterValueChangedCallback(e => readout.text = format(e.newValue));
        }

        // "inverted" toggles read as "Reduced ..." so ticking them turns the option off.
        private void BindGraphicsToggle(int index, string name, RoadBackGraphicsSettings.Option option, bool inverted)
        {
            var toggle = root.Q<Toggle>(name);
            graphicsToggles[index] = (option, toggle, inverted);
            toggle.RegisterValueChangedCallback(e =>
            {
                graphicsSettings.SetEnabled(option, e.newValue != inverted);
                SyncGraphicsControls();
            });
        }

        private void ApplyPreset(RoadBackGraphicsSettings.Preset preset)
        {
            graphicsSettings.ApplyPreset(preset);
            SyncGraphicsControls();
        }

        private void SyncGraphicsControls()
        {
            foreach (var (option, toggle, inverted) in graphicsToggles)
                toggle?.SetValueWithoutNotify(graphicsSettings.IsEnabled(option) != inverted);
            var current = graphicsSettings.CurrentPreset;
            root.Q<Button>("upscaling").text = graphicsSettings.UpscalingLabel;
            // The highlighted button names the preset; the label only has to say when none applies.
            presetLabel.text = current == RoadBackGraphicsSettings.Preset.Custom ? "Custom" : "Preset";
            root.Q("preset-low").EnableInClassList("selected", current == RoadBackGraphicsSettings.Preset.Low);
            root.Q("preset-medium").EnableInClassList("selected", current == RoadBackGraphicsSettings.Preset.Medium);
            root.Q("preset-high").EnableInClassList("selected", current == RoadBackGraphicsSettings.Preset.High);
        }

        private void OnDestroy()
        {
            var state = RoadBackState.Instance;
            if (state != null)
            {
                state.CaptureTriggered -= HandleCapture;
                state.EndingTriggered -= HandleEnding;
                state.Died -= HandleDeath;
            }
            ReleaseStartupVideo();
            graphicsSettings?.Dispose();
        }

        private IEnumerator AdvanceWarning()
        {
            // Give UI Toolkit time to lay out the poster before starting its display timer.
            do { yield return null; }
            while (!(safety.layout.width > 0f && safety.layout.height > 0f));

            yield return new WaitForSecondsRealtime(5f);
            FinishWarning(false);
        }

        private void FinishWarning(bool playerSkipped)
        {
            if (warningTimer == null) return;
            if (playerSkipped) StopCoroutine(warningTimer);
            warningTimer = null;
            var state = RoadBackState.Instance;
            if (state != null) state.AcceptSafetyNotice(state.ReduceCameraMotion);
            Show(safety, false);
            Show(root.Q("startup-video"), true);
            startupTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            startupPlayer = gameObject.AddComponent<VideoPlayer>();
            startupPlayer.playOnAwake = false;
            startupPlayer.source = VideoSource.Url;
            startupPlayer.renderMode = VideoRenderMode.RenderTexture;
            startupPlayer.targetTexture = startupTexture;
            startupPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            startupPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            // Browsers can autoplay the timed reveal silently before the first user gesture.
            if (Application.platform == RuntimePlatform.WebGLPlayer && !playerSkipped)
                startupPlayer.SetDirectAudioMute(0, true);
            startupPlayer.waitForFirstFrame = true;
            startupPlayer.frameReady += ShowStartupFrame;
            startupPlayer.loopPointReached += StudioFinished;
            startupPlayer.errorReceived += StartupVideoFailed;
            studioTimeout = Time.realtimeSinceStartup + 25f;
            PlayStartupVideo(false);
        }

        private void PlayStartupVideo(bool home)
        {
            startupPlayer.Stop();
            homeActive = home;
            Show(root.Q("startup-poster"), home);
            Show(root.Q("startup-picture"), false);
            Show(root.Q("home-enter"), home);
            if (home) Focus("home-enter");
            startupPlayer.isLooping = home;
            startupPlayer.sendFrameReadyEvents = true;
            startupPlayer.url = Application.streamingAssetsPath + (home ? "/Startup/home.mp4" : "/Startup/studio.mp4");
            startupPlayer.Play();
        }

        private void ShowStartupFrame(VideoPlayer source, long frame)
        {
            source.sendFrameReadyEvents = false;
            var picture = root.Q("startup-picture");
            picture.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(startupTexture));
            Show(picture, true);
        }

        private void StudioFinished(VideoPlayer source)
        {
            if (!homeActive) PlayStartupVideo(true);
        }

        private void StartupVideoFailed(VideoPlayer source, string reason)
        {
            Debug.LogWarning("Startup video playback failed: " + reason);
            if (!homeActive) PlayStartupVideo(true);
            else Show(root.Q("startup-picture"), false);
        }

        private void EnterMenu()
        {
            if (!homeActive) return;
            startupCompleted = true;
            ReleaseStartupVideo();
            Show(root.Q("startup-video"), false);
            ShowTitle();
        }

        private void ReleaseStartupVideo()
        {
            homeActive = false;
            if (startupPlayer == null) return;
            startupPlayer.frameReady -= ShowStartupFrame;
            startupPlayer.loopPointReached -= StudioFinished;
            startupPlayer.errorReceived -= StartupVideoFailed;
            startupPlayer.Stop();
            startupPlayer.targetTexture = null;
            Destroy(startupPlayer);
            startupPlayer = null;
            root.Q("startup-picture").style.backgroundImage = StyleKeyword.None;
            startupTexture.Release();
            Destroy(startupTexture);
        }

        private void ShowTitle()
        {
            Show(title, true);
            Focus("play");
        }

        public void StartGame()
        {
            Show(safety, false);
            Show(title, false);
            Show(comic, false);
            comicTimeRemaining = 0f;
            RoadBackState.Instance?.BeginPlayFromTitle();
        }

        private static readonly string[] ComicCaptions =
        {
            "An empty road. Nowhere to be.",
            "I turned it up for the chorus.",
            null,
            "By then the rain was coming in sideways.",
            "A sharp pop. The steering pulled right.",
            null,
            null,
            "I sat there until the song was over.",
            null,
            "A metal rod. Right through the tyre.",
            "No jack. No wrench. No tools at all. No signal either.",
            "Just road and trees. I'll have to walk to find tools."
        };

        private void PlayPressed()
        {
            Show(title, false);
            if (RoadBackState.LoopCount > 0) { StartGame(); return; }
            Show(comic, true);
            ShowComicPage(0);
            Focus("comic-next");
        }

        private void ShowComicPage(int page)
        {
            if (page >= ComicCaptions.Length) { StartGame(); return; }
            comicPage = page;
            comicTimeRemaining = ComicPageSeconds;
            Show(comicText, ComicCaptions[page] != null);
            comicText.text = ComicCaptions[page];
            var art = Resources.Load<Texture2D>("Comic/panel" + (page + 1));
            comicImage.style.backgroundImage = art != null ? new StyleBackground(art) : new StyleBackground(StyleKeyword.None);
        }

        public void ShowVoice(string speaker, string text, float duration)
        {
            voiceSpeaker.text = speaker + "  (handset)";
            voiceText.text = text;
            voiceTimer = duration;
        }

        private void WakeUp()
        {
            RoadBackState.LoopCount++;
            RoadBackState.Instance?.RestartRun();
        }

        private void HandleDeath()
        {
            CloseNotePanel();
            CloseRadioPanel();
            CloseJournal();
            StopAllCoroutines();
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            RoadBackState.Instance?.SetTransitioning(true);
            fadeMessage = "Everything goes dark. You wake beside the car.";
            yield return Fade(fadeAlpha, 1f, 0.8f);
            yield return new WaitForSecondsRealtime(2f);
            WakeUp();
        }

        private void BackToTitle()
        {
            RoadBackState.LoopCount = 0;
            RoadBackState.Instance?.ReturnToTitle();
        }

        private void OpenSub(VisualElement screen)
        {
            subScreen = screen;
            Show(screen, true);
            Focus(screen.name + "-back");
        }

        private void CloseSub()
        {
            if (subScreen == null) return;
            Show(subScreen, false);
            subScreen = null;
            PlayerPrefs.Save();
            Focus(FrontEndOpen ? "play" : "resume");
        }

        public void ShowToast(string message, float duration = 3.2f)
        {
            toastText = message;
            toastTimer = duration;
        }

        public void OpenNotePanel(string title, string leftBody, string rightBody = null, Action onClosed = null)
        {
            noteOpen = true;
            openedFrame = Time.frameCount;
            noteTitle.text = title;
            noteLeft.text = leftBody;
            noteRight.text = rightBody;
            Show(noteRight, !string.IsNullOrEmpty(rightBody));
            onNoteClosed = onClosed;
            Show(note, true);
            RoadBackState.Instance?.SetModalPanelOpen(true);
            Focus("note-close");
        }

        public void CloseNotePanel()
        {
            if (!noteOpen) return;
            noteOpen = false;
            Show(note, false);
            RoadBackState.Instance?.SetModalPanelOpen(false);
            var callback = onNoteClosed;
            onNoteClosed = null;
            callback?.Invoke();
        }

        public void OpenRadioPanel(RadioDeskInteractable desk)
        {
            activeRadioDesk = desk;
            radioOpen = true;
            openedFrame = Time.frameCount;
            Show(radio, true);
            RoadBackState.Instance?.SetModalPanelOpen(true);
        }

        public void CloseRadioPanel()
        {
            if (!radioOpen) return;
            radioOpen = false;
            Show(radio, false);
            if (activeRadioDesk != null) activeRadioDesk.OnPanelClosed();
            activeRadioDesk = null;
            RoadBackState.Instance?.SetModalPanelOpen(false);
        }

        private void OpenJournal()
        {
            var state = RoadBackState.Instance;
            if (state == null) return;
            var list = root.Q<ScrollView>("journal-list");
            list.Clear();
            if (state.DiscoveredClues.Count == 0) list.Add(Line("Nothing written down yet.", "body"));
            foreach (var clue in state.DiscoveredClues)
            {
                list.Add(Line(clue.Title, "eyebrow"));
                list.Add(Line(clue.Body, "body"));
            }
            AddWarningComparison(list, state);
            journalOpen = true;
            Show(journal, true);
            state.SetModalPanelOpen(true);
            Focus("journal-close");
        }

        private void AddWarningComparison(ScrollView list, RoadBackState state)
        {
            ClueRecord camp = default, station = default;
            foreach (var clue in state.DiscoveredClues)
            {
                if (clue.Id == "warning_matched") return;
                if (clue.Id == "camp_warning") camp = clue;
                if (clue.Id == "station_handwriting_reveal") station = clue;
            }
            if (camp.Id == null || station.Id == null || !state.RadioRoomLatched) return;
            var pair = new VisualElement();
            pair.style.flexDirection = FlexDirection.Row;
            foreach (var text in new[] { camp.Body, station.RightBody ?? station.Body })
            {
                var half = Line(text, "body");
                half.style.width = Length.Percent(50);
                pair.Add(half);
            }
            list.Add(pair);
            var match = new Button(() =>
            {
                const string realization = "The tear fits. The hooked arrow is mine. I sent myself the warning.";
                state.RecordClue("warning_matched", "My warning", realization);
                OpenJournal();
            }) { name = "match-warning", text = "Match the torn edges and hooked pencil marks" };
            match.AddToClassList("button");
            list.Add(match);
        }

        private void CloseJournal()
        {
            if (!journalOpen) return;
            journalOpen = false;
            Show(journal, false);
            RoadBackState.Instance?.SetModalPanelOpen(false);
        }

        /// <summary>Called on Esc. True means Esc was used up and must not toggle pause.</summary>
        public bool TryCloseOpenPanel()
        {
            if (subScreen != null) { CloseSub(); return true; }
            if (FrontEndOpen) return true;
            if (noteOpen) { CloseNotePanel(); return true; }
            if (radioOpen) { CloseRadioPanel(); return true; }
            if (journalOpen) { CloseJournal(); return true; }
            return false;
        }

        public void UpdatePatrolSketch(float fill, string arrowLabel, bool pauseDot, bool greyedOut, bool keepVisible)
        {
            UpdatePatrolSketch(fill, arrowLabel, -1, pauseDot, false, greyedOut, keepVisible);
        }

        public void UpdatePatrolSketch(float fill, string arrowLabel, int observedLegIndex, bool pauseDot,
            bool offPatrol, bool sightLost, bool keepVisible)
        {
            sketchFillProgress = fill;
            if (!string.IsNullOrEmpty(arrowLabel)) sketchArrowLabel = arrowLabel;
            sketchOffPatrol = offPatrol;
            sketchSightLost = sightLost;
            if (observedLegIndex >= 0 && observedLegIndex < legFreshness.Length && !offPatrol && !sightLost)
            {
                legFreshness[observedLegIndex] = 1f;
                lastObservedLegIndex = observedLegIndex;
            }
            if (pauseDot)
            {
                sketchHasPauseDot = true;
                pauseMarkerFreshness = 1f;
            }
            if (keepVisible) sketchVisibleTimer = 6.5f;
        }

        public float GetLegFreshness(int legIndex) =>
            legIndex >= 0 && legIndex < legFreshness.Length ? legFreshness[legIndex] : 0f;

        private void Update()
        {
            if (startupPlayer != null && !homeActive && Time.realtimeSinceStartup >= studioTimeout)
                PlayStartupVideo(true);
            if (comicTimeRemaining > 0f)
            {
                comicTimeRemaining -= Time.unscaledDeltaTime;
                if (comicTimeRemaining <= 0f) ShowComicPage(comicPage + 1);
            }

            bool holdingObserve = player != null && player.IsHoldingObserve;
            if (sketchVisibleTimer > 0f && !holdingObserve) sketchVisibleTimer -= Time.deltaTime;
            if (!holdingObserve || sketchSightLost || sketchOffPatrol) FadePatrolLegs(Time.deltaTime / ObservationFadeSeconds);
            if (toastTimer > 0f) toastTimer -= Time.unscaledDeltaTime;
            if (voiceTimer > 0f) voiceTimer -= Time.deltaTime;
            if (graphicsSettings != null && player != null)
                graphicsSettings.TickDynamicBudgets(player.transform.position, Time.unscaledDeltaTime);
            UpdateFps();
            HandleKeys();
            Refresh();
        }

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            var state = RoadBackState.Instance;
            if (kb == null || state == null || FrontEndOpen || Time.frameCount == openedFrame) return;

            if (noteOpen)
            {
                if (kb.eKey.wasPressedThisFrame) CloseNotePanel();
            }
            else if (radioOpen && activeRadioDesk != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) activeRadioDesk.StepChannel(-1);
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) activeRadioDesk.StepChannel(1);
                else if (kb.eKey.wasPressedThisFrame) activeRadioDesk.TransmitCurrentChannel();
            }
            else if (kb.jKey.wasPressedThisFrame) // Tab belongs to the field kit
            {
                if (journalOpen) CloseJournal();
                else if (!state.IsPaused && !state.IsInModalPanel && !state.IsTransitioning && !state.EndingPlayed) OpenJournal();
            }
        }

        private void Refresh()
        {
            var state = RoadBackState.Instance;
            if (state == null) return;

            bool paused = state.IsPaused;
            Show(pause, paused && subScreen == null);
            if (!paused && !FrontEndOpen && subScreen != null) CloseSub();

            Show(fade, fadeAlpha > 0.005f);
            fade.style.opacity = fadeAlpha;
            fadeText.text = fadeAlpha > 0.35f ? fadeMessage : null;
            Show(ending, showEndingOverlay);

            bool seated = player != null && player.IsOnWreckBonnet;
            bool showGameplay = !FrontEndOpen && !showEndingOverlay && fadeAlpha < 0.95f;
            bool showHud = showGameplay && !seated;
            Show(bonnetExit, showGameplay && seated && !paused && !state.IsTransitioning);
            Show(hud, showHud);
            if (radioOpen && activeRadioDesk != null) RefreshRadio();
            if (!showHud) return;

            objective.text = state.CurrentObjective;
            health.text = $"HEALTH {state.Health}/{RoadBackState.MaxHealth}" + (RoadBackState.LoopCount > 0 ? $"   LOOP {RoadBackState.LoopCount + 1}" : "");
            Show(voice, voiceTimer > 0f);
            Badge(fuseBadge, state.FuseCollected, state.FuseInstalled ? "FUSE: INSTALLED" : "FUSE: CARRIED");
            Badge(cableBadge, state.CableCollected, state.CableInstalled ? "CABLE: INSTALLED" : "CABLE: CARRIED");

            Show(rainBadge, rain != null);
            if (rain != null)
                rainBadge.text = state.PermanentHeavyRain || rain.IsHeavyRainActive ? "HEAVY RAIN: steps masked" : "LIGHT RAIN: steps heard";

            bool free = !paused && !state.IsInModalPanel && !state.IsTransitioning;
            Show(crosshair, free);

            string promptValue = null;
            if (free && player != null && player.CurrentInteractTarget != null) promptValue = "[E]  " + player.CurrentInteractTarget.Prompt;
            else if (free && player != null && player.ActiveLookoutZone != null) promptValue = "[Hold Q]  Sketch the patrol";
            Badge(prompt, promptValue != null, promptValue);

            bool lowClearance = player != null && player.ShowLowClearanceHint;
            Badge(toast, free && (lowClearance || toastTimer > 0f), lowClearance ? "Low clearance" : toastText);

            Show(stamina, player != null && player.ShowStaminaBar);
            if (player != null) staminaFill.style.width = Length.Percent(player.StaminaNormalized * 100f);
            Badge(posture, player != null && (player.IsCrouched || player.IsInTube),
                player != null && player.IsInTube ? "CRAWLING" : "CROUCHED");

            for (int i = 0; i < captionLabels.Length; i++)
            {
                bool used = state.SubtitlesEnabled && i < state.Captions.Count;
                Badge(captionLabels[i], used, used ? state.Captions[i].Text : null);
            }

            bool sketchOpen = !state.ChaseActive && ((player != null && player.IsHoldingObserve) || sketchVisibleTimer > 0f);
            Show(sketch, sketchOpen);
            if (sketchOpen)
            {
                sketch.EnableInClassList("muted", sketchOffPatrol);
                sketchText.text = sketchOffPatrol ? "Stalker off patrol. Alert!"
                    : sketchSightLost ? "Sight lost, the sketch is fading (" + sketchArrowLabel + ")"
                    : "Observed: " + sketchArrowLabel;
                Show(sketchPause, sketchHasPauseDot);
                Show(sketchBar, player != null && player.IsHoldingObserve);
                sketchFill.style.width = Length.Percent(Mathf.Clamp01(sketchFillProgress) * 100f);
                sketchMap.MarkDirtyRepaint();
            }
            Show(fpsBadge, graphicsSettings != null && graphicsSettings.ShowFpsCounter);

            Show(debug, state.ShowStalkerDebug);
            if (state.ShowStalkerDebug)
                debug.text = $"F3 debug\nCheckpoint: {state.ActiveCheckpoint}\n" +
                             (stalker != null ? stalker.GetDebugSummary() : "No stalker");
        }

        private void RefreshRadio()
        {
            for (int i = 0; i < channelButtons.Length; i++)
                channelButtons[i].EnableInClassList("selected", activeRadioDesk.SelectedChannel == i);
            needle.style.left = Length.Percent(activeRadioDesk.GetNeedleLevel() * 96f);
            bool lit = activeRadioDesk.IsSignalLampLit();
            lamp.EnableInClassList("lamp-on", lit);
            lamp.text = lit ? "PULSE" : "quiet";
            radioCaption.text = activeRadioDesk.GetChannelCaption();
            radioStatus.text = activeRadioDesk.StatusMessage;
        }

        public void RunFadeTeleport(string message, float holdSeconds, Action midFadeAction)
        {
            StartCoroutine(FadeTeleportRoutine(message, holdSeconds, midFadeAction));
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fadeAlpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            fadeAlpha = to;
        }

        private IEnumerator FadeTeleportRoutine(string message, float holdSeconds, Action midFadeAction)
        {
            var state = RoadBackState.Instance;
            state?.SetTransitioning(true);
            fadeMessage = message;
            yield return Fade(0f, 1f, 0.35f);
            midFadeAction?.Invoke();
            yield return new WaitForSecondsRealtime(holdSeconds);
            yield return Fade(1f, 0f, 0.45f);
            fadeMessage = null;
            state?.SetTransitioning(false);
        }

        private void HandleCapture(string reason)
        {
            if (captureOrEndingActive) return;
            CloseNotePanel();
            CloseRadioPanel();
            CloseJournal();
            StartCoroutine(CaptureResetRoutine(reason));
        }

        private IEnumerator CaptureResetRoutine(string reason)
        {
            var state = RoadBackState.Instance;
            if (state == null) yield break;

            captureOrEndingActive = true;
            state.SetTransitioning(true);
            fadeMessage = string.IsNullOrEmpty(reason) ? "Caught. Back to the last checkpoint." : reason;
            yield return Fade(0f, 1f, 0.35f);
            yield return new WaitForSecondsRealtime(1.35f);

            // Reset player and stalker, keeping collected and installed parts.
            state.GetCheckpointSpawn(out Vector3 position, out float yaw);
            if (player != null) player.TeleportTo(position, yaw, true);

            if (state.ActiveCheckpoint == RoadBackCheckpoint.Generator)
            {
                state.ResetGeneratorForRetry();
                var generator = FindAnyObjectByType<GeneratorPanelController>();
                if (generator != null) generator.RearmAfterCapture();
            }

            state.NotifyCheckpointRestored(); // the field kit restores its checkpoint snapshot

            foreach (var each in allStalkers)
                if (each != null) each.ResetToSafeStart(state.ActiveCheckpoint == RoadBackCheckpoint.Generator);

            yield return new WaitForSecondsRealtime(0.45f);
            yield return Fade(1f, 0f, 0.5f);
            fadeMessage = null;
            state.SetTransitioning(false);
            captureOrEndingActive = false;
        }

        private void HandleEnding()
        {
            CloseNotePanel();
            CloseRadioPanel();
            CloseJournal();
            captureOrEndingActive = true;
            StartCoroutine(EndingFadeRoutine());
        }

        // Stepping outside: the view tilts and goes black (no shaking when "reduce effects" is on).
        private IEnumerator EndingFadeRoutine()
        {
            var state = RoadBackState.Instance;
            var view = Camera.main != null ? Camera.main.transform : null;
            bool shake = view != null && (state == null || !state.ReduceCameraMotion);
            var rest = view != null ? view.localRotation : Quaternion.identity;
            fadeMessage = null;
            // Give the player time to read the last call before the view goes.
            yield return new WaitForSecondsRealtime(3.0f);
            for (float t = 0f; t < 3.5f; t += Time.unscaledDeltaTime)
            {
                if (shake)
                    view.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 11f) * t * 0.7f, 0f, Mathf.Sin(t * 7f) * t * 2.5f);
                fadeAlpha = Mathf.Clamp01((t - 1f) / 2.5f);
                yield return null;
            }
            endingTitle.text = "DISTRESS SIGNAL SENT";
            endingBody.text = RoadBackState.LoopCount == 0
                ? "You step outside. The ground tilts. The voice on the handset sounded so familiar...\n\nYou wake up beside your car."
                : $"Signal number {RoadBackState.LoopCount + 1} is out there. The voice was always yours.\n\nYou wake up beside your car.";
            endingBody.text += $"\nClues discovered: {(state != null ? state.DiscoveredClues.Count : 0)}";
            root.Q<Button>("ending-again").text = "Wake up";
            showEndingOverlay = true;
            fadeAlpha = 0f;
            state?.UpdateCursorState();
            Focus("ending-again");
        }

        private void FadePatrolLegs(float decay)
        {
            for (int i = 0; i < legFreshness.Length; i++)
                if (legFreshness[i] > 0.14f) legFreshness[i] = Mathf.Max(0.14f, legFreshness[i] - decay);
            if (pauseMarkerFreshness > 0.25f) pauseMarkerFreshness = Mathf.Max(0.25f, pauseMarkerFreshness - decay * 0.6f);
        }

        private void UpdateFps()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0.0001f || dt >= 1f) return;
            fpsAccumTime += dt;
            fpsAccumFrames++;
            if (fpsAccumTime < 0.25f) return;
            float fps = fpsAccumFrames / fpsAccumTime;
            fpsAccumTime = 0f;
            fpsAccumFrames = 0;
            if (graphicsSettings == null || !graphicsSettings.ShowFpsCounter) return;
            fpsBadge.text = $"FPS {Mathf.RoundToInt(fps)}  ({1000f / Mathf.Max(1f, fps):0.0} ms)  {graphicsSettings.CurrentPreset}";
            fpsBadge.EnableInClassList("fps-ok", fps >= 55f);
            fpsBadge.EnableInClassList("fps-low", fps < 30f);
        }

        // World X 71..107 and Z 57..79 is the ravine seen from the lookout (north is up).
        private static Vector2 WorldToPatrolMap(Rect map, Vector3 world) =>
            new Vector2(map.x + Mathf.InverseLerp(71f, 107f, world.x) * map.width,
                        map.yMax - Mathf.InverseLerp(57f, 79f, world.z) * map.height);

        private static readonly Vector3[] DefaultPatrolPoints =
        {
            new Vector3(104, 4, 76), new Vector3(96, 4, 74), new Vector3(95, 3, 63),
            new Vector3(97, 3.2f, 59), new Vector3(104, 4, 61)
        };

        // Top-down patrol sketch: ravine, bridge, shed, lookout, the 5 patrol legs and the pause at the beam.
        private void DrawPatrolMap(MeshGenerationContext context)
        {
            var map = sketchMap.contentRect;
            if (map.width < 4f) return;
            var painter = context.painter2D;
            bool muted = sketchOffPatrol;

            void Box(Vector3 world, float half, Color color)
            {
                var c = WorldToPatrolMap(map, world);
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(new Vector2(c.x - half, c.y - half));
                painter.LineTo(new Vector2(c.x + half, c.y - half));
                painter.LineTo(new Vector2(c.x + half, c.y + half));
                painter.LineTo(new Vector2(c.x - half, c.y + half));
                painter.ClosePath();
                painter.Fill();
            }

            void Line(Vector2 a, Vector2 b, float width, Color color)
            {
                painter.strokeColor = color;
                painter.lineWidth = width;
                painter.BeginPath();
                painter.MoveTo(a);
                painter.LineTo(b);
                painter.Stroke();
            }

            // River ravine band and the timber bridge.
            float riverLeft = WorldToPatrolMap(map, new Vector3(81f, 0f, 0f)).x;
            float riverRight = WorldToPatrolMap(map, new Vector3(94f, 0f, 0f)).x;
            painter.fillColor = new Color(0.24f, 0.38f, 0.44f, 0.45f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(riverLeft, map.y));
            painter.LineTo(new Vector2(riverRight, map.y));
            painter.LineTo(new Vector2(riverRight, map.yMax));
            painter.LineTo(new Vector2(riverLeft, map.yMax));
            painter.ClosePath();
            painter.Fill();
            Line(WorldToPatrolMap(map, new Vector3(79f, 0f, 68f)), WorldToPatrolMap(map, new Vector3(96f, 0f, 68f)), 6f,
                new Color(0.35f, 0.25f, 0.16f, 0.85f));
            Box(new Vector3(102f, 0f, 70.5f), 9f, new Color(0.28f, 0.30f, 0.28f, 0.8f)); // cable shed
            Box(new Vector3(73.5f, 0f, 68f), 7f, new Color(0.18f, 0.44f, 0.34f, 0.92f)); // lookout

            var points = stalker != null && stalker.BridgePatrolPoints != null && stalker.BridgePatrolPoints.Length >= 5
                ? stalker.BridgePatrolPoints : DefaultPatrolPoints;
            for (int leg = 0; leg < 5; leg++)
            {
                var from = WorldToPatrolMap(map, points[(leg + 4) % 5]);
                var to = WorldToPatrolMap(map, points[leg]);
                Line(from, to, 1.5f, new Color(0.22f, 0.25f, 0.22f, 0.3f));
                float fresh = legFreshness[leg];
                if (fresh <= 0.02f) continue;
                var ink = muted ? new Color(0.6f, 0.6f, 0.6f, fresh * 0.65f) : new Color(0.10f, 0.38f, 0.25f, Mathf.Clamp01(fresh));
                Line(from, to, leg == lastObservedLegIndex ? 3.2f : 2.4f, ink);
                var dir = (to - from).normalized;
                var side = new Vector2(-dir.y, dir.x);
                var tip = Vector2.Lerp(from, to, 0.78f);
                Line(tip, tip - dir * 6f + side * 4f, 2f, ink);
                Line(tip, tip - dir * 6f - side * 4f, 2f, ink);
            }

            // Landmark pins: C fence, B shed, A under the bridge beam.
            var pin = new Color(0.18f, 0.26f, 0.24f, 0.95f);
            Box(points[0], 6f, pin);
            Box(points[1], 6f, pin);
            Box(points[2], 6f, pin);
            if (sketchHasPauseDot)
                Box(points[2], 10f, new Color(0.95f, 0.28f, 0.14f, pauseMarkerFreshness * 0.55f));
        }

        private void Click(string name, Action action) => root.Q<Button>(name).clicked += action;

        private void Focus(string name) => root.Q(name)?.schedule.Execute(() => root.Q(name).Focus());

        private static Label Line(string text, string styleClass)
        {
            var label = new Label(text);
            label.AddToClassList(styleClass);
            return label;
        }

        private static void Show(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Badge(Label label, bool visible, string text)
        {
            Show(label, visible);
            if (visible) label.text = text;
        }
    }
}
