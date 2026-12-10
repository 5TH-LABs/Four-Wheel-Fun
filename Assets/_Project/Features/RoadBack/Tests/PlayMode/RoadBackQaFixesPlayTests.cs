using System.Collections;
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
    public sealed class RoadBackQaFixesPlayTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static IEnumerator LoadScene(bool loop2)
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.WakeOnNextLoad = false;
            RoadBackState.LoopCount = loop2 ? 1 : 0;
            RoadBackState.RescueLoopCompleted = loop2;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.WakeOnNextLoad = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Loop2_StartsWithSpareBatteryObjective_AndCampNeverOverwritesIt()
        {
            yield return LoadScene(loop2: true);
            var state = RoadBackState.Instance;
            Assert.IsNotNull(state);

            StringAssert.Contains("tarp", state.CurrentObjective.ToLowerInvariant(),
                "Loop 2 must open immediately with the spare battery tarp objective (RB-25).");
            Assert.IsTrue(state.DiscoveredClues.Any(c => c.Id == "loop1_memory"),
                "Loop 2 must carry Loop 1 memory into the Journal for strong continuity.");

            // Visiting familiar Loop 1 areas must NEVER regress the Loop 2 objective
            state.MarkWreckReached();
            state.MarkWashoutReached();
            state.MarkRoadReturned();
            state.ReachCampCheckpoint();
            StringAssert.Contains("tarp", state.CurrentObjective.ToLowerInvariant(),
                "Loop 1 area triggers must never overwrite Loop 2 spare battery objective.");
        }

        [UnityTest]
        public IEnumerator FieldKit_ShowsCarriedBatterySlot_AndClearsAfterFitting()
        {
            yield return LoadScene(loop2: true);
            var state = RoadBackState.Instance;
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            Assert.IsNotNull(state);
            Assert.IsNotNull(kit);
            Assert.IsNotNull(hud);

            Assert.IsTrue(state.TryTakeJeepBattery(), "Loop 2 player can pick up spare battery.");
            // Open Field Kit UI via reflection/internal field or direct state + LateUpdate
            var invField = typeof(RoadBackFieldKit).GetField("inventory",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(invField);
            invField.SetValue(kit, true);
            yield return null;
            yield return null;

            var list = hud.Root.Q<ScrollView>("kit-list");
            Assert.IsNotNull(list);
            bool hasBatterySlot = list.Query<Label>(className: "slot-name").ToList()
                .Any(l => l.text != null && l.text.ToLowerInvariant().Contains("battery"));
            Assert.IsTrue(hasBatterySlot, "Field Kit Items tab must show Spare battery while carried (RB-22).");

            Assert.IsTrue(state.TryFitJeepBattery());
            yield return null;
            yield return null;

            bool stillCarried = list.Query<Label>(className: "slot-name").ToList()
                .Any(l => l.text != null && l.text.ToLowerInvariant().Contains("battery"));
            Assert.IsFalse(stillCarried, "Spare battery slot should clear once fitted in Jeep.");
            invField.SetValue(kit, false);
        }

        [UnityTest]
        public IEnumerator ForestTrackLoggingGate_BlocksEarlyLoop1Bypass_AndOpensForJeepOrLoop2()
        {
            yield return LoadScene(loop2: false);
            var gate = Object.FindAnyObjectByType<ForestTrackGateController>();
            Assert.IsNotNull(gate, "ForestTrackLoggingGate must exist in RoadBack_Graybox (C-4).");
            Assert.IsFalse(gate.IsOpen, "Logging gate must be closed in early Loop 1 to prevent skipping Camp.");

            var blockers = gate.GetComponentsInChildren<BoxCollider>(true).Where(c => !c.isTrigger).ToArray();
            Assert.IsTrue(blockers.Any(c => c.enabled), "Closed logging gate must have an active solid blocker.");

            // Unlock via RadioRoomLatched (or Loop 2) -> gate swings open and disables its blocking collider
            var state = RoadBackState.Instance;
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            yield return null;
            yield return null;

            Assert.IsTrue(gate.IsOpen, "Logging gate must open once Radio Room is latched for the battery/Jeep track.");
            var gateBlocker = gate.transform.Find("ForestTrackGateBlocker")?.GetComponent<Collider>();
            Assert.IsNotNull(gateBlocker);
            Assert.IsFalse(gateBlocker.enabled, "Gate blocker collider must disable when the boom arm opens.");
        }

        [UnityTest]
        public IEnumerator IndoorStationBattery_HidesOutdoorTarpMeshes()
        {
            yield return LoadScene(loop2: false);
            var stationBat = GameObject.Find("Jeep Station Battery");
            Assert.IsNotNull(stationBat);
            var activeTarps = stationBat.GetComponentsInChildren<Renderer>(false)
                .Where(r => r.name.ToLowerInvariant().Contains("tarp"))
                .ToArray();
            Assert.AreEqual(0, activeTarps.Length, "Indoor Radio Room battery must not show outdoor teal tarp meshes (RB-17).");
        }

        [UnityTest]
        [Explicit("Visual proof capture of Phase 1-4 QA polish fixes.")]
        [Timeout(360000)]
        public IEnumerator CaptureQaPolishShowcase()
        {
            string outDir = @"C:\Users\abdul\.gemini\antigravity\brain\e3006c4b-668a-47e2-b000-c0ad913340bb\qa_fixes_proof";
            Directory.CreateDirectory(outDir);

            const int width = 1280;
            const int height = 720;
            var camRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var uiRt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            var readCamTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var readUiTex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var mergedTex = new Texture2D(width, height, TextureFormat.RGBA32, false);

            try
            {
                // 1. Loop 1 shots: Radio Room doorway (RB-19/RB-17), Wind Gate (RB-16), Logging Gate (C-4), Bench+Call (RB-04/24), Padlock (RB-08)
                yield return LoadScene(loop2: false);
                var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
                var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
                var hud = Object.FindAnyObjectByType<RoadBackHUD>();
                var state = RoadBackState.Instance;

                // Shot 3: Padlocked Forestry Logging Gate + Mossy Cliff Rockfalls along the Jeep track (C-4!)
                AimPlayer(player, new Vector3(45.5f, 2.3f, 23.0f), 102f, 4f);
                yield return CaptureFrame(Path.Combine(outDir, "qa_03_logging_gate_and_rockfall.png"), camRt, uiRt, readCamTex, readUiTex, mergedTex);

                // Shot 4: Maintenance bench + prominent side Incoming Call card (RB-04 & RB-24!)
                AimPlayer(player, new Vector3(50.3f, 3.1f, 59.5f), 180f, 12f);
                kit.InspectGate();
                typeof(RoadBackFieldKit).GetProperty("Entered")?.SetValue(kit, true);
                kit.TakeHandset();
                yield return CaptureFrame(Path.Combine(outDir, "qa_04_incoming_call_and_bench.png"), camRt, uiRt, readCamTex, readUiTex, mergedTex);

                // Shot 5: Cleaned-up 3D Padlock cue strip (RB-08!)
                var crate = Object.FindAnyObjectByType<CampCrateInteractable>();
                hud.OpenCratePuzzle(crate);
                yield return CaptureFrame(Path.Combine(outDir, "qa_05_padlock_clean_strip.png"), camRt, uiRt, readCamTex, readUiTex, mergedTex);
                Object.FindAnyObjectByType<RoadBackMiniGameOverlay>()?.Close();

                // 2. Loop 2 shot: Spare Battery in Field Kit + Compass HDG + Loop 2 objective (RB-22, RB-02, RB-25!)
                yield return LoadScene(loop2: true);
                state = RoadBackState.Instance;
                kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
                hud = Object.FindAnyObjectByType<RoadBackHUD>();
                state.TryTakeJeepBattery();
                var invField = typeof(RoadBackFieldKit).GetField("inventory",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                invField?.SetValue(kit, true);
                yield return CaptureFrame(Path.Combine(outDir, "qa_06_loop2_fieldkit_battery.png"), camRt, uiRt, readCamTex, readUiTex, mergedTex);
                invField?.SetValue(kit, false);

                // Shot 7: Battery Isolator Switch highlighted when both clamps locked (RB-15!)
                hud.OpenJeepBatteryWiring(Vector3.zero, () => { });
                var wb = Object.FindAnyObjectByType<RoadBack3DWorkbench>();
                var logicField = typeof(RoadBack3DWorkbench).GetField("batteryLogic",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var logic = logicField?.GetValue(wb) as JeepBatteryWiringLogic;
                logic?.ConnectRedToPositive();
                logic?.ConnectBlackToNegative();
                yield return CaptureFrame(Path.Combine(outDir, "qa_07_battery_isolator_highlight.png"), camRt, uiRt, readCamTex, readUiTex, mergedTex);
                Object.FindAnyObjectByType<RoadBackMiniGameOverlay>()?.Close();
            }
            finally
            {
                Object.Destroy(camRt);
                Object.Destroy(uiRt);
                Object.Destroy(readCamTex);
                Object.Destroy(readUiTex);
                Object.Destroy(mergedTex);
            }
        }

        private static void AimPlayer(RoadBackPlayerController player, Vector3 feetPos, float yaw, float pitch)
        {
            player.TeleportTo(feetPos, yaw);
            if (player.PlayerCamera != null)
                player.PlayerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static IEnumerator CaptureFrame(
            string path,
            RenderTexture camRt,
            RenderTexture uiRt,
            Texture2D readCamTex,
            Texture2D readUiTex,
            Texture2D mergedTex)
        {
            int width = camRt.width;
            int height = camRt.height;

            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var doc = hud != null ? hud.GetComponent<UIDocument>() : null;
            PanelSettings ps = doc != null ? doc.panelSettings : null;
            RenderTexture prevUiTarget = null;
            bool prevClear = false;
            Color prevClearColor = Color.clear;

            try
            {
                for (int i = 0; i < 3; i++) yield return null;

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

                Camera activeCam = Camera.main;
                if (activeCam != null)
                {
                    var prevCamTarget = activeCam.targetTexture;
                    activeCam.targetTexture = camRt;
                    activeCam.Render();
                    activeCam.targetTexture = prevCamTarget;
                }

                var prevActive = RenderTexture.active;
                RenderTexture.active = camRt;
                readCamTex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                readCamTex.Apply(false);

                RenderTexture.active = uiRt;
                readUiTex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                readUiTex.Apply(false);
                RenderTexture.active = prevActive;

                Color32[] bg = readCamTex.GetPixels32();
                Color32[] fg = readUiTex.GetPixels32();
                Color32[] merged = new Color32[bg.Length];
                for (int i = 0; i < bg.Length; i++)
                {
                    Color32 b = bg[i];
                    Color32 f = fg[i];
                    float a = f.a / 255f;
                    float inv = 1f - a;
                    merged[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(f.r * a + b.r * inv), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(f.g * a + b.g * inv), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(f.b * a + b.b * inv), 0, 255),
                        255);
                }
                mergedTex.SetPixels32(merged);
                mergedTex.Apply(false);
                File.WriteAllBytes(path, mergedTex.EncodeToPNG());
            }
            finally
            {
                if (ps != null)
                {
                    ps.targetTexture = prevUiTarget;
                    ps.clearColor = prevClear;
                    ps.colorClearValue = prevClearColor;
                }
            }
        }
    }
}
