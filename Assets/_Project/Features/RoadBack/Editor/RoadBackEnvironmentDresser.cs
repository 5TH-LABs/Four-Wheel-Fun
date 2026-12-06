using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Builds the sculpted multi-layer PBR Unity Terrain, high-density realistic forest canopy,
    /// layered ferns/bushes/grass/wild plants, photogrammetry mossy boulders/cliffs/deadfall,
    /// utility poles/cables, and volumetric horror fog/spray/rain particle systems so there are
    /// zero plain or empty areas anywhere on the 180m x 110m map.
    /// </summary>
    public static class RoadBackEnvironmentDresser
    {
        private const string TerrainDataPath = "Assets/_Project/Features/RoadBack/Materials/RoadBack_TerrainData.asset";

        private static readonly string[] BushPrefabs =
        {
            "Assets/TerrainSampleAssets/Prefabs/Bush_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Bush_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/BushDry_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/BushDry_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Heather_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Heather_B.prefab"
        };

        private static readonly string[] GroundFoliagePrefabs =
        {
            "Assets/TerrainSampleAssets/Prefabs/Fern_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Fern_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Fern_C.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Grass_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Grass_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Grass_C.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Grass_D.prefab",
            "Assets/TerrainSampleAssets/Prefabs/GrassDry_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/GrassDry_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Plant_A.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Plant_B.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Plant_C.prefab",
            "Assets/TerrainSampleAssets/Prefabs/Plant_D.prefab"
        };

        // Route clearance polylines (centerline + half-width clearance) so trees/boulders NEVER block gameplay paths
        private static readonly (Vector2 a, Vector2 b, float halfWidth)[] RouteCorridors =
        {
            // Hairpin road
            (new Vector2(4,25), new Vector2(29,25), 3.4f),
            (new Vector2(29,25), new Vector2(35,30), 3.4f),
            (new Vector2(35,30), new Vector2(37,39), 3.4f),
            (new Vector2(37,39), new Vector2(32,46), 3.4f),
            (new Vector2(32,46), new Vector2(18,46), 3.4f),
            // Forest spur
            (new Vector2(26,25), new Vector2(31,18), 2.8f),
            (new Vector2(31,18), new Vector2(42,21), 2.8f),
            (new Vector2(42,21), new Vector2(46,32), 2.8f),
            (new Vector2(46,32), new Vector2(45.5f,46), 3.4f),
            (new Vector2(45.5f,46), new Vector2(41,53), 2.8f),
            (new Vector2(41,53), new Vector2(45,57), 2.8f),
            // Camp -> Runoff -> Lookout
            (new Vector2(54,64), new Vector2(60,67), 3.2f),
            (new Vector2(58,66), new Vector2(68,69.3f), 3.0f),
            (new Vector2(65,67.5f), new Vector2(73,68), 3.2f),
            // Bridge & far bank
            (new Vector2(73,68), new Vector2(101,70), 3.2f),
            // Sheltered ledge
            (new Vector2(73,70), new Vector2(76,82), 2.6f),
            (new Vector2(76,82), new Vector2(81,89), 2.6f),
            (new Vector2(81,89), new Vector2(94,89), 2.6f),
            (new Vector2(94,89), new Vector2(98,77), 2.6f),
            (new Vector2(98,77), new Vector2(101,70), 2.6f),
            // Stalker bridge patrol & off-route ramp
            (new Vector2(104,76), new Vector2(96,74), 2.8f),
            (new Vector2(96,74), new Vector2(95,63), 3.0f),
            (new Vector2(95,63), new Vector2(97,59), 2.8f),
            (new Vector2(97,59), new Vector2(104,61), 2.8f),
            (new Vector2(104,61), new Vector2(104,76), 2.8f),
            (new Vector2(104,76), new Vector2(116,77), 2.6f),
            (new Vector2(116,77), new Vector2(125,69), 2.6f),
            (new Vector2(125,69), new Vector2(128.5f,66), 2.6f),
            // Service trail
            (new Vector2(102,68), new Vector2(108,65), 3.0f),
            (new Vector2(108,65), new Vector2(114,61), 3.4f),
            (new Vector2(114,61), new Vector2(122,57), 3.0f),
            (new Vector2(122,57), new Vector2(128.5f,59), 3.0f),
            // Rescue switchback & road
            (new Vector2(153,75), new Vector2(155,64), 3.4f),
            (new Vector2(155,64), new Vector2(150.5f,53), 3.4f),
            (new Vector2(150.5f,53), new Vector2(155,43), 3.4f),
            (new Vector2(155,43), new Vector2(158,38), 3.4f),
            (new Vector2(158,38), new Vector2(182,38), 3.8f)
        };

        // Rectangular pad zones to keep free of tree trunks
        private static readonly Rect[] ClearPads =
        {
            new Rect(17f, 26f, 8f, 6f),     // Wreck car zone
            new Rect(40.5f, 54.5f, 15.5f, 13.5f), // Camp pad
            new Rect(59f, 63.5f, 7f, 7.5f), // Runoff cut & tube
            new Rect(69.5f, 65f, 7.5f, 6f), // Lookout pad
            new Rect(95.5f, 65.5f, 11f, 9f),// Cable shed pad
            new Rect(127.5f, 54.5f, 28.5f, 30.5f), // Station yard pad
            new Rect(81f, 40f, 13f, 42f)    // Ravine river channel
        };

        public static Terrain BuildSculptedTerrain(Transform envRoot)
        {
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, TerrainDataPath);
            }

            const float originX = -20f;
            const float originZ = -20f;
            const float sizeX = 220f;
            const float sizeZ = 150f;
            const float maxHeight = 24f;
            const int res = 257;

            td.heightmapResolution = res;
            td.size = new Vector3(sizeX, maxHeight, sizeZ);

            float[,] heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            {
                float wz = originZ + (iz / (float)(res - 1)) * sizeZ;
                for (int ix = 0; ix < res; ix++)
                {
                    float wx = originX + (ix / (float)(res - 1)) * sizeX;
                    float h = SampleTargetTerrainHeight(wx, wz);
                    heights[iz, ix] = Mathf.Clamp01(h / maxHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // Paint 5-layer realistic PBR TerrainLayers from TerrainSampleAssets
            var layers = LoadTerrainLayers();
            if (layers.Length > 0)
            {
                td.terrainLayers = layers;
                const int alphaRes = 256;
                td.alphamapResolution = alphaRes;
                float[,,] alpha = new float[alphaRes, alphaRes, layers.Length];

                for (int iz = 0; iz < alphaRes; iz++)
                {
                    float wz = originZ + (iz / (float)(alphaRes - 1)) * sizeZ;
                    for (int ix = 0; ix < alphaRes; ix++)
                    {
                        float wx = originX + (ix / (float)(alphaRes - 1)) * sizeX;
                        float normX = ix / (float)(alphaRes - 1);
                        float normZ = iz / (float)(alphaRes - 1);
                        float slope = td.GetSteepness(normX, normZ);
                        float n1 = Mathf.PerlinNoise(wx * 0.055f + 13.7f, wz * 0.055f + 4.1f);
                        float n2 = Mathf.PerlinNoise(wx * 0.14f + 71.2f, wz * 0.14f + 19.3f);

                        float wMud = 0.35f + 0.35f * n1;
                        float wGrass = Mathf.Clamp01((1f - slope / 35f) * (0.45f + 0.45f * n2));
                        float wRock = Mathf.Clamp01((slope - 14f) / 22f);
                        float wSoilRock = 0.25f * (1f - wRock) + (IsNearRoute(wx, wz, 2.2f) ? 0.55f : 0f);
                        float wDryGrass = 0.18f * Mathf.PerlinNoise(wx * 0.09f + 40f, wz * 0.09f + 22f);

                        // Ravine canyon walls & riverbed are rocky/muddy
                        if (wx >= 79f && wx <= 96f && wz >= 35f && wz <= 85f)
                        {
                            wRock += 0.65f;
                            wMud += 0.35f;
                            wGrass *= 0.25f;
                        }

                        float[] raw = { wMud, wGrass, wRock, wSoilRock, wDryGrass };
                        float sum = 0f;
                        for (int k = 0; k < layers.Length; k++) sum += raw[k];
                        if (sum <= 0.0001f) sum = 1f;
                        for (int k = 0; k < layers.Length; k++) alpha[iz, ix, k] = raw[k] / sum;
                    }
                }
                td.SetAlphamaps(0, 0, alpha);
            }

            EditorUtility.SetDirty(td);

            var terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "IslandTerrain";
            terrainGo.transform.SetParent(envRoot);
            terrainGo.transform.position = new Vector3(originX, 0f, originZ);
            terrainGo.isStatic = true;

            var terrain = terrainGo.GetComponent<Terrain>();
            terrain.drawInstanced = true;
            terrain.detailObjectDistance = 85f;
            terrain.treeDistance = 220f;
            return terrain;
        }

        public static void PopulateDenseVegetationAndAtmosphere(Terrain terrain, Transform envRoot, Transform cuesRoot)
        {
            var vegRoot = new GameObject("DenseVegetation").transform;
            vegRoot.SetParent(envRoot);
            var treeRoot = new GameObject("ForestCanopy").transform;
            treeRoot.SetParent(vegRoot);
            var bushRoot = new GameObject("UndergrowthBushes").transform;
            bushRoot.SetParent(vegRoot);
            var groundRoot = new GameObject("FernsAndGrass").transform;
            groundRoot.SetParent(vegRoot);
            var rockRoot = new GameObject("PhotogrammetryBoulders").transform;
            rockRoot.SetParent(envRoot);
            var infraRoot = new GameObject("UtilityInfrastructure").transform;
            infraRoot.SetParent(envRoot);
            var fxRoot = new GameObject("HorrorAtmosphereFX").transform;
            fxRoot.SetParent(cuesRoot);

            var rng = new System.Random(20261205);

            // 2) Dense roadside & ravine bushes + Poly Haven shrubs (~260 bushes hugging every road/trail edge!)
            for (float z = 6f; z <= 104f; z += 4.6f)
            {
                for (float x = 2f; x <= 178f; x += 4.6f)
                {
                    float wx = x + (float)(rng.NextDouble() * 3.4 - 1.7);
                    float wz = z + (float)(rng.NextDouble() * 3.4 - 1.7);

                    if (IsInsideWalkableSurface(wx, wz, 0.45f)) continue;
                    // Keep lookout window unobstructed above waist height
                    if (wx >= 74f && wx <= 96f && wz >= 65.5f && wz <= 70.5f) continue;

                    float groundY = terrain.SampleHeight(new Vector3(wx, 0f, wz));
                    float yaw = (float)(rng.NextDouble() * 360.0);

                    if (rng.NextDouble() < 0.22)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "shrub_04", $"PH_Shrub_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.08f, wz), yaw, (float)(1.1 + rng.NextDouble() * 0.7),
                            bushRoot, true, true, 0.35f);
                    }
                    else
                    {
                        string bushPath = BushPrefabs[rng.Next(BushPrefabs.Length)];
                        float scale = (float)(0.85 + rng.NextDouble() * 0.75);
                        RoadBackAssetPipeline.SpawnPrefabAtGround(
                            bushPath, $"Bush_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY, wz), yaw, scale, bushRoot, true, 0.08f);
                    }
                }
            }

            // 3) High-density ground ferns, wild grass, and forest plants (~580 clusters so NO plain ground exists!)
            for (float z = 10f; z <= 100f; z += 3.1f)
            {
                for (float x = 4f; x <= 176f; x += 3.1f)
                {
                    float wx = x + (float)(rng.NextDouble() * 2.4 - 1.2);
                    float wz = z + (float)(rng.NextDouble() * 2.4 - 1.2);

                    if (IsInsideWalkableSurface(wx, wz, -0.15f)) continue;
                    if (wx >= 81.5f && wx <= 93.5f && wz >= 40f && wz <= 81f) continue; // Ravine water

                    // Concentrate lush ferns & grass especially tightly within 18m of playable routes!
                    if (!IsNearRoute(wx, wz, 16f) && rng.NextDouble() > 0.35) continue;

                    float groundY = terrain.SampleHeight(new Vector3(wx, 0f, wz));
                    float yaw = (float)(rng.NextDouble() * 360.0);
                    double pick = rng.NextDouble();

                    if (pick < 0.12)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "fern_02", $"PH_Fern_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.05f, wz), yaw, (float)(0.65 + rng.NextDouble() * 0.55),
                            groundRoot, true, true, 0.38f);
                    }
                    else if (pick < 0.20)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "grass_medium_01", $"PH_Grass_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.04f, wz), yaw, (float)(0.55 + rng.NextDouble() * 0.45),
                            groundRoot, true, true, 0.32f);
                    }
                    else if (pick < 0.27)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "weed_plant_02", $"PH_Weed_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.04f, wz), yaw, (float)(0.50 + rng.NextDouble() * 0.45),
                            groundRoot, true, true, 0.35f);
                    }
                    else if (pick < 0.33)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "moss_01", $"PH_Moss_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.02f, wz), yaw, (float)(0.28 + rng.NextDouble() * 0.25),
                            groundRoot, true, false, 0.42f);
                    }
                    else if (pick < 0.37)
                    {
                        RoadBackAssetPipeline.SpawnPolyHavenModel(
                            "dry_branches_medium_01", $"PH_Branches_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY - 0.02f, wz), yaw, (float)(0.35 + rng.NextDouble() * 0.35),
                            groundRoot, true, false, 0.35f);
                    }
                    else
                    {
                        string foliagePath = GroundFoliagePrefabs[rng.Next(GroundFoliagePrefabs.Length)];
                        float scale = (float)(0.9 + rng.NextDouble() * 0.85);
                        RoadBackAssetPipeline.SpawnPrefabAtGround(
                            foliagePath, $"Foliage_{Mathf.RoundToInt(wx)}_{Mathf.RoundToInt(wz)}",
                            new Vector3(wx, groundY, wz), yaw, scale, groundRoot, true, 0.05f);
                    }
                }
            }

            // 4) Photogrammetry Mossy Boulders, Roots, Cliff Faces & Fallen Deadwood around key focal areas
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(17.5f, 2f, 31.2f), "rock_moss_set_01", 2.3f, 25f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(19.0f, 2f, 30.8f), "pine_roots", 1.3f, 65f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(23.5f, 2f, 32.0f), "boulder_01", 2.6f, 110f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(38.5f, 2f, 28.0f), "rock_face_01", 3.6f, 210f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(34.5f, 2f, 48.8f), "rock_moss_set_02", 2.8f, 45f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(41.5f, 2.5f, 37.5f), "tree_stump_02", 1.5f, 30f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(43.2f, 2.6f, 41.8f), "root_cluster_01", 1.4f, 15f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(48.8f, 2.6f, 46.5f), "rock_moss_set_01", 2.1f, 165f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(58.5f, 3.0f, 63.2f), "rock_moss_set_02", 1.8f, 80f);
            PlaceHeroRockCluster(rockRoot, terrain, new Vector3(66.5f, 3.0f, 64.2f), "boulder_01", 2.0f, 195f);

            // Ravine canyon rock faces lining West (X=80) & East (X=94.5) cliffs
            for (float z = 44f; z <= 82f; z += 7.5f)
            {
                if (z >= 64f && z <= 72f) continue; // Keep bridge approaches clear
                RoadBackAssetPipeline.SpawnPolyHavenModel("rock_face_01", $"RavineCliffW_{z}",
                    new Vector3(80.2f, 1.0f, z), 90f + (z % 23f), 3.6f, rockRoot, true, false, 0.45f);
                RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_02", $"RavineCliffE_{z}",
                    new Vector3(94.8f, 1.0f, z), -90f + (z % 19f), 3.4f, rockRoot, true, false, 0.45f);
            }

            // Sheltered Ledge sightline rock outcrops & Service Trail cliffside boulders
            RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "LedgeBoulder1", new Vector3(80.8f, 4.3f, 86.2f), 40f, 2.8f, rockRoot, true, false, 0.42f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "LedgeBoulder2", new Vector3(94.2f, 4.3f, 85.8f), 150f, 2.9f, rockRoot, true, false, 0.42f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_02", "TrailBoulder1", new Vector3(106.5f, 4.3f, 61.5f), 25f, 2.4f, rockRoot, true, false, 0.42f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "TrailBoulder2", new Vector3(120.5f, 5.5f, 53.8f), 75f, 2.8f, rockRoot, true, false, 0.42f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_face_01", "RescueRidgeRock1", new Vector3(147.2f, 4.2f, 52.5f), 110f, 3.8f, rockRoot, true, false, 0.42f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "RescueRoadBoulder", new Vector3(163.5f, 2.0f, 42.8f), 35f, 2.6f, rockRoot, true, false, 0.42f);

            // 6) Dynamic Horror Atmosphere Particles (GroundFog, WaterFall spray, Sparks, DustMotes)
            Vector3[] fogPoints =
            {
                new Vector3(24f, 2.1f, 26f),
                new Vector3(35f, 2.1f, 38f),
                new Vector3(45f, 2.7f, 45f),
                new Vector3(62f, 2.8f, 67f),
                new Vector3(87f, 2.0f, 66f),
                new Vector3(87f, 2.0f, 74f),
                new Vector3(114f, 5.1f, 61f),
                new Vector3(136f, 8.1f, 66f),
                new Vector3(164f, 2.1f, 38f)
            };
            for (int i = 0; i < fogPoints.Length; i++)
            {
                RoadBackAssetPipeline.SpawnPrefabAtGround(
                    "Assets/UnityTechnologies/ParticlePack/EffectExamples/Smoke & Steam Effects/Prefabs/GroundFog.prefab",
                    $"GroundFog_{i}", fogPoints[i], i * 45f, 1.35f, fxRoot, true);
            }

            // Water spray at runoff and ravine river
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Legacy Particles/Prefabs/WaterFall.prefab",
                "RunoffSprayFX", new Vector3(62.5f, 2.55f, 65.0f), 0f, 0.45f, fxRoot, true);
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Legacy Particles/Prefabs/WaterFall.prefab",
                "RavineSprayFX", new Vector3(87.5f, 1.2f, 79.0f), 180f, 1.0f, fxRoot, true);

            // Subtle electrical sparks at wreck car & station generator + radio room dust motes
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Misc Effects/Prefabs/ElectricalSparks.prefab",
                "WreckSparksFX", new Vector3(22.1f, 2.65f, 28.4f), 0f, 0.55f, fxRoot, true);
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Misc Effects/Prefabs/ElectricalSparks.prefab",
                "GeneratorSparksFX", new Vector3(132.8f, 9.1f, 60.4f), 0f, 0.55f, fxRoot, true);
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Misc Effects/Prefabs/DustMotesEffect.prefab",
                "RadioRoomDustFX", new Vector3(149f, 9.2f, 77f), 0f, 0.9f, fxRoot, true);
        }

        private static void PlaceHeroRockCluster(Transform parent, Terrain terrain, Vector3 pos, string modelId, float height, float yaw)
        {
            float y = terrain != null ? Mathf.Min(pos.y, terrain.SampleHeight(pos)) : pos.y;
            RoadBackAssetPipeline.SpawnPolyHavenModel(modelId, $"HeroRock_{modelId}_{Mathf.RoundToInt(pos.x)}",
                new Vector3(pos.x, y - 0.15f, pos.z), yaw, height, parent, true, false, 0.44f);
        }

        private static TerrainLayer[] LoadTerrainLayers()
        {
            string[] paths =
            {
                "Assets/TerrainSampleAssets/TerrainLayers/Muddy_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Grass_Soil_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Rock_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Soil_Rocks_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Grass_Dry_TerrainLayer.terrainlayer"
            };
            var list = new List<TerrainLayer>();
            foreach (var p in paths)
            {
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
                if (l != null) list.Add(l);
            }
            return list.ToArray();
        }

        /// <summary>
        /// Smooth continuous heightfield honoring exact blueprint elevations (Y=1.1..8.0)
        /// while rising into dramatic wooded canyon ridges around the outer bounds and hairpin bend.
        /// </summary>
        private static float SampleTargetTerrainHeight(float x, float z)
        {
            // Base elevation gradient across the island from west (2m) -> camp (3m) -> lookout/shed (4m) -> station (8m) -> rescue road (2m)
            float h;
            if (x < 38f)
            {
                h = 1.92f;
            }
            else if (x < 56f)
            {
                h = Mathf.Lerp(1.92f, 2.92f, Mathf.SmoothStep(0f, 1f, (z - 22f) / 36f));
            }
            else if (x < 70f)
            {
                h = Mathf.Lerp(2.92f, 3.92f, Mathf.SmoothStep(0f, 1f, (x - 65f) / 5.5f));
            }
            else if (x < 107f)
            {
                h = z > 80f ? 4.42f : 3.92f;
            }
            else if (x < 128f)
            {
                h = Mathf.Lerp(3.92f, 7.92f, Mathf.SmoothStep(0f, 1f, (x - 106f) / 22f));
            }
            else if (x < 155.5f)
            {
                if (z >= 54f) h = 7.92f;
                else h = Mathf.Lerp(1.92f, 7.92f, Mathf.SmoothStep(0f, 1f, (z - 40f) / 24f));
            }
            else
            {
                h = 1.92f;
            }

            // Carve Runoff water channel (X=60..65, Z=64..70)
            if (x >= 59.5f && x <= 65.5f && z >= 63.5f && z <= 70.5f)
            {
                float dx = Mathf.Clamp01(1f - Mathf.Abs(x - 62.5f) / 3.2f);
                float dz = Mathf.Clamp01(1f - Mathf.Abs(z - 67.0f) / 3.8f);
                h = Mathf.Lerp(h, 2.0f, dx * dz);
            }

            // Carve Deep Ravine canyon (X=81..94, Z=36..82)
            if (x >= 79f && x <= 96f && z >= 34f && z <= 83.5f)
            {
                float dx = Mathf.Clamp01((8.5f - Mathf.Abs(x - 87.5f)) / 2.2f);
                float dz = Mathf.Clamp01((25f - Mathf.Abs(z - 58.5f)) / 3.0f);
                h = Mathf.Lerp(h, 0.75f, dx * dz);
            }

            // Slight dip under far-bank bridge supports (X=94..99, Z=57..65)
            if (x >= 93.5f && x <= 99.5f && z >= 57f && z <= 65.5f)
            {
                h = Mathf.Min(h, 2.92f);
            }

            // Add organic woodland undulations + dramatic perimeter hills ONLY away from playable surfaces
            bool onWalkable = IsInsideWalkableSurface(x, z, 2.2f);
            if (!onWalkable)
            {
                float noise = (Mathf.PerlinNoise(x * 0.045f, z * 0.045f) - 0.35f) * 3.6f
                            + (Mathf.PerlinNoise(x * 0.11f + 31f, z * 0.11f + 17f) - 0.5f) * 1.1f;

                // Hairpin inner mound blocking sight across the road bend
                if (x >= 13f && x <= 29f && z >= 31f && z <= 42f)
                {
                    float mound = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, z), new Vector2(21f, 36.5f)) / 9f);
                    noise += mound * 4.8f;
                }

                // Surrounding outer mountain ridges framing the misty horizon
                float edgeDist = Mathf.Min(Mathf.Min(x + 12f, 192f - x), Mathf.Min(z + 12f, 122f - z));
                float rimBoost = Mathf.Clamp01((18f - edgeDist) / 18f) * 10.5f;

                // Keep lookout -> bridge/shed sightline low
                if (x >= 70f && x <= 106f && z >= 60f && z <= 78f)
                {
                    noise = Mathf.Min(noise, 0.2f);
                    rimBoost = 0f;
                }

                h += Mathf.Max(-0.4f, noise + rimBoost);
            }

            return Mathf.Clamp(h, 0.5f, 23.5f);
        }

        private static bool IsBlockedForTree(float x, float z)
        {
            if (IsInsideWalkableSurface(x, z, 2.4f)) return true;
            // Keep ravine water clear of trees
            if (x >= 80.5f && x <= 94.5f && z >= 38f && z <= 82.5f) return true;
            return false;
        }

        internal static bool IsInsideWalkableSurface(float x, float z, float extraMargin)
        {
            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < ClearPads.Length; i++)
            {
                var r = ClearPads[i];
                if (x >= r.xMin - extraMargin && x <= r.xMax + extraMargin &&
                    z >= r.yMin - extraMargin && z <= r.yMax + extraMargin)
                {
                    return true;
                }
            }

            for (int i = 0; i < RouteCorridors.Length; i++)
            {
                var seg = RouteCorridors[i];
                if (DistanceToSegment(p, seg.a, seg.b) <= seg.halfWidth + extraMargin)
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsNearRoute(float x, float z, float radius)
        {
            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < RouteCorridors.Length; i++)
            {
                var seg = RouteCorridors[i];
                if (DistanceToSegment(p, seg.a, seg.b) <= seg.halfWidth + radius)
                {
                    return true;
                }
            }
            return false;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
