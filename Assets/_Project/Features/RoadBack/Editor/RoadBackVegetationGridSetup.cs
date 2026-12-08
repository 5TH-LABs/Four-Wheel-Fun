using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    // Puts one RoadBackVegetationGrid on VisualDressing in the RoadBack scene and points it at the
    // static tree groups. Safe to run again: it reuses the component and only refreshes the roots.
    // Headless: -executeMethod FWF.RoadBack.EditorTools.RoadBackVegetationGridSetup.Install
    public static class RoadBackVegetationGridSetup
    {
        // Hierarchy path endings of the static tree groups. (DenseVegetation/ForestCanopy is empty:
        // the woodland pass moved those trees into Woodland Art/Canopy.)
        internal static readonly string[] RootPaths =
        {
            "VisualDressing/Woodland Art/Canopy",
            "Scenic highway",
        };

        [MenuItem("Tools/FWF/RoadBack/Install Vegetation Grid")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != RoadBackGrayboxBuilder.ScenePath)
                scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);

            var dressing = FindByPath(scene, "VisualDressing");
            if (dressing == null)
            {
                Debug.LogError("[RoadBack] VisualDressing not found; vegetation grid not installed.");
                return;
            }

            var roots = RootPaths.Select(path => FindByPath(scene, path)).ToArray();
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] == null) Debug.LogWarning($"[RoadBack] Vegetation grid root not found: {RootPaths[i]}");

            var grid = dressing.GetComponent<RoadBackVegetationGrid>();
            if (grid == null) grid = Undo.AddComponent<RoadBackVegetationGrid>(dressing.gameObject);
            Undo.RecordObject(grid, "Set vegetation grid roots");
            grid.SetRoots(roots.Where(root => root != null).ToArray());
            EditorUtility.SetDirty(grid);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[RoadBack] Vegetation grid installed with {grid.Roots.Count} roots.");
        }

        // First transform whose hierarchy path ends with the given path.
        internal static Transform FindByPath(Scene scene, string pathEnd)
        {
            var parts = pathEnd.Split('/');
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != parts[parts.Length - 1]) continue;
                    var node = t.parent;
                    bool match = true;
                    for (int i = parts.Length - 2; i >= 0; i--)
                    {
                        if (node == null || node.name != parts[i]) { match = false; break; }
                        node = node.parent;
                    }
                    if (match) return t;
                }
            }
            return null;
        }
    }
}
