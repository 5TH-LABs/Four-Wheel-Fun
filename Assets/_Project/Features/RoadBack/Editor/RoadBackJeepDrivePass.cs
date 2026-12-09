using System.Linq;
using FWF.Jeep;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>Places the scripted Jeep drive (D-036) and its route along the coast road. Safe to run again.</summary>
    public static class RoadBackJeepDrivePass
    {
        public const string RootName = "FWF_JeepDrive";

        // East to west along the old through road, ending where the wreck stands.
        private static readonly float[] RouteX = { 96f, 84f, 70f, 56f, 43f, 33f, 26f };
        private const int BrakeFailPoint = 3;

        // The wreck (the Jeep becomes it) and the lane closures across the route, so nothing is driven through.
        private static readonly string[] HiddenNames =
        {
            RoadBackWreckJeep.JeepName, "Washed-out lane closure", "Closure trestle", "Faded closure reflector",
            "OldRoad_Jersey_42", "OldRoad_Jersey_43", "OldRoad_Jersey_44", "OldRoad_AFrame", "OldRoad_Cone1", "OldRoad_Cone2"
        };

        [MenuItem("Tools/FWF/RoadBack/Install Jeep drive")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var truck = all.FirstOrDefault(t => t.name == "RescueTruck");
            var model = truck != null ? truck.Find("RescueJeepGrandWagoneer") : null;
            if (model == null) throw new System.InvalidOperationException("Open RoadBack_Graybox first.");

            var old = all.FirstOrDefault(t => t != null && t.name == RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // The parked Jeep faces the way down (-X), so its nose is at the headlight end.
            model.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // How far the truck's pivot rides above the ground under its tyres.
            float ride = truck.position.y - RoadBackAssetPipeline.CalculateBounds(model.gameObject).min.y;

            var root = new GameObject(RootName);
            var route = new Transform[RouteX.Length];
            for (int i = 0; i < route.Length; i++)
            {
                float x = RouteX[i];
                route[i] = new GameObject("Waypoint " + i).transform;
                route[i].SetParent(root.transform);
                route[i].position = new Vector3(x, RoadBackScenicHighway.Grade(x) + ride, RoadBackScenicHighway.Center(x));
            }

            var hide = all.Where(t => t != null && HiddenNames.Contains(t.name)).Select(t => t.gameObject).ToArray();
            root.AddComponent<JeepRailDrive>().Configure(truck, route, BrakeFailPoint, 10f, 0.6f, hide);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[FWF] Jeep drive installed: {route.Length} waypoints, {hide.Length} hidden objects, ride {ride:F2}.");
        }

        public static void ApplyAndSave()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            Apply();
            EditorSceneManager.SaveScene(scene);
        }
    }
}
