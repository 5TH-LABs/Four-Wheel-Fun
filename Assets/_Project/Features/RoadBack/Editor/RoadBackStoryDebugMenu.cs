using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Play-mode shortcuts for checking the story beats without replaying the whole route.
    /// Tools > FWF > RoadBack > Story Debug. Editor only; nothing here ships.
    /// </summary>
    public static class RoadBackStoryDebugMenu
    {
        private const string Root = "Tools/FWF/RoadBack/Story Debug/";
        public const string CapturePath = "Temp/fwf-story-capture.png";

        [MenuItem(Root + "0 Start loop 1 (skip the title)")]
        private static void StartLoopOne()
        {
            if (!Application.isPlaying || RoadBackState.Instance == null) return;
            RoadBackState.RescueLoopCompleted = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.Instance.RestartRun();
        }

        [MenuItem(Root + "0a Show the intro cards")]
        private static void ShowIntroCards()
        {
            if (!Application.isPlaying || RoadBackState.Instance == null) return;
            RoadBackState.RescueLoopCompleted = false;
            RoadBackState.LoopCount = 0;
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            typeof(RoadBackHUD).GetMethod("PlayPressed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(hud, null);
        }

        [MenuItem(Root + "0b Next intro card")]
        private static void NextIntroCard()
        {
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            if (hud == null) return;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            int page = (int)typeof(RoadBackHUD).GetField("comicPage", flags).GetValue(hud);
            typeof(RoadBackHUD).GetMethod("ShowComicPage", flags).Invoke(hud, new object[] { page + 1 });
        }

        [MenuItem(Root + "1 Skip to the tower (station done)")]
        private static void SkipToTower()
        {
            var state = RoadBackState.Instance;
            if (!Application.isPlaying || state == null) { Debug.Log("[StoryDebug] Enter Play mode first."); return; }
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            state.AcknowledgeSos();

            var beacon = Object.FindAnyObjectByType<BeaconInteractable>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            if (beacon == null || player == null) return;
            var relays = Object.FindAnyObjectByType<TowerRelayPuzzle>();
            Vector3 look = relays != null ? relays.transform.position : beacon.transform.position;
            // Stand where the tower stairs reach the deck.
            var deck = GameObject.Find("TowerDeck");
            Vector3 stand = deck != null
                ? deck.transform.position + new Vector3(0f, 0.15f, -1.1f)
                : look - beacon.transform.forward * 2.2f;
            Vector3 dir = look - stand;
            player.TeleportTo(stand, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, true);
            Debug.Log($"[StoryDebug] At the tower. Loop 2: {RoadBackState.RescueLoopCompleted}. Beacon {beacon.transform.position}, relays {(relays != null ? relays.transform.position.ToString() : "none")}.");
        }

        [MenuItem(Root + "2a Do the Jeep errand up to the desk radio")]
        private static void JeepErrand()
        {
            var state = RoadBackState.Instance;
            if (!Application.isPlaying || state == null) return;
            if (!RoadBackState.IsLastSignalLoop && !state.RadioRoomLatched) { Debug.Log("[StoryDebug] Run step 1 first (latch the door)."); return; }
            state.TryTakeJeepBattery();
            state.TryFitJeepBattery();
            state.SetJeepDriving(true);
            state.NotifyJeepParked();
            state.TryRemoveJeepRadio(Object.FindAnyObjectByType<RoadBackFieldKit>());
            state.TryInstallJeepRadio();
            Debug.Log($"[StoryDebug] Jeep parts: {state.JeepParts}");
        }

        [MenuItem(Root + "2b Drive the Jeep down (loop 1 ending)")]
        private static void DriveDown()
        {
            var state = RoadBackState.Instance;
            if (!Application.isPlaying || state == null) return;
            Debug.Log($"[StoryDebug] Drive requested: {state.RequestJeepDrive()}");
        }

        [MenuItem(Root + "3 Wake up into the last-signal loop")]
        private static void WakeIntoLastSignal()
        {
            if (!Application.isPlaying || RoadBackState.Instance == null) return;
            RoadBackState.RescueLoopCompleted = true;
            RoadBackState.LoopCount++;
            RoadBackState.Instance.RestartRun();
        }

        [MenuItem(Root + "4 Solve the relays and transmit (loop 2)")]
        private static void SolveRelays()
        {
            var puzzle = Object.FindAnyObjectByType<TowerRelayPuzzle>();
            if (puzzle == null) { Debug.Log("[StoryDebug] No relays: not in the last-signal loop."); return; }
            if (!puzzle.Solved) { puzzle.Flip(0); puzzle.Flip(1); }
            var beacon = Object.FindAnyObjectByType<BeaconInteractable>();
            if (beacon != null && beacon.CanInteract) beacon.Interact(null);
            Debug.Log($"[StoryDebug] Relays solved: {puzzle.Solved}. Ending: {RoadBackState.Instance?.Ending}");
        }

        static readonly float[] WakePreviewTimes = { 0.3f, 1.2f, 2.05f, 2.4f, 3.1f, 3.6f, 4.4f };
        static int wakePreview;

        /// <summary>
        /// Pauses the game and jumps the wake-up to its next preview moment (eyes shut, half-open, sitting up,
        /// standing), so each pose can be captured even when the editor stalls. Unpause to play on.
        /// </summary>
        [MenuItem(Root + "5 Wake-up: pause at next pose")]
        private static void WakePreview()
        {
            var wake = RoadBackWakeUp.Current;
            if (!Application.isPlaying || wake == null) return;
            if (!wake.IsPlaying) { wake.Play(); wakePreview = 0; }
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            float time = WakePreviewTimes[wakePreview % WakePreviewTimes.Length];
            wakePreview++;
            typeof(RoadBackWakeUp).GetField("elapsed", flags).SetValue(wake, time);
            typeof(RoadBackWakeUp).GetMethod("Apply", flags).Invoke(wake, null);
            EditorApplication.isPaused = true;
            EditorApplication.delayCall += EditorApplication.Step; // after the menu call returns
            Debug.Log($"[StoryDebug] Wake-up at {time:0.00}s, eyes {wake.Openness:0.00}.");
        }

        [MenuItem(Root + "Capture Game view")]
        private static void Capture()
        {
            ScreenCapture.CaptureScreenshot(CapturePath);
            // Paused (wake-up preview): run one frame so the capture is written.
            if (EditorApplication.isPaused) EditorApplication.delayCall += EditorApplication.Step;
            Debug.Log("[StoryDebug] Captured " + CapturePath);
        }
    }
}
