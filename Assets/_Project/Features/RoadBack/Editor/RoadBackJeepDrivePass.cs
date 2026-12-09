using System.Collections.Generic;
using System.Linq;
using FWF.Jeep;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Places the scripted one-Jeep drive (D-038): the wreck is the only Jeep. Up the coast road and a cleared forest
    /// track to a parking spot outside the station yard; down the same way into the crash where it was found.
    /// Run "Install Jeep parts" first. Safe to run again.
    /// </summary>
    public static class RoadBackJeepDrivePass
    {
        public const string RootName = "FWF_JeepDrive";
        public const string ParkedName = "FWF_JeepParked";

        // Along the coast road (x), then the forest track (x, z). The Jeep's pivot rides at the wreck's own height.
        private static readonly float[] RoadX = { 40f, 56f, 70f, 84f, 96f };
        private static readonly Vector2[] Track =
        {
            new Vector2(100f, 19f), new Vector2(101f, 23f), new Vector2(106f, 32f), new Vector2(108f, 41f),
            new Vector2(113f, 46f), new Vector2(119f, 49f), new Vector2(124f, 53f)
        };
        private const int BrakeFailPoint = 3;
        private const float TrackHalfWidth = 3.4f;
        private const float ParkingPadRadius = 4.5f;

        // The wreck's lane closures across the road, so nothing is driven through. Hidden for good on the first drive.
        private static readonly string[] HiddenNames =
        {
            "Washed-out lane closure", "Closure trestle", "Faded closure reflector",
            "OldRoad_Jersey_42", "OldRoad_Jersey_43", "OldRoad_Jersey_44", "OldRoad_AFrame", "OldRoad_Cone1", "OldRoad_Cone2"
        };

        // Renderers with these names are the forest, safe to switch off along the track.
        private static readonly string[] Forest =
        {
            "Spruce", "Chestnut", "Canopy", "Ash", "Bush", "Foliage", "fern", "Grass", "Tree", "Pine", "Birch", "Oak", "Undergrowth"
        };
        private static readonly string[] Keep = { "NavWalkable", "TrailBend", "WindGate", "Yard", "Wall" };

        [MenuItem("Tools/FWF/RoadBack/Install Jeep drive")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var wreck = Object.FindAnyObjectByType<WreckAmbience>(FindObjectsInactive.Include);
            var hull = wreck != null ? wreck.transform.Find("WreckCollider") : null;
            var vehicle = all.FirstOrDefault(t => t.name == RoadBackWreckJeep.JeepName);
            var nose = vehicle != null ? vehicle.Find("Hood") : null;
            if (hull == null || vehicle == null || nose == null) throw new System.InvalidOperationException("Open RoadBack_Graybox with the wreck Jeep first.");
            var terrain = Terrain.activeTerrain;

            foreach (var name in new[] { RootName, ParkedName })
            {
                var old = all.FirstOrDefault(t => t != null && t.name == name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // The pivot is the model's own origin; its tyres rest a little below it.
            Physics.SyncTransforms();
            float ride = vehicle.position.y - RoadBackScenicHighway.Grade(vehicle.position.x);

            var root = new GameObject(RootName);
            var route = new List<Transform> { Waypoint(root, 0, vehicle.position) };
            foreach (var x in RoadX)
                route.Add(Waypoint(root, route.Count, new Vector3(x, RoadBackScenicHighway.Grade(x) + ride, RoadBackScenicHighway.Center(x))));
            foreach (var p in Track)
                route.Add(Waypoint(root, route.Count, new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + terrain.transform.position.y + ride, p.y)));
            int parkIndex = route.Count - 1;

            // Where the Jeep ends up, and the solid body, radio and door that appear there.
            Vector3 park = route[parkIndex].position;
            Vector3 heading = Vector3.ProjectOnPlane(park - route[parkIndex - 1].position, Vector3.up).normalized;
            Vector3 noseDir = Vector3.ProjectOnPlane(nose.position - vehicle.position, Vector3.up).normalized;
            float noseYaw = Quaternion.LookRotation(noseDir).eulerAngles.y;
            float parkYaw = Quaternion.LookRotation(heading).eulerAngles.y;
            var parked = BuildParked(hull, vehicle, noseYaw, parkYaw, park);

            var exit = new GameObject("Player exit").transform;
            exit.SetParent(root.transform);
            Vector3 left = Quaternion.Euler(0f, -90f, 0f) * heading;
            Vector3 exitPos = park + left * 3.0f;
            exitPos.y = terrain.SampleHeight(new Vector3(exitPos.x, 0f, exitPos.z)) + terrain.transform.position.y + 0.05f;
            exit.position = exitPos;
            exit.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, 35f, 0f) * (-left));

            int cleared = ClearForest(all, route.Select(r => r.position).Skip(RoadX.Length + 1).ToArray(), park);

            var hide = all.Where(t => t != null && HiddenNames.Contains(t.name)).Select(t => t.gameObject).ToList();
            var away = new List<GameObject> { hull.gameObject };
            foreach (var n in new[] { "HazardBulb", "HazardLight" })
            {
                var t = wreck.transform.Find(n);
                if (t != null) away.Add(t.gameObject);
            }
            var ignition = Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include)
                .FirstOrDefault(i => i.name.Contains("ignition"));
            if (ignition != null) away.Add(ignition.gameObject);

            var drive = root.AddComponent<JeepRailDrive>();
            drive.Configure(vehicle, route.ToArray(), BrakeFailPoint, 11f, 0.6f, hide.ToArray(), 17f);
            drive.ConfigureStops(exit, parked, away.ToArray());
            SetNose(drive, nose);

            // The station Jeep is gone; this one is the only Jeep. Its door trigger lives on the parked body.
            var station = all.FirstOrDefault(t => t != null && t.name == "RescueTruck");
            if (station != null) Object.DestroyImmediate(station.gameObject);
            var door = new GameObject("RescueTruckInteractBox");
            door.transform.SetParent(parked.transform.Find("ParkedJeepHull"), false);
            door.transform.localPosition = new Vector3(1.2f, 0.1f, 0.1f);
            var box = door.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.4f, 1.5f, 1.8f);
            door.AddComponent<RescueTruckInteractable>().Configure(null, JeepLeg.Down);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[FWF] Jeep drive installed: {route.Count} waypoints, park at {park:F1}, exit {exitPos:F1}, " +
                      $"{hide.Count} closures hidden, {cleared} forest objects cleared, ride {ride:F2}.");
        }

        private static Transform Waypoint(GameObject root, int index, Vector3 position)
        {
            var t = new GameObject("Waypoint " + index).transform;
            t.SetParent(root.transform);
            t.position = position;
            return t;
        }

        private static void SetNose(JeepRailDrive drive, Transform nose)
        {
            var so = new SerializedObject(drive);
            so.FindProperty("noseMarker").objectReferenceValue = nose;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // A solid hull, the cab radio to pull and the door to drive down, hidden until the Jeep parks.
        private static GameObject BuildParked(Transform wreckHull, Transform vehicle, float noseYaw, float parkYaw, Vector3 park)
        {
            var root = new GameObject(ParkedName);
            var hull = new GameObject("ParkedJeepHull");
            hull.transform.SetParent(root.transform);
            Vector3 hullOffset = Quaternion.Inverse(Quaternion.Euler(0f, noseYaw, 0f)) * (wreckHull.position - vehicle.position);
            hull.transform.position = park + Quaternion.Euler(0f, parkYaw, 0f) * hullOffset;
            hull.transform.rotation = Quaternion.Euler(0f, parkYaw + (wreckHull.eulerAngles.y - noseYaw), 0f);
            var wreckBox = wreckHull.GetComponent<BoxCollider>();
            var box = hull.AddComponent<BoxCollider>();
            box.size = wreckBox.size;
            box.center = wreckBox.center;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Features/Jeep/Prefabs/JeepWreckParts.prefab");
            var parts = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            parts.name = "Jeep Wreck Parts";
            parts.transform.SetParent(hull.transform, false);
            var source = wreckHull.Find("Jeep Wreck Parts");
            foreach (Transform child in source)
            {
                var twin = parts.transform.Find(child.name);
                if (twin != null) twin.localPosition = child.localPosition;
            }
            foreach (var path in new[] { "Battery bay/Fitted battery", "Cab radio/Radio chassis" })
            {
                var from = source.Find(path);
                var to = parts.transform.Find(path);
                if (from != null && to != null) to.localPosition = from.localPosition;
            }
            root.SetActive(false);
            return root;
        }

        // Switches off the trees, bushes and ferns on the track and the parking pad. Terrain trees would need other means.
        private static int ClearForest(Transform[] all, Vector3[] track, Vector3 park)
        {
            var seen = new HashSet<GameObject>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                var node = r.transform;
                string n = node.name;
                if (n == "Mesh" || n == "Canopy") node = node.parent != null ? node.parent : node;
                if (!IsForest(node) || !IsNear(node.position, track, park)) continue;
                seen.Add(node.gameObject);
            }
            foreach (var go in seen) go.SetActive(false);

            // Trees painted on the terrain.
            var terrain = Terrain.activeTerrain;
            var data = terrain.terrainData;
            var kept = new List<TreeInstance>();
            foreach (var tree in data.treeInstances)
                if (!IsNear(Vector3.Scale(tree.position, data.size) + terrain.transform.position, track, park)) kept.Add(tree);
            int painted = data.treeInstanceCount - kept.Count;
            if (painted > 0)
            {
                data.SetTreeInstances(kept.ToArray(), true);
                EditorUtility.SetDirty(data);
            }
            Debug.Log($"[FWF] Cleared {seen.Count} placed objects and {painted} terrain trees along the track.");
            return seen.Count + painted;
        }

        private static bool IsForest(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (Keep.Any(k => p.name.Contains(k))) return false;
            return Forest.Any(f => t.name.Contains(f) || (t.parent != null && t.parent.name.Contains(f)));
        }

        private static bool IsNear(Vector3 p, Vector3[] track, Vector3 park)
        {
            var flat = new Vector2(p.x, p.z);
            if (Vector2.Distance(flat, new Vector2(park.x, park.z)) < ParkingPadRadius) return true;
            for (int i = 1; i < track.Length; i++)
            {
                var a = new Vector2(track[i - 1].x, track[i - 1].z);
                var d = new Vector2(track[i].x, track[i].z) - a;
                float k = Mathf.Clamp01(Vector2.Dot(flat - a, d) / d.sqrMagnitude);
                if (Vector2.Distance(flat, a + d * k) < TrackHalfWidth) return true;
            }
            return false;
        }

        public static void ApplyAndSave()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            Apply();
            EditorSceneManager.SaveScene(scene);
        }
    }
}
