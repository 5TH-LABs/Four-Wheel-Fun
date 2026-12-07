using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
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
            // Official assets, the yard gate and ladder, and the handset are placed by Bavindu's yard pass already.
            Physics.SyncTransforms();
            BuildTowerClimb(root);
            PlaceExtraStalkers(root);
            root.gameObject.AddComponent<WalkieTalkie>();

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


        static GameObject Block(Transform parent, string name, Vector3 centre, Vector3 size, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent);
            block.transform.position = centre;
            block.transform.localScale = size;
            if (material == null) UnityEngine.Object.DestroyImmediate(block.GetComponent<MeshRenderer>());
            else block.GetComponent<MeshRenderer>().sharedMaterial = material;
            return block;
        }

        static T Hotspot<T>(Transform parent, string name, Vector3 centre, Vector3 size) where T : Component
        {
            var spot = new GameObject(name);
            spot.transform.SetParent(parent);
            spot.transform.position = centre;
            var box = spot.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            return spot.AddComponent<T>();
        }

        static Material Mat(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/PBR/" + name + ".mat")
            ?? GameObject.Find("CampWallNorth").GetComponentInChildren<MeshRenderer>(true).sharedMaterial;

        static void Ladder(Transform parent, Vector3 foot, float height, Material material)
        {
            foreach (var side in new[] { -0.3f, 0.3f })
                UnityEngine.Object.DestroyImmediate(Block(parent, "LadderRail", foot + new Vector3(side, height / 2f, 0f),
                    new Vector3(0.08f, height, 0.08f), material).GetComponent<Collider>());
            for (float y = 0.3f; y < height; y += 0.35f)
                UnityEngine.Object.DestroyImmediate(Block(parent, "LadderRung", foot + new Vector3(0f, y, 0f),
                    new Vector3(0.62f, 0.06f, 0.06f), material).GetComponent<Collider>());
        }



        static void BuildTowerClimb(Transform root)
        {
            var tower = GameObject.Find("VisualDressing").GetComponentsInChildren<Transform>(true).First(t => t.name == "Relay tower");
            var beacon = tower.Find("Tower_Aviation_Beacon");
            var metal = Mat("M_RB_RustyMetal");
            var foot = OnGround(new Vector3(tower.position.x, tower.position.y, tower.position.z - 2.2f));
            float top = beacon != null ? beacon.GetComponentInChildren<Renderer>().bounds.center.y - 1.6f : foot.y + 10f;
            var deck = new Vector3(foot.x, top, foot.z);

            Block(root, "TowerDeck", deck, new Vector3(3f, 0.2f, 2.6f), metal);
            foreach (var (offset, size) in new[]
                     {
                         (new Vector3(-1.5f, 0.6f, 0f), new Vector3(0.1f, 1.1f, 2.6f)),
                         (new Vector3(1.5f, 0.6f, 0f), new Vector3(0.1f, 1.1f, 2.6f)),
                         (new Vector3(0f, 0.6f, -1.3f), new Vector3(3f, 1.1f, 0.1f)),
                         (new Vector3(0f, 0.6f, 1.3f), new Vector3(3f, 1.1f, 0.1f))
                     })
                Block(root, "TowerRail", deck + offset, size, metal);

            Ladder(root, foot + new Vector3(0f, 0f, -0.4f), top - foot.y, metal);
            Hotspot<ClimbInteractable>(root, "TowerClimbUp", foot + new Vector3(0f, 1.1f, -0.6f), new Vector3(1f, 2.2f, 0.6f))
                .Configure("Climb the signal tower", deck + new Vector3(0f, 0.15f, -0.5f), 0f, true);
            Hotspot<ClimbInteractable>(root, "TowerClimbDown", deck + new Vector3(-1.1f, 0.7f, -0.6f), new Vector3(0.5f, 1.2f, 0.8f))
                .Configure("Climb down", foot + new Vector3(0f, 0.05f, -1.4f), 180f, false);
            var button = Block(root, "BeaconSwitch", deck + new Vector3(0f, 0.7f, 0.9f), new Vector3(0.5f, 1.1f, 0.4f), metal);
            button.AddComponent<BeaconInteractable>();
        }

        static void PlaceExtraStalkers(Transform root)
        {
            var main = StalkerController.FindMain();
            AddPatrol(root, main, "Stalker_Camp", new Vector3(59f, 3f, 66f), new Vector3(64f, 3.5f, 71f), new Vector3(67f, 4f, 68f));
            AddPatrol(root, main, "Stalker_CableShed", new Vector3(112f, 4.8f, 62f), new Vector3(117f, 5.5f, 68f), new Vector3(110f, 4.5f, 72f));
        }

        static void AddPatrol(Transform root, StalkerController template, string name, params Vector3[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (!NavMesh.SamplePosition(points[i], out var hit, 6f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"{name}: no NavMesh near {points[i]}");
                points[i] = hit.position;
            }
            var extra = UnityEngine.Object.Instantiate(template.gameObject, points[0], Quaternion.identity, root);
            extra.name = name;
            var data = new SerializedObject(extra.GetComponent<StalkerController>());
            data.FindProperty("patrolOnly").boolValue = true;
            data.FindProperty("maxSightDistance").floatValue = 9f;
            data.FindProperty("pursueSpeed").floatValue = 4.4f;
            var patrol = data.FindProperty("bridgePatrolPoints");
            patrol.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) patrol.GetArrayElementAtIndex(i).vector3Value = points[i];
            data.ApplyModifiedPropertiesWithoutUndo();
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
