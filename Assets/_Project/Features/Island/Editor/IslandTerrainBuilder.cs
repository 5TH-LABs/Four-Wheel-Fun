using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FWF.Island.EditorTools
{
    /// <summary>
    /// Bakes IslandHeight into a Unity Terrain inside the Island prefab. "Apply" only adds a missing terrain,
    /// so brush sculpting and painting are safe. "Regenerate" throws them away and starts from the settings.
    /// </summary>
    public static class IslandTerrainBuilder
    {
        const string Root = "Assets/_Project/Features/Island";
        const string IslandPath = Root + "/Prefabs/Island.prefab";
        const string OldHillPath = Root + "/Prefabs/TowerHill.asset";
        public const string SettingsPath = Root + "/Editor/IslandTerrainSettings.asset";
        public const string DataPath = Root + "/Terrain/IslandTerrain.asset";
        const string LayerFolder = Root + "/Terrain/Layers";
        const string MaterialPath = Root + "/Materials/M_Terrain.mat";
        const string VendorTextures = "Assets/TerrainSampleAssets/Textures/Terrain/";

        public const float Size = 300f;
        const float Bottom = -7f;
        const float Depth = 20f;
        const int HeightResolution = 257;
        const int PaintResolution = 256;

        [MenuItem("Tools/FWF/Island/Apply Terrain")]
        public static void Apply()
        {
            var island = PrefabUtility.LoadPrefabContents(IslandPath);
            bool added = island.transform.Find("Terrain") == null;
            if (added)
            {
                var settings = Settings();
                // The first draft stood on a flat box and a cone: keep every object at the same height above ground.
                Reseat(island.transform, (x, z) => DraftHeight(x, z, settings), (x, z) => IslandHeight.At(x, z, settings));
                Remove(island.transform, "Ground");
                Remove(island.transform, "TowerHill");
                AddTerrain(island.transform, settings);
                FitSeaAndWalls(island.transform, settings);
                PrefabUtility.SaveAsPrefabAsset(island, IslandPath);
            }
            PrefabUtility.UnloadPrefabContents(island);
            if (!added) { Debug.Log("[FWF] the island already has a terrain: nothing changed"); return; }

            AssetDatabase.DeleteAsset(OldHillPath);
            IslandBlockoutBuilder.RebakeNavMesh();
            Debug.Log("[FWF] island terrain added");
        }

        [MenuItem("Tools/FWF/Island/Regenerate Terrain (overwrites sculpting)")]
        public static void Regenerate()
        {
            var island = PrefabUtility.LoadPrefabContents(IslandPath);
            var terrain = island.transform.Find("Terrain");
            if (terrain == null)
            {
                PrefabUtility.UnloadPrefabContents(island);
                Apply();
                return;
            }
            var settings = Settings();
            var data = terrain.GetComponent<Terrain>().terrainData;
            Func<float, float, float> current = (x, z) => Sample(data, x, z);
            Reseat(island.transform, current, (x, z) => IslandHeight.At(x, z, settings));
            Fill(data, settings);
            FitSeaAndWalls(island.transform, settings);
            PrefabUtility.SaveAsPrefabAsset(island, IslandPath);
            PrefabUtility.UnloadPrefabContents(island);
            IslandBlockoutBuilder.RebakeNavMesh();
            Debug.Log("[FWF] island terrain regenerated");
        }

        public static IslandTerrainSettings Settings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<IslandTerrainSettings>(SettingsPath);
            if (settings != null) return settings;
            settings = ScriptableObject.CreateInstance<IslandTerrainSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        public static void AddTerrain(Transform island, IslandTerrainSettings settings)
        {
            Directory.CreateDirectory(LayerFolder);
            AssetDatabase.Refresh();

            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(DataPath);
            if (data == null)
            {
                data = new TerrainData();
                data.heightmapResolution = HeightResolution; // set before size: it resets it
                data.size = new Vector3(Size, Depth, Size);
                data.alphamapResolution = PaintResolution;
                data.baseMapResolution = 512;
                data.SetDetailResolution(32, 16);
                AssetDatabase.CreateAsset(data, DataPath);
                // Tints keep the pack's textures in the dead, dim palette (GDD 9).
                data.terrainLayers = new[]
                {
                    Layer("Black_Sand", 4f, new Color(0.75f, 0.72f, 0.7f)),
                    Layer("Grass_Dry", 4f, new Color(0.6f, 0.58f, 0.5f)),
                    Layer("Soil_Rocks", 5f, new Color(0.55f, 0.5f, 0.45f)),
                    Layer("Rock", 7f, new Color(0.55f, 0.55f, 0.57f))
                };
                Fill(data, settings);
            }

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(island, false);
            go.transform.localPosition = new Vector3(-Size / 2f, Bottom, -Size / 2f);
            go.isStatic = true;

            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = TerrainMaterial();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 8f;
            terrain.basemapDistance = 150f;
        }

        /// <summary>Writes heights, then paints by height and steepness.</summary>
        static void Fill(TerrainData data, IslandTerrainSettings settings)
        {
            int n = data.heightmapResolution;
            var heights = new float[n, n]; // indexed [z, x]
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                float height = IslandHeight.At(x * Size / (n - 1) - Size / 2f, z * Size / (n - 1) - Size / 2f, settings);
                heights[z, x] = Mathf.Clamp01((height - Bottom) / Depth);
            }
            data.SetHeights(0, 0, heights);

            int p = data.alphamapResolution;
            var paint = new float[p, p, 4];
            for (int z = 0; z < p; z++)
            for (int x = 0; x < p; x++)
            {
                float u = (x + 0.5f) / p, v = (z + 0.5f) / p;
                float height = data.GetInterpolatedHeight(u, v) + Bottom;
                float patch = Mathf.PerlinNoise(u * 22f + 40f, v * 22f + 40f);

                float rock = Mathf.InverseLerp(24f, 36f, data.GetSteepness(u, v));
                rock = Mathf.Max(rock, Mathf.InverseLerp(5.5f, 8.5f, height) * Mathf.InverseLerp(46f, 62f, new Vector2(u - 0.5f, v - 0.5f).magnitude * Size));
                float soil = Mathf.InverseLerp(0.45f, 0.65f, patch) * (1f - rock);
                float grass = Mathf.InverseLerp(0.4f, 2f, height) * (1f - rock - soil);
                paint[z, x, 0] = 1f - rock - soil - grass; // black sand: shore, paths and hollows
                paint[z, x, 1] = grass;
                paint[z, x, 2] = soil;
                paint[z, x, 3] = rock;
            }
            data.SetAlphamaps(0, 0, paint);
            EditorUtility.SetDirty(data);
        }

        /// <summary>Our own layers over the pack's textures: colour only, to stay inside the WebGL size budget.</summary>
        static TerrainLayer Layer(string name, float tile, Color tint)
        {
            string path = $"{LayerFolder}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer != null) return layer;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VendorTextures}{name}_BaseColor.tif");
            if (texture == null) throw new FileNotFoundException("missing terrain texture " + name);
            layer = new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = new Vector2(tile, tile),
                diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f),
                metallic = 0f,
                smoothness = 0f,
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly
            };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        static Material TerrainMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        public static float Sample(TerrainData data, float x, float z) =>
            data.GetInterpolatedHeight(x / Size + 0.5f, z / Size + 0.5f) + Bottom;

        static float DraftHeight(float x, float z, IslandTerrainSettings s) =>
            s.hillHeight * Mathf.InverseLerp(s.hillBaseRadius, s.hillTopRadius, new Vector2(x, z).magnitude);

        // Moves each placed object up or down with the ground under it. Zones are markers on level ground:
        // their children move one by one.
        static void Reseat(Transform island, Func<float, float, float> before, Func<float, float, float> after)
        {
            void Move(Transform item)
            {
                Vector3 at = item.position;
                float change = after(at.x, at.z) - before(at.x, at.z);
                if (Mathf.Abs(change) > 0.01f) item.position = at + Vector3.up * change;
            }

            foreach (Transform child in island)
            {
                if (child.name is "Ground" or "TowerHill" or "Terrain" or "Sea" or "Boundary") continue;
                if (child.name.StartsWith("Zone_") || child.name == IslandDressingBuilder.RootName) foreach (Transform item in child) Move(item);
                else Move(child);
            }
        }

        public static void FitSeaAndWalls(Transform island, IslandTerrainSettings settings)
        {
            var sea = island.Find("Sea");
            if (sea != null) sea.localPosition = new Vector3(0f, settings.seaLevel - sea.localScale.y / 2f, 0f);

            // The ground now dips below zero, so the invisible walls reach further down.
            var boundary = island.Find("Boundary");
            if (boundary == null) return;
            foreach (Transform wall in boundary)
            {
                var box = wall.GetComponent<BoxCollider>();
                wall.localPosition = new Vector3(wall.localPosition.x, 3f, wall.localPosition.z);
                box.size = new Vector3(box.size.x, 16f, box.size.z);
            }
        }

        static void Remove(Transform island, string name)
        {
            var child = island.Find(name);
            if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }
}
