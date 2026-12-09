using FWF.RoadBack;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.Jeep.EditorTools
{
    /// <summary>Rebuilds Jeep_TestScene. Press Play there to watch the drive with a box Jeep.</summary>
    public static class JeepTestSceneBuilder
    {
        const string Path = "Assets/_Project/Features/Jeep/Jeep_TestScene.unity";

        [MenuItem("Tools/FWF/Jeep/Build test scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(0f, -0.5f, 80f);
            ground.transform.localScale = new Vector3(10f, 1f, 20f);

            var jeep = GameObject.CreatePrimitive(PrimitiveType.Cube);
            jeep.name = "Box Jeep";
            jeep.transform.localScale = new Vector3(2f, 1.2f, 4f);

            Vector3[] route = { new Vector3(0, 0.2f, 0), new Vector3(0, 0.2f, 30), new Vector3(12, 0.2f, 60),
                                new Vector3(-8, 0.2f, 100), new Vector3(0, 0.2f, 150) };
            var points = new Transform[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "Waypoint " + i;
                marker.transform.position = route[i] + Vector3.right * 4f;
                points[i] = new GameObject("Point " + i).transform;
                points[i].position = route[i];
            }

            new GameObject("State", typeof(RoadBackState), typeof(RoadBackAudio));
            var drive = new GameObject("JeepDrive").AddComponent<JeepRailDrive>();
            drive.gameObject.AddComponent<JeepTestHarness>();
            var so = new SerializedObject(drive);
            so.FindProperty("vehicle").objectReferenceValue = jeep.transform;
            so.FindProperty("noseYawOffset").floatValue = 0f;
            var list = so.FindProperty("waypoints");
            list.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Path);
        }
    }
}
