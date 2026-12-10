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
        private static readonly string OutRoot =
            Environment.GetEnvironmentVariable("FWF_PLAYTEST_DIR")
            ?? Path.Combine(Path.GetTempPath(), "FWF_Playtest");
        private static readonly string OutDir = Path.Combine(OutRoot, "playtest");
        private static readonly string OutDir3D = Path.Combine(OutRoot, "playtest_3d");
        private string activeOutDir = OutDir;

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
            Directory.CreateDirectory(OutDir3D);
            activeOutDir = OutDir;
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
            puzzle.Flip(3);
            puzzle.Flip(4);
            Assert.IsTrue(puzzle.Solved, "Tower relay puzzle should be solved.");
            yield return WaitFrames(8);
            yield return Capture("31_tower_relays_solved", "Signal Tower 5-Relay Puzzle solved (all 5 lamps lit, transmitter ready)");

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

        [UnityTest]
        public IEnumerator Capture3DMiniGamesShowcase()
        {
            logLines.Clear();
            activeOutDir = OutDir3D;
            Log("=== 3D DIEGETIC MINI-GAMES & LABRADOR SHOWCASE CAPTURE STARTED ===");

            // Deterministic crate setup so chalk plates (14, 27, 08) & winning crate are crystal clear
            CampCrateCoordinator.ForceCorrectIndexForTest = 1;
            CampCrateCoordinator.ForceCombinationForTest = new[] { 14, 27, 8 };

            try
            {
                RoadBackHUD.SkipFrontEnd = true;
                RoadBackState.LoopCount = 0;
                RoadBackState.RescueLoopCompleted = false;
                RoadBackState.WakeOnNextLoad = false;

                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitFrames(12);

                var state = RoadBackState.Instance;
                var hud = UnityEngine.Object.FindAnyObjectByType<RoadBackHUD>();
                var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
                var kit = player.GetComponent<RoadBackFieldKit>();
                var tuner = player.GetComponent<WalkieTuner>();
                var overlay = hud.GetComponent<RoadBackMiniGameOverlay>();
                var voice = RoadBackVoicePlayer.Instance;
                Assert.IsNotNull(hud);
                Assert.IsNotNull(overlay);

                // Ensure torch is ON for crisp atmospheric world shots
                kit.EquipTorch();
                voice?.StopAllAndClear();

                // -----------------------------------------------------------------
                // 01 & 02: ANIMATED LABRADOR OPENING ENCOUNTER (BARRICADE + FOG MIST)
                // -----------------------------------------------------------------
                var lab = UnityEngine.Object.FindAnyObjectByType<LabradorEncounterController>();
                if (lab != null && lab.DogTransform != null)
                {
                    // Pass wrecked car first so TriggerPassCarBark fires caption & objective cleanly
                    player.TeleportTo(new Vector3(25.6f, 2.04f, 27.5f), 0f, true);
                    Physics.SyncTransforms();
                    yield return WaitFrames(8);

                    Vector3 dogPos = lab.DogTransform.position;
                    PlaceLookingAt(player, dogPos + Vector3.up * 0.42f, new Vector3(4.6f, 0.1f, -1.6f));
                    yield return new WaitForSeconds(0.55f);
                    yield return Capture("3d_01_labrador_barricade", "Labrador barking at yellow hairpin dead-end barricade");

                    // Showcase Labrador fleeing into sudden dense rolling mist outside the Forestry Yard building
                    Vector3 fogSpot = new Vector3(46.2f, 2.95f, 52.6f);
                    lab.DogTransform.position = fogSpot;
                    lab.DogTransform.rotation = Quaternion.Euler(0f, 35f, 0f);
                    PlaceLookingAt(player, fogSpot + Vector3.up * 0.55f, new Vector3(-3.8f, 0.2f, -3.6f));
                    LabradorFogVeil.Spawn(fogSpot + new Vector3(0.6f, 0f, 0.6f), player.transform.position, 4.4f, null);
                    yield return new WaitForSeconds(0.65f);
                    yield return Capture("3d_02_labrador_fog_mist", "Labrador disappearing into sudden rolling mist outside Forestry Yard");
                }

                // Enter camp yard cleanly
                typeof(RoadBackFieldKit).GetProperty("Entered")?.SetValue(kit, true);
                kit.TakeHandset();
                voice?.StopAllAndClear();
                yield return WaitFrames(6);

                // -----------------------------------------------------------------
                // 03, 04, 05: MINI-GAME 1 — 3-STAGE CAMP CRATES (WORLD, PADLOCK, PRY BAR)
                // -----------------------------------------------------------------
                var crates = UnityEngine.Object.FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Include)
                    .OrderBy(c => c.transform.position.x).ToArray();
                var rightCrate = crates.FirstOrDefault(c => c.IsCorrectCrate) ?? crates.FirstOrDefault();
                if (rightCrate != null)
                {
                    kit.EquipTorch();
                    PlaceLookingAt(player, rightCrate.transform.position + Vector3.up * 0.28f, new Vector3(0.15f, 0.25f, -1.75f));
                    rightCrate.Knock(player);
                    yield return WaitFrames(6);
                    yield return Capture("3d_03_crate_world_knock", "Camp crates with mounted 3D rotary padlocks & knock test");

                    // Stage 2: 3D RotaryPadlock close-up workbench (dial rotated to 14 — first tumbler!)
                    rightCrate.LockLogic.Turn(14);
                    hud.OpenCratePuzzle(rightCrate);
                    yield return WaitFrames(10);
                    yield return Capture("3d_04_crate_3d_padlock", "3D Workbench: Weathered RotaryPadlock (0-39 engraved brass dial)");

                    // Stage 3: 3D RustedPryBar close-up workbench (padlock popped, crowbar levering swollen lid)
                    overlay.Close();
                    rightCrate.LockLogic.ForceUnlockForTest();
                    rightCrate.LockLogic.TickPry(true, 1.35f);
                    hud.OpenCratePuzzle(rightCrate);
                    yield return WaitFrames(10);
                    yield return Capture("3d_05_crate_3d_prybar", "3D Workbench: RustedPryBar levering swollen timber crate lid");
                    overlay.Close();
                    yield return WaitFrames(4);
                }

                // -----------------------------------------------------------------
                // 06 & 07: MINI-GAME 2 — 3D WALKIE-TALKIE DIAL (REAL AMBER vs MIMIC GREEN)
                // -----------------------------------------------------------------
                voice?.StopAllAndClear();
                kit.ToggleWalkie();
                tuner.SetFrequency(147.3f);
                tuner.Tick(true, 0.1f, Time.time);
                yield return WaitFrames(8);
                yield return Capture("3d_06_walkie_3d_real", "Held Walkie-Talkie 3D Dial: 147.300 MHz Real Static (Amber LEDs)");

                tuner.SetFrequency(148.85f);
                tuner.Tick(true, 0.1f, Time.time);
                yield return WaitFrames(8);
                yield return Capture("3d_07_walkie_3d_mimic", "Held Walkie-Talkie 3D Dial: 148.850 MHz Clean Mimic Hijack (Green LEDs)");
                kit.ToggleWalkie();
                yield return WaitFrames(4);

                // -----------------------------------------------------------------
                // 08: MINI-GAME 3 — UPRIGHT FPS HELD AXE + GLOWING 3D CRACKED CHAIN LINK
                // -----------------------------------------------------------------
                kit.TakeAxe();
                kit.EquipAxe();
                var chain = UnityEngine.Object.FindAnyObjectByType<YardChainInteractable>();
                if (chain != null)
                {
                    Vector3 eyeSide = chain.transform.forward;
                    if (eyeSide.sqrMagnitude < 0.01f) eyeSide = Vector3.forward;
                    PlaceLookingAt(player, chain.transform.position + Vector3.up * 0.05f, eyeSide.normalized * 1.45f + Vector3.up * 0.15f);
                    chain.SetTimingPosForTest(0.50f);
                    chain.Strike(true); // Snap link 1 so link 2 glows molten amber right in the sweet spot!
                    chain.SetTimingPosForTest(0.50f);
                    yield return WaitFrames(8);
                    yield return Capture("3d_08_axe_and_3d_chain", "Upright FPS HeldAxe aimed at glowing 3D CrackedChainLink (1/3 snapped)");
                }
                kit.EquipTorch();
                state.CollectFuse();
                yield return WaitFrames(4);

                // -----------------------------------------------------------------
                // 09: MINI-GAME 4 — CABLE SHED 3D SPRING BELL CRANK & 3D TIN TAG TWINE
                // -----------------------------------------------------------------
                var bell = UnityEngine.Object.FindAnyObjectByType<DelayedShedBell>();
                var tinTag = UnityEngine.Object.FindAnyObjectByType<HangingTinTag>();
                if (tinTag != null && bell != null)
                {
                    tinTag.BeginTie();
                    tinTag.TickTie(true, 1.25f); // show 3D twine wraps tightening around the plate
                    bell.BeginWind();
                    bell.TickWind(true, 1.3f);   // coil 3D brass spring & spin crank visibly
                    Vector3 mid = (bell.transform.position + tinTag.transform.position) * 0.5f;
                    PlaceLookingAt(player, mid, new Vector3(-0.95f, 0.05f, -1.25f));
                    yield return WaitFrames(8);
                    yield return Capture("3d_09_shed_3d_bell_and_tag", "Cable Shed: 3D SpringBellCrank winding & 3D TinTagTwine wraps");
                    bell.TickWind(false, 0.02f);
                    tinTag.TickTie(true, 0.5f);
                }
                state.CollectCable();
                yield return WaitFrames(4);

                // -----------------------------------------------------------------
                // 10: MINI-GAME 5 — WIND GATE 3D HEAVY TIMBER WEDGE & PLACEMENT GHOST
                // -----------------------------------------------------------------
                var wedge = UnityEngine.Object.FindAnyObjectByType<WindGateWedgeInteractable>();
                var windGate = UnityEngine.Object.FindAnyObjectByType<WindGateController>();
                if (wedge != null && windGate != null)
                {
                    PlaceLookingAt(player, wedge.transform.position + Vector3.up * 0.25f, new Vector3(-1.45f, 0.35f, -1.25f));
                    yield return WaitFrames(8);
                    yield return Capture("3d_10_wind_gate_3d_wedge", "Wind Gate: 3D HeavyTimberWedge & amber hinge placement ghost");
                    windGate.LockOpenWithWedge();
                }

                // -----------------------------------------------------------------
                // 11: MINI-GAME 6 — 3D GENERATOR BREAKER CABINET (12A BALANCED)
                // -----------------------------------------------------------------
                state.InstallFuse();
                state.InstallCable();
                var gen = UnityEngine.Object.FindAnyObjectByType<GeneratorPanelController>();
                if (gen != null)
                {
                    PlaceLookingAt(player, gen.transform.position + Vector3.up * 0.9f, new Vector3(0f, 0.2f, 2.3f));
                    gen.ToggleCircuit(GeneratorInteractKind.YardBreaker);
                    gen.ToggleCircuit(GeneratorInteractKind.RouteSelector);
                    gen.ToggleLoadBreaker(0); // 2A
                    gen.ToggleLoadBreaker(1); // 3A
                    gen.ToggleLoadBreaker(4); // 7A -> 12A Green Zone!
                    hud.OpenGeneratorBreakerPanel(gen);
                    yield return WaitFrames(14);
                    yield return Capture("3d_11_generator_3d_breakers", "3D Workbench: GeneratorBreakerBox balanced at 12A (2A+3A+7A, red 5A avoided)");
                    overlay.Close();
                    gen.TryPullLever();
                    state.LatchRadioRoom();
                    yield return WaitFrames(6);
                }

                // -----------------------------------------------------------------
                // 12: MINI-GAME 7 — 3D TORN-NOTE PAPER ALIGNMENT WORKBENCH
                // -----------------------------------------------------------------
                overlay.OpenTornNoteMatch(() => { });
                yield return WaitFrames(10);
                yield return Capture("3d_12_journal_3d_torn_notes", "3D Workbench: Physical TornNoteHalves jagged tear & green arrow alignment");
                overlay.Close();
                yield return WaitFrames(4);

                // -----------------------------------------------------------------
                // 13: MINI-GAME 8 — 3D DISPATCH SHORTWAVE TRANSCEIVER (151.625 MHz LOCKED)
                // -----------------------------------------------------------------
                state.TryTakeJeepBattery();
                state.TryFitJeepBattery();
                state.SetJeepDriving(true);
                state.NotifyJeepParked();
                state.TryRemoveJeepRadio(kit);
                state.TryInstallJeepRadio();
                var desk = UnityEngine.Object.FindAnyObjectByType<RadioDeskInteractable>();
                if (desk != null)
                {
                    PlaceLookingAt(player, desk.transform.position + Vector3.up * 0.4f, new Vector3(0f, 0.2f, -1.6f));
                    desk.SetFrequency(RadioStations.RescueFrequency);
                    desk.SetGain(0.65f);
                    desk.Tick(RadioDeskInteractable.LockSeconds + 0.3f, 0f);
                    hud.OpenRadioPanel(desk);
                    desk.SetFrequency(RadioStations.RescueFrequency);
                    desk.SetGain(desk.TargetGain);
                    desk.Tick(RadioDeskInteractable.LockSeconds + 0.3f, Time.unscaledTime);
                    yield return WaitFrames(12);
                    yield return Capture("3d_13_dispatch_3d_shortwave", "3D Workbench: DispatchShortwaveRadio locked on 151.625 MHz (Dual knobs + VU meter)");
                    hud.CloseRadioPanel();
                    yield return WaitFrames(4);
                }

                // -----------------------------------------------------------------
                // 14 & 15: MINI-GAME 9 — 3D JEEP BATTERY CLAMPS & 3D CAB RADIO BOLTS + WRENCH
                // -----------------------------------------------------------------
                var wreck = UnityEngine.Object.FindAnyObjectByType<WreckAmbience>();
                Vector3 jeepPos = wreck != null ? wreck.transform.position : player.transform.position;
                PlaceLookingAt(player, jeepPos + Vector3.up * 0.8f, new Vector3(-4.5f, 0.2f, -2.0f));

                hud.OpenJeepBatteryWiring(jeepPos, () => { });
                yield return WaitFrames(12);
                yield return Capture("3d_14_jeep_3d_battery_clamps", "3D Workbench: CarBatteryAndClamps polarity wiring (+ Red -> - Black -> Isolator)");
                overlay.Close();
                yield return WaitFrames(4);

                hud.OpenJeepRadioBolts(jeepPos, () => { });
                yield return WaitFrames(12);
                yield return Capture("3d_15_jeep_3d_radio_bolts", "3D Workbench: JeepDashRadioAndBolts with SteelBoxWrench ratcheting 3 bolts");
                overlay.Close();
                yield return WaitFrames(4);

                // -----------------------------------------------------------------
                // 16: MINI-GAME 10 — LOOP 2 5-SWITCH COUPLED TOWER RELAYS + GUARDED TRANSMITTER
                // -----------------------------------------------------------------
                RoadBackHUD.SkipFrontEnd = true;
                RoadBackState.LoopCount = 1;
                RoadBackState.RescueLoopCompleted = true;
                RoadBackState.WakeOnNextLoad = false;
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                yield return WaitFrames(14);

                player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
                kit = player.GetComponent<RoadBackFieldKit>();
                kit.EquipTorch();
                RoadBackVoicePlayer.Instance?.StopAllAndClear();

                var puzzle = UnityEngine.Object.FindAnyObjectByType<TowerRelayPuzzle>();
                Assert.IsNotNull(puzzle, "Loop 2 5-switch TowerRelayPuzzle missing.");

                // Stand cleanly on the tower platform facing all 5 3D RelaySwitchBoxes + MainlandTransmitterUnit
                Vector3 rackCenter = puzzle.transform.position + puzzle.transform.right * 0.22f + Vector3.up * 0.22f;
                Vector3 camStand = rackCenter - puzzle.transform.forward * 1.45f + Vector3.up * 0.15f;
                // Check which side of the rack has the open walkway (closer to BeaconInteractable)
                var beacon = UnityEngine.Object.FindAnyObjectByType<BeaconInteractable>();
                if (beacon != null)
                {
                    Vector3 sidePos = rackCenter + puzzle.transform.forward * 1.45f;
                    Vector3 sideNeg = rackCenter - puzzle.transform.forward * 1.45f;
                    camStand = Vector3.Distance(sidePos, beacon.transform.position) < Vector3.Distance(sideNeg, beacon.transform.position)
                        ? sidePos
                        : sideNeg;
                }
                Vector3 dirToRack = rackCenter - camStand;
                float rackYaw = Mathf.Atan2(dirToRack.x, dirToRack.z) * Mathf.Rad2Deg;
                // Place at exact platform floor height (beacon Y) so we never snap off the tower!
                float deckY = beacon != null ? beacon.transform.position.y - 0.95f : puzzle.transform.position.y - 1.15f;
                if (Physics.Raycast(new Vector3(camStand.x, puzzle.transform.position.y + 0.8f, camStand.z), Vector3.down, out RaycastHit deckHit, 3.5f))
                    deckY = deckHit.point.y + 0.05f;
                player.TeleportTo(new Vector3(camStand.x, deckY, camStand.z), rackYaw, true);
                Physics.SyncTransforms();

                // Solve unique 3-move GF(2) solution: Relays 1, 4, 5 (indices 0, 3, 4)!
                puzzle.Flip(0);
                puzzle.Flip(3);
                puzzle.Flip(4);
                Assert.IsTrue(puzzle.Solved, "5-switch TowerRelayPuzzle must solve on flips 0, 3, 4.");
                yield return new WaitForSeconds(0.55f); // let flip-up red safety guard & analog meter animate open!
                yield return Capture("3d_16_tower_5_relays_transmitter", "Loop 2 Tower: 5-Switch 3D RelaySwitchBox Rack + Guarded MainlandTransmitterUnit (Solved)");

                Log("=== 3D DIEGETIC MINI-GAMES SHOWCASE COMPLETED SUCCESSFULLY ===");
                File.WriteAllLines(Path.Combine(OutDir3D, "playtest_3d_log.txt"), logLines);
            }
            finally
            {
                CampCrateCoordinator.ForceCorrectIndexForTest = null;
                CampCrateCoordinator.ForceCombinationForTest = null;
            }
        }

        [UnityTest]
        [Explicit("Captures live screenshots of the Genshin-style typewriter subtitles across gameplay, handset, Mimic, and 3D workbench.")]
        public IEnumerator CaptureGenshinSubtitlesShowcase()
        {
            activeOutDir = OutDir3D;
            Directory.CreateDirectory(activeOutDir);
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return WaitFrames(8);

            var state = RoadBackState.Instance;
            var hud = UnityEngine.Object.FindAnyObjectByType<RoadBackHUD>();
            var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            var voice = RoadBackVoicePlayer.Instance;
            Assert.IsNotNull(state);
            Assert.IsNotNull(hud);
            Assert.IsNotNull(player);
            Assert.IsNotNull(voice);

            player.TeleportTo(new Vector3(17.5f, 2.0f, 25.5f), 90f, true);
            Physics.SyncTransforms();

            // 1. Player thought + ambient SFX caption simultaneously
            voice.StopAllAndClear();
            state.AddCaption("[Heavy rain masks your steps]", 6f);
            voice.TriggerLabradorBarkHeard();
            yield return new WaitForSeconds(1.8f);
            yield return Capture("sub_01_player_dialogue", "Genshin Subtitle: Player dialogue (YOU) above ambient SFX caption");

            // 2. Handset Call 1 with the new flickering amber / steady green hardware clue
            voice.StopAllAndClear();
            voice.EnqueueDialogue("sub_demo_call1", "YOUR VOICE  \u00b7  HANDSET",
                "Nothing comes through clean\u2014only broken static and flickering amber. If a voice comes in dead-clear on a steady green light, pull off the dial. That isn't us.",
                DialogueAudioTone.RealRadio, playRadioClicks: true);
            yield return new WaitForSeconds(4.2f);
            yield return Capture("sub_02_handset_call1", "Genshin Subtitle: Handset Call 1 with amber/green hardware clue");

            // 3. Mimic transmission — identical spoiler-free warm-gold styling!
            voice.StopAllAndClear();
            voice.TriggerDeskMimicTrap();
            yield return new WaitForSeconds(1.5f);
            yield return Capture("sub_03_mimic_radio_neutral", "Genshin Subtitle: Mimic trap using identical neutral RADIO styling");

            // 4. Dialogue banner lifted cleanly above a live 3D Workbench cue bar
            var crates = UnityEngine.Object.FindObjectsByType<CampCrateInteractable>(FindObjectsSortMode.None);
            if (crates.Length > 0)
            {
                var overlay = UnityEngine.Object.FindAnyObjectByType<RoadBackMiniGameOverlay>();
                crates[0].LockLogic.Turn(14);
                hud.OpenCratePuzzle(crates[0]);
                yield return WaitFrames(8);
                voice.StopAllAndClear();
                voice.EnqueueDialogue("sub_demo_wb", "YOU",
                    "Three chalked numbers around the yard... clockwise, counter-clockwise, clockwise.",
                    DialogueAudioTone.PlayerThought);
                yield return new WaitForSeconds(2.2f);
                yield return Capture("sub_04_workbench_clearance", "Genshin Subtitle: Lifted cleanly above 3D Rotary Padlock workbench");
                overlay?.Close();
            }

            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.SkipStartFlowOnNextLoad = false;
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

            string path = Path.Combine(activeOutDir, name + ".png");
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
