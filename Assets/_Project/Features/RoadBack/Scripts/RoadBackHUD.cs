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
        private LabradorEncounterController labrador;

        private VisualElement root;
        private VisualElement hud, note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending;
        private Button bonnetExit;
        private VisualElement crosshair, captions, needle, lockFill, walkie, dogIndicator;
        private RoadBackVitalsBadge vitals;
        private Label radioFrequency, radioGain, walkieReadout, walkieHeard, dogIndicatorText;
        private RoadBackMiniGameOverlay miniGames;
        private WalkieTuner tuner;
        private float tuneHeld;
        private Label objective, fuseBadge, cableBadge, rainBadge, loopBadge, toast, prompt, posture, debug,
            noteTitle, noteLeft, noteRight, lamp, radioCaption, radioStatus, fadeText, endingTitle, endingBody;
        private readonly Label[] captionLabels = new Label[4];

        private static bool startupCompleted;
        private Coroutine startupRoutine;
        private bool homeActive;
        private int homeShownFrame;
        private VisualElement eyelids, lidTop, lidBottom, lidDim;

        private VideoPlayer logoPlayer;
        private RenderTexture logoTexture;
        private bool logoEnded;
        private RoadBackStartPrompt startPrompt;

        // Studio logo video: fade in and out (seconds), and how long to wait for a video that never starts or ends.
        private const float LogoFadeIn = 0.4f, LogoFadeOut = 0.6f, LogoStartTimeout = 6f, LogoTimeout = 20f;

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
        private float voiceDuration;
        private float voiceElapsed;
        private string voiceFullSpeaker = "";
        private string voiceFullText = "";
        private int voiceVisibleChars;
        private float voiceTypeTimer;
        private int voiceTickCounter;
        private DialogueAudioTone voiceTone = DialogueAudioTone.PlayerThought;

        private VisualElement voice, comic, comicImage;
        private Label voiceSpeaker, voiceText, comicText;
        private int comicPage;
        private float comicTimeRemaining;
        private string comicFullText = "";
        private int comicVisibleChars;
        private float comicTypeTimer;
        private int comicTickCounter;
        private const float ComicPageSeconds = 3.5f;

        private string walkieLastStationId;
        private string walkieLastFullText = "";
        private int walkieVisibleChars;
        private float walkieTypeTimer;
        private int walkieTickCounter;

        private string toastText;
        private float toastTimer;

        /// <summary>Safety notice, title or comic is showing (RoadBackState's start flow).</summary>
        public bool FrontEndOpen => RoadBackState.Instance != null && RoadBackState.Instance.IsInStartFlow;
        public VisualElement Root => root;
        public bool IsNoteOpen => noteOpen;
        public bool IsRadioOpen => radioOpen;
        public string ActiveVoiceSpeaker => voiceTimer > 0f ? voiceFullSpeaker : "";
        public string ActiveVoiceFullText => voiceTimer > 0f ? voiceFullText : "";
        public string ActiveVoiceVisibleText => voiceTimer > 0f && voiceText != null ? voiceText.text : "";
        public bool IsVoiceTyping => voiceTimer > 0f && !string.IsNullOrEmpty(voiceFullText) && voiceVisibleChars < voiceFullText.Length;
        public string ActiveComicFullText => comicFullText;
        public string ActiveComicVisibleText => comicText != null ? comicText.text : "";
        internal bool ScoreMenuVisible { get; private set; }
        internal bool ScoreOpeningCutscene => comicTimeRemaining > 0f;
        internal bool ScoreRescue { get; private set; }
        internal bool ScoreSheltered => rain != null && rain.UnderRoof;
        internal bool ButcherChasing => stalker != null &&
            (stalker.CurrentState == StalkerState.Pursue || stalker.CurrentState == StalkerState.ChaseApproach);
        public void AttachJeepDriveOverlay(VisualElement overlay) => hud.Insert(0, overlay);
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
            crosshair = root.Q("crosshair");
            dogIndicator = root.Q("dog-indicator");
            dogIndicatorText = root.Q<Label>("dog-indicator-text");
            Show(dogIndicator, false);
            vitals = new RoadBackVitalsBadge();
            root.Q("vitals").Add(vitals);
            captions = root.Q("captions"); needle = root.Q("needle");
            eyelids = root.Q("eyelids"); lidTop = root.Q("lid-top"); lidBottom = root.Q("lid-bottom"); lidDim = root.Q("lid-dim");
            voice = root.Q("voice"); comic = root.Q("comic"); comicImage = root.Q("comic-image");
            voiceSpeaker = root.Q<Label>("voice-speaker"); voiceText = root.Q<Label>("voice-text");
            comicText = root.Q<Label>("comic-text");
            loopBadge = root.Q<Label>("loop-badge");

            objective = root.Q<Label>("objective-text"); fuseBadge = root.Q<Label>("fuse-badge");
            cableBadge = root.Q<Label>("cable-badge"); rainBadge = root.Q<Label>("rain-badge");
            toast = root.Q<Label>("toast"); prompt = root.Q<Label>("prompt"); posture = root.Q<Label>("posture");
            debug = root.Q<Label>("debug");
            noteTitle = root.Q<Label>("note-title"); noteLeft = root.Q<Label>("note-left");
            noteRight = root.Q<Label>("note-right"); lamp = root.Q<Label>("lamp");
            radioCaption = root.Q<Label>("radio-caption"); radioStatus = root.Q<Label>("radio-status");
            radioFrequency = root.Q<Label>("radio-frequency"); radioGain = root.Q<Label>("radio-gain"); lockFill = root.Q("lock-fill");
            walkie = root.Q("walkie"); walkieReadout = root.Q<Label>("walkie-readout"); walkieHeard = root.Q<Label>("walkie-heard");
            fadeText = root.Q<Label>("fade-text"); endingTitle = root.Q<Label>("ending-title");
            endingBody = root.Q<Label>("ending-body");
            fpsBadge = root.Q<Label>("fps");
            presetLabel = root.Q<Label>("preset-label");

            for (int i = 0; i < captionLabels.Length; i++)
            {
                captionLabels[i] = new Label();
                captionLabels[i].AddToClassList("caption");
                captions.Add(captionLabels[i]);
            }

            Click("tune-down-coarse", () => activeRadioDesk?.Nudge(-RadioDeskInteractable.CoarseStep));
            Click("tune-down", () => activeRadioDesk?.Nudge(-RadioDeskInteractable.FineStep));
            Click("tune-up", () => activeRadioDesk?.Nudge(RadioDeskInteractable.FineStep));
            Click("tune-up-coarse", () => activeRadioDesk?.Nudge(RadioDeskInteractable.CoarseStep));
            Click("gain-down", () => activeRadioDesk?.NudgeGain(-RadioDeskInteractable.GainStep));
            Click("gain-up", () => activeRadioDesk?.NudgeGain(RadioDeskInteractable.GainStep));

            miniGames = GetComponent<RoadBackMiniGameOverlay>();
            if (miniGames == null) miniGames = gameObject.AddComponent<RoadBackMiniGameOverlay>();
            miniGames.Bind(root, hud);

            Click("note-close", CloseNotePanel);
            Click("bonnet-exit", () => player?.LeaveWreckBonnet());
            Click("radio-send", () => activeRadioDesk?.Transmit());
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
            Click("ending-again", EndingButtonPressed);
            Show(root.Q("quit"), Application.platform != RuntimePlatform.WebGLPlayer);

            foreach (var screen in new[] { note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending, debug, comic, voice, fpsBadge, bonnetExit, root.Q("startup"), root.Q("eyelids") })
                Show(screen, false);
        }

        private void Start()
        {
            RoadBackScore.Bind(this);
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
            var musicVolume = root.Q<Slider>("music-volume");
            var sfxVolume = root.Q<Slider>("sfx-volume");
            var sensitivity = root.Q<Slider>("sensitivity");
            var fov = root.Q<Slider>("fov");
            var captionsToggle = root.Q<Toggle>("captions-toggle");
            var effects = root.Q<Toggle>("effects-toggle");
            var showFps = root.Q<Toggle>("fps-toggle");
            volume.SetValueWithoutNotify(graphicsSettings.MasterVolume);
            musicVolume?.SetValueWithoutNotify(graphicsSettings.MusicVolume);
            sfxVolume?.SetValueWithoutNotify(graphicsSettings.SfxVolume);
            sensitivity.SetValueWithoutNotify(RoadBackSettings.Sensitivity);
            captionsToggle.SetValueWithoutNotify(RoadBackSettings.Captions);
            if (state != null)
            {
                effects.SetValueWithoutNotify(state.ReduceCameraMotion);
                fov.SetValueWithoutNotify(state.FieldOfView);
            }
            showFps.SetValueWithoutNotify(graphicsSettings.ShowFpsCounter);
            volume.RegisterValueChangedCallback(e => graphicsSettings.SetMasterVolume(e.newValue));
            musicVolume?.RegisterValueChangedCallback(e => graphicsSettings.SetMusicVolume(e.newValue));
            sfxVolume?.RegisterValueChangedCallback(e => graphicsSettings.SetSfxVolume(e.newValue));
            sensitivity.RegisterValueChangedCallback(e => { RoadBackSettings.Sensitivity = e.newValue; RoadBackSettings.Apply(state); });
            captionsToggle.RegisterValueChangedCallback(e => { RoadBackSettings.Captions = e.newValue; RoadBackSettings.Apply(state); });
            effects.RegisterValueChangedCallback(e => { if (state != null) state.ReduceCameraMotion = e.newValue; });
            fov.RegisterValueChangedCallback(e => { if (state != null) state.FieldOfView = e.newValue; });
            showFps.RegisterValueChangedCallback(e => graphicsSettings.SetShowFpsCounter(e.newValue));
            ShowValue(volume, v => Mathf.RoundToInt(v * 100f) + "%");
            if (musicVolume != null) ShowValue(musicVolume, v => Mathf.RoundToInt(v * 100f) + "%");
            if (sfxVolume != null) ShowValue(sfxVolume, v => Mathf.RoundToInt(v * 100f) + "%");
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
            StopStartup();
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
            Show(root.Q("startup"), true);
            startupRoutine = StartCoroutine(StudioLogo(playerSkipped));
        }

        private IEnumerator StudioLogo(bool playerSkipped)
        {
            var logo = root.Q("startup-logo");
            logo.style.opacity = 0f;
            Show(logo, true);
            Show(root.Q("startup-poster"), false);
            Show(root.Q("start-prompt"), false);
            Show(root.Q("home-enter"), false);

            logoTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            logo.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(logoTexture));
            logoPlayer = gameObject.AddComponent<VideoPlayer>();
            logoPlayer.playOnAwake = false;
            logoPlayer.source = VideoSource.Url; // the only source WebGL supports
            logoPlayer.url = Application.streamingAssetsPath + "/Startup/studio.webm";
            logoPlayer.renderMode = VideoRenderMode.RenderTexture;
            logoPlayer.targetTexture = logoTexture;
            logoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            logoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            // Browsers only autoplay silently until the first user gesture.
            if (Application.platform == RuntimePlatform.WebGLPlayer && !playerSkipped)
                logoPlayer.SetDirectAudioMute(0, true);
            logoEnded = false;
            logoPlayer.loopPointReached += LogoFinished;
            logoPlayer.errorReceived += LogoFailed;
            logoPlayer.Play();

            int startFrame = Time.frameCount;
            // Capped step: one long hitch (tab switch, loading) must not trip the timeouts.
            for (float t = 0f; t < LogoTimeout && !logoEnded; t += Mathf.Min(Time.unscaledDeltaTime, 0.1f))
            {
                bool playing = logoPlayer.frame >= 0;
                if (!playing && t > LogoStartTimeout) break;
                float time = (float)logoPlayer.time;
                float left = (float)logoPlayer.length - time;
                logo.style.opacity = playing ? Mathf.Clamp01(Mathf.Min(time / LogoFadeIn, left / LogoFadeOut)) : 0f;
                if (Time.frameCount > startFrame + 1 && AnyStartInput()) break;
                yield return null;
            }
            ShowPressToStart();
        }

        private void LogoFinished(VideoPlayer source) => logoEnded = true;

        private void LogoFailed(VideoPlayer source, string reason)
        {
            Debug.LogWarning("Studio logo video failed: " + reason);
            logoEnded = true;
        }

        private void ReleaseLogoVideo()
        {
            if (logoPlayer == null) return;
            logoPlayer.loopPointReached -= LogoFinished;
            logoPlayer.errorReceived -= LogoFailed;
            logoPlayer.Stop();
            logoPlayer.targetTexture = null;
            Destroy(logoPlayer);
            logoPlayer = null;
            var logo = root.Q("startup-logo");
            if (logo != null) logo.style.backgroundImage = StyleKeyword.None;
            logoTexture.Release();
            Destroy(logoTexture);
        }

        private void ShowPressToStart()
        {
            startupRoutine = null;
            homeActive = true;
            homeShownFrame = Time.frameCount;
            ReleaseLogoVideo();
            Show(root.Q("startup-logo"), false);
            Show(root.Q("startup-poster"), true);
            var prompt = root.Q("start-prompt");
            Show(prompt, true);
            startPrompt = new RoadBackStartPrompt(prompt);
            Show(root.Q("home-enter"), true);
            Focus("home-enter");
        }

        /// <summary>The screen says "click to start", but any key counts too.</summary>
        private static bool AnyStartInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        /// <summary>
        /// Eyelids for the wake-up (RoadBackWakeUp.Openness: 0 shut, 1 open). The lids are curved images that slide
        /// apart; a dark layer deepens the first half-open looks.
        /// </summary>
        private void RefreshEyelids()
        {
            if (eyelids == null) return;
            var wake = RoadBackWakeUp.Current;
            bool active = RoadBackWakeUp.IsWaking;
            Show(eyelids, active);
            if (!active) return;
            float open = wake.Openness;
            // Shut: lids at rest overlap (edge at 59% in the middle). Open: slid 76% away, clear of the screen.
            float slide = 76f * open;
            lidTop.style.translate = new Translate(0, new Length(-slide, LengthUnit.Percent));
            lidBottom.style.translate = new Translate(0, new Length(slide, LengthUnit.Percent));
            lidDim.style.opacity = Mathf.Clamp01(1f - open) * 0.7f;
        }

        private void EnterMenu()
        {
            if (!homeActive) return;
            RoadBackScore.NotifyPlayerInput();
            startupCompleted = true;
            StopStartup();
            Show(root.Q("startup"), false);
            ShowTitle();
        }

        private void StopStartup()
        {
            homeActive = false;
            if (startupRoutine != null) StopCoroutine(startupRoutine);
            startupRoutine = null;
            ReleaseLogoVideo();
        }

        private void ShowTitle()
        {
            ScoreMenuVisible = true;
            Show(title, true);
            Focus("play");
        }

        public void StartGame()
        {
            RoadBackVoicePlayer.Instance?.StopIntro();
            Show(safety, false);
            Show(title, false);
            Show(comic, false);
            comicTimeRemaining = 0f;
            RoadBackState.Instance?.BeginPlayFromTitle();
        }

        // Opening cards: the boat in the storm, the light on the cliffs, the reef. Art: UI/Resources/Comic/Boat/panelN
        // (a missing panel shows as black, so the last card is a deliberate cut to black before you wake).
        private static readonly string[] ComicCaptions =
        {
            "Dusk. Off the coast, the engine coughed and died.",
            "The storm pushed me toward an island I couldn't see.",
            "Then a light on the cliffs. A harbour, I thought.",
            "The reef.",
            null
        };
        private static readonly string[] ComicVoiceIds =
        {
            "vo_intro_01",
            "vo_intro_02",
            "vo_intro_03",
            "vo_intro_04",
            null
        };
        private const int ReefCard = 3;

        private void PlayPressed()
        {
            RoadBackScore.NotifyPlayerInput();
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
            string caption = ComicCaptions[page];
            float voiceLength = 0f;
            if (page >= 0 && page < ComicVoiceIds.Length && !string.IsNullOrEmpty(ComicVoiceIds[page]))
                voiceLength = RoadBackVoicePlayer.Instance != null ? RoadBackVoicePlayer.Instance.PlayIntroLine(ComicVoiceIds[page], caption) : 0f;
            else
                RoadBackVoicePlayer.Instance?.StopIntro();
            comicTimeRemaining = Mathf.Max(ComicPageSeconds, voiceLength > 0f ? voiceLength + 0.55f : ComicPageSeconds);
            Show(comicText, caption != null);
            comicFullText = caption ?? "";
            comicVisibleChars = 0;
            comicTypeTimer = 0f;
            comicTickCounter = 0;
            comicText.text = string.IsNullOrEmpty(comicFullText) ? "" : comicFullText.Substring(0, 1);
            if (comicFullText.Length > 0) comicVisibleChars = 1;
            var art = Resources.Load<Texture2D>("Comic/Boat/panel" + (page + 1));
            comicImage.style.backgroundImage = art != null ? new StyleBackground(art) : new StyleBackground(StyleKeyword.None);
            var audio = RoadBackAudio.Instance;
            if (audio != null && page == ReefCard) { audio.PlayUi(audio.GateSlamClip, 0.9f); audio.PlayUi(audio.DoorThudClip, 0.8f); }
        }

        public void ShowVoice(string speaker, string text, float duration) =>
            ShowVoice(speaker, text, duration, DialogueAudioTone.RealRadio);

        public void ShowVoice(string speaker, string text, float duration, DialogueAudioTone tone)
        {
            voiceFullSpeaker = FormatSpeakerName(speaker, tone);
            voiceFullText = text ?? "";
            voiceTone = tone;
            voiceDuration = Mathf.Max(0.4f, duration);
            voiceTimer = voiceDuration;
            voiceElapsed = 0f;
            voiceVisibleChars = voiceFullText.Length > 0 ? 1 : 0;
            voiceTypeTimer = 0f;
            voiceTickCounter = 0;
            if (voiceSpeaker != null) voiceSpeaker.text = voiceFullSpeaker;
            if (voiceText != null) voiceText.text = voiceVisibleChars > 0 ? voiceFullText.Substring(0, voiceVisibleChars) : "";
            if (voice != null)
            {
                voice.style.opacity = 0f;
                bool reduced = RoadBackState.Instance != null && RoadBackState.Instance.ReduceCameraMotion;
                voice.style.translate = reduced ? new StyleTranslate(new Translate(0f, 0f)) : new StyleTranslate(new Translate(0f, 8f));
            }
        }

        public void ClearVoice()
        {
            voiceTimer = 0f;
            voiceDuration = 0f;
            voiceElapsed = 0f;
            voiceFullText = "";
            voiceFullSpeaker = "";
            voiceVisibleChars = 0;
            if (voiceText != null) voiceText.text = "";
            if (voice != null) Show(voice, false);
        }

        private static string FormatSpeakerName(string speaker, DialogueAudioTone tone)
        {
            string s = (speaker ?? "").Trim();
            if (string.IsNullOrEmpty(s)) return tone == DialogueAudioTone.PlayerThought ? "YOU" : "RADIO";
            string upper = s.ToUpperInvariant();
            if (upper == "YOU" || upper.Contains("\u00b7") || upper.Contains("(HANDSET)") || upper == "RADIO")
                return upper;
            if (upper.Contains("OWN VOICE") || upper.Contains("YOUR VOICE"))
                return upper + "  \u00b7  HANDSET";
            if (upper.Contains("COAST GUARD"))
                return "COAST GUARD  \u00b7  RADIO";
            return tone == DialogueAudioTone.PlayerThought ? upper : upper + "  \u00b7  RADIO";
        }

        private static void PlayTypewriterTick(DialogueAudioTone tone, ref int tickCounter)
        {
            tickCounter++;
            int stride = tone == DialogueAudioTone.MimicRadio ? 3 : 3;
            if (tickCounter % stride != 1) return;
            var audio = RoadBackAudio.Instance;
            if (audio == null) return;
            switch (tone)
            {
                case DialogueAudioTone.RealRadio:
                    audio.PlayUi(audio.RadioTypeTickClip, 0.24f, UnityEngine.Random.Range(0.90f, 1.10f));
                    break;
                case DialogueAudioTone.MimicRadio:
                    // Uncanny frozen pitch & zero static crackle!
                    audio.PlayUi(audio.MimicTypeTickClip, 0.22f, 1.0f);
                    break;
                case DialogueAudioTone.IntroCard:
                    audio.PlayUi(audio.DialogueTickClip, 0.16f, UnityEngine.Random.Range(0.95f, 1.04f));
                    break;
                default:
                    audio.PlayUi(audio.DialogueTickClip, 0.18f, UnityEngine.Random.Range(0.93f, 1.06f));
                    break;
            }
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
            miniGames?.Close();
            StopAllCoroutines();
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            RoadBackState.Instance?.SetTransitioning(true);
            fadeMessage = "Everything goes dark. You wake on the shore.";
            yield return Fade(fadeAlpha, 1f, 0.8f);
            yield return new WaitForSecondsRealtime(2f);
            WakeUp();
        }

        // Loop 1 ending: "Wake up" starts the last-signal loop. The escape ending goes back to the title.
        private void EndingButtonPressed()
        {
            var ending = RoadBackState.Instance != null ? RoadBackState.Instance.Ending : RoadBackEnding.None;
            if (ending == RoadBackEnding.SignalReceived) { BackToTitle(); return; }
            if (ending == RoadBackEnding.LoopReset) RoadBackState.RescueLoopCompleted = true;
            WakeUp();
        }

        private void BackToTitle()
        {
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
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
            // Pure 3D diegetic DispatchShortwaveRadio close-up — no flat UI slider box!
            Show(radio, false);
            if (miniGames != null) miniGames.OpenDispatchRadio(desk);
            else RoadBackState.Instance?.SetModalPanelOpen(true);
        }

        public void CloseRadioPanel()
        {
            if (!radioOpen) return;
            radioOpen = false;
            Show(radio, false);
            var desk = activeRadioDesk;
            activeRadioDesk = null;
            if (miniGames != null && miniGames.IsOpen) miniGames.Close();
            if (desk != null) desk.OnPanelClosed();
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

        public void OpenCratePuzzle(CampCrateInteractable crate) => miniGames?.OpenCratePuzzle(crate);
        public void OpenGeneratorBreakerPanel(GeneratorPanelController panel) => miniGames?.OpenGeneratorBreakerPanel(panel);
        public void OpenJeepBatteryWiring(Vector3 worldPos, Action onComplete) => miniGames?.OpenJeepBatteryWiring(worldPos, onComplete);
        public void OpenJeepRadioBolts(Vector3 worldPos, Action onComplete) => miniGames?.OpenJeepRadioBolts(worldPos, onComplete);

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

            int offsetY = 24;
            int angle = -12;

            var titleLine = Line("ALIGN THE TORN EDGES (shift & tilt until the hooked arrow lines up)", "eyebrow");
            titleLine.style.marginTop = 12;
            list.Add(titleLine);

            var pair = new VisualElement();
            pair.style.flexDirection = FlexDirection.Row;
            pair.style.marginBottom = 10;
            var leftHalf = Line(camp.Body, "body");
            leftHalf.style.width = Length.Percent(50);
            var rightHalf = Line(station.RightBody ?? station.Body, "body");
            rightHalf.style.width = Length.Percent(50);
            pair.Add(leftHalf);
            pair.Add(rightHalf);
            list.Add(pair);

            var alignStatus = Line("", "eyebrow");
            list.Add(alignStatus);

            var match = new Button(() =>
            {
                const string realization = "The tear fits. The hooked arrow is mine. I sent myself the warning.\n\n" +
                    "(Margin note on back: Tower relays couple in threes. Watch for storm surges.)";
                state.RecordClue("warning_matched", "My warning", realization);
                RoadBackVoicePlayer.Instance?.TriggerJournalMatched();
                OpenJournal();
            }) { name = "match-warning", text = "Confirm torn-edge match" };
            match.AddToClassList("button");
            match.AddToClassList("primary");

            void SyncAlign()
            {
                rightHalf.style.translate = new Translate(0, offsetY);
                rightHalf.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
                bool aligned = Mathf.Abs(offsetY) <= 4 && Mathf.Abs(angle) <= 4;
                alignStatus.text = aligned
                    ? "EDGES ALIGNED! The hooked pencil arrow matches exactly."
                    : $"Offset: {offsetY:+#;-#;0} px  |  Tilt: {angle:+#;-#;0}°";
                match.SetEnabled(aligned);
            }

            var controlsRow = new VisualElement();
            controlsRow.AddToClassList("row");
            Button AlignBtn(string name, string text, Action act)
            {
                var b = new Button(() => { act(); SyncAlign(); }) { name = name, text = text };
                b.AddToClassList("button");
                b.AddToClassList("small");
                return b;
            }
            controlsRow.Add(AlignBtn("align-up", "Shift Up", () => offsetY = Mathf.Clamp(offsetY - 8, -32, 32)));
            controlsRow.Add(AlignBtn("align-down", "Shift Down", () => offsetY = Mathf.Clamp(offsetY + 8, -32, 32)));
            controlsRow.Add(AlignBtn("align-rot-left", "Tilt Left", () => angle = Mathf.Clamp(angle - 4, -24, 24)));
            controlsRow.Add(AlignBtn("align-rot-right", "Tilt Right", () => angle = Mathf.Clamp(angle + 4, -24, 24)));
            list.Add(controlsRow);

            var inspect3DBtn = new Button(() =>
            {
                CloseJournal();
                miniGames?.OpenTornNoteMatch(() =>
                {
                    const string realization = "The tear fits. The hooked arrow is mine. I sent myself the warning.\n\n" +
                        "(Margin note on back: Tower relays couple in threes. Watch for storm surges.)";
                    state.RecordClue("warning_matched", "My warning", realization);
                    state.AddCaption("[The torn pages lock together. The hooked arrow is your own handwriting!]", 4.5f);
                    OpenJournal();
                });
            }) { name = "inspect-torn-3d", text = "Hold Torn Pages in 3D Flashlight Beam" };
            inspect3DBtn.AddToClassList("button");
            inspect3DBtn.AddToClassList("primary");
            list.Add(inspect3DBtn);

            SyncAlign();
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
            if (radioOpen) { CloseRadioPanel(); return true; }
            if (miniGames != null && miniGames.IsOpen) { miniGames.Close(); return true; }
            if (noteOpen) { CloseNotePanel(); return true; }
            if (journalOpen) { CloseJournal(); return true; }
            return false;
        }

        private void Update()
        {
            // Press-to-start: any key or click (the frame it appeared is ignored, so a skip doesn't also start).
            if (homeActive && Time.frameCount > homeShownFrame + 1 && AnyStartInput()) EnterMenu();
            if (homeActive)
            {
                var state = RoadBackState.Instance;
                startPrompt.Tick(Time.unscaledTime, state == null || !state.ReduceCameraMotion);
            }
            RefreshEyelids();
            if (comicTimeRemaining > 0f)
            {
                TickComicTypewriter(Time.unscaledDeltaTime);
                comicTimeRemaining -= Time.unscaledDeltaTime;
                if (comicTimeRemaining <= 0f) ShowComicPage(comicPage + 1);
            }

            if (toastTimer > 0f) toastTimer -= Time.unscaledDeltaTime;
            bool pausedNow = RoadBackState.Instance != null && RoadBackState.Instance.IsPaused;
            if (voiceTimer > 0f && !pausedNow)
            {
                voiceTimer -= Time.deltaTime;
                voiceElapsed += Time.deltaTime;
                TickVoiceTypewriter(Time.deltaTime);
            }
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
                TuneDesk(kb);
            }
            else if (kb.jKey.wasPressedThisFrame) // Tab belongs to the field kit
            {
                if (journalOpen) CloseJournal();
                else if (!state.IsPaused && !state.IsInModalPanel && !state.IsTransitioning && !state.EndingPlayed) OpenJournal();
            }
        }

        // A/D nudges and then creeps while held, W/S jumps, the wheel does both.
        private void TuneDesk(Keyboard kb)
        {
            int direction = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) -
                            (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            {
                tuneHeld = 0f;
                activeRadioDesk.Nudge(direction * RadioDeskInteractable.FineStep);
            }
            else if (direction != 0)
            {
                tuneHeld += Time.unscaledDeltaTime;
                if (tuneHeld > 0.25f) activeRadioDesk.Nudge(direction * RadioDeskInteractable.SweepPerSecond * Time.unscaledDeltaTime);
            }

            if (kb.wKey.wasPressedThisFrame) activeRadioDesk.Nudge(RadioDeskInteractable.CoarseStep);
            if (kb.sKey.wasPressedThisFrame) activeRadioDesk.Nudge(-RadioDeskInteractable.CoarseStep);
            if (kb.zKey.wasPressedThisFrame) activeRadioDesk.NudgeGain(-RadioDeskInteractable.GainStep);
            if (kb.xKey.wasPressedThisFrame) activeRadioDesk.NudgeGain(RadioDeskInteractable.GainStep);
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (wheel != 0f) activeRadioDesk.Nudge(Mathf.Sign(wheel) * WalkieTuner.Step);
            if (kb.eKey.wasPressedThisFrame) activeRadioDesk.Transmit();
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
            // Waking up: keep captions (you hear the crash with your eyes shut), hide the rest until you stand.
            hud.EnableInClassList("hud-waking", RoadBackWakeUp.IsWaking);
            hud.EnableInClassList("hud-driving", state.JeepDriving);
            bool showHud = showGameplay && !seated;
            Show(bonnetExit, showGameplay && seated && !paused && !state.IsTransitioning);
            Show(hud, showHud);
            if (radioOpen && activeRadioDesk != null && (miniGames == null || !miniGames.IsOpen))
            {
                // Workbench closed itself (e.g. step back button or transition) — keep radioOpen synced
                CloseRadioPanel();
            }
            if (radioOpen && activeRadioDesk != null) RefreshRadio();
            if (!showHud) return;

            objective.text = state.CurrentObjective;
            Badge(loopBadge, RoadBackState.LoopCount > 0, $"LOOP {RoadBackState.LoopCount + 1}");
            Show(voice, voiceTimer > 0f);
            if (voiceTimer > 0f && voice != null)
            {
                float fadeIn = Mathf.Clamp01(voiceElapsed / 0.18f);
                float fadeOut = Mathf.Clamp01(voiceTimer / 0.22f);
                voice.style.opacity = Mathf.Min(fadeIn, fadeOut);
                bool reduced = state.ReduceCameraMotion;
                float slideY = reduced ? 0f : Mathf.Lerp(8f, 0f, fadeIn);
                voice.style.translate = new StyleTranslate(new Translate(0f, slideY));
            }
            if (tuner == null && player != null) tuner = player.GetComponent<WalkieTuner>();
            bool listening = tuner != null && tuner.Listening;
            Show(walkie, listening);
            if (listening)
            {
                walkieReadout.text = tuner.Readout;
                TickWalkieTypewriter(tuner.Station, tuner.Heard, Time.deltaTime);
            }
            else
            {
                walkieLastStationId = null;
                walkieLastFullText = "";
                walkieVisibleChars = 0;
            }
            Badge(fuseBadge, state.FuseCollected, state.FuseInstalled ? "FUSE: INSTALLED" : "FUSE: CARRIED");
            Badge(cableBadge, state.CableCollected, state.CableInstalled ? "CABLE: INSTALLED" : "CABLE: CARRIED");

            Show(rainBadge, rain != null);
            if (rain != null)
                rainBadge.text = state.PermanentHeavyRain || rain.IsHeavyRainActive ? "HEAVY RAIN: steps masked" : "LIGHT RAIN: steps heard";

            bool free = !paused && !state.IsInModalPanel && !state.IsTransitioning;
            Show(crosshair, free && !RoadBackWakeUp.IsWaking);

            string promptValue = null;
            if (free && player != null && player.CurrentInteractTarget != null) promptValue = "[E]  " + player.CurrentInteractTarget.Prompt;
            Badge(prompt, promptValue != null, promptValue);

            bool lowClearance = player != null && player.ShowLowClearanceHint;
            Badge(toast, free && (lowClearance || toastTimer > 0f), lowClearance ? "Low clearance" : toastText);

            RefreshVitals(state);
            RefreshDogIndicator(state, free);
            Badge(posture, player != null && (player.IsCrouched || player.IsInTube),
                player != null && player.IsInTube ? "CRAWLING" : "CROUCHED");

            for (int i = 0; i < captionLabels.Length; i++)
            {
                bool used = state.SubtitlesEnabled && i < state.Captions.Count;
                Badge(captionLabels[i], used, used ? state.Captions[i].Text : null);
            }

            Show(fpsBadge, graphicsSettings != null && graphicsSettings.ShowFpsCounter);

            Show(debug, state.ShowStalkerDebug);
            if (state.ShowStalkerDebug)
                debug.text = $"F3 debug\nCheckpoint: {state.ActiveCheckpoint}\n" +
                             (stalker != null ? stalker.GetDebugSummary() : "No stalker");
        }

        private void TickVoiceTypewriter(float dt)
        {
            if (string.IsNullOrEmpty(voiceFullText) || voiceVisibleChars >= voiceFullText.Length) return;
            voiceTypeTimer += dt;
            int guard = 0;
            while (voiceVisibleChars < voiceFullText.Length && guard++ < 8)
            {
                float needed = RoadBackVoicePlayer.GetCharacterDelay(voiceFullText, voiceVisibleChars - 1, voiceTone);
                if (voiceTypeTimer < needed) break;
                voiceTypeTimer -= needed;
                char next = voiceFullText[voiceVisibleChars];
                voiceVisibleChars++;
                if (!char.IsWhiteSpace(next)) PlayTypewriterTick(voiceTone, ref voiceTickCounter);
            }
            if (voiceText != null)
                voiceText.text = voiceFullText.Substring(0, Mathf.Min(voiceVisibleChars, voiceFullText.Length));
        }

        private void TickComicTypewriter(float dt)
        {
            if (string.IsNullOrEmpty(comicFullText) || comicVisibleChars >= comicFullText.Length) return;
            comicTypeTimer += dt;
            int guard = 0;
            while (comicVisibleChars < comicFullText.Length && guard++ < 8)
            {
                float needed = RoadBackVoicePlayer.GetCharacterDelay(comicFullText, comicVisibleChars - 1, DialogueAudioTone.IntroCard);
                if (comicTypeTimer < needed) break;
                comicTypeTimer -= needed;
                char next = comicFullText[comicVisibleChars];
                comicVisibleChars++;
                if (!char.IsWhiteSpace(next)) PlayTypewriterTick(DialogueAudioTone.IntroCard, ref comicTickCounter);
            }
            if (comicText != null)
                comicText.text = comicFullText.Substring(0, Mathf.Min(comicVisibleChars, comicFullText.Length));
        }

        private void TickWalkieTypewriter(RadioStation station, string heard, float dt)
        {
            string target = heard ?? "";
            string stationId = station != null ? station.Id : null;
            bool isStaticOnly = station == null || target.StartsWith("[Static", StringComparison.OrdinalIgnoreCase);

            if (isStaticOnly)
            {
                walkieLastStationId = stationId;
                walkieLastFullText = target;
                walkieVisibleChars = target.Length;
                walkieHeard.text = target;
                return;
            }

            // Detect a genuinely new line (station changed or length/prefix diverged significantly) vs minor clarity garble refresh.
            bool stationChanged = stationId != walkieLastStationId;
            bool lineChanged = stationChanged || Mathf.Abs(target.Length - walkieLastFullText.Length) > 6
                || (walkieLastFullText.Length == 0 && target.Length > 0);
            if (lineChanged)
            {
                walkieLastStationId = stationId;
                walkieLastFullText = target;
                // Jump past the leading "[static]  " tag so only the message text visibly types out!
                int bracketEnd = target.IndexOf("]  ", StringComparison.Ordinal);
                walkieVisibleChars = bracketEnd >= 0 ? Mathf.Min(target.Length, bracketEnd + 4) : Mathf.Min(target.Length, 1);
                walkieTypeTimer = 0f;
                walkieTickCounter = 0;
            }
            else
            {
                walkieLastFullText = target;
            }

            DialogueAudioTone tone = station != null && station.Clean ? DialogueAudioTone.MimicRadio : DialogueAudioTone.RealRadio;
            if (walkieVisibleChars < target.Length)
            {
                walkieTypeTimer += dt;
                int guard = 0;
                while (walkieVisibleChars < target.Length && guard++ < 8)
                {
                    int prevIdx = Mathf.Max(0, walkieVisibleChars - 1);
                    float needed = RoadBackVoicePlayer.GetCharacterDelay(target, prevIdx, tone);
                    if (walkieTypeTimer < needed) break;
                    walkieTypeTimer -= needed;
                    char next = target[walkieVisibleChars];
                    walkieVisibleChars++;
                    if (!char.IsWhiteSpace(next)) PlayTypewriterTick(tone, ref walkieTickCounter);
                }
            }
            walkieHeard.text = target.Substring(0, Mathf.Min(walkieVisibleChars, target.Length));
        }

        private void RefreshDogIndicator(RoadBackState state, bool free)
        {
            if (dogIndicator == null || dogIndicatorText == null) return;
            if (labrador == null) labrador = FindAnyObjectByType<LabradorEncounterController>();

            bool canShow = free && !RoadBackWakeUp.IsWaking && !state.JeepDriving &&
                labrador != null && labrador.IsDiscovered && labrador.IsDogVisible &&
                labrador.Stage != LabradorStage.Riding && labrador.DogTransform != null &&
                player != null && player.PlayerCamera != null;
            if (!canShow)
            {
                Show(dogIndicator, false);
                return;
            }

            Vector3 dogWorld = labrador.DogTransform.position + Vector3.up * 0.85f;
            float dist = Vector3.Distance(player.transform.position, labrador.DogTransform.position);
            if (dist < 2.6f)
            {
                Show(dogIndicator, false);
                return;
            }

            Vector3 vp = player.PlayerCamera.WorldToViewportPoint(dogWorld);
            bool behind = vp.z < 0f;
            if (behind)
            {
                vp.x = 1f - vp.x;
                vp.y = 1f - vp.y;
                // Push behind-camera markers cleanly to the left/right/bottom screen edge.
                if (Mathf.Abs(vp.x - 0.5f) >= Mathf.Abs(vp.y - 0.5f))
                    vp.x = vp.x < 0.5f ? 0.05f : 0.95f;
                else
                    vp.y = 0.10f;
            }

            bool offScreen = behind || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.08f || vp.y > 0.92f;
            float cx = Mathf.Clamp(vp.x, 0.06f, 0.94f);
            float cy = Mathf.Clamp(vp.y, 0.10f, 0.90f);

            Show(dogIndicator, true);
            dogIndicator.EnableInClassList("dog-indicator-edge", offScreen);
            dogIndicator.style.left = Length.Percent(cx * 100f);
            dogIndicator.style.top = Length.Percent((1f - cy) * 100f);

            int meters = Mathf.Max(1, Mathf.RoundToInt(dist));
            if (offScreen && cx <= 0.08f) dogIndicatorText.text = $"◀ DOG {meters}m";
            else if (offScreen && cx >= 0.92f) dogIndicatorText.text = $"DOG {meters}m ▶";
            else dogIndicatorText.text = $"DOG · {meters}m";
        }

        private void RefreshRadio()
        {
            radioFrequency.text = $"{activeRadioDesk.Frequency:0.000} MHz    signal {WalkieTuner.Meter(activeRadioDesk.Clarity)}";
            if (radioGain != null)
                radioGain.text = $"GAIN {Mathf.RoundToInt(activeRadioDesk.Gain * 100f)}%   match {WalkieTuner.Meter(activeRadioDesk.GainMatch01)}";
            needle.style.left = Length.Percent(activeRadioDesk.Dial01 * 98f);
            lockFill.style.width = Length.Percent(activeRadioDesk.Lock01 * 100f);
            lamp.EnableInClassList("lamp-on", activeRadioDesk.Locked);
            lamp.text = activeRadioDesk.Locked ? "LOCKED" : "no lock";
            radioCaption.text = activeRadioDesk.Caption;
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
            miniGames?.Close();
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

            state.RestoreHealth();            // the run starts again with a full bar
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
            miniGames?.Close();
            captureOrEndingActive = true;
            StartCoroutine(EndingFadeRoutine());
        }

        // Loop 1 cliff-road escape: accelerating speedometer + frantic Space-to-brake failure before the crash.
        private IEnumerator EndingFadeRoutine()
        {
            var state = RoadBackState.Instance;
            var view = Camera.main != null ? Camera.main.transform : null;
            bool shake = view != null && (state == null || !state.ReduceCameraMotion);
            var rest = view != null ? view.localRotation : Quaternion.identity;
            fadeMessage = null;
            if (state != null && state.Ending == RoadBackEnding.SignalReceived)
            {
                yield return SignalReceivedRoutine(state);
                yield break;
            }

            // Give the player time to read the last call before the view goes.
            yield return new WaitForSecondsRealtime(3.0f);
            for (float t = 0f; t < 3.5f; t += Time.unscaledDeltaTime)
            {
                if (shake)
                    view.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 11f) * t * 0.7f, 0f, Mathf.Sin(t * 7f) * t * 2.5f);
                fadeAlpha = Mathf.Clamp01((t - 1f) / 2.5f);
                yield return null;
            }
            endingTitle.text = "COME TO THE SHORE";
            endingBody.text =
                "The voice on the radio was not rescue. It called you down to the shore, and you drove the Jeep you had " +
                "just repaired. On the last curve the brakes gave out, and the road ended where you first found the wreck.\n\n" +
                "Its headlights point out to sea. To a boat in the storm they look like the harbour mouth. " +
                "The wreck you woke beside is the one you made.";
            endingBody.text += $"\n\nClues discovered: {(state != null ? state.DiscoveredClues.Count : 0)}";
            root.Q<Button>("ending-again").text = "Wake up";
            showEndingOverlay = true;
            fadeAlpha = 0f;
            state?.UpdateCursorState();
            Focus("ending-again");
        }

        // The escape: the coast guard answers, the storm eases, and a helicopter comes at first light. No shaking.
        private IEnumerator SignalReceivedRoutine(RoadBackState state)
        {
            // Let the handset finish, coast guard reply included (WalkieTalkie queues it on "SignalReceived").
            var walkie = FindAnyObjectByType<WalkieTalkie>();
            yield return new WaitForSecondsRealtime(1f);
            for (float waited = 0f; walkie != null && !walkie.IsIdle && waited < 30f; waited += Time.unscaledDeltaTime)
                yield return null;
            yield return new WaitForSecondsRealtime(1f);
            state.AddCaption("[The rain thins. Far off over the sea, rotor blades, getting closer.]", 4.5f);
            ScoreRescue = true;
            var audio = RoadBackAudio.Instance;
            Vector3 listener = Camera.main != null ? Camera.main.transform.position : transform.position;
            if (audio != null) audio.PlayAtPoint(audio.HelicopterClip, listener + new Vector3(-12f, 5f, 3f), 0.55f, 48f);
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Fade(0f, 1f, 2.5f);
            endingTitle.text = "SIGNAL RECEIVED";
            endingBody.text =
                "The beacon is lit, and this time it carries your coordinates. Your mayday reaches the mainland, and the small boat turns back before the reef.\n\n" +
                "At first light the rain stops and a helicopter lifts you off the island. " +
                "The boat never hits the reef, so the loop has nowhere left to begin.";
            endingBody.text += $"\n\nClues discovered: {state.DiscoveredClues.Count}";
            root.Q<Button>("ending-again").text = "Play again";
            showEndingOverlay = true;
            fadeAlpha = 0f;
            state.UpdateCursorState();
            Focus("ending-again");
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

        private void Click(string name, Action action) => root.Q<Button>(name).clicked += action;

        private void Focus(string name) => root.Q(name)?.schedule.Execute(() => root.Q(name).Focus());

        private static Label Line(string text, string styleClass)
        {
            var label = new Label(text);
            label.AddToClassList(styleClass);
            return label;
        }

        /// <summary>
        /// Feeds the vitals gauge. Presentation only: it reads the health and stamina the
        /// game already tracks and never writes back to either, so the bars behave exactly as
        /// they did when they were two separate readouts.
        /// </summary>
        private void RefreshVitals(RoadBackState state)
        {
            if (vitals == null) return;

            float healthNormalized = Mathf.Clamp01(state.Health / (float)RoadBackState.MaxHealth);
            float staminaNormalized = player != null ? player.StaminaNormalized : 1f;
            float heading = player != null ? player.Yaw
                : Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;
            bool lowHealth = state.Health > 0 && state.Health <= 1;

            vitals.SetVitals(healthNormalized, staminaNormalized, heading, lowHealth, state.ReduceCameraMotion);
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
