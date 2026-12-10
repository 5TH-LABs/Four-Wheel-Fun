using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.PlayMode
{
    public sealed class RoadBack3DMiniGamesTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static IEnumerator LoadScene(bool lastSignalLoop = false)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = lastSignalLoop ? 1 : 0;
            RoadBackState.RescueLoopCompleted = lastSignalLoop;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Loop1_MountsAllDiegetic3DPropsWithUrpMaterials()
        {
            yield return LoadScene(lastSignalLoop: false);

            var chain = Object.FindAnyObjectByType<YardChainInteractable>();
            Assert.IsNotNull(chain);
            Assert.IsNotNull(chain.transform.Find("DiegeticChainLinks3D"), "Yard chain must mount 3D CrackedChainLink props.");

            var coord = CampCrateCoordinator.Instance;
            Assert.IsNotNull(coord);
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(coord.transform, "YardCode_I_Plaque3D"), "Camp yard must mount 3D YardChalkPlate plaques.");

            // C-1 regression: every yard chalk plate's readable face (-transform.forward) must face inward toward the camp yard!
            Vector3 crateCenter = Vector3.zero;
            var crates = Object.FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Exclude);
            Assert.GreaterOrEqual(crates.Length, 3);
            foreach (var c in crates) crateCenter += c.transform.position;
            crateCenter /= crates.Length;
            foreach (string codeName in new[] { "YardCode_I", "YardCode_II", "YardCode_III" })
            {
                var plate = coord.transform.Find(codeName);
                Assert.IsNotNull(plate, $"Missing {codeName}.");
                Vector3 toInterior = crateCenter - plate.position;
                toInterior.y = 0f;
                if (toInterior.sqrMagnitude > 0.25f)
                {
                    float facingDot = Vector3.Dot(-plate.forward, toInterior.normalized);
                    Assert.Greater(facingDot, 0.2f, $"{codeName} readable side (-forward) must face into the camp yard, not mirrored outward.");
                }
            }

            foreach (var c in crates)
            {
                var pad = c.CrateRoot != null ? c.CrateRoot.Find("CratePadlock") : c.transform.Find("CratePadlock");
                Assert.IsNotNull(pad, "Every camp crate must carry a weathered 3D RotaryPadlock.");
                AssertUrpLitRenderers(pad.gameObject);
            }

            var bell = Object.FindAnyObjectByType<DelayedShedBell>();
            Assert.IsNotNull(bell);
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(bell.transform, "SpringBellCrank3D"), "Shed bell must mount 3D SpringBellCrank.");

            var tag = Object.FindAnyObjectByType<HangingTinTag>();
            Assert.IsNotNull(tag);
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(tag.transform.parent, "TinTagTwine3D"), "Tin tag must mount 3D TinTagTwine.");

            var wedge = Object.FindAnyObjectByType<WindGateWedgeInteractable>();
            Assert.IsNotNull(wedge);
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(wedge.transform, "HeavyTimberWedge_Loose3D"), "Wind gate wedge must mount 3D HeavyTimberWedge.");

            var gen = Object.FindAnyObjectByType<GeneratorPanelController>();
            Assert.IsNotNull(gen);
            var genBox = RoadBackPropVisuals.FindChildDeep(gen.transform, "GeneratorBreakerBox3D");
            Assert.IsNotNull(genBox, "Station generator must mount 3D GeneratorBreakerBox.");
            AssertUrpLitRenderers(genBox.gameObject);

            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            Assert.IsNotNull(desk);
            var radio3D = RoadBackPropVisuals.FindChildDeep(desk.transform, "DispatchShortwaveRadio3D");
            Assert.IsNotNull(radio3D, "Radio desk must mount 3D DispatchShortwaveRadio.");
            AssertUrpLitRenderers(radio3D.gameObject);
        }

        [UnityTest]
        public IEnumerator Workbench3D_OpensSpawnsClickableHardwareAndCleansUpForAllSixModes()
        {
            yield return LoadScene(lastSignalLoop: false);

            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsNotNull(hud);
            var overlay = hud.GetComponent<RoadBackMiniGameOverlay>();
            Assert.IsNotNull(overlay);
            var wb = overlay.Workbench;
            Assert.IsNotNull(wb);

            float originalNearClip = Camera.main.nearClipPlane;

            // 1. Crate Padlock + Pry Bar
            var crate = Object.FindAnyObjectByType<CampCrateInteractable>();
            hud.OpenCratePuzzle(crate);
            yield return null;
            Assert.IsTrue(wb.IsOpen);
            Assert.AreEqual(RoadBack3DWorkbench.Mode.Crate, wb.ActiveMode);
            var padStage = GameObject.Find("RotaryPadlock_Workbench");
            Assert.IsNotNull(padStage);

            // C-4 regression: workbench cue strip must hide bottom-left hotkeys and lift captions cleanly above the bar
            var bottomLeft = hud.Root.Q(className: "bottom-left");
            var captionBand = hud.Root.Q(className: "caption-band");
            Assert.AreEqual(DisplayStyle.None, bottomLeft.style.display.value, "Bottom-left hotkeys must hide while 3D workbench is open.");
            Assert.GreaterOrEqual(captionBand.style.bottom.value.value, 100f, "Caption band must lift above 3D workbench cue strip.");

            // C-3 dial regression: Padlock_Dial must stay face-on (not flipped 90 deg edge-on) after turning
            var padBody = RoadBackPropVisuals.FindChildDeep(padStage.transform, "Padlock_Body");
            var padDial = RoadBackPropVisuals.FindChildDeep(padStage.transform, "Padlock_Dial");
            if (padBody != null && padDial != null)
            {
                crate.LockLogic.Turn(10);
                yield return null;
                Assert.Greater(Mathf.Abs(Vector3.Dot(padBody.up, padDial.up)), 0.9f, "Padlock_Dial must stay coplanar with Padlock_Body when rotated.");
            }

            wb.Close();
            yield return null;
            Assert.IsFalse(wb.IsOpen);
            Assert.AreEqual(DisplayStyle.Flex, bottomLeft.style.display.value, "Bottom-left hotkeys must restore when 3D workbench closes.");
            Assert.AreEqual(originalNearClip, Camera.main.nearClipPlane, 0.001f);

            // 2. Generator Breaker Cabinet
            var gen = Object.FindAnyObjectByType<GeneratorPanelController>();
            hud.OpenGeneratorBreakerPanel(gen);
            yield return null;
            Assert.AreEqual(RoadBack3DWorkbench.Mode.Generator, wb.ActiveMode);
            var genStage = GameObject.Find("GeneratorBreakerBox_Workbench");
            Assert.IsNotNull(genStage);
            Assert.GreaterOrEqual(genStage.GetComponentsInChildren<RoadBackWorkbenchPart>(true).Length, 8,
                "3D Generator Breaker Box must expose all clickable breaker switches and Start lever.");
            wb.Close();
            yield return null;

            // 3. Dispatch Shortwave Radio
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            hud.OpenRadioPanel(desk);
            yield return null;
            Assert.AreEqual(RoadBack3DWorkbench.Mode.DispatchRadio, wb.ActiveMode);
            Assert.IsNotNull(GameObject.Find("DispatchShortwaveRadio_Workbench"));
            hud.CloseRadioPanel();
            yield return null;
            Assert.IsFalse(wb.IsOpen);

            // 4. 3D Torn-Note Paper Match
            overlay.OpenTornNoteMatch(() => { });
            yield return null;
            Assert.AreEqual(RoadBack3DWorkbench.Mode.TornNote, wb.ActiveMode);
            var noteStage = GameObject.Find("TornNoteHalves_Workbench");
            Assert.IsNotNull(noteStage);
            // C-3 regression: Note_RightHalf must remain coplanar with Note_LeftHalf (never flipped edge-on!)
            var noteL = RoadBackPropVisuals.FindChildDeep(noteStage.transform, "Note_LeftHalf");
            var noteR = RoadBackPropVisuals.FindChildDeep(noteStage.transform, "Note_RightHalf");
            Assert.IsNotNull(noteL);
            Assert.IsNotNull(noteR);
            Assert.Greater(Mathf.Abs(Vector3.Dot(noteL.up, noteR.up)), 0.95f,
                "Note_RightHalf must stay flat/coplanar with Note_LeftHalf when tilted (preserving FBX base rotation).");
            wb.Close();
            yield return null;

            // 5. Loop 2 Jeep Battery & Alligator Clamps
            hud.OpenJeepBatteryWiring(Vector3.zero, () => { });
            yield return null;
            Assert.AreEqual(RoadBack3DWorkbench.Mode.JeepBattery, wb.ActiveMode);
            var batStage = GameObject.Find("CarBatteryAndClamps_Workbench");
            Assert.IsNotNull(batStage);
            Assert.GreaterOrEqual(batStage.GetComponentsInChildren<RoadBackWorkbenchPart>(true).Length, 5);
            wb.Close();
            yield return null;

            // 6. Loop 2 Jeep Radio Bolts & Steel Box Wrench
            hud.OpenJeepRadioBolts(Vector3.zero, () => { });
            yield return null;
            Assert.AreEqual(RoadBack3DWorkbench.Mode.JeepRadioBolts, wb.ActiveMode);
            Assert.IsNotNull(GameObject.Find("JeepDashRadioAndBolts_Workbench"));
            Assert.IsNotNull(GameObject.Find("SteelBoxWrench_Workbench"));
            wb.Close();
            yield return null;
            Assert.IsFalse(wb.IsOpen);
            Assert.IsNull(GameObject.Find("RoadBack3DWorkbenchStage"), "Closing workbench must clean up stage cleanly.");
        }

        [UnityTest]
        public IEnumerator Loop2_MountsUpgraded3DRelayKnifeSwitchesBusConduitAndGuardedTransmitter()
        {
            yield return LoadScene(lastSignalLoop: true);
            yield return new WaitForSeconds(0.2f);

            var loop = Object.FindAnyObjectByType<RoadBackLastSignalLoop>();
            Assert.IsNotNull(loop);
            Assert.IsNotNull(loop.Puzzle);

            var root = loop.Puzzle.transform;
            Assert.IsNotNull(root.Find("RelayCopperBusConduit"), "Tower relays must have physical 3D copper bus conduit.");

            var tx = Object.FindAnyObjectByType<TowerRelayTransmitter>();
            Assert.IsNotNull(tx);
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(tx.transform, "Guard_FlipCover"),
                "Mainland transmitter must use weathered 3D MainlandTransmitterUnit with Guard_FlipCover.");
            Assert.IsNotNull(RoadBackPropVisuals.FindChildDeep(tx.transform, "Meter_Needle"),
                "Mainland transmitter must include animated analog Meter_Needle.");
            AssertUrpLitRenderers(tx.gameObject);

            // C-2 regression: RelaySwitchBoxes & MainlandTransmitterUnit face -localZ in Blender FBX; verify -root.forward points inward toward the tower beacon deck!
            var beacon = Object.FindAnyObjectByType<BeaconInteractable>();
            Assert.IsNotNull(beacon);
            Vector3 toDeck = beacon.transform.position - root.position;
            toDeck.y = 0f;
            Assert.Greater(Vector3.Dot(-root.forward, toDeck.normalized), 0.35f,
                "Tower 5-relay rack & transmitter front face (-forward) must face inward toward the walkable tower deck.");

            // C-5 regression: solving all 5 relays must play the updated five-relays caption/voice (never 'three relays')
            var state = RoadBackState.Instance;
            RoadBackVoicePlayer.Instance?.StopAllAndClear();
            loop.Puzzle.Flip(0);
            loop.Puzzle.Flip(3);
            loop.Puzzle.Flip(4);
            Assert.IsTrue(loop.Puzzle.Solved);
            yield return null;
            yield return null;
            bool sawFive = RoadBackVoicePlayer.Instance != null && RoadBackVoicePlayer.Instance.HasSpokenOrQueuedContaining("five relays");
            bool sawThree = RoadBackVoicePlayer.Instance != null && RoadBackVoicePlayer.Instance.HasSpokenOrQueuedContaining("three relays");
            foreach (var cap in state.Captions)
            {
                if (cap.Text.Contains("five relays")) sawFive = true;
                if (cap.Text.Contains("three relays")) sawThree = true;
            }
            Assert.IsTrue(sawFive, "Solved 5-relay tower must display 'five relays' subtitle.");
            Assert.IsFalse(sawThree, "Solved 5-relay tower must never display stale 'three relays' subtitle.");
        }

        private static void AssertUrpLitRenderers(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers);
            foreach (var r in renderers)
            {
                Assert.IsNotNull(r.sharedMaterial, $"Renderer {r.name} is missing a URP material.");
                Assert.IsNotNull(r.sharedMaterial.shader, $"Material on {r.name} has null shader.");
                Assert.AreNotEqual("Standard", r.sharedMaterial.shader.name,
                    $"Renderer {r.name} must never use Built-in Standard shader (URP only).");
            }
        }
    }
}
