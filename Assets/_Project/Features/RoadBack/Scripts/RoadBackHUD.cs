using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>
    /// Lightweight, WebGL-safe runtime HUD and modal panels:
    /// Objective, Fuse/Cable badges, crosshair + single E prompt, stamina bar,
    /// directional captions, top-down Lookout patrol mini-map with fading observations,
    /// Note reader (with side-by-side reveal), 3-channel Radio Tuning panel,
    /// Pause & Accessibility menu, Fade/Capture/Ending screens, and F3 Debug info.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class RoadBackHUD : MonoBehaviour
    {
        private RoadBackPlayerController player;
        private RainCycleController rain;
        private StalkerController stalker;

        // Fade & transition state (guarded against competing coroutines)
        private float fadeAlpha;
        private string fadeMessage;
        private bool showEndingOverlay;
        private bool showControlsInPause;
        private bool showGraphicsInPause;
        private bool safetyReduceEffectsChoice;
        private bool showTitleControls;
        private bool showTitleCredits;
        private bool showGraphicsFromTitle;
        private RoadBackGraphicsSettings graphicsSettings;
        private Coroutine activeFadeRoutine;
        private bool captureOrEndingActive;

        // Note modal
        private bool noteOpen;
        private int modalOpenedFrame = -1;
        private string noteTitle;
        private string noteLeftColumn;
        private string noteRightColumn;
        private Action onNoteClosed;

        // Radio modal
        private bool radioOpen;
        private RadioDeskInteractable activeRadioDesk;

        // Top-down Patrol Mini-Map state (tracks all 5 patrol legs + freshness fade + under-bridge pause)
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

        // Temporary toast banner
        private string toastText;
        private float toastTimer;

        // Cached GUI styles & strings (minimize per-frame IMGUI allocations)
        private Texture2D whiteTex;
        private GUIStyle boxStyle;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle promptStyle;
        private GUIStyle captionStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private GUIStyle mapTitleStyle;
        private GUIStyle mapBodyStyle;
        private GUIStyle mapNodeStyle;
        private GUIStyle heroTitleStyle;
        private GUIStyle subtitleStyle;
        private bool stylesBuilt;
        private string cachedObjectiveText;
        private float cachedObjectiveHeight = 24f;
        private readonly GUIContent measureContent = new GUIContent();
        private float fpsAccumTime;
        private int fpsAccumFrames;
        private float currentFps = 60f;
        private string cachedFpsLabel = "FPS: --";
        private static readonly string[] RainPhaseLabels =
        {
            "RAIN: DRIZZLE",
            "RAIN: RISING",
            "RAIN: HEAVY (MASKED)",
            "RAIN: TAPER"
        };

        internal RoadBackGraphicsSettings GraphicsOptions => graphicsSettings;

        public bool IsNoteOpen => noteOpen;
        public bool IsRadioOpen => radioOpen;

        private void Awake()
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
        }

        private void Start()
        {
            player = FindAnyObjectByType<RoadBackPlayerController>();
            rain = FindAnyObjectByType<RainCycleController>();
            stalker = FindAnyObjectByType<StalkerController>();
            graphicsSettings = new RoadBackGraphicsSettings(gameObject.scene);

            if (RoadBackState.Instance != null)
            {
                safetyReduceEffectsChoice = RoadBackState.Instance.ReduceCameraMotion;
                RoadBackState.Instance.CaptureTriggered += HandleCapture;
                RoadBackState.Instance.EndingTriggered += HandleEnding;
            }
        }

        private void OnDestroy()
        {
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.CaptureTriggered -= HandleCapture;
                RoadBackState.Instance.EndingTriggered -= HandleEnding;
            }
            graphicsSettings?.Dispose();
            if (whiteTex != null) Destroy(whiteTex);
        }

        private void Update()
        {
            bool holdingObserve = player != null && player.IsHoldingObserve;
            if (sketchVisibleTimer > 0f && !holdingObserve)
            {
                sketchVisibleTimer -= Time.deltaTime;
            }

            // Smoothly fade stale patrol leg observations when sight is lost or not actively observing
            if (!holdingObserve || sketchSightLost || sketchOffPatrol)
            {
                float decay = Time.deltaTime / ObservationFadeSeconds;
                for (int i = 0; i < legFreshness.Length; i++)
                {
                    if (legFreshness[i] > 0.14f)
                        legFreshness[i] = Mathf.Max(0.14f, legFreshness[i] - decay);
                }
                if (pauseMarkerFreshness > 0.25f)
                    pauseMarkerFreshness = Mathf.Max(0.25f, pauseMarkerFreshness - decay * 0.6f);
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
            }

            if (graphicsSettings != null && player != null)
            {
                graphicsSettings.TickDynamicBudgets(player.transform.position, Time.unscaledDeltaTime);
            }

            // Smooth 4 Hz FPS readout (zero per-frame string allocations)
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f && dt < 1f)
            {
                fpsAccumTime += dt;
                fpsAccumFrames++;
                if (fpsAccumTime >= 0.25f)
                {
                    currentFps = fpsAccumFrames / fpsAccumTime;
                    float ms = 1000f / Mathf.Max(1f, currentFps);
                    string presetTag = graphicsSettings != null ? graphicsSettings.CurrentPreset.ToString() : "";
                    cachedFpsLabel = $"FPS: {Mathf.RoundToInt(currentFps)}  ({ms:0.0} ms)  ·  {presetTag}";
                    fpsAccumTime = 0f;
                    fpsAccumFrames = 0;
                }
            }

            // Prevent same-frame E-key race between RoadBackPlayerController.Interact and modal close/transmit!
            if (Time.frameCount == modalOpenedFrame) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            var startState = RoadBackState.Instance;
            if (startState != null && startState.IsOnTitleScreen && !startState.IsShowingSafetyNotice)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (showGraphicsFromTitle) showGraphicsFromTitle = false;
                    else if (showTitleControls) showTitleControls = false;
                    else if (showTitleCredits) showTitleCredits = false;
                }
                return;
            }

            if (noteOpen && kb.eKey.wasPressedThisFrame)
            {
                CloseNotePanel();
                return;
            }

            if (radioOpen && activeRadioDesk != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    activeRadioDesk.StepChannel(-1);
                }
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    activeRadioDesk.StepChannel(1);
                }
                else if (kb.eKey.wasPressedThisFrame)
                {
                    activeRadioDesk.TransmitCurrentChannel();
                }
            }
        }

        public void ShowToast(string message, float duration = 3.2f)
        {
            toastText = message;
            toastTimer = duration;
        }

        public void OpenNotePanel(string title, string leftBody, string rightBody = null, Action onClosed = null)
        {
            noteOpen = true;
            modalOpenedFrame = Time.frameCount;
            noteTitle = title;
            noteLeftColumn = leftBody;
            noteRightColumn = rightBody;
            onNoteClosed = onClosed;
            if (RoadBackState.Instance != null) RoadBackState.Instance.SetModalPanelOpen(true);
        }

        public void CloseNotePanel()
        {
            if (!noteOpen) return;
            noteOpen = false;
            if (RoadBackState.Instance != null) RoadBackState.Instance.SetModalPanelOpen(false);
            var cb = onNoteClosed;
            onNoteClosed = null;
            cb?.Invoke();
        }

        public void OpenRadioPanel(RadioDeskInteractable desk)
        {
            activeRadioDesk = desk;
            radioOpen = true;
            modalOpenedFrame = Time.frameCount;
            if (RoadBackState.Instance != null) RoadBackState.Instance.SetModalPanelOpen(true);
        }

        public void CloseRadioPanel()
        {
            if (!radioOpen) return;
            radioOpen = false;
            if (activeRadioDesk != null) activeRadioDesk.OnPanelClosed();
            activeRadioDesk = null;
            if (RoadBackState.Instance != null) RoadBackState.Instance.SetModalPanelOpen(false);
        }

        public bool TryCloseOpenPanel()
        {
            if (noteOpen)
            {
                CloseNotePanel();
                return true;
            }
            if (radioOpen)
            {
                CloseRadioPanel();
                return true;
            }
            return false;
        }

        public void UpdatePatrolSketch(float fill, string arrowLabel, bool pauseDot, bool greyedOut, bool keepVisible)
        {
            UpdatePatrolSketch(fill, arrowLabel, -1, pauseDot, false, greyedOut, keepVisible);
        }

        public void UpdatePatrolSketch(
            float fill,
            string arrowLabel,
            int observedLegIndex,
            bool pauseDot,
            bool offPatrol,
            bool sightLost,
            bool keepVisible)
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

        public void RunFadeTeleport(string message, float holdSeconds, Action midFadeAction)
        {
            if (captureOrEndingActive) return;
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = StartCoroutine(FadeTeleportRoutine(message, holdSeconds, midFadeAction));
        }

        private IEnumerator FadeTeleportRoutine(string message, float holdSeconds, Action midFadeAction)
        {
            var state = RoadBackState.Instance;
            if (state != null) state.SetTransitioning(true);
            fadeMessage = message;

            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            fadeAlpha = 1f;

            midFadeAction?.Invoke();

            float wait = 0f;
            while (wait < holdSeconds)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = 1f - Mathf.Clamp01(t / 0.45f);
                yield return null;
            }

            fadeAlpha = 0f;
            fadeMessage = null;
            activeFadeRoutine = null;
            if (state != null) state.SetTransitioning(false);
        }

        private void HandleCapture(string reason)
        {
            CloseNotePanel();
            CloseRadioPanel();
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
            captureOrEndingActive = true;
            activeFadeRoutine = StartCoroutine(CaptureResetRoutine(reason));
        }

        private IEnumerator CaptureResetRoutine(string reason)
        {
            var state = RoadBackState.Instance;
            if (state == null)
            {
                captureOrEndingActive = false;
                yield break;
            }

            state.SetTransitioning(true);
            fadeMessage = string.IsNullOrEmpty(reason) ? "Caught. Returning to last checkpoint..." : reason;

            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            fadeAlpha = 1f;

            yield return new WaitForSecondsRealtime(1.35f);

            // Reset player, field kit snapshot, generator, & stalker cleanly while keeping collected/installed parts
            state.GetCheckpointSpawn(out Vector3 pos, out float yaw);
            if (player != null)
            {
                player.TeleportTo(pos, yaw, true);
            }

            if (state.ActiveCheckpoint == RoadBackCheckpoint.Generator)
            {
                state.ResetGeneratorForRetry();
                var gen = FindAnyObjectByType<GeneratorPanelController>();
                if (gen != null) gen.RearmAfterCapture();
            }

            state.NotifyCheckpointRestored();

            if (stalker != null)
            {
                stalker.ResetToSafeStart(state.ActiveCheckpoint == RoadBackCheckpoint.Generator);
            }

            yield return new WaitForSecondsRealtime(0.45f);

            t = 0f;
            while (t < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = 1f - Mathf.Clamp01(t / 0.5f);
                yield return null;
            }

            fadeAlpha = 0f;
            fadeMessage = null;
            captureOrEndingActive = false;
            activeFadeRoutine = null;
            state.SetTransitioning(false);
        }

        private void HandleEnding()
        {
            CloseNotePanel();
            CloseRadioPanel();
            if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
            captureOrEndingActive = true;
            activeFadeRoutine = StartCoroutine(EndingFadeRoutine());
        }

        private IEnumerator EndingFadeRoutine()
        {
            // Hold 3.0s so the player reads the full cab-radio distress transmission caption before fading to black!
            yield return new WaitForSecondsRealtime(3.0f);
            fadeMessage = "Heading toward town...";
            float t = 0f;
            while (t < 2.0f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = Mathf.Clamp01(t / 2.0f);
                yield return null;
            }
            fadeAlpha = 1f;
            showEndingOverlay = true;
            if (RoadBackState.Instance != null) RoadBackState.Instance.UpdateCursorState();
        }

        private void EnsureStyles()
        {
            if (stylesBuilt) return;
            stylesBuilt = true;

            boxStyle = new GUIStyle(GUI.skin.box);
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            titleStyle.normal.textColor = new Color(0.95f, 0.96f, 0.92f);

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                wordWrap = true
            };
            bodyStyle.normal.textColor = new Color(0.90f, 0.92f, 0.88f);

            promptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            promptStyle.normal.textColor = Color.white;

            captionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            captionStyle.normal.textColor = new Color(1f, 0.96f, 0.82f);

            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            smallStyle.normal.textColor = new Color(0.84f, 0.9f, 0.86f);

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };

            mapTitleStyle = new GUIStyle(smallStyle) { fontStyle = FontStyle.Bold, fontSize = 12 };
            mapBodyStyle = new GUIStyle(smallStyle) { fontSize = 11 };
            mapNodeStyle = new GUIStyle(smallStyle) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            heroTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            heroTitleStyle.normal.textColor = new Color(0.95f, 0.97f, 0.93f);

            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Italic,
                wordWrap = true
            };
            subtitleStyle.normal.textColor = new Color(0.72f, 0.84f, 0.78f);
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = prev;
        }

        private void DrawLine(Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 prevMat = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, a);
            DrawRect(new Rect(a.x, a.y - width * 0.5f, len, width), c);
            GUI.matrix = prevMat;
        }

        private void OnGUI()
        {
            EnsureStyles();
            var state = RoadBackState.Instance;
            if (state == null) return;

            if (state.IsShowingSafetyNotice)
            {
                DrawSafetyNotice(state);
                return;
            }

            if (state.IsOnTitleScreen)
            {
                if (showGraphicsFromTitle && graphicsSettings != null)
                {
                    DrawGraphicsMenu(state, fromTitle: true);
                }
                else
                {
                    DrawTitleScreen(state);
                }
                DrawFpsBadge(state);
                return;
            }

            if (!showEndingOverlay && !state.IsInModalPanel && fadeAlpha < 0.95f)
            {
                DrawTopLeftHud(state);
                DrawCenterPromptAndCrosshair(state);
                DrawStaminaAndCaptions(state);
                if (!state.ChaseActive) DrawPatrolSketch(state);
                DrawDebugOverlay(state);
            }
            if (!showEndingOverlay && fadeAlpha < 0.95f)
            {
                DrawFpsBadge(state);
            }

            if (noteOpen) DrawNotePanel();
            if (radioOpen) DrawRadioPanel();
            if (state.IsPaused)
            {
                if (showGraphicsInPause && graphicsSettings != null) DrawGraphicsMenu(state, fromTitle: false);
                else DrawPauseMenu(state);
            }
            else
            {
                showGraphicsInPause = false;
            }
            if (fadeAlpha > 0.005f) DrawFadeOverlay();
            // Keep rescue cab-radio distress caption readable right up until the ending card appears!
            if (state.EndingPlayed && !showEndingOverlay && fadeAlpha >= 0.35f)
            {
                DrawCaptionsOnly(state, 2);
            }
            if (showEndingOverlay) DrawEndingOverlay(state);
        }

        private void DrawTopLeftHud(RoadBackState state)
        {
            float objWidth = 408f;
            if (!string.Equals(cachedObjectiveText, state.CurrentObjective, StringComparison.Ordinal))
            {
                cachedObjectiveText = state.CurrentObjective;
                measureContent.text = cachedObjectiveText ?? string.Empty;
                cachedObjectiveHeight = Mathf.Max(24f, bodyStyle.CalcHeight(measureContent, objWidth));
            }
            float objHeight = cachedObjectiveHeight;
            bool showBadges = !state.ChaseActive && (state.FuseCollected || state.CableCollected);
            float panelHeight = 46f + objHeight + (showBadges ? 28f : 10f);

            Rect panel = new Rect(16, 16, 434, panelHeight);
            DrawRect(panel, new Color(0.06f, 0.11f, 0.10f, 0.78f));
            GUI.Label(new Rect(28, 22, objWidth, 20), state.ChaseActive ? "ESCAPE" : "OBJECTIVE", smallStyle);
            GUI.Label(new Rect(28, 40, objWidth, objHeight + 4f), state.CurrentObjective, bodyStyle);

            if (showBadges)
            {
                float bx = 28f;
                float by = 46f + objHeight;
                if (state.FuseCollected)
                {
                    string label = state.FuseInstalled ? "FUSE: INSTALLED" : "FUSE: CARRIED";
                    DrawBadge(new Rect(bx, by, 145, 20), label, state.FuseInstalled ? new Color(0.18f, 0.52f, 0.34f, 0.9f) : new Color(0.75f, 0.52f, 0.14f, 0.9f));
                    bx += 154f;
                }
                if (state.CableCollected)
                {
                    string label = state.CableInstalled ? "CABLE: INSTALLED" : "CABLE: CARRIED";
                    DrawBadge(new Rect(bx, by, 155, 20), label, state.CableInstalled ? new Color(0.18f, 0.52f, 0.34f, 0.9f) : new Color(0.20f, 0.48f, 0.68f, 0.9f));
                }
            }

            // Rain status badge (top-right; hidden during active chase to keep HUD clean!)
            if (rain != null && !state.ChaseActive)
            {
                int phaseIdx = Mathf.Clamp((int)rain.CurrentPhase, 0, RainPhaseLabels.Length - 1);
                string rainLabel = state.PermanentHeavyRain ? "RAIN: HEAVY (LOCKED)" : RainPhaseLabels[phaseIdx];
                Color rc = rain.IsHeavyRainActive ? new Color(0.16f, 0.42f, 0.58f, 0.85f) : new Color(0.12f, 0.18f, 0.18f, 0.78f);
                DrawBadge(new Rect(Screen.width - 246, 16, 230, 26), rainLabel, rc);
            }
        }

        private void DrawBadge(Rect rect, string text, Color bg)
        {
            DrawRect(rect, bg);
            GUI.Label(new Rect(rect.x + 8, rect.y + 2, rect.width - 16, rect.height), text, smallStyle);
        }

        private void DrawCenterPromptAndCrosshair(RoadBackState state)
        {
            if (state.IsPaused || state.IsInModalPanel || state.IsTransitioning) return;

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            DrawRect(new Rect(cx - 2, cy - 2, 4, 4), new Color(1f, 1f, 1f, 0.85f));

            if (player != null && player.CurrentInteractTarget != null)
            {
                string prompt = "E  ·  " + player.CurrentInteractTarget.Prompt;
                Rect r = new Rect(cx - 210, cy + 24, 420, 32);
                DrawRect(r, new Color(0.05f, 0.09f, 0.08f, 0.82f));
                GUI.Label(r, prompt, promptStyle);
            }
            else if (!state.ChaseActive && player != null && player.ActiveLookoutZone != null)
            {
                Rect r = new Rect(cx - 210, cy + 24, 420, 30);
                DrawRect(r, new Color(0.05f, 0.09f, 0.08f, 0.75f));
                GUI.Label(r, "[Hold Q] Observe & sketch stalker patrol", promptStyle);
            }

            if (player != null && player.ShowLowClearanceHint)
            {
                Rect r = new Rect(cx - 120, cy - 64, 240, 28);
                DrawRect(r, new Color(0.55f, 0.22f, 0.12f, 0.9f));
                GUI.Label(r, "Low clearance", promptStyle);
            }
            else if (!state.ChaseActive && toastTimer > 0f && !string.IsNullOrEmpty(toastText))
            {
                Rect r = new Rect(cx - 260, cy - 92, 520, 34);
                DrawRect(r, new Color(0.08f, 0.14f, 0.12f, 0.88f));
                GUI.Label(r, toastText, captionStyle);
            }
        }

        private void DrawStaminaAndCaptions(RoadBackState state)
        {
            if (player != null && player.ShowStaminaBar)
            {
                Rect bg = new Rect(16, Screen.height - 46, 190, 14);
                DrawRect(bg, new Color(0.08f, 0.1f, 0.1f, 0.8f));
                DrawRect(new Rect(bg.x + 2, bg.y + 2, (bg.width - 4) * player.StaminaNormalized, bg.height - 4),
                    new Color(0.84f, 0.72f, 0.28f, 0.95f));
                GUI.Label(new Rect(16, Screen.height - 64, 190, 18), "STAMINA", smallStyle);
            }

            if (player != null && (player.IsCrouched || player.IsInTube))
            {
                string posture = player.IsInTube ? "CRAWLING (TUBE)" : "CROUCHED";
                DrawBadge(new Rect(16, Screen.height - 92, 145, 22), posture, new Color(0.14f, 0.25f, 0.22f, 0.82f));
            }

            DrawCaptionsOnly(state, state.ChaseActive ? 2 : 4);
        }

        private void DrawCaptionsOnly(RoadBackState state, int maxLines)
        {
            if (!state.SubtitlesEnabled || state.Captions.Count == 0) return;
            int total = state.Captions.Count;
            int start = Mathf.Max(0, total - maxLines);
            int shown = total - start;
            float w = Mathf.Min(580f, Screen.width - 40f);
            float x = (Screen.width - w) * 0.5f;
            float lineH = 28f;
            float y = Screen.height - 44f - (shown * lineH);
            DrawRect(new Rect(x, y - 6, w, shown * lineH + 12f), new Color(0.04f, 0.07f, 0.07f, 0.82f));
            for (int i = 0; i < shown; i++)
            {
                GUI.Label(new Rect(x + 10, y + i * lineH, w - 20, lineH), state.Captions[start + i].Text, captionStyle);
            }
        }

        private Vector2 WorldToPatrolMap(Rect mapRect, Vector3 worldPos)
        {
            // Maps world X in [71..107] and Z in [57..79] onto the sketched top-down ravine map (North = up)
            float nx = Mathf.InverseLerp(71f, 107f, worldPos.x);
            float nz = Mathf.InverseLerp(57f, 79f, worldPos.z);
            return new Vector2(mapRect.x + nx * mapRect.width, mapRect.yMax - nz * mapRect.height);
        }

        private void DrawPatrolSketch(RoadBackState state)
        {
            bool holding = player != null && player.IsHoldingObserve;
            if (!holding && sketchVisibleTimer <= 0f) return;

            Rect card = new Rect(Screen.width - 306, 52, 290, 206);
            bool muted = sketchOffPatrol;
            Color cardBg = muted ? new Color(0.22f, 0.22f, 0.22f, 0.86f) : new Color(0.91f, 0.88f, 0.79f, 0.93f);
            DrawRect(card, cardBg);

            mapTitleStyle.normal.textColor = muted ? new Color(0.82f, 0.78f, 0.76f) : new Color(0.10f, 0.18f, 0.15f);
            mapBodyStyle.normal.textColor = muted ? new Color(0.76f, 0.74f, 0.72f) : new Color(0.14f, 0.24f, 0.20f);
            mapNodeStyle.normal.textColor = Color.white;

            GUI.Label(new Rect(card.x + 10, card.y + 6, card.width - 20, 18), "RAVINE PATROL SKETCH  (LOOKOUT)", mapTitleStyle);

            // Top-down sketched mini-map region
            Rect map = new Rect(card.x + 10, card.y + 26, card.width - 20, 114);
            DrawRect(map, muted ? new Color(0.16f, 0.17f, 0.17f, 0.92f) : new Color(0.82f, 0.79f, 0.70f, 0.95f));

            // River ravine band (X = 81..94)
            Vector2 rivTL = WorldToPatrolMap(map, new Vector3(81f, 0, 79f));
            Vector2 rivBR = WorldToPatrolMap(map, new Vector3(94f, 0, 57f));
            DrawRect(new Rect(rivTL.x, map.y, rivBR.x - rivTL.x, map.height), new Color(0.24f, 0.38f, 0.44f, 0.45f));

            // Timber bridge span (X = 79..96, Z = 68)
            Vector2 brL = WorldToPatrolMap(map, new Vector3(79f, 0, 68f));
            Vector2 brR = WorldToPatrolMap(map, new Vector3(96f, 0, 68f));
            DrawLine(brL, brR, 6f, new Color(0.35f, 0.25f, 0.16f, 0.85f));

            // Cable Shed footprint (102, 70.5)
            Vector2 shedPos = WorldToPatrolMap(map, new Vector3(102f, 0, 70.5f));
            DrawRect(new Rect(shedPos.x - 10, shedPos.y - 8, 20, 16), new Color(0.28f, 0.30f, 0.28f, 0.75f));

            // Lookout shelter icon (73, 68)
            Vector2 lookPos = WorldToPatrolMap(map, new Vector3(73.5f, 0, 68f));
            DrawRect(new Rect(lookPos.x - 7, lookPos.y - 7, 14, 14), new Color(0.18f, 0.44f, 0.34f, 0.92f));
            GUI.Label(new Rect(lookPos.x - 7, lookPos.y - 7, 14, 14), "L", mapNodeStyle);

            // Patrol waypoints (0:C Fence, 1:B Shed, 2:A Under Bridge, 3:South Bank, 4:East Loop)
            Vector3[] wps = stalker != null && stalker.BridgePatrolPoints != null && stalker.BridgePatrolPoints.Length >= 5
                ? stalker.BridgePatrolPoints
                : new[] {
                    new Vector3(104, 4, 76), new Vector3(96, 4, 74), new Vector3(95, 3, 63),
                    new Vector3(97, 3.2f, 59), new Vector3(104, 4, 61)
                };

            // Draw faint baseline track + inked observed legs with freshness fade!
            for (int leg = 0; leg < 5; leg++)
            {
                int prevIdx = (leg + 4) % 5;
                Vector2 p0 = WorldToPatrolMap(map, wps[prevIdx]);
                Vector2 p1 = WorldToPatrolMap(map, wps[leg]);
                DrawLine(p0, p1, 1.5f, new Color(0.22f, 0.25f, 0.22f, 0.22f));

                float fresh = legFreshness[leg];
                if (fresh > 0.02f)
                {
                    Color ink = muted
                        ? new Color(0.60f, 0.60f, 0.60f, fresh * 0.65f)
                        : new Color(0.10f, 0.38f, 0.25f, Mathf.Clamp01(fresh));
                    DrawLine(p0, p1, leg == lastObservedLegIndex ? 3.2f : 2.4f, ink);
                    // Arrowhead tick near destination
                    Vector2 dir = (p1 - p0).normalized;
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    Vector2 tip = Vector2.Lerp(p0, p1, 0.78f);
                    DrawLine(tip, tip - dir * 6f + perp * 4f, 2f, ink);
                    DrawLine(tip, tip - dir * 6f - perp * 4f, 2f, ink);
                }
            }

            // Landmark pins A, B, C
            DrawMapPin(WorldToPatrolMap(map, wps[2]), "A", new Color(0.18f, 0.26f, 0.24f, 0.95f));
            DrawMapPin(WorldToPatrolMap(map, wps[1]), "B", new Color(0.18f, 0.26f, 0.24f, 0.95f));
            DrawMapPin(WorldToPatrolMap(map, wps[0]), "C", new Color(0.18f, 0.26f, 0.24f, 0.95f));

            // Pulsing under-bridge pause warning marker at A!
            if (sketchHasPauseDot)
            {
                Vector2 aPos = WorldToPatrolMap(map, wps[2]);
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
                DrawRect(new Rect(aPos.x - 10, aPos.y - 10, 20, 20), new Color(0.95f, 0.28f, 0.14f, pauseMarkerFreshness * pulse * 0.55f));
                DrawRect(new Rect(aPos.x + 5, aPos.y - 9, 7, 7), new Color(0.98f, 0.30f, 0.14f, pauseMarkerFreshness));
            }

            string statusLine = sketchOffPatrol
                ? "Stalker off patrol — alert!"
                : (sketchSightLost
                    ? "Sight lost — observation fading (" + sketchArrowLabel + ")"
                    : "Observed: " + sketchArrowLabel);
            GUI.Label(new Rect(card.x + 10, card.y + 143, card.width - 20, 28), statusLine, mapBodyStyle);
            if (sketchHasPauseDot)
            {
                GUI.Label(new Rect(card.x + 10, card.y + 169, card.width - 20, 16), "● Checks under bridge (A)", mapBodyStyle);
            }

            if (holding)
            {
                DrawRect(new Rect(card.x + 10, card.y + 186, card.width - 20, 12), new Color(0.2f, 0.25f, 0.22f, 0.45f));
                DrawRect(new Rect(card.x + 12, card.y + 188, (card.width - 24) * Mathf.Clamp01(sketchFillProgress), 8),
                    new Color(0.14f, 0.45f, 0.34f, 0.95f));
            }
        }

        private void DrawMapPin(Vector2 pos, string code, Color bg)
        {
            DrawRect(new Rect(pos.x - 7, pos.y - 7, 14, 14), bg);
            GUI.Label(new Rect(pos.x - 7, pos.y - 7, 14, 14), code, mapNodeStyle);
        }

        private void DrawNotePanel()
        {
            bool split = !string.IsNullOrEmpty(noteRightColumn);
            float w = split ? 740f : 480f;
            float h = 340f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            DrawRect(r, new Color(0.11f, 0.15f, 0.14f, 0.97f));
            GUI.Label(new Rect(r.x + 20, r.y + 16, r.width - 40, 28), noteTitle, titleStyle);

            if (split)
            {
                float colW = (r.width - 60f) * 0.5f;
                DrawRect(new Rect(r.x + 20, r.y + 54, colW, r.height - 114), new Color(0.16f, 0.21f, 0.19f, 0.95f));
                GUI.Label(new Rect(r.x + 30, r.y + 64, colW - 20, r.height - 134), noteLeftColumn, bodyStyle);

                DrawRect(new Rect(r.x + 40 + colW, r.y + 54, colW, r.height - 114), new Color(0.16f, 0.21f, 0.19f, 0.95f));
                GUI.Label(new Rect(r.x + 50 + colW, r.y + 64, colW - 20, r.height - 134), noteRightColumn, bodyStyle);
            }
            else
            {
                GUI.Label(new Rect(r.x + 22, r.y + 56, r.width - 44, r.height - 116), noteLeftColumn, bodyStyle);
            }

            if (GUI.Button(new Rect(r.x + r.width * 0.5f - 95, r.yMax - 46, 190, 32), "Close [E / Esc]", buttonStyle))
            {
                CloseNotePanel();
            }
        }

        private void DrawRadioPanel()
        {
            if (activeRadioDesk == null) return;

            float w = 540f;
            float h = 360f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.58f));
            DrawRect(r, new Color(0.09f, 0.13f, 0.12f, 0.97f));

            GUI.Label(new Rect(r.x + 20, r.y + 16, r.width - 40, 28), "STATION THREE — EMERGENCY RADIO", titleStyle);
            GUI.Label(new Rect(r.x + 20, r.y + 44, r.width - 40, 22), "Channel Card: Rescue crew responds on the steady two-note double pulse.", smallStyle);

            string[] names = { "Channel A", "Channel B", "Channel C" };
            for (int i = 0; i < 3; i++)
            {
                bool selected = activeRadioDesk.SelectedChannel == i;
                Rect btn = new Rect(r.x + 24 + i * 166, r.y + 78, 154, 40);
                if (selected) DrawRect(new Rect(btn.x - 3, btn.y - 3, btn.width + 6, btn.height + 6), new Color(0.26f, 0.72f, 0.52f, 1f));
                if (GUI.Button(btn, names[i], buttonStyle))
                {
                    activeRadioDesk.SelectChannel(i);
                }
            }

            Rect strip = new Rect(r.x + 24, r.y + 136, r.width - 110, 36);
            DrawRect(strip, new Color(0.04f, 0.06f, 0.06f, 1f));
            float needleNorm = activeRadioDesk.GetNeedleLevel();
            float needleX = strip.x + 6 + (strip.width - 18) * needleNorm;
            DrawRect(new Rect(needleX, strip.y + 4, 6, strip.height - 8), new Color(0.95f, 0.35f, 0.20f, 1f));

            bool lampLit = activeRadioDesk.IsSignalLampLit();
            DrawRect(new Rect(r.xMax - 72, r.y + 136, 48, 36), lampLit ? new Color(0.24f, 0.92f, 0.45f, 1f) : new Color(0.16f, 0.22f, 0.18f, 1f));
            GUI.Label(new Rect(r.xMax - 70, r.y + 174, 52, 18), "PULSE", smallStyle);

            DrawRect(new Rect(r.x + 24, r.y + 196, r.width - 48, 72), new Color(0.14f, 0.19f, 0.18f, 0.95f));
            GUI.Label(new Rect(r.x + 34, r.y + 204, r.width - 68, 26), activeRadioDesk.GetChannelCaption(), bodyStyle);
            GUI.Label(new Rect(r.x + 34, r.y + 234, r.width - 68, 28), activeRadioDesk.StatusMessage, smallStyle);

            if (GUI.Button(new Rect(r.x + 24, r.yMax - 54, 230, 36), "Send SOS [E]", buttonStyle))
            {
                activeRadioDesk.TransmitCurrentChannel();
            }
            if (GUI.Button(new Rect(r.xMax - 174, r.yMax - 54, 150, 36), "Close [Esc]", buttonStyle))
            {
                CloseRadioPanel();
            }
        }

        private static string GetControlsSummaryText()
        {
#if UNITY_WEBGL
            const string crouchLine = "C: Toggle Crouch   |   Space: Hop low log\n";
#else
            const string crouchLine = "C / Ctrl: Toggle Crouch   |   Space: Hop low log\n";
#endif
            return "WASD: Move   |   Mouse: Look   |   Shift: Sprint\n" +
                   crouchLine +
                   "E: Interact / Read / Transmit   |   Q: Sketch at Lookout\n" +
                   "Tab: Field kit   |   Click: Use tool   |   Esc: Pause / Close";
        }

        private void DrawSafetyNotice(RoadBackState state)
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.04f, 0.04f, 0.84f));

            float w = Mathf.Min(560f, Screen.width - 32f);
            float h = 320f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(r, new Color(0.07f, 0.11f, 0.10f, 0.98f));
            DrawRect(new Rect(r.x, r.y, r.width, 4f), new Color(0.76f, 0.32f, 0.18f, 1f));

            GUI.Label(new Rect(r.x + 24, r.y + 20, r.width - 48, 30), "PHOTOSENSITIVITY & COMFORT NOTICE", titleStyle);
            GUI.Label(new Rect(r.x + 24, r.y + 60, r.width - 48, 128),
                "The Road Back contains dark storm environments, suspenseful encounters, first-person camera motion, " +
                "and subtle emergency lamp flicker (strictly capped below 3 Hz with no full-screen strobes).\n\n" +
                "Enable Reduce Effects & Camera Motion below to disable all light flicker, pulse animations, head-bob, " +
                "and screen shake. You can change this anytime in the Pause menu.",
                bodyStyle);

            safetyReduceEffectsChoice = GUI.Toggle(
                new Rect(r.x + 24, r.y + 202, r.width - 48, 26),
                safetyReduceEffectsChoice,
                " Enable Reduce Effects & Camera Motion (recommended if motion- or light-sensitive)");

            if (GUI.Button(new Rect(r.x + r.width * 0.5f - 110, r.yMax - 56, 220, 38), "Continue", buttonStyle))
            {
                state.AcceptSafetyNotice(safetyReduceEffectsChoice);
            }
        }

        private void DrawTitleScreen(RoadBackState state)
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.04f, 0.04f, 0.52f));

            bool hasDetailPanel = showTitleControls || showTitleCredits;
            float leftW = 360f;
            float detailW = hasDetailPanel ? 380f : 0f;
            float gap = hasDetailPanel ? 18f : 0f;
            float totalW = leftW + gap + detailW;
            float startX = Mathf.Max(24f, (Screen.width - totalW) * 0.5f);

#if UNITY_WEBGL
            float panelH = 342f;
#else
            float panelH = 386f;
#endif
            float startY = Mathf.Max(24f, (Screen.height - panelH) * 0.5f);

            Rect card = new Rect(startX, startY, leftW, panelH);
            DrawRect(card, new Color(0.06f, 0.10f, 0.09f, 0.94f));
            DrawRect(new Rect(card.x, card.y, card.width, 4f), new Color(0.24f, 0.66f, 0.48f, 1f));

            GUI.Label(new Rect(card.x + 24, card.y + 22, card.width - 48, 42), "THE ROAD BACK", heroTitleStyle);
            GUI.Label(new Rect(card.x + 24, card.y + 66, card.width - 48, 22), "5TH-LABs  ·  Survival Horror Short", subtitleStyle);

            float y = card.y + 108f;
            float btnW = card.width - 48f;

            if (GUI.Button(new Rect(card.x + 24, y, btnW, 40), "Play", buttonStyle))
            {
                showTitleControls = false;
                showTitleCredits = false;
                showGraphicsFromTitle = false;
                state.BeginPlayFromTitle();
            }
            y += 50f;

            if (GUI.Button(new Rect(card.x + 24, y, btnW, 36), showTitleControls ? "Hide Controls" : "Controls", buttonStyle))
            {
                showTitleControls = !showTitleControls;
                if (showTitleControls) showTitleCredits = false;
            }
            y += 44f;

            if (graphicsSettings != null)
            {
                if (GUI.Button(new Rect(card.x + 24, y, btnW, 36), "Graphics & Audio", buttonStyle))
                {
                    showGraphicsFromTitle = true;
                }
                y += 44f;
            }

            if (GUI.Button(new Rect(card.x + 24, y, btnW, 36), showTitleCredits ? "Hide Credits" : "Credits", buttonStyle))
            {
                showTitleCredits = !showTitleCredits;
                if (showTitleCredits) showTitleControls = false;
            }
            y += 44f;

#if !UNITY_WEBGL
            if (GUI.Button(new Rect(card.x + 24, y, btnW, 36), "Quit", buttonStyle))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
#endif

            if (hasDetailPanel)
            {
                Rect detail = new Rect(card.xMax + gap, startY, detailW, panelH);
                DrawRect(detail, new Color(0.06f, 0.10f, 0.09f, 0.94f));
                DrawRect(new Rect(detail.x, detail.y, detail.width, 4f), new Color(0.24f, 0.66f, 0.48f, 1f));

                if (showTitleControls)
                {
                    GUI.Label(new Rect(detail.x + 22, detail.y + 22, detail.width - 44, 28), "CONTROLS", titleStyle);
                    GUI.Label(new Rect(detail.x + 22, detail.y + 60, detail.width - 44, 150), GetControlsSummaryText(), bodyStyle);
                    GUI.Label(new Rect(detail.x + 22, detail.y + 216, detail.width - 44, 100),
                        "Tip: Heavy rain masks your footsteps. Watch the ravine patrol from the Lookout before crossing the bridge.",
                        smallStyle);
                }
                else if (showTitleCredits)
                {
                    GUI.Label(new Rect(detail.x + 22, detail.y + 22, detail.width - 44, 28), "CREDITS", titleStyle);
                    GUI.Label(new Rect(detail.x + 22, detail.y + 60, detail.width - 44, 250),
                        "THE ROAD BACK\n" +
                        "Created by 5TH-LABs for GAMORA Game Buildathon\n\n" +
                        "Built with Unity 6 URP\n\n" +
                        "Accessibility & Safety:\n" +
                        "• Subtitles & directional captions\n" +
                        "• Adjustable FOV & Mouse Sensitivity\n" +
                        "• Reduce Effects & Camera Motion mode",
                        bodyStyle);
                }
            }
        }

        private void DrawPauseMenu(RoadBackState state)
        {
            float w = 440f;
            float h = showControlsInPause ? 526f : 446f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.62f));
            DrawRect(r, new Color(0.08f, 0.12f, 0.11f, 0.97f));
            GUI.Label(new Rect(r.x + 20, r.y + 16, r.width - 40, 28), "PAUSED — THE ROAD BACK", titleStyle);

            float y = r.y + 56f;
            if (GUI.Button(new Rect(r.x + 24, y, r.width - 48, 34), "Resume", buttonStyle))
            {
                state.SetPaused(false);
            }
            y += 42f;

            if (GUI.Button(new Rect(r.x + 24, y, r.width - 48, 34), showControlsInPause ? "Hide Controls" : "Controls", buttonStyle))
            {
                showControlsInPause = !showControlsInPause;
            }
            y += 42f;

            if (graphicsSettings != null)
            {
                if (GUI.Button(new Rect(r.x + 24, y, r.width - 48, 34), "Graphics & Audio", buttonStyle))
                    showGraphicsInPause = true;
                y += 42f;
            }

            if (showControlsInPause)
            {
                GUI.Label(new Rect(r.x + 26, y, r.width - 52, 86), GetControlsSummaryText(), smallStyle);
                y += 90f;
            }

            state.SubtitlesEnabled = GUI.Toggle(new Rect(r.x + 24, y, r.width - 48, 24), state.SubtitlesEnabled, " Captions & Subtitles");
            y += 28f;
            state.ReduceCameraMotion = GUI.Toggle(new Rect(r.x + 24, y, r.width - 48, 24), state.ReduceCameraMotion, " Reduce Effects & Camera Motion");
            y += 30f;

            GUI.Label(new Rect(r.x + 24, y, 220, 22), $"Mouse Sensitivity: {state.MouseSensitivity:0.00}", smallStyle);
            state.MouseSensitivity = GUI.HorizontalSlider(new Rect(r.x + 24, y + 22, r.width - 48, 18), state.MouseSensitivity, 0.04f, 0.50f);
            y += 46f;

            GUI.Label(new Rect(r.x + 24, y, 220, 22), $"Field of View: {Mathf.RoundToInt(state.FieldOfView)}°", smallStyle);
            state.FieldOfView = GUI.HorizontalSlider(new Rect(r.x + 24, y + 22, r.width - 48, 18), state.FieldOfView, 60f, 90f);
            y += 50f;

            float halfBtnW = (r.width - 56f) * 0.5f;
            if (GUI.Button(new Rect(r.x + 24, y, halfBtnW, 34), "Restart Run", buttonStyle))
            {
                state.RestartRun();
            }
            if (GUI.Button(new Rect(r.x + 32 + halfBtnW, y, halfBtnW, 34), "Return to Title", buttonStyle))
            {
                state.ReturnToTitle();
            }
        }

        private void DrawFpsBadge(RoadBackState state)
        {
            if (graphicsSettings == null || !graphicsSettings.ShowFpsCounter) return;
            float y = (rain != null && !state.ChaseActive) ? 46f : 16f;
            // Shift below Patrol Sketch if sketch card is visible on the right
            bool holding = player != null && player.IsHoldingObserve;
            if (!state.ChaseActive && (holding || sketchVisibleTimer > 0f))
            {
                y = 264f;
            }
            Color bg = currentFps >= 55f
                ? new Color(0.10f, 0.34f, 0.22f, 0.84f)
                : (currentFps >= 30f
                    ? new Color(0.46f, 0.34f, 0.10f, 0.86f)
                    : new Color(0.52f, 0.14f, 0.14f, 0.88f));
            DrawBadge(new Rect(Screen.width - 246f, y, 230f, 22f), cachedFpsLabel, bg);
        }

        private void DrawGraphicsMenu(RoadBackState state, bool fromTitle)
        {
            float width = Mathf.Min(460f, Screen.width - 24f);
            float height = Mathf.Min(468f, Screen.height - 24f);
            var panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.62f));
            DrawRect(panel, new Color(0.08f, 0.12f, 0.11f, 0.97f));
            GUI.Label(new Rect(panel.x + 20, panel.y + 14, panel.width - 40, 28),
                $"GRAPHICS & AUDIO   ({graphicsSettings.CurrentPreset})", titleStyle);

            float x = panel.x + 24;
            float y = panel.y + 52;
            float contentWidth = panel.width - 48;
            float presetBtnW = (contentWidth - 16f) / 3f;

            DrawPresetButton(new Rect(x, y, presetBtnW, 32), RoadBackGraphicsSettings.Preset.Low, "Low (WebGL)");
            DrawPresetButton(new Rect(x + presetBtnW + 8f, y, presetBtnW, 32), RoadBackGraphicsSettings.Preset.Medium, "Medium");
            DrawPresetButton(new Rect(x + (presetBtnW + 8f) * 2f, y, presetBtnW, 32), RoadBackGraphicsSettings.Preset.High, "High (PC)");

            y += 42;
            GraphicsToggle(new Rect(x, y, contentWidth, 24), RoadBackGraphicsSettings.Option.DirectionalShadows, " Directional shadows");
            GraphicsToggle(new Rect(x, y + 26, contentWidth, 24), RoadBackGraphicsSettings.Option.LocalShadows, " Local light shadows (auto-budgeted)");
            GraphicsToggle(new Rect(x, y + 52, contentWidth, 24), RoadBackGraphicsSettings.Option.Grass, " Custom grass");
            GraphicsToggle(new Rect(x, y + 78, contentWidth, 24), RoadBackGraphicsSettings.Option.Rain, " Rain visuals");
            GraphicsToggle(new Rect(x, y + 104, contentWidth, 24), RoadBackGraphicsSettings.Option.FullRenderScale, " Reduced render scale", inverted: true);
            GraphicsToggle(new Rect(x, y + 130, contentWidth, 24), RoadBackGraphicsSettings.Option.FullVegetationDistance, " Reduced vegetation distance", inverted: true);

            bool nextShowFps = GUI.Toggle(new Rect(x, y + 156, contentWidth, 24), graphicsSettings.ShowFpsCounter, " Show FPS indicator");
            if (nextShowFps != graphicsSettings.ShowFpsCounter)
                graphicsSettings.SetShowFpsCounter(nextShowFps);

            y += 188;
            int volPct = Mathf.RoundToInt(graphicsSettings.MasterVolume * 100f);
            GUI.Label(new Rect(x, y, contentWidth, 20), $"Master Volume: {volPct}%", smallStyle);
            float nextVol = GUI.HorizontalSlider(new Rect(x, y + 22, contentWidth, 18), graphicsSettings.MasterVolume, 0f, 1f);
            if (!Mathf.Approximately(nextVol, graphicsSettings.MasterVolume))
                graphicsSettings.SetMasterVolume(nextVol);

            y += 46;
            GUI.Label(new Rect(x, y, contentWidth, 20), $"Field of View: {Mathf.RoundToInt(state.FieldOfView)}°", smallStyle);
            state.FieldOfView = GUI.HorizontalSlider(new Rect(x, y + 22, contentWidth, 18), state.FieldOfView, 60f, 90f);

            if (GUI.Button(new Rect(x, panel.yMax - 46, contentWidth, 32), "Back", buttonStyle))
            {
                if (fromTitle) showGraphicsFromTitle = false;
                else showGraphicsInPause = false;
            }
        }

        private void DrawPresetButton(Rect rect, RoadBackGraphicsSettings.Preset preset, string label)
        {
            if (graphicsSettings.CurrentPreset == preset)
                DrawRect(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), new Color(0.24f, 0.70f, 0.50f, 1f));
            if (GUI.Button(rect, label, buttonStyle))
                graphicsSettings.ApplyPreset(preset);
        }

        private void GraphicsToggle(Rect rect, RoadBackGraphicsSettings.Option option, string label, bool inverted = false)
        {
            bool current = graphicsSettings.IsEnabled(option) != inverted;
            bool next = GUI.Toggle(rect, current, label);
            if (next != current) graphicsSettings.SetEnabled(option, next != inverted);
        }

        private void DrawDebugOverlay(RoadBackState state)
        {
            if (!state.ShowStalkerDebug) return;

            Rect r = new Rect(16, 134, 340, 152);
            DrawRect(r, new Color(0.05f, 0.05f, 0.08f, 0.84f));
            string pPos = player != null ? player.transform.position.ToString("F1") : "n/a";
            string sInfo = stalker != null ? stalker.GetDebugSummary() : "Stalker not found";
            GUI.Label(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16),
                $"DEBUG (F3 toggle, F2 heavy rain)\n" +
                $"Player: {pPos} | Rain Mult: {state.GetCurrentNoiseMultiplier():0.00}x\n" +
                $"Checkpoint: {state.ActiveCheckpoint}\n" +
                sInfo, smallStyle);
        }

        private void DrawFadeOverlay()
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, fadeAlpha));
            if (!string.IsNullOrEmpty(fadeMessage) && fadeAlpha > 0.35f)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 260, Screen.height * 0.5f - 24, 520, 48), fadeMessage, promptStyle);
            }
        }

        private void DrawEndingOverlay(RoadBackState state)
        {
            float w = 480f;
            float h = 230f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(r, new Color(0.07f, 0.12f, 0.11f, 0.96f));
            GUI.Label(new Rect(r.x + 24, r.y + 24, r.width - 48, 32), "LAST SIGNAL — RESCUED", titleStyle);
            GUI.Label(new Rect(r.x + 24, r.y + 66, r.width - 48, 86),
                "The rescue truck accelerates past Checkpoint 3 toward the causeway.\n" +
                "On the cab radio, the earlier distress call echoes your own three-note tune.\n" +
                $"Clues discovered: {state.DiscoveredClues.Count}", bodyStyle);
            float btnW = (r.width - 60f) * 0.5f;
            if (GUI.Button(new Rect(r.x + 24, r.yMax - 54, btnW, 36), "Replay Run", buttonStyle))
            {
                state.RestartRun();
            }
            if (GUI.Button(new Rect(r.x + 36 + btnW, r.yMax - 54, btnW, 36), "Return to Title", buttonStyle))
            {
                state.ReturnToTitle();
            }
        }
    }
}
