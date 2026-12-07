using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// All Road Back screens (UI Toolkit). Layout: UI/Resources/RoadBackUI.uxml, look: RoadBackUI.uss.
    /// Gameplay scripts only call the public methods; the screens read the rest from RoadBackState.
    /// </summary>
    public class RoadBackHUD : MonoBehaviour
    {
        /// <summary>Set after Play (so Restart goes straight to the game) and by tests.</summary>
        public static bool SkipFrontEnd { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => SkipFrontEnd = false;

        private RoadBackPlayerController player;
        private RainCycleController rain;
        private StalkerController stalker;
        private StalkerController[] allStalkers;

        private VisualElement root;
        private VisualElement hud, note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending;
        private VisualElement crosshair, stamina, staminaFill, sketch, sketchBar, sketchFill, captions, needle;
        private Label objective, fuseBadge, cableBadge, rainBadge, toast, prompt, posture, sketchA, sketchText, debug,
            noteTitle, noteLeft, noteRight, lamp, radioCaption, radioStatus, fadeText, endingTitle, endingBody;
        private readonly Label[] captionLabels = new Label[4];
        private readonly Button[] channelButtons = new Button[3];

        private float fadeAlpha;
        private string fadeMessage;
        private bool showEndingOverlay;
        private bool noteOpen, radioOpen, journalOpen;
        private int openedFrame = -1;
        private Action onNoteClosed;
        private RadioDeskInteractable activeRadioDesk;
        private VisualElement subScreen; // controls, settings or credits

        private float sketchVisibleTimer;
        private float sketchFillProgress;
        private string sketchArrowLabel = "No leg observed yet";
        private bool sketchHasPauseDot;
        private bool sketchGreyedOut;

        private float voiceTimer;
        private VisualElement voice, comic, comicImage;
        private Label voiceSpeaker, voiceText, health, comicText;
        private int comicPage;

        private string toastText;
        private float toastTimer;

        public bool FrontEndOpen { get; private set; }
        public VisualElement Root => root;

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
            sketchA = root.Q<Label>("sketch-a"); sketchText = root.Q<Label>("sketch-text"); debug = root.Q<Label>("debug");
            noteTitle = root.Q<Label>("note-title"); noteLeft = root.Q<Label>("note-left");
            noteRight = root.Q<Label>("note-right"); lamp = root.Q<Label>("lamp");
            radioCaption = root.Q<Label>("radio-caption"); radioStatus = root.Q<Label>("radio-status");
            fadeText = root.Q<Label>("fade-text"); endingTitle = root.Q<Label>("ending-title");
            endingBody = root.Q<Label>("ending-body");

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
            Click("radio-send", () => activeRadioDesk?.TransmitCurrentChannel());
            Click("radio-close", CloseRadioPanel);
            Click("journal-close", CloseJournal);
            Click("resume", () => RoadBackState.Instance?.SetPaused(false));
            Click("pause-controls", () => OpenSub(controls));
            Click("pause-settings", () => OpenSub(settings));
            Click("restart", () => RoadBackState.Instance?.RestartRun());
            Click("to-title", BackToTitle);
            Click("safety-ok", () => { Show(safety, false); Show(title, true); Focus("play"); });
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

            foreach (var screen in new[] { note, radio, journal, pause, safety, title, controls, settings, credits, fade, ending, sketch, debug, comic, voice })
                Show(screen, false);
        }

        private void Start()
        {
            player = FindAnyObjectByType<RoadBackPlayerController>();
            rain = FindAnyObjectByType<RainCycleController>();
            stalker = StalkerController.FindMain();
            allStalkers = FindObjectsByType<StalkerController>();

            var state = RoadBackState.Instance;
            if (state != null)
            {
                state.CaptureTriggered += HandleCapture;
                state.EndingTriggered += HandleEnding;
                state.Died += HandleDeath;
            }
            RoadBackSettings.Apply(state);
            BindSettings(state);

            if (!SkipFrontEnd)
            {
                FrontEndOpen = true;
                Time.timeScale = 0f;
                state?.SetModalPanelOpen(true);
                Show(safety, true);
                Focus("safety-ok");
            }
        }

        private void BindSettings(RoadBackState state)
        {
            var volume = root.Q<Slider>("volume");
            var sensitivity = root.Q<Slider>("sensitivity");
            var captionsToggle = root.Q<Toggle>("captions-toggle");
            var effects = root.Q<Toggle>("effects-toggle");
            volume.SetValueWithoutNotify(RoadBackSettings.Volume);
            sensitivity.SetValueWithoutNotify(RoadBackSettings.Sensitivity);
            captionsToggle.SetValueWithoutNotify(RoadBackSettings.Captions);
            effects.SetValueWithoutNotify(RoadBackSettings.ReduceEffects);
            volume.RegisterValueChangedCallback(e => RoadBackSettings.Volume = e.newValue);
            sensitivity.RegisterValueChangedCallback(e => { RoadBackSettings.Sensitivity = e.newValue; RoadBackSettings.Apply(state); });
            captionsToggle.RegisterValueChangedCallback(e => { RoadBackSettings.Captions = e.newValue; RoadBackSettings.Apply(state); });
            effects.RegisterValueChangedCallback(e => { RoadBackSettings.ReduceEffects = e.newValue; RoadBackSettings.Apply(state); });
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
        }

        public void StartGame()
        {
            SkipFrontEnd = true;
            FrontEndOpen = false;
            Show(safety, false);
            Show(title, false);
            Show(comic, false);
            Time.timeScale = 1f;
            RoadBackState.Instance?.SetModalPanelOpen(false);
        }

        // Comic panels: drop images named panel1..panel4 into UI/Resources/Comic to replace the placeholders.
        private static readonly string[] ComicCaptions =
        {
            "An empty road. Good music, a cold drink, nowhere to be.",
            "BANG. Something sharp. The front tyre is gone.",
            "No jack. No wrench. No tools at all. No signal either.",
            "Somewhere out here there has to be a toolbox."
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
            comicText.text = ComicCaptions[page];
            var art = Resources.Load<Texture2D>("Comic/panel" + (page + 1));
            comicImage.style.backgroundImage = art != null ? new StyleBackground(art) : new StyleBackground(StyleKeyword.None);
            root.Q<Label>("comic-number").text = $"{page + 1} / {ComicCaptions.Length}";
        }

        public void ShowVoice(string speaker, string text, float duration)
        {
            voiceSpeaker.text = speaker + "  (walkie-talkie)";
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
            SkipFrontEnd = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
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
            journalOpen = true;
            Show(journal, true);
            state.SetModalPanelOpen(true);
            Focus("journal-close");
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
            sketchFillProgress = fill;
            if (!string.IsNullOrEmpty(arrowLabel)) sketchArrowLabel = arrowLabel;
            sketchHasPauseDot = pauseDot;
            sketchGreyedOut = greyedOut;
            if (keepVisible) sketchVisibleTimer = 5.0f;
        }

        private void Update()
        {
            if (sketchVisibleTimer > 0f && (player == null || !player.IsHoldingObserve)) sketchVisibleTimer -= Time.deltaTime;
            if (toastTimer > 0f) toastTimer -= Time.unscaledDeltaTime;
            if (voiceTimer > 0f) voiceTimer -= Time.deltaTime;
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
            else if (kb.jKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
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

            bool showHud = !FrontEndOpen && !showEndingOverlay && fadeAlpha < 0.95f;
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

            bool sketchOpen = (player != null && player.IsHoldingObserve) || sketchVisibleTimer > 0f;
            Show(sketch, sketchOpen);
            if (sketchOpen)
            {
                sketchA.text = sketchHasPauseDot ? "A: Beam (pauses)" : "A: Beam";
                sketchText.text = sketchGreyedOut ? "Off patrol, sketch paused." : "Observed: " + sketchArrowLabel;
                Show(sketchBar, player != null && player.IsHoldingObserve);
                sketchFill.style.width = Length.Percent(Mathf.Clamp01(sketchFillProgress) * 100f);
            }

            Show(debug, state.ShowStalkerDebug);
            if (state.ShowStalkerDebug)
                debug.text = $"F3 debug, F2 heavy rain\nCheckpoint: {state.ActiveCheckpoint}\n" +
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
            CloseNotePanel();
            CloseRadioPanel();
            CloseJournal();
            StartCoroutine(CaptureResetRoutine(reason));
        }

        private IEnumerator CaptureResetRoutine(string reason)
        {
            var state = RoadBackState.Instance;
            if (state == null) yield break;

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

            foreach (var each in allStalkers)
                if (each != null) each.ResetToSafeStart(state.ActiveCheckpoint == RoadBackCheckpoint.Generator);

            yield return new WaitForSecondsRealtime(0.45f);
            yield return Fade(1f, 0f, 0.5f);
            fadeMessage = null;
            state.SetTransitioning(false);
        }

        private void HandleEnding()
        {
            CloseNotePanel();
            CloseRadioPanel();
            CloseJournal();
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
            for (float t = 0f; t < 3.5f; t += Time.unscaledDeltaTime)
            {
                if (shake)
                    view.localRotation = rest * Quaternion.Euler(Mathf.Sin(t * 11f) * t * 0.7f, 0f, Mathf.Sin(t * 7f) * t * 2.5f);
                fadeAlpha = Mathf.Clamp01((t - 1f) / 2.5f);
                yield return null;
            }
            endingTitle.text = "DISTRESS SIGNAL SENT";
            endingBody.text = RoadBackState.LoopCount == 0
                ? "You step outside. The ground tilts. The voice on the walkie sounded so familiar...\n\nYou wake up beside your car."
                : $"The signal is out there, for the {RoadBackState.LoopCount + 1} time. The voice was always yours.\n\nYou wake up beside your car.";
            endingBody.text += $"\nClues discovered: {(state != null ? state.DiscoveredClues.Count : 0)}";
            root.Q<Button>("ending-again").text = "Wake up";
            showEndingOverlay = true;
            fadeAlpha = 0f;
            state?.UpdateCursorState();
            Focus("ending-again");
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
