using FWF.Jeep;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Places the Jeep prefabs in the game scene: the driving HUD, the spare battery under its tarp by the
    /// wreck's guardrail, and the battery bay and cab radio on the wreck. Safe to run again.
    /// </summary>
    public static class RoadBackJeepPartsPass
    {
        private const string Prefabs = "Assets/_Project/Features/Jeep/Prefabs/";
        private static readonly Vector3 TarpSpot = new Vector3(21f, 6f, 22.2f);
        // Loop one: a car battery on the floor of the radio room, in the open between the west door and the desk.
        // The ray starts low: from above the roof it landed on top of the building (y 11.6) and nobody found it.
        private static readonly Vector3 StationSpot = new Vector3(147.4f, 9.2f, 76.9f);

        [MenuItem("Tools/FWF/RoadBack/Install Jeep parts")]
        public static void ApplyAndSave()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            Physics.SyncTransforms();
            var wreck = Object.FindAnyObjectByType<WreckAmbience>(FindObjectsInactive.Include);
            var hull = wreck != null ? wreck.transform.Find("WreckCollider") : null;
            if (hull == null) throw new System.InvalidOperationException("The wreck's moving hull is missing.");

            Place("JeepDrivingHud", "Jeep Driving HUD", null);

            // The tarp lies on the road; turned so the battery's side faces someone walking up the road.
            var tarp = Place("JeepSpareBattery", "Jeep Spare Battery", null);
            if (!Physics.Raycast(TarpSpot, Vector3.down, out var ground, 10f, ~0, QueryTriggerInteraction.Ignore))
                throw new System.InvalidOperationException("No ground under the tarp spot.");
            tarp.transform.SetPositionAndRotation(ground.point, Quaternion.Euler(0f, 180f, 0f));
            SetLoops(tarp, JeepPartInteraction.LoopFilter.LastSignalOnly);

            var station = Place("JeepSpareBattery", "Jeep Station Battery", null);
            if (!Physics.Raycast(StationSpot, Vector3.down, out var floor, 10f, ~0, QueryTriggerInteraction.Ignore))
                throw new System.InvalidOperationException("No floor under the station battery spot.");
            station.transform.SetPositionAndRotation(floor.point, Quaternion.Euler(0f, 90f, 0f));
            SetLoops(station, JeepPartInteraction.LoopFilter.FirstLoopOnly);

            // Hull space: +z is the nose, -x the driver's side. Both triggers poke out of the solid hull.
            var parts = Place("JeepWreckParts", "Jeep Wreck Parts", hull);
            parts.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Move(parts, "Battery bay", new Vector3(-0.55f, 0.93f, 1.4f));
            Move(parts, "Cab radio", new Vector3(-0.85f, 0.95f, -0.15f));
            // The visible boxes sit lower than their triggers, so they rest on the Jeep instead of floating.
            Move(parts, "Battery bay/Fitted battery", new Vector3(0f, -0.2f, 0f));
            Move(parts, "Cab radio/Radio chassis", new Vector3(0.12f, -0.16f, 0f));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.InvalidOperationException("Failed to save the scene.");
        }

        private static GameObject Place(string prefab, string name, Transform parent)
        {
            var old = parent != null ? parent.Find(name) : GameObject.Find(name)?.transform;
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab");
            if (asset == null) throw new System.InvalidOperationException("Missing prefab " + prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.name = name;
            if (parent != null) instance.transform.SetParent(parent, false);
            return instance;
        }

        private static void SetLoops(GameObject instance, JeepPartInteraction.LoopFilter filter)
        {
            foreach (var part in instance.GetComponentsInChildren<JeepPartInteraction>(true))
            {
                var so = new SerializedObject(part);
                so.FindProperty("loops").enumValueIndex = (int)filter;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void Move(GameObject root, string child, Vector3 local)
        {
            var part = root.transform.Find(child);
            part.localPosition = local;
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }
    }
}
