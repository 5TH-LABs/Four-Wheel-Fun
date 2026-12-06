using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.RoadBack
{
    /// <summary>
    /// Lightweight, WebGL-safe runtime HUD and modal panels:
    /// Objective, Fuse/Cable badges, crosshair + single E prompt, stamina bar,
    /// directional captions, Lookout patrol sketch overlay, Note reader (with side-by-side reveal),
    /// 3-channel Radio Tuning panel, Pause & Accessibility menu, Fade/Capture/Ending screens, and F3 Debug info.
    /// </summary>
    public class RoadBackHUD : MonoBehaviour
    {
        private RoadBackPlayerController player;
        private RainCycleController rain;
        private StalkerController stalker;

        // Fade state
        private float fadeAlpha;
        private string fadeMessage;
        private bool showEndingOverlay;
        private bool showControlsInPause;

        // Note modal
        private bool noteOpen;
        private string noteTitle;
        private string noteLeftColumn;
        private string noteRightColumn;
        private Action onNoteClosed;

        // Radio modal
        private bool radioOpen;
        private RadioDeskInteractable activeRadioDesk;

        // Patrol sketch HUD state
        private float sketchVisibleTimer;
        private float sketchFillProgress;
        private string sketchArrowLabel = "No leg observed yet";
        private bool sketchHasPauseDot;
        private bool sketchGreyedOut;

        // Temporary toast banner
        private string toastText;
        private float toastTimer;

        // Cached GUI styles
        private Texture2D whiteTex;
        private GUIStyle boxStyle;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle promptStyle;
        private GUIStyle captionStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private bool stylesBuilt;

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

            if (RoadBackState.Instance != null)
            {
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
            if (whiteTex != null) Destroy(whiteTex);
        }

        private void Update()
        {
            if (sketchVisibleTimer > 0f && (player == null || !player.IsHoldingObserve))
            {
                sketchVisibleTimer -= Time.deltaTime;
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
            }

            var kb = Keyboard.current;
            if (kb == null) return;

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
            sketchFillProgress = fill;
            if (!string.IsNullOrEmpty(arrowLabel)) sketchArrowLabel = arrowLabel;
            sketchHasPauseDot = pauseDot;
            sketchGreyedOut = greyedOut;
            if (keepVisible) sketchVisibleTimer = 5.0f;
        }

        public void RunFadeTeleport(string message, float holdSeconds, Action midFadeAction)
        {
            StartCoroutine(FadeTeleportRoutine(message, holdSeconds, midFadeAction));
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
            if (state != null) state.SetTransitioning(false);
        }

        private void HandleCapture(string reason)
        {
            CloseNotePanel();
            CloseRadioPanel();
            StartCoroutine(CaptureResetRoutine(reason));
        }

        private IEnumerator CaptureResetRoutine(string reason)
        {
            var state = RoadBackState.Instance;
            if (state == null) yield break;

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

            // Reset player & stalker cleanly while preserving collected/installed parts & wedged gate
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
            state.SetTransitioning(false);
        }

        private void HandleEnding()
        {
            CloseNotePanel();
            CloseRadioPanel();
            StartCoroutine(EndingFadeRoutine());
        }

        private IEnumerator EndingFadeRoutine()
        {
            fadeMessage = "Heading toward town...";
            float t = 0f;
            while (t < 1.8f)
            {
                t += Time.unscaledDeltaTime;
                fadeAlpha = Mathf.Clamp01(t / 1.8f);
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
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = prev;
        }

        private void OnGUI()
        {
            EnsureStyles();
            var state = RoadBackState.Instance;
            if (state == null) return;

            if (!showEndingOverlay && !state.IsInModalPanel && fadeAlpha < 0.95f)
            {
                DrawTopLeftHud(state);
                DrawCenterPromptAndCrosshair(state);
                DrawStaminaAndCaptions(state);
                DrawPatrolSketch(state);
                DrawDebugOverlay(state);
            }

            if (noteOpen) DrawNotePanel();
            if (radioOpen) DrawRadioPanel();
            if (state.IsPaused) DrawPauseMenu(state);
            if (fadeAlpha > 0.005f) DrawFadeOverlay();
            if (showEndingOverlay) DrawEndingOverlay(state);
        }

        private void DrawTopLeftHud(RoadBackState state)
        {
            Rect panel = new Rect(16, 16, 430, 86);
            DrawRect(panel, new Color(0.06f, 0.11f, 0.10f, 0.78f));
            GUI.Label(new Rect(28, 22, 408, 24), "OBJECTIVE", smallStyle);
            GUI.Label(new Rect(28, 40, 408, 36), state.CurrentObjective, bodyStyle);

            // Inventory badges (Fuse & Cable)
            float bx = 28f;
            float by = 78f;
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

            // Rain status badge (top-right)
            if (rain != null)
            {
                string rainLabel = state.PermanentHeavyRain
                    ? "RAIN: HEAVY (LOCKED)"
                    : "RAIN: " + rain.CurrentPhase.ToString().ToUpperInvariant() + (rain.IsHeavyRainActive ? " (MASKED)" : "");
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
                string prompt = "[E] " + player.CurrentInteractTarget.Prompt;
                Rect r = new Rect(cx - 210, cy + 24, 420, 32);
                DrawRect(r, new Color(0.05f, 0.09f, 0.08f, 0.82f));
                GUI.Label(r, prompt, promptStyle);
            }
            else if (player != null && player.ActiveLookoutZone != null)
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
            else if (toastTimer > 0f && !string.IsNullOrEmpty(toastText))
            {
                Rect r = new Rect(cx - 260, cy - 92, 520, 34);
                DrawRect(r, new Color(0.08f, 0.14f, 0.12f, 0.88f));
                GUI.Label(r, toastText, captionStyle);
            }
        }

        private void DrawStaminaAndCaptions(RoadBackState state)
        {
            // Stamina bar bottom-left (only when sprinting or recovering)
            if (player != null && player.ShowStaminaBar)
            {
                Rect bg = new Rect(16, Screen.height - 46, 190, 14);
                DrawRect(bg, new Color(0.08f, 0.1f, 0.1f, 0.8f));
                DrawRect(new Rect(bg.x + 2, bg.y + 2, (bg.width - 4) * player.StaminaNormalized, bg.height - 4),
                    new Color(0.84f, 0.72f, 0.28f, 0.95f));
                GUI.Label(new Rect(16, Screen.height - 64, 190, 18), "STAMINA", smallStyle);
            }

            // Crouch / crawl badge
            if (player != null && (player.IsCrouched || player.IsInTube))
            {
                string posture = player.IsInTube ? "CRAWLING (TUBE)" : "CROUCHED";
                DrawBadge(new Rect(16, Screen.height - 92, 145, 22), posture, new Color(0.14f, 0.25f, 0.22f, 0.82f));
            }

            // Directional captions bottom-center
            if (state.SubtitlesEnabled && state.Captions.Count > 0)
            {
                float w = 520f;
                float x = (Screen.width - w) * 0.5f;
                float y = Screen.height - 48f - (state.Captions.Count * 26f);
                DrawRect(new Rect(x, y - 6, w, state.Captions.Count * 26f + 12f), new Color(0.04f, 0.07f, 0.07f, 0.76f));
                for (int i = 0; i < state.Captions.Count; i++)
                {
                    GUI.Label(new Rect(x + 8, y + i * 26f, w - 16, 24), state.Captions[i].Text, captionStyle);
                }
            }
        }

        private void DrawPatrolSketch(RoadBackState state)
        {
            bool holding = player != null && player.IsHoldingObserve;
            if (!holding && sketchVisibleTimer <= 0f) return;

            Rect card = new Rect(Screen.width - 296, 56, 280, 142);
            Color tint = sketchGreyedOut ? new Color(0.24f, 0.24f, 0.24f, 0.84f) : new Color(0.92f, 0.89f, 0.80f, 0.92f);
            DrawRect(card, tint);

            var darkTitle = new GUIStyle(smallStyle) { fontStyle = FontStyle.Bold, fontSize = 13 };
            darkTitle.normal.textColor = sketchGreyedOut ? new Color(0.75f, 0.75f, 0.75f) : new Color(0.10f, 0.18f, 0.15f);

            var darkBody = new GUIStyle(smallStyle) { fontSize = 12 };
            darkBody.normal.textColor = sketchGreyedOut ? new Color(0.72f, 0.72f, 0.72f) : new Color(0.14f, 0.24f, 0.20f);

            GUI.Label(new Rect(card.x + 10, card.y + 8, card.width - 20, 20), "PATROL SKETCH (LOOKOUT RAIL)", darkTitle);

            // Ink only the leg actually observed. The direction marker falls at its destination.
            float[] marks = { 51, 140, 229 };
            int from = sketchArrowLabel.StartsWith("C (") ? 2 : sketchArrowLabel.StartsWith("B (") ? 1 : -1;
            if(from > 0) {
                Color ink=sketchGreyedOut?Color.gray:new Color(.16f,.36f,.26f);
                DrawRect(new Rect(card.x+marks[from-1], card.y+67, marks[from]-marks[from-1], 2),ink);
                DrawRect(new Rect(card.x+marks[from-1], card.y+63, 4, 8),ink);
            }
            DrawLandmarkBox(new Rect(card.x + 12, card.y + 34, 78, 30), "A: Beam", sketchHasPauseDot);
            DrawLandmarkBox(new Rect(card.x + 101, card.y + 34, 78, 30), "B: Shed", false);
            DrawLandmarkBox(new Rect(card.x + 190, card.y + 34, 78, 30), "C: Fence", false);

            GUI.Label(new Rect(card.x + 12, card.y + 72, card.width - 24, 34),
                sketchGreyedOut ? "Stalker off patrol — sketch paused." : "Observed: " + sketchArrowLabel, darkBody);

            if (holding)
            {
                DrawRect(new Rect(card.x + 12, card.y + 114, card.width - 24, 14), new Color(0.2f, 0.25f, 0.22f, 0.5f));
                DrawRect(new Rect(card.x + 14, card.y + 116, (card.width - 28) * Mathf.Clamp01(sketchFillProgress), 10),
                    new Color(0.14f, 0.45f, 0.34f, 0.95f));
            }
        }

        private void DrawLandmarkBox(Rect r, string label, bool showPauseDot)
        {
            DrawRect(r, new Color(0.14f, 0.24f, 0.21f, 0.88f));
            GUI.Label(new Rect(r.x + 6, r.y + 6, r.width - 12, 18), label, smallStyle);
            if (showPauseDot)
            {
                DrawRect(new Rect(r.xMax - 12, r.y + 4, 8, 8), new Color(0.95f, 0.35f, 0.18f, 1f));
            }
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

            // Channel selector buttons A / B / C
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

            // Signal needle strip + double pulse indicator lamp
            Rect strip = new Rect(r.x + 24, r.y + 136, r.width - 110, 36);
            DrawRect(strip, new Color(0.04f, 0.06f, 0.06f, 1f));
            float needleNorm = activeRadioDesk.GetNeedleLevel();
            float needleX = strip.x + 6 + (strip.width - 18) * needleNorm;
            DrawRect(new Rect(needleX, strip.y + 4, 6, strip.height - 8), new Color(0.95f, 0.35f, 0.20f, 1f));

            bool lampLit = activeRadioDesk.IsSignalLampLit();
            DrawRect(new Rect(r.xMax - 72, r.y + 136, 48, 36), lampLit ? new Color(0.24f, 0.92f, 0.45f, 1f) : new Color(0.16f, 0.22f, 0.18f, 1f));
            GUI.Label(new Rect(r.xMax - 70, r.y + 174, 52, 18), "PULSE", smallStyle);

            // Signal caption & status
            DrawRect(new Rect(r.x + 24, r.y + 196, r.width - 48, 72), new Color(0.14f, 0.19f, 0.18f, 0.95f));
            GUI.Label(new Rect(r.x + 34, r.y + 204, r.width - 68, 26), activeRadioDesk.GetChannelCaption(), bodyStyle);
            GUI.Label(new Rect(r.x + 34, r.y + 234, r.width - 68, 28), activeRadioDesk.StatusMessage, smallStyle);

            // Transmit & Close buttons
            if (GUI.Button(new Rect(r.x + 24, r.yMax - 54, 230, 36), "Send SOS [E]", buttonStyle))
            {
                activeRadioDesk.TransmitCurrentChannel();
            }
            if (GUI.Button(new Rect(r.xMax - 174, r.yMax - 54, 150, 36), "Close [Esc]", buttonStyle))
            {
                CloseRadioPanel();
            }
        }

        private void DrawPauseMenu(RoadBackState state)
        {
            float w = 440f;
            float h = showControlsInPause ? 430f : 360f;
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

            if (showControlsInPause)
            {
                GUI.Label(new Rect(r.x + 26, y, r.width - 52, 108),
                    "WASD: Move   |   Mouse: Look   |   Shift: Sprint\n" +
                    "C / Ctrl: Toggle Crouch   |   Space: Hop low log\n" +
                    "E: Interact / Read / Transmit   |   Q: Sketch at Lookout   |   Tab: Field kit   |   Click: Use tool\n" +
                    "Esc: Pause / Close panel   |   F2: Heavy Rain   |   F3: Debug", smallStyle);
                y += 110f;
            }

            state.SubtitlesEnabled = GUI.Toggle(new Rect(r.x + 24, y, r.width - 48, 24), state.SubtitlesEnabled, " Captions & Subtitles");
            y += 28f;
            state.ReduceCameraMotion = GUI.Toggle(new Rect(r.x + 24, y, r.width - 48, 24), state.ReduceCameraMotion, " Reduce Camera Motion");
            y += 30f;

            GUI.Label(new Rect(r.x + 24, y, 220, 22), $"Mouse Sensitivity: {state.MouseSensitivity:0.00}", smallStyle);
            state.MouseSensitivity = GUI.HorizontalSlider(new Rect(r.x + 24, y + 22, r.width - 48, 18), state.MouseSensitivity, 0.04f, 0.50f);
            y += 50f;

            if (GUI.Button(new Rect(r.x + 24, y, r.width - 48, 34), "Restart Run", buttonStyle))
            {
                state.RestartRun();
            }
        }

        private void DrawDebugOverlay(RoadBackState state)
        {
            if (!state.ShowStalkerDebug) return;

            Rect r = new Rect(16, 114, 340, 152);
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
            if (GUI.Button(new Rect(r.x + r.width * 0.5f - 100, r.yMax - 54, 200, 36), "Replay Run", buttonStyle))
            {
                state.RestartRun();
            }
        }
    }
}
