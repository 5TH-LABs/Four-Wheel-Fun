using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Adds the story layer on top of the Road Back scene. Safe to re-run (for example after a
    /// teammate pushes a new scene): everything it creates lives under one root, FWF_Story.
    /// Headless: -executeMethod FWF.RoadBack.EditorTools.RoadBackStoryPass.Run
    /// </summary>
    public static class RoadBackStoryPass
    {
        public const string RootName = "FWF_Story";
        public const float SeaLevel = 0.6f;
        const float CoastBand = 18f; // metres of terrain edge that slope into the sea
        const string Official = "Assets/_Project/Art/Official/";
        const string WaterMaterial = "Assets/IgniteCoders/Simple Water Shader/Resources/Water_mat_01.mat";

        [MenuItem("Tools/FWF/RoadBack/Apply story layer")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Leave Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != RoadBackGrayboxBuilder.ScenePath)
                scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);

            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;

            EnsurePanelSettings();
            ShapeCoast();
            BuildSea(root);
            PlaceOfficialAssets(root);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
            AssetDatabase.SaveAssets();
        }

        // The UI Toolkit panel the HUD loads from Resources. Created once, then hand-editable.
        static void EnsurePanelSettings()
        {
            const string folder = "Assets/_Project/Features/RoadBack/UI/Resources/";
            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(folder + "RoadBackPanel.asset") != null) return;
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(folder + "RoadBackTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 0.5f;
            AssetDatabase.CreateAsset(panel, folder + "RoadBackPanel.asset");
        }

        // Lower the outer edge of the terrain below sea level. Using Min makes re-running harmless.
        static void ShapeCoast()
        {
            var terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            var data = terrain.terrainData;
            int res = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, res, res);
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                float fromX = Mathf.Min(x, res - 1 - x) / (float)(res - 1) * data.size.x;
                float fromZ = Mathf.Min(z, res - 1 - z) / (float)(res - 1) * data.size.z;
                float edge = Mathf.Min(fromX, fromZ);
                if (edge >= CoastBand) continue;
                float limit = Mathf.Lerp(0f, 6f, edge / CoastBand) / data.size.y;
                heights[z, x] = Mathf.Min(heights[z, x], limit);
            }
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            ReseatWoodland(terrain);
        }

        // Plants on the lowered edge would float: drop them, and hide the ones now in the sea.
        static void ReseatWoodland(Terrain terrain)
        {
            var woodland = GameObject.Find("VisualDressing/Woodland Art");
            if (woodland == null) return;
            foreach (Transform group in woodland.transform)
            foreach (Transform plant in group)
            {
                var p = plant.position;
                float ground = terrain.SampleHeight(p) + terrain.transform.position.y;
                float fromEdge = Mathf.Min(
                    Mathf.Min(p.x - terrain.transform.position.x, terrain.transform.position.x + terrain.terrainData.size.x - p.x),
                    Mathf.Min(p.z - terrain.transform.position.z, terrain.transform.position.z + terrain.terrainData.size.z - p.z));
                if (fromEdge >= CoastBand || p.y <= ground + 0.2f) continue;
                plant.position = new Vector3(p.x, ground, p.z);
                if (ground < SeaLevel + 0.2f) plant.gameObject.SetActive(false);
            }
        }

        static void BuildSea(Transform root)
        {
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 x 10 m
            sea.name = "Sea";
            UnityEngine.Object.DestroyImmediate(sea.GetComponent<Collider>());
            sea.transform.SetParent(root);
            sea.transform.position = new Vector3(90f, SeaLevel, 55f);
            sea.transform.localScale = new Vector3(90f, 1f, 90f);
            var renderer = sea.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(WaterMaterial);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void PlaceOfficialAssets(Transform root)
        {
            var crate = UnityEngine.Object.FindObjectsByType<CampCrateInteractable>()
                .OrderBy(c => c.transform.position.x).First().transform.position;
            var cable = UnityEngine.Object.FindObjectsByType<PickupItemInteractable>(FindObjectsInactive.Include)
                .First(p => p.PartType == RepairPartType.Cable).transform.position;
            var desk = UnityEngine.Object.FindAnyObjectByType<RadioDeskInteractable>().transform.position;

            Place(root, "Crate/Prefabs/OC_Crate", OnGround(crate + new Vector3(-1.4f, 0f, 0f)), 20f);
            Place(root, "Crate/Prefabs/OC_Crate", OnGround(cable + new Vector3(1.5f, 0f, 0.4f)), -35f);
            Place(root, "PowerCable/Prefabs/OC_PowerCable", OnGround(cable + new Vector3(-0.9f, 0f, 0.6f)), 0f);
            Place(root, "RadioKit/Prefabs/OC_Radio", OnGround(desk + new Vector3(0f, 0f, -1.2f), 1.2f), 180f);
            // Downstream of the walkable bridge, so it is seen from the lookout.
            Place(root, "Bridge/Prefabs/OC_Bridge", new Vector3(87.5f, 1.2f, 50f), 90f);
        }

        static Vector3 OnGround(Vector3 near, float fallbackLift = 0f)
        {
            return Physics.Raycast(near + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : near + Vector3.up * fallbackLift;
        }

        internal static GameObject Place(Transform root, string officialPath, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Official + officialPath + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Missing official prefab " + officialPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return instance;
        }
    }
}
