using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Loop 2, "the last signal". Only acts after the full first loop (RoadBackState.RescueLoopCompleted).
    /// You remember the route, so the run starts at the station with the fuse, cable and handset already in hand.
    /// At the tower the beacon stays dark; a relay puzzle routes the mayday to the mainland instead (the escape).
    /// Added to the RoadBackState object at runtime, so the scene file is untouched.
    /// </summary>
    public class RoadBackLastSignalLoop : MonoBehaviour
    {
        // The relay row stands along the right rail of the tower deck, facing the ladder landing.
        // Offset from the beacon switch, in its local space (metres); the deck is 3 x 2.6 m.
        [SerializeField] private Vector3 relayRowOffset = new Vector3(1.25f, 0.35f, -0.9f);
        [SerializeField] private float relayRowYaw = -90f;
        [SerializeField] private float relaySpacing = 0.45f;

        public TowerRelayPuzzle Puzzle { get; private set; }

        private IEnumerator Start()
        {
            if (!RoadBackState.RescueLoopCompleted) yield break;
            // Let every Start() run first (field kit snapshot, generator panel, stalker).
            yield return null;
            var state = RoadBackState.Instance;
            if (state == null) yield break;

            var kit = FindAnyObjectByType<RoadBackFieldKit>();
            if (kit != null) kit.GrantHandsetForLastSignal();
            state.BeginLastSignalLoop();

            var generator = FindAnyObjectByType<GeneratorPanelController>();
            if (generator != null)
            {
                generator.TryInstallFuse();
                generator.TryInstallCable();
            }

            foreach (var pickup in FindObjectsByType<PickupItemInteractable>())
                pickup.gameObject.SetActive(false);

            var player = FindAnyObjectByType<RoadBackPlayerController>();
            state.GetCheckpointSpawn(out Vector3 position, out float yaw);
            if (player != null) player.TeleportTo(position, yaw, true);

            var butcher = StalkerController.FindMain();
            if (butcher != null) butcher.ResetToSafeStart(true);

            BuildRelayPuzzle();
        }

        private void BuildRelayPuzzle()
        {
            var beacon = FindAnyObjectByType<BeaconInteractable>();
            if (beacon == null) return;
            var anchor = beacon.transform;
            int layer = beacon.gameObject.layer;

            var root = new GameObject("Tower relays (last signal)");
            root.layer = layer;
            root.transform.SetPositionAndRotation(anchor.TransformPoint(relayRowOffset), anchor.rotation * Quaternion.Euler(0f, relayRowYaw, 0f));
            Puzzle = root.AddComponent<TowerRelayPuzzle>();

            var lamps = new Renderer[3];
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * relaySpacing;
                var lever = Part(root.transform, PrimitiveType.Cube, $"Relay switch {i + 1}", new Vector3(x, 0f, 0f), new Vector3(0.12f, 0.3f, 0.12f), layer);
                lever.AddComponent<TowerRelaySwitch>().Configure(Puzzle, i);
                var lamp = Part(root.transform, PrimitiveType.Sphere, $"Relay lamp {i + 1}", new Vector3(x, 0.38f, 0f), Vector3.one * 0.16f, layer);
                Destroy(lamp.GetComponent<Collider>());
                lamps[i] = lamp.GetComponent<Renderer>();
            }
            Puzzle.Setup(lamps);

            var box = Part(root.transform, PrimitiveType.Cube, "Mainland transmitter", new Vector3(relaySpacing * 2.1f, 0.05f, 0f), new Vector3(0.4f, 0.45f, 0.3f), layer);
            box.GetComponent<Renderer>().material.color = new Color(0.22f, 0.25f, 0.22f);
            box.AddComponent<TowerRelayTransmitter>().Configure(Puzzle);
        }

        private static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, int layer)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go;
        }
    }
}
