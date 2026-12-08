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
            // Stand where the tower ladder lands you.
            Vector3 stand = look - beacon.transform.forward * 2.2f;
            foreach (var climb in Object.FindObjectsByType<ClimbInteractable>())
                if (climb.name == "TowerClimbUp") stand = climb.Destination;
            Vector3 dir = look - stand;
            player.TeleportTo(stand, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, true);
            Debug.Log($"[StoryDebug] At the tower. Loop 2: {RoadBackState.RescueLoopCompleted}. Beacon {beacon.transform.position}, relays {(relays != null ? relays.transform.position.ToString() : "none")}.");
        }

        [MenuItem(Root + "2a Light the beacon (loop 1)")]
        private static void LightBeacon()
        {
            var beacon = Object.FindAnyObjectByType<BeaconInteractable>();
            if (beacon != null && beacon.CanInteract) beacon.Interact(null);
            Debug.Log($"[StoryDebug] Beacon lit: {RoadBackState.Instance?.BeaconActivated}");
        }

        [MenuItem(Root + "2b Board the truck (loop 1 ending)")]
        private static void BoardTruck()
        {
            var truck = Object.FindAnyObjectByType<RescueTruckInteractable>();
            if (truck != null && truck.CanInteract) truck.Interact(null);
            Debug.Log($"[StoryDebug] Ending: {RoadBackState.Instance?.Ending}");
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
            var transmitter = Object.FindAnyObjectByType<TowerRelayTransmitter>();
            if (transmitter != null && transmitter.CanInteract) transmitter.Interact(null);
            Debug.Log($"[StoryDebug] Relays solved: {puzzle.Solved}. Ending: {RoadBackState.Instance?.Ending}");
        }

        [MenuItem(Root + "Capture Game view")]
        private static void Capture()
        {
            ScreenCapture.CaptureScreenshot(CapturePath);
            Debug.Log("[StoryDebug] Captured " + CapturePath);
        }
    }
}
