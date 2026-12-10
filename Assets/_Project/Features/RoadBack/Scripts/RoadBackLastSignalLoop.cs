using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Loop 2, "the last signal". Only acts after the full first loop (RoadBackState.RescueLoopCompleted).
    /// The player wakes at the shore and recovers the Jeep radio before continuing to the station.
    /// At the tower the beacon stays dark; a weathered 3D 5-relay knife-switch rack with copper bus
    /// jumpers, storm-surge beacons, and a guarded 3D MainlandTransmitterUnit routes the mayday instead.
    /// Added to the RoadBackState object at runtime, so the scene file is untouched.
    /// </summary>
    public class RoadBackLastSignalLoop : MonoBehaviour
    {
        [SerializeField] private Vector3 relayRowOffset = new Vector3(1.25f, 0.35f, -0.9f);
        [SerializeField] private float relayRowYaw = 90f;
        [SerializeField] private float relaySpacing = 0.36f;

        public TowerRelayPuzzle Puzzle { get; private set; }

        private IEnumerator Start()
        {
            if (!RoadBackState.IsLastSignalLoop) yield break;
            yield return null;
            var state = RoadBackState.Instance;
            if (state == null) yield break;

            state.BeginLastSignalLoop();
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

            GameObject relayBoxPrefab = RoadBackPropVisuals.LoadPropPrefab("RelaySwitchBox");
            int count = TowerRelayPuzzle.RelayCount;
            var lamps = new Renderer[count];
            var surgeBeacons = new Renderer[count];
            float halfSpan = (count - 1) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float x = (i - halfSpan) * relaySpacing;
                if (relayBoxPrefab != null)
                {
                    var unit = Instantiate(relayBoxPrefab, root.transform);
                    unit.name = $"Relay switch {i + 1}";
                    unit.layer = layer;
                    unit.transform.localPosition = new Vector3(x, 0.14f, 0f);
                    unit.transform.localRotation = Quaternion.identity;

                    foreach (Transform child in unit.GetComponentsInChildren<Transform>(true))
                        child.gameObject.layer = layer;

                    RoadBackPropVisuals.ApplyPbrMaterials(unit);

                    var collider = unit.AddComponent<BoxCollider>();
                    collider.size = new Vector3(0.26f, 0.38f, 0.24f);

                    Transform lever = RoadBackPropVisuals.FindChildDeep(unit.transform, "Lever_KnifeBlade");
                    var lampTf = RoadBackPropVisuals.FindChildDeep(unit.transform, "Lamp_Bulb");
                    var surgeTf = RoadBackPropVisuals.FindChildDeep(unit.transform, "Surge_Beacon");
                    lamps[i] = lampTf != null ? lampTf.GetComponent<Renderer>() : null;
                    surgeBeacons[i] = surgeTf != null ? surgeTf.GetComponent<Renderer>() : null;

                    unit.AddComponent<TowerRelaySwitch>().Configure(Puzzle, i, lever);
                }
                else
                {
                    var lever = Part(root.transform, PrimitiveType.Cube, $"Relay switch {i + 1}", new Vector3(x, 0f, 0f), new Vector3(0.12f, 0.3f, 0.12f), layer);
                    lever.AddComponent<TowerRelaySwitch>().Configure(Puzzle, i);
                    var lamp = Part(root.transform, PrimitiveType.Sphere, $"Relay lamp {i + 1}", new Vector3(x, 0.38f, 0f), Vector3.one * 0.16f, layer);
                    Destroy(lamp.GetComponent<Collider>());
                    lamps[i] = lamp.GetComponent<Renderer>();
                }
            }

            // Physical weathered 3D copper conduit bus-bar linking the coupled relay rack visually
            var busBar = Part(root.transform, PrimitiveType.Cylinder, "RelayCopperBusConduit",
                new Vector3(0f, 0.12f, 0f), new Vector3(0.022f, (count - 1) * relaySpacing * 0.54f, 0.022f), layer);
            busBar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Destroy(busBar.GetComponent<Collider>());
            busBar.GetComponent<Renderer>().sharedMaterial = RoadBackPropVisuals.CopperMat;

            Puzzle.Setup(lamps, surgeBeacons);

            // Mount the weathered 3D MainlandTransmitterUnit.fbx with flip-up red safety guard & analog meter!
            Vector3 txPos = new Vector3((halfSpan + 1.32f) * relaySpacing, 0.14f, 0f);
            GameObject txPrefab = RoadBackPropVisuals.LoadPropPrefab("MainlandTransmitterUnit");
            if (txPrefab != null)
            {
                var txUnit = Instantiate(txPrefab, root.transform);
                txUnit.name = "Mainland transmitter";
                txUnit.layer = layer;
                txUnit.transform.localPosition = txPos;
                txUnit.transform.localRotation = Quaternion.identity;
                txUnit.transform.localScale = Vector3.one * 1.05f;
                foreach (Transform child in txUnit.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = layer;

                RoadBackPropVisuals.ApplyPbrMaterials(txUnit);
                var col = txUnit.AddComponent<BoxCollider>();
                col.size = new Vector3(0.42f, 0.48f, 0.32f);

                Transform guard = RoadBackPropVisuals.FindChildDeep(txUnit.transform, "Guard_FlipCover");
                Transform meterNeedle = RoadBackPropVisuals.FindChildDeep(txUnit.transform, "Meter_Needle");
                Transform button = RoadBackPropVisuals.FindChildDeep(txUnit.transform, "Button_Transmit");
                txUnit.AddComponent<TowerRelayTransmitter>().Configure(Puzzle, guard, meterNeedle, button);
            }
            else
            {
                var box = Part(root.transform, PrimitiveType.Cube, "Mainland transmitter", txPos, new Vector3(0.38f, 0.45f, 0.28f), layer);
                box.GetComponent<Renderer>().sharedMaterial = RoadBackPropVisuals.OliveMetalMat;
                box.AddComponent<TowerRelayTransmitter>().Configure(Puzzle);
            }

            // Mount a diegetic weathered coupling legend plaque on the rack front so first-time players can deduce the 5-switch matrix (M-5)
            MountRelayWiringPlaque(root.transform, layer);
        }

        private static void MountRelayWiringPlaque(Transform root, int layer)
        {
            var holder = new GameObject("RelayWiringPlaque");
            holder.layer = layer;
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = new Vector3(0.28f, -0.14f, -0.11f);
            holder.transform.localRotation = Quaternion.identity;

            var backplate = Part(holder.transform, PrimitiveType.Cube, "PlaqueBackplate",
                new Vector3(0f, 0f, 0.012f), new Vector3(1.36f, 0.20f, 0.016f), layer);
            Destroy(backplate.GetComponent<Collider>());
            backplate.GetComponent<Renderer>().sharedMaterial = RoadBackPropVisuals.DarkMetalMat;

            var tm = holder.AddComponent<TextMesh>();
            tm.text = "BUS COUPLING\nS1:1-2-3  S2:2-3-4  S3:3-4-5  S4:1-4-5  S5:1-2-5";
            tm.characterSize = 0.0085f;
            tm.fontSize = 36;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.95f, 0.84f, 0.56f, 0.95f);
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
