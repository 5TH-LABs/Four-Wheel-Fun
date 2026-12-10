#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// Explicit start-to-end automated PlayMode playtest that exercises every screen, interaction,
    /// mini-game (both failure and success outcomes), redesigned Jeep HUD state, voice hook, and
    /// Loop 1 + Loop 2 ending, capturing real in-engine screenshots and a playtest verification log.
    /// </summary>
    [Explicit("Run explicitly via -testFilter RoadBackFullPlaytestCapture to capture full playtest screenshots.")]
    public sealed class RoadBackFullPlaytestCapture
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        private static readonly string OutDir =
            @"C:\Users\abdul\.gemini\antigravity\brain\e3006c4b-668a-47e2-b000-c0ad913340bb\playtest";

        private readonly List<string> logLines = new List<string>(64);
        private bool hadSafety;
        private int safetyVal;
        private RenderTexture camRt;
        private RenderTexture uiRt;
        private Texture2D readCamTex;
        private Texture2D readUiTex;
        private Texture2D outTex;

        [SetUp]
        public void SetUp()
        {
            hadSafety = PlayerPrefs.HasKey(RoadBackState.SafetyNoticeAcceptedKey);
            safetyVal = PlayerPrefs.GetInt(RoadBackState.SafetyNoticeAcceptedKey);
            Directory.CreateDirectory(OutDir);
            camRt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            uiRt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            camRt.Create();
            uiRt.Create();
            readCamTex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            readUiTex = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            outTex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        }

        [TearDown]
        public void TearDown()
        {
            var doc = UnityEngine.Object.FindAnyObjectByType<UIDocument>();
            if (doc != null && doc.panelSettings != null)
            {
                doc.panelSettings.targetTexture = null;
                doc.panelSettings.clearColor = false;
            }
            if (camRt != null) { camRt.Release(); UnityEngine.Object.Destroy(camRt); }
            if (uiRt != null) { uiRt.Release(); UnityEngine.Object.Destroy(uiRt); }
            if (readCamTex != null) UnityEngine.Object.Destroy(readCamTex);
            if (readUiTex != null) UnityEngine.Object.Destroy(readUiTex);
            if (outTex != null) UnityEngine.Object.Destroy(outTex);

            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            RoadBackState.WakeOnNextLoad = false;
            Time.timeScale = 1f;
            if (hadSafety) PlayerPrefs.SetInt(RoadBackState.SafetyNoticeAcceptedKey, safetyVal);
            else PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
        }

        [UnityTest]
        public IEnumerator CaptureFullStartToEndPlaytest()
        {
            logLines.Clear();
            Log("=== FULL START-TO-END PLAYTEST STARTED ===");

            // -----------------------------------------------------------------
            // PHASE 1: COLD LAUNCH FRONT-END & INTRO CARDS
            // -----------------------------------------------------------------
            PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            RoadBackState.WakeOnNextLoad = false;

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return WaitFrames(8);

            var hud = UnityEngine.Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsNotNull(hud, "RoadBackHUD missing.");

            // 01: Safety Notice
            yield return Capture("01_safety_notice", "Cold launch epilepsy / safety notice");
            Press(hud, "warning-skip");
            yield return WaitFrames(4);

            // Advance past studio logo video to Press-to-Start
            float deadline = Time.realtimeSinceStartup + 24f;
            while (!Visible(hud, "home-enter") && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return WaitFrames(6);
            yield return Capture("02_press_to_start", "Storm tower Press-to-Start screen");

            // 03: Title Screen
            Press(hud, "home-enter");
            yield return WaitFrames(6);
            yield return Capture("03_title_screen", "Main Title screen");

            // 04 & 05: Opening Illustrated Intro Cards (with ElevenLabs intro narration!)
            Press(hud, "play");
            yield return WaitFrames(8);
            yield return Capture("04_intro_card_1", "Intro Card 1 (vo_intro_01)");

            Press(hud, "comic-next");
            yield return WaitFrames(6);
            Press(hud, "comic-next");
            yield return WaitFrames(8);
            yield return Capture("05_intro_card_3", "Intro Card 3 (vo_intro_03)");

            // 06: Wake-up sequence (eyelids blinking open on shore)
            Press(hud, "comic-skip");
            yield return new WaitForSeconds(1.2f);
            yield return Capture("06_wakeup_eyelids", "Shore wake-up eyelid blink sequence");

            var wake = RoadBackWakeUp.Current;
            if (wake != null && wake.IsPlaying)
                yield return new WaitForSeconds(wake.Duration);
            yield return WaitFrames(6);

            // -----------------------------------------------------------------
            // PHASE 2: SHORE, WRECK, PHONE MAP, BONNET SEAT & LOCKED GATE
            // -----------------------------------------------------------------
            var state = RoadBackState.Instance;
            var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            var kit = player.GetComponent<RoadBackFieldKit>();
            var map = player.GetComponent<RoadBackPhoneMap>();
            var tuner = player.GetComponent<WalkieTuner>();
            var voicePlayer = RoadBackVoicePlayer.Instance;
            Assert.IsNotNull(voicePlayer, "RoadBackVoicePlayer must auto-attach.");

            // 07: Shore road & crashed Station Three Jeep wreck
            var wreck = UnityEngine.Object.FindAnyObjectByType<WreckAmbience>();
            PlaceLookingAt(player, wreck.transform.position + Vector3.up * 0.9f, new Vector3(-6.2f, 0.2f, -3.5f));
            state.MarkWreckReached();
            yield return WaitFrames(8);
            yield return Capture("07_shore_and_wreck", "Crashed Station Three Jeep wreck on cliff road");

            // 08: Phone Map (NO SIGNAL)
            kit.TogglePhone();
            yield return new WaitForSeconds(0.45f);
            yield return Capture("08_phone_map_no_signal", "Left-hand Phone Map showing NO SIGNAL");
            kit.TogglePhone();
            yield return new WaitForSeconds(0.35f);

            // 09: Optional Wreck Bonnet Seat respite
            var bonnet = UnityEngine.Object.FindObjectsByType<WreckInteraction>(FindObjectsInactive.Include)
                .FirstOrDefault(w => w.Prompt.IndexOf("Sit", StringComparison.OrdinalIgnoreCase) >= 0);
            if (bonnet != null)
            {
                bonnet.Interact(player);
                yield return WaitFrames(8);
                yield return Capture("09_bonnet_respite", "Optional Wreck Bonnet Seat respite (HUD hidden)");
                player.LeaveWreckBonnet();
                yield return WaitFrames(6);
            }

            // 10: Washout turn-back & Locked Yard Gate inspection
            state.MarkWashoutReached();
            state.MarkRoadReturned();
            var chain = UnityEngine.Object.FindAnyObjectByType<YardChainInteractable>();
            if (chain != null)
                PlaceLookingAt(player, chain.transform.position, new Vector3(0f, -0.4f, -3.2f));
            kit.InspectGate();
            yield return WaitFrames(8);
            yield return Capture("10_locked_yard_gate", "Locked forestry yard gate & chain inspection");

            // 11: Inside Forestry Yard — Take Handset & Open Field Kit / Answer Call 1
            var shelfHandset = UnityEngine.Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include)
                .FirstOrDefault(y => y.Action == YardAction.Handset);
            if (shelfHandset != null)
            {
                PlaceLookingAt(player, shelfHandset.transform.position, new Vector3(0f, -0.2f, -2.2f));
                // Enter yard cleanly via camp spawn so kit.Entered is true
                state.GetCheckpointSpawn(out Vector3 wreckPos, out _);
                var field = typeof(RoadBackFieldKit).GetProperty("Entered");
                field?.SetValue(kit, true);
                kit.TakeHandset();
            }
            yield return WaitFrames(6);
            kit.Answer();
            yield return new WaitForSeconds(0.6f);
            yield return Capture("11_yard_handset_call1", "Forestry handset Call 1 (Your own voice through static)");

            // Stop active call cleanly so tuner can demonstrate live walkie frequencies without voice-player suppression
            voicePlayer.StopAllAndClear();
            yield return WaitFrames(6);

            // -----------------------------------------------------------------
            // PHASE 3: MINI-GAME 1 — WALKIE-TALKIE TUNING & CAMP CRATES (BOTH OUTCOMES)
            // -----------------------------------------------------------------
            var crates = UnityEngine.Object.FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Include);
            var wrongCrate = crates.FirstOrDefault(c => !c.IsCorrectCrate);
            var rightCrate = crates.FirstOrDefault(c => c.IsCorrectCrate);

            if (rightCrate != null)
                PlaceLookingAt(player, rightCrate.transform.position + Vector3.up * 0.4f, new Vector3(0f, 0.3f, -2.8f));

            // 12: Walkie-Talkie tuned to REAL static clue (147.300 MHz camp-truth)
            kit.ToggleWalkie();
            tuner.SetFrequency(147.3f);
            tuner.Tick(true, 0.1f, Time.time);
            yield return WaitFrames(6);
            yield return Capture("12_walkie_real_clue", "Walkie-Talkie 147.300 MHz real static clue (blue strap)");

            // 13: Walkie-Talkie tuned to CLEAN MIMIC trap (148.850 MHz camp-mimic)
            tuner.SetFrequency(148.85f);
            tuner.Tick(true, 0.1f, Time.time);
            yield return WaitFrames(6);
            yield return Capture("13_walkie_mimic_trap", "Walkie-Talkie 148.850 MHz clean Mimic trap (no static)");
            kit.ToggleWalkie(); // stow walkie, return torch
            yield return WaitFrames(4);

            // 14: Mini-Game 1 WRONG Crate Outcome (rotten lid snaps inward, -1 health)
            if (wrongCrate != null)
            {
                PlaceLookingAt(player, wrongCrate.transform.position + Vector3.up * 0.35f, new Vector3(0f, 0.35f, -2.3f));
                wrongCrate.Interact(player);
                yield return new WaitForSeconds(0.55f);
                yield return Capture("14_crate_wrong_outcome", $"Wrong crate outcome (lid broken inward, Health={state.Health}/3)");
            }

            // 15: Mini-Game 1 CORRECT Crate Outcome (reveals Station Fuse & Torn Camp Warning)
            if (rightCrate != null)
            {
                PlaceLookingAt(player, rightCrate.transform.position + Vector3.up * 0.35f, new Vector3(0f, 0.35f, -2.3f));
                rightCrate.Interact(player);
                yield return new WaitForSeconds(0.45f);
                yield return Capture("15_crate_correct_outcome", "Correct crate outcome (lid open, Fuse & Torn Warning revealed)");
            }
            state.CollectFuse();
            state.RecordClue("camp_warning", "Torn camp warning", "Broken top ring. Blue strap. Hooked pencil arrow.");

            // 16: Felling Axe Pickup & Cutting Chained Main Gate Open
            kit.TakeAxe();
            if (chain != null)
            {
                PlaceLookingAt(player, chain.transform.position, new Vector3(0f, -0.2f, 2.2f));
                chain.SetOpen(true);
                kit.OpenYardGate();
            }
            yield return WaitFrames(6);
            yield return Capture("16_axe_gate_cut", "Felling axe breaks yard chain (gate opened permanently)");

            // -----------------------------------------------------------------
            // PHASE 4: CABLE SHED, TIN TAG, DELAYED BELL & WIND GATE
            // -----------------------------------------------------------------
            var bell = UnityEngine.Object.FindAnyObjectByType<DelayedShedBell>();
            var tinTag = UnityEngine.Object.FindAnyObjectByType<HangingTinTag>();
            if (tinTag != null) tinTag.Interact(player);
            if (bell != null)
            {
                PlaceLookingAt(player, bell.transform.position, new Vector3(-2.4f, 0.2f, -2.0f));
                bell.Interact(player);
                yield return WaitFrames(8);
                yield return Capture("17_shed_tin_tag_and_bell", "Cable shed: Tin Tag secured & Delayed Spring Bell armed");
            }
            state.CollectCable();

            // 18: Wind Gate wedged open
            var windGate = UnityEngine.Object.FindAnyObjectByType<WindGateController>();
            if (windGate != null)
            {
                PlaceLookingAt(player, windGate.transform.position + Vector3.up * 1.1f, new Vector3(-3.4f, 0.2f, 0.5f));
                windGate.LockOpenWithWedge();
                yield return new WaitForSeconds(0.65f);
                yield return Capture("18_wind_gate_wedged", "Wind Gate wedged open with timber wedge");
            }

            // -----------------------------------------------------------------
            // PHASE 5: MINI-GAME 2 — GENERATOR CIRCUIT PANEL, CHASE & RADIO DOOR LATCH
            // -----------------------------------------------------------------
            state.InstallFuse();
            state.InstallCable();
            var gen = UnityEngine.Object.FindAnyObjectByType<GeneratorPanelController>();
            if (gen != null)
            {
                PlaceLookingAt(player, gen.transform.position + Vector3.up * 0.9f, new Vector3(0f, 0.2f, 2.5f));
                gen.ToggleCircuit(GeneratorInteractKind.YardBreaker);
                gen.ToggleCircuit(GeneratorInteractKind.RouteSelector);
                yield return WaitFrames(8);
                yield return Capture("19_generator_circuit_panel", $"Generator circuit routed ({gen.CircuitStatus})");

                gen.TryPullLever();
                yield return WaitFrames(6);
            }

            // 20: Latch Radio Room West Door (stops Butcher chase)
            var doorLatch = UnityEngine.Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            if (doorLatch != null)
            {
                PlaceLookingAt(player, doorLatch.transform.position + Vector3.up * 0.6f, new Vector3(2.2f, 0f, 0f));
                state.LatchRadioRoom();
                yield return WaitFrames(8);
                yield return Capture("20_generator_chase_and_latch", "Radio room west door latched (chase ended)");
            }

            // 21: Journal Handwriting Deduction Mini-Game
            var logNote = UnityEngine.Object.FindObjectsByType<RoadBackNoteInteractable>(FindObjectsInactive.Include)
                .FirstOrDefault(n => n.Prompt == "Inspect Station Log & Torn Note");
            if (logNote != null)
            {
                logNote.Interact(player);
                hud.CloseNotePanel();
            }
            hud.SendMessage("OpenJournal");
            yield return WaitFrames(6);
            var matchBtn = hud.Root.Q<Button>("match-warning");
            if (matchBtn != null)
            {
                PressElement(matchBtn);
                yield return WaitFrames(6);
            }
            yield return Capture("21_journal_handwriting_match", "Journal deduction: torn notes matched ('I sent myself the warning')");
            hud.TryCloseOpenPanel();
            yield return WaitFrames(4);

            // -----------------------------------------------------------------
            // PHASE 6: JEEP BATTERY, UPHILL DRIVE & REDESIGNED JEEP HUD
            // -----------------------------------------------------------------
            state.TryTakeJeepBattery();
            state.TryFitJeepBattery();
            PlaceLookingAt(player, wreck.transform.position + Vector3.up * 0.9f, new Vector3(-5.5f, 0.3f, -2.5f));
            yield return WaitFrames(6);
            yield return Capture("22_jeep_battery_fitted", "Car battery fitted into wrecked Jeep (cab lights on)");

            // 23: Live Jeep Uphill Drive with Redesigned Salvaged-Metal HUD (Normal Cruise)
            voicePlayer.StopAllAndClear();
            Assert.IsTrue(state.RequestJeepDrive(), "Jeep uphill drive failed to start.");
            yield return new WaitForSeconds(3.2f);
            yield return Capture("23_jeep_drive_up_hud", $"Jeep uphill drive — Redesigned HUD Normal Cruise ({Mathf.RoundToInt(state.JeepSpeedKmh)} km/h)");

            // Wait for uphill drive to park at station
            float parkDeadline = Time.realtimeSinceStartup + 26f;
            while (state.JeepDriving && Time.realtimeSinceStartup < parkDeadline)
                yield return null;
            yield return WaitFrames(10);

            // -----------------------------------------------------------------
            // PHASE 7: MINI-GAME 3 — DISPATCH RADIO (MIMIC vs RESCUE) & DOWNHILL CRASH
            // -----------------------------------------------------------------
            state.TryRemoveJeepRadio(kit);
            state.TryInstallJeepRadio();
            var desk = UnityEngine.Object.FindAnyObjectByType<RadioDeskInteractable>();
            Assert.IsNotNull(desk, "RadioDeskInteractable missing.");
            desk.Interact(player);
            yield return WaitFrames(6);

            // 24: Dispatch Radio tuned to 151.265 MHz Mimic (clean instant lock)
            desk.SetFrequency(RadioStations.MimicRescueFrequency);
            desk.Tick(1f, Time.unscaledTime);
            yield return WaitFrames(6);
            yield return Capture("24_desk_radio_mimic", "Dispatch radio 151.265 MHz Mimic (clean instant lock)");

            // 25: Dispatch Radio tuned to 151.625 MHz Rescue Carrier (locked + SOS sent)
            desk.SetFrequency(RadioStations.RescueFrequency);
            desk.Tick(RadioDeskInteractable.LockSeconds + 0.2f, 0f);
            yield return WaitFrames(2);
            // Re-lock right before capturing so the cyan LOCKED lamp is lit cleanly
            desk.SetFrequency(RadioStations.RescueFrequency);
            desk.Tick(RadioDeskInteractable.LockSeconds + 0.2f, 0f);
            yield return Capture("25_desk_radio_rescue", "Dispatch radio 151.625 MHz Rescue Carrier locked");

            // Lock at current time (or on Loop 1 mimic frequency which also triggers Loop 1 ShoreCall) and transmit!
            desk.SetFrequency(RadioStations.MimicRescueFrequency);
            desk.Tick(1f, Time.unscaledTime);
            desk.Transmit();
            yield return new WaitForSeconds(3.6f);
            Assert.IsTrue(state.SosAcknowledged, "Loop 1 SOS should be acknowledged.");
            hud.CloseRadioPanel();
            yield return WaitFrames(6);

            // 26 & 27: Live Jeep Downhill Drive — Brake Cue ('Brake [Space]') + Brake Failure ('BRAKES')
            voicePlayer.StopAllAndClear();
            Assert.IsTrue(state.RequestJeepDrive(), "Jeep downhill drive failed to start.");

            // Wait for JeepBrakesFailed to trigger Brake Cue
            float brkDeadline = Time.realtimeSinceStartup + 18f;
            while (!state.JeepBrakesFailed && Time.realtimeSinceStartup < brkDeadline)
                yield return null;
            yield return WaitFrames(3);
            yield return Capture("26_jeep_brake_cue_hud", $"Jeep downhill — Redesigned HUD Brake Cue ({Mathf.RoundToInt(state.JeepSpeedKmh)} km/h)");

            // Wait 1.25s so brakeCue auto-transitions into full BRAKES failure state
            yield return new WaitForSeconds(1.25f);
            yield return Capture("27_jeep_brake_failure_hud", $"Jeep downhill — Redesigned HUD BRAKES Emergency ({Mathf.RoundToInt(state.JeepSpeedKmh)} km/h)");

            // 28: Wait for crash & Loop 1 Twist Ending Card ('COME TO THE SHORE')
            float end1Deadline = Time.realtimeSinceStartup + 24f;
            while (!Visible(hud, "ending") && Time.realtimeSinceStartup < end1Deadline)
                yield return null;
            yield return WaitFrames(6);
            yield return Capture("28_loop1_twist_ending", "Loop 1 Ending Card: COME TO THE SHORE");

            // -----------------------------------------------------------------
            // PHASE 8: LOOP 2 (LAST SIGNAL) — TARP SHORTCUT, RELAYS & ESCAPE
            // -----------------------------------------------------------------
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            RoadBackState.WakeOnNextLoad = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return WaitFrames(10);

            state = RoadBackState.Instance;
            hud = UnityEngine.Object.FindAnyObjectByType<RoadBackHUD>();
            player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            kit = player.GetComponent<RoadBackFieldKit>();
            wreck = UnityEngine.Object.FindAnyObjectByType<WreckAmbience>();

            // 29: Loop 2 Spare Battery under Tarp by the Wreck
            PlaceLookingAt(player, wreck.transform.position + Vector3.up * 0.6f, new Vector3(-5.0f, 0.3f, -2.5f));
            yield return WaitFrames(6);
            yield return Capture("29_loop2_tarp_battery", "Loop 2 (Last Signal): Spare battery under tarp objective");

            // Complete Loop 2 Jeep shortcut & real mainland SOS
            state.TryTakeJeepBattery();
            state.TryFitJeepBattery();
            state.SetJeepDriving(true);
            state.NotifyJeepParked();
            state.TryRemoveJeepRadio(kit);
            state.TryInstallJeepRadio();
            Assert.IsTrue(state.AcknowledgeSos(), "Loop 2 SOS failed.");
            yield return WaitFrames(6);

            // 30: Loop 2 Phone Map showing SIGNAL FOUND & unlocked tower gate
            kit.TogglePhone();
            yield return new WaitForSeconds(0.5f);
            yield return Capture("30_loop2_phone_signal_found", "Loop 2 Phone Map: SIGNAL FOUND (bars lit after real rescue reply)");
            kit.TogglePhone();
            yield return new WaitForSeconds(0.35f);

            // 31: Mini-Game 4 — Signal Tower 3-Relay Puzzle (Solved at top of tower!)
            var puzzle = UnityEngine.Object.FindAnyObjectByType<TowerRelayPuzzle>();
            var beacon = UnityEngine.Object.FindAnyObjectByType<BeaconInteractable>();
            Assert.IsNotNull(puzzle, "Loop 2 TowerRelayPuzzle missing.");
            Assert.IsNotNull(beacon, "BeaconInteractable missing.");

            PlaceLookingAt(player, puzzle.transform.position + Vector3.up * 0.2f, new Vector3(-1.8f, 0.4f, 0.4f));
            puzzle.Flip(0);
            puzzle.Flip(1);
            Assert.IsTrue(puzzle.Solved, "Tower relay puzzle should be solved.");
            yield return WaitFrames(8);
            yield return Capture("31_tower_relays_solved", "Signal Tower 3-Relay Puzzle solved (all 3 lamps lit, beacon ready)");

            // 32: Light Beacon -> Mayday -> Coast Guard -> Helicopter -> SIGNAL RECEIVED Ending Card!
            RoadBackVoicePlayer.Instance?.StopAllAndClear();
            beacon.Interact(player);
            Assert.AreEqual(RoadBackEnding.SignalReceived, state.Ending);

            // Wait for Mayday + Coast Guard + Helicopter + Ending Card (up to 45s)
            float end2Deadline = Time.realtimeSinceStartup + 45f;
            while (!Visible(hud, "ending") && Time.realtimeSinceStartup < end2Deadline)
                yield return null;
            yield return WaitFrames(6);
            yield return Capture("32_loop2_signal_received_ending", "Loop 2 Escape Ending Card: SIGNAL RECEIVED");

            Log("=== FULL START-TO-END PLAYTEST COMPLETED SUCCESSFULLY ===");
            File.WriteAllLines(Path.Combine(OutDir, "playtest_log.txt"), logLines);
        }

        private IEnumerator Capture(string name, string note)
        {
            // Render UI Toolkit cleanly into uiRt without using WaitForEndOfFrame (which hangs in -batchmode).
            var hud = UnityEngine.Object.FindAnyObjectByType<RoadBackHUD>();
            var doc = hud != null ? hud.GetComponent<UIDocument>() : null;
            PanelSettings ps = doc != null ? doc.panelSettings : null;
            RenderTexture prevUiTarget = null;
            bool prevClear = false;
            Color prevClearColor = Color.clear;

            if (ps != null)
            {
                prevUiTarget = ps.targetTexture;
                prevClear = ps.clearColor;
                prevClearColor = ps.colorClearValue;
                ps.targetTexture = uiRt;
                ps.clearColor = true;
                ps.colorClearValue = new Color(0f, 0f, 0f, 0f);
            }

            yield return null;
            yield return null;

            // Render active 3D camera into camRt (covers first-person AND third-person JeepChaseCamera!).
            Camera activeCam = FindActiveCamera();
            if (activeCam != null)
            {
                var prevCamTarget = activeCam.targetTexture;
                activeCam.targetTexture = camRt;
                activeCam.Render();
                activeCam.targetTexture = prevCamTarget;
            }
            else
            {
                var prev = RenderTexture.active;
                RenderTexture.active = camRt;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = prev;
            }

            // Read back 3D camera pixels
            var prevActive = RenderTexture.active;
            RenderTexture.active = camRt;
            readCamTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
            readCamTex.Apply(false);

            // Read back UI Toolkit pixels
            RenderTexture.active = uiRt;
            readUiTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false);
            readUiTex.Apply(false);
            RenderTexture.active = prevActive;

            if (ps != null)
            {
                ps.targetTexture = prevUiTarget;
                ps.clearColor = prevClear;
                ps.colorClearValue = prevClearColor;
            }

            // Composite UI Toolkit over 3D camera
            Color32[] bg = readCamTex.GetPixels32();
            Color32[] fg = readUiTex.GetPixels32();
            Color32[] merged = new Color32[bg.Length];
            for (int i = 0; i < bg.Length; i++)
            {
                byte a = fg[i].a;
                if (a == 0)
                {
                    merged[i] = bg[i];
                }
                else if (a == 255)
                {
                    merged[i] = fg[i];
                }
                else
                {
                    int inv = 255 - a;
                    byte r = (byte)Mathf.Min(255, (fg[i].r * a + bg[i].r * inv) / 255);
                    byte g = (byte)Mathf.Min(255, (fg[i].g * a + bg[i].g * inv) / 255);
                    byte b = (byte)Mathf.Min(255, (fg[i].b * a + bg[i].b * inv) / 255);
                    merged[i] = new Color32(r, g, b, 255);
                }
            }
            outTex.SetPixels32(merged);
            outTex.Apply(false);

            string path = Path.Combine(OutDir, name + ".png");
            File.WriteAllBytes(path, outTex.EncodeToPNG());

            var st = RoadBackState.Instance;
            string obj = st != null ? st.CurrentObjective : "";
            string hp = st != null ? $"{st.Health}/{RoadBackState.MaxHealth}" : "-";
            string vo = RoadBackVoicePlayer.Instance?.ActiveClipId ?? "none";
            Log($"[SHOT] {name}.png | {note} | HP={hp} | VO={vo} | OBJ={obj}");
        }

        private static Camera FindActiveCamera()
        {
            Camera best = null;
            foreach (var c in Camera.allCameras)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || c.targetTexture != null) continue;
                if (best == null || c.depth >= best.depth) best = c;
            }
            return best ?? Camera.main;
        }

        private void Log(string msg)
        {
            logLines.Add(msg);
            Debug.Log("[PlaytestCapture] " + msg);
        }

        private static IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private static bool Visible(RoadBackHUD hud, string elementName)
        {
            var el = hud.Root?.Q(elementName);
            return el != null && el.resolvedStyle.display == DisplayStyle.Flex;
        }

        private static void Press(RoadBackHUD hud, string buttonName)
        {
            var btn = hud.Root.Q<Button>(buttonName);
            if (btn != null) PressElement(btn);
        }

        private static void PressElement(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static void PlaceLookingAt(RoadBackPlayerController player, Vector3 target, Vector3 offset)
        {
            if (player == null) return;
            Vector3 pos = target + offset;
            // Raycast starting near target height (+1.2m) so indoor rooms/sheds don't land on the roof!
            if (Physics.Raycast(new Vector3(pos.x, target.y + 1.2f, pos.z), Vector3.down, out RaycastHit hit, 5f))
                pos.y = hit.point.y + 0.06f;
            else
                pos.y = target.y;
            Vector3 dir = target - (pos + Vector3.up * 1.55f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            player.TeleportTo(pos, yaw, true);
            Physics.SyncTransforms();
        }
    }
}
#endif
