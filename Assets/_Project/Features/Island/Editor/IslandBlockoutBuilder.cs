using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using FWF.Core;

namespace FWF.Island.EditorTools
{
    /// <summary>
    /// Draft grey-box island (GDD 8): hub hill with the tower, crash beach (south), relay ruins (west),
    /// wreck cove (east), drowned jungle (north). Only creates what is missing, so hand edits to the
    /// prefabs and scenes are never overwritten. Delete an asset to generate it again.
    /// After moving geometry, run "Rebake Island NavMesh".
    /// </summary>
    public static class IslandBlockoutBuilder
    {
        const string Root = "Assets/_Project/Features/Island";
        const string IslandPath = Root + "/Prefabs/Island.prefab";
        const string FirePath = Root + "/Prefabs/Campfire_Placeholder.prefab";
        const string NavMeshPath = Root + "/Prefabs/IslandNavMesh.asset";
        const string MainPath = "Assets/_Project/Scenes/Main.unity";
        const string TestScenePath = Root + "/Island_TestScene.unity";
        const string PlayerPath = "Assets/_Project/Features/Player/Player.prefab";
        const string Official = "Assets/_Project/Art/Official/";

        const float HalfSize = 125f;
        const float HillHeight = 8f;
        const float HillTopRadius = 20f;
        const float HillBaseRadius = 46f;

        [MenuItem("Tools/FWF/Island/Generate Missing Island Draft")]
        public static void Generate()
        {
            Directory.CreateDirectory(Root + "/Prefabs");
            Directory.CreateDirectory(Root + "/Materials");
            AssetDatabase.Refresh();

            if (AssetDatabase.LoadAssetAtPath<GameObject>(IslandPath) == null) CreateIsland();
            if (!File.Exists(MainPath)) CreateScene(MainPath);
            if (!File.Exists(TestScenePath)) CreateScene(TestScenePath);

            // The game starts in the main scene.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainPath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[FWF] island draft ready");
        }

        [MenuItem("Tools/FWF/Island/Rebake Island NavMesh")]
        public static void RebakeNavMesh()
        {
            var island = PrefabUtility.LoadPrefabContents(IslandPath);
            Bake(island.GetComponent<NavMeshSurface>());
            PrefabUtility.SaveAsPrefabAsset(island, IslandPath);
            PrefabUtility.UnloadPrefabContents(island);
            AssetDatabase.SaveAssets();
        }

        static void Bake(NavMeshSurface surface)
        {
            surface.RemoveData();
            surface.navMeshData = null;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        static void CreateIsland()
        {
            var sand = Material("M_Blockout_Ground", new Color(0.16f, 0.15f, 0.14f));
            var rock = Material("M_Blockout_Rock", new Color(0.35f, 0.35f, 0.36f));
            var wood = Material("M_Blockout_Wood", new Color(0.25f, 0.2f, 0.16f));
            var metal = Material("M_Blockout_Metal", new Color(0.45f, 0.3f, 0.22f));
            var grass = Material("M_Blockout_Grass", new Color(0.5f, 0.45f, 0.28f));
            var water = Material("M_Blockout_Water", new Color(0.07f, 0.16f, 0.19f));
            var fire = Material("M_Blockout_Fire", new Color(1f, 0.45f, 0.1f));

            var firePrefab = CreateFire(rock, fire);
            var island = new GameObject("Island");
            var root = island.transform;

            Box(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(HalfSize * 2f, 1f, HalfSize * 2f), sand);
            // Sea around the island: looks only, the boundary walls stop the player.
            Strip(root, "Sea", new Vector3(0f, -0.6f, 0f), new Vector3(600f, 0.2f, 600f), water);
            CreateBoundary(root);
            CreateHill(root, rock);
            CreateTower(root, metal);

            Zone(root, "Zone_TowerHill", new Vector3(0f, HillHeight, -8f));
            var beach = Zone(root, "Zone_CrashBeach", new Vector3(0f, 0f, -105f));
            var ruins = Zone(root, "Zone_RelayRuins", new Vector3(-105f, 0f, 0f));
            var cove = Zone(root, "Zone_WreckCove", new Vector3(105f, 0f, 0f));
            var jungle = Zone(root, "Zone_DrownedJungle", new Vector3(0f, 0f, 105f));

            CreateBeach(beach, metal, wood);
            CreateRuins(ruins, rock, grass);
            CreateCove(cove, rock, metal, water);
            CreateJungle(jungle, wood, water);

            // Fires: beach, tower hill and each zone entrance (GDD 7.3).
            Place(firePrefab, root, "Campfire_Beach", new Vector3(8f, 0f, -98f));
            Place(firePrefab, root, "Campfire_TowerHill", new Vector3(10f, HillHeight, -10f));
            Place(firePrefab, root, "Campfire_RelayRuins", new Vector3(-72f, 0f, 6f));
            Place(firePrefab, root, "Campfire_WreckCove", new Vector3(72f, 0f, -6f));
            Place(firePrefab, root, "Campfire_DrownedJungle", new Vector3(7f, 0f, 72f));

            // Official organizer assets as landmarks (GDD 0.1, 8).
            Landmark(root, "Crate/Prefabs/OC_Crate", new Vector3(-6f, 0f, -100f), 20f);
            Landmark(root, "Crate/Prefabs/OC_Crate", new Vector3(-7.5f, 0f, -98f), 55f);
            // The radio sits on a crate beside the tower, high enough to be noticed.
            var stand = Landmark(root, "Crate/Prefabs/OC_Crate", new Vector3(2.5f, HillHeight, -2f), 0f);
            float standTop = stand.GetComponentInChildren<Renderer>().bounds.max.y;
            Landmark(root, "RadioKit/Prefabs/OC_Radio", new Vector3(2.5f, standTop, -2f), 180f);
            Landmark(root, "PowerCable/Prefabs/OC_PowerCable", new Vector3(-3f, HillHeight, -2f), 0f);
            Landmark(root, "Bridge/Prefabs/OC_Bridge", new Vector3(-16f, 0f, 90f), 0f);

            var surface = island.AddComponent<NavMeshSurface>();
            Bake(surface);
            PrefabUtility.SaveAsPrefabAsset(island, IslandPath);
            surface.RemoveData();
            Object.DestroyImmediate(island);
        }

        static void CreateBoundary(Transform root)
        {
            var boundary = Child(root, "Boundary", Vector3.zero);
            float edge = HalfSize - 3f;
            foreach (var side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var wall = Child(boundary, "Wall", side * edge + Vector3.up * 5f);
                var size = Mathf.Abs(side.z) > 0f ? new Vector3(HalfSize * 2f, 12f, 1f) : new Vector3(1f, 12f, HalfSize * 2f);
                wall.gameObject.AddComponent<BoxCollider>().size = size; // invisible
            }
        }

        // A flat-topped cone with gentle sides, walkable from every direction.
        static void CreateHill(Transform root, Material material)
        {
            const int Sides = 32;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }

            Vector3 Ring(int i, float radius, float height)
            {
                float angle = i * Mathf.PI * 2f / Sides;
                return new Vector3(Mathf.Sin(angle) * radius, height, Mathf.Cos(angle) * radius);
            }

            var centre = new Vector3(0f, HillHeight, 0f);
            for (int i = 0; i < Sides; i++)
            {
                Vector3 low = Ring(i, HillBaseRadius, 0f), nextLow = Ring(i + 1, HillBaseRadius, 0f);
                Vector3 high = Ring(i, HillTopRadius, HillHeight), nextHigh = Ring(i + 1, HillTopRadius, HillHeight);
                Triangle(centre, high, nextHigh);
                Triangle(low, nextLow, nextHigh);
                Triangle(low, nextHigh, high);
            }

            var mesh = new Mesh { name = "TowerHill" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Root + "/Prefabs/TowerHill.asset");

            var hill = Child(root, "TowerHill", Vector3.zero).gameObject;
            hill.AddComponent<MeshFilter>().sharedMesh = mesh;
            hill.AddComponent<MeshRenderer>().sharedMaterial = material;
            hill.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // Stand-in: the official pack has no tower model (GDD 8).
        static void CreateTower(Transform root, Material material)
        {
            var tower = Child(root, "Tower", new Vector3(0f, HillHeight, 4f));
            Box(tower, "Mast", new Vector3(0f, 14f, 0f), new Vector3(1.2f, 28f, 1.2f), material);
            Box(tower, "Dish", new Vector3(0f, 26f, 0f), new Vector3(6f, 1f, 1f), material);
            Box(tower, "Hut", new Vector3(0f, 1.25f, 2.5f), new Vector3(4f, 2.5f, 3f), material);
        }

        static void CreateBeach(Transform zone, Material metal, Material wood)
        {
            Box(zone, "Fuselage", new Vector3(-18f, 1.5f, -6f), new Vector3(12f, 3f, 4f), metal, 25f);
            Box(zone, "Wing", new Vector3(14f, 0.4f, -8f), new Vector3(9f, 0.8f, 2f), metal, -35f);
            for (int i = 0; i < 6; i++)
                Box(zone, "Debris", new Vector3(-12f + i * 5f, 0.35f, -10f + (i % 3) * 2f), new Vector3(1.5f, 0.7f, 1f), wood, i * 37f);
        }

        // Broken walls to break sight lines, tall grass to hide in (no collider: the creature owner decides).
        static void CreateRuins(Transform zone, Material stone, Material grass)
        {
            var walls = new[]
            {
                new Vector3(-8f, 0f, -9f), new Vector3(6f, 0f, -12f), new Vector3(-13f, 0f, 6f),
                new Vector3(9f, 0f, 9f), new Vector3(-3f, 0f, 15f), new Vector3(14f, 0f, -3f)
            };
            for (int i = 0; i < walls.Length; i++)
                Box(zone, "RuinWall", walls[i] + Vector3.up * 1.5f, new Vector3(7f, 3f, 0.8f), stone, i % 2 == 0 ? 0f : 90f);
            Box(zone, "RelayPlinth", new Vector3(-10f, 0.5f, 0f), new Vector3(3f, 1f, 3f), stone);
            for (int i = 0; i < 8; i++)
            {
                var at = Quaternion.Euler(0f, i * 45f + 20f, 0f) * Vector3.forward * (i % 2 == 0 ? 8f : 17f);
                Strip(zone, "TallGrass", at + Vector3.up * 0.6f, new Vector3(3.5f, 1.2f, 3.5f), grass);
            }
        }

        // Little cover and a long open approach.
        static void CreateCove(Transform zone, Material rock, Material metal, Material water)
        {
            Strip(zone, "ShallowWater", new Vector3(4f, 0.02f, 0f), new Vector3(26f, 0.02f, 40f), water);
            Box(zone, "Hull", new Vector3(10f, 2f, 10f), new Vector3(5f, 4f, 16f), metal, 30f);
            Box(zone, "HullBroken", new Vector3(8f, 1.2f, -14f), new Vector3(4f, 2.4f, 9f), metal, -50f);
            foreach (var at in new[] { new Vector3(-14f, 0f, 10f), new Vector3(-8f, 0f, -8f), new Vector3(-22f, 0f, -14f), new Vector3(2f, 0f, 18f) })
                Box(zone, "Rock", at + Vector3.up * 0.9f, new Vector3(3f, 1.8f, 2.5f), rock, at.x * 7f);
        }

        // Dense dead trees and short sight lines. Fixed seed: the same draft every time.
        static void CreateJungle(Transform zone, Material wood, Material water)
        {
            Strip(zone, "Swamp", new Vector3(0f, 0.02f, 0f), new Vector3(50f, 0.02f, 32f), water);
            var random = new System.Random(5);
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 2; z++)
            {
                var at = new Vector3(x * 6f + random.Next(-20, 21) / 10f, 0f, z * 6f + random.Next(-20, 21) / 10f);
                // Keep clear: the zone centre, the path south to the hub, and the bridge.
                if (at.magnitude < 5f || (Mathf.Abs(at.x) < 4f && at.z < 0f) || (at.x < -9f && at.z < -8f)) continue;
                var tree = Shape(PrimitiveType.Cylinder, zone, "DeadTree", at + Vector3.up * 2.5f, new Vector3(0.7f, 2.5f, 0.7f), wood);
                tree.transform.localRotation = Quaternion.Euler(random.Next(-8, 9), 0f, random.Next(-8, 9));
            }
        }

        static GameObject CreateFire(Material stone, Material flame)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(FirePath);
            if (existing != null) return existing;

            var fire = new GameObject("Campfire_Placeholder");
            for (int i = 0; i < 6; i++)
                Strip(fire.transform, "Stone", Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.7f + Vector3.up * 0.15f, new Vector3(0.35f, 0.3f, 0.35f), stone);
            Strip(fire.transform, "Flame", Vector3.up * 0.45f, new Vector3(0.45f, 0.9f, 0.45f), flame);
            var light = Child(fire.transform, "Light", Vector3.up * 1.2f).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.range = 12f;
            light.intensity = 6f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(fire, FirePath);
            Object.DestroyImmediate(fire);
            return prefab;
        }

        static void CreateScene(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.9f;
            sun.color = new Color(0.75f, 0.8f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.38f, 0.44f);

            new GameObject("GameState").AddComponent<GameState>();
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(IslandPath));
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
            player.transform.position = new Vector3(0f, 1.05f, -108f); // on the beach, facing the tower

            EditorSceneManager.SaveScene(scene, path);
        }

        static Material Material(string name, Color color)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color, enableInstancing = true };
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        static Transform Zone(Transform root, string name, Vector3 position) => Child(root, name, position);

        static GameObject Shape(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            return shape;
        }

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material, float yaw = 0f)
        {
            var box = Shape(PrimitiveType.Cube, parent, name, position, scale, material);
            box.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return box;
        }

        // A box you can walk through.
        static void Strip(Transform parent, string name, Vector3 position, Vector3 scale, Material material) =>
            Object.DestroyImmediate(Box(parent, name, position, scale, material).GetComponent<Collider>());

        static void Place(GameObject prefab, Transform parent, string name, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
        }

        static GameObject Landmark(Transform parent, string asset, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Official + asset + ".prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return instance;
        }
    }
}
