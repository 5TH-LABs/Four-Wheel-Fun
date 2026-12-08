using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// The story opens in a small black-sand cove on the west coast, north of the coast road: the boat hit the
    /// reef, you wake on the sand, the wreck in view, and walk up to the road. This pass shapes the cove into the
    /// terrain, paints it, clears its trees, places the boat, rocks and surf, and moves the start there.
    /// Re-runnable: heights only ever go down, and it replaces its own objects.
    /// Tools > FWF > RoadBack > Build shore cove and start.
    /// </summary>
    public static class RoadBackShoreStart
    {
        const string RootName = "ShoreStart";
        const string RowboatPrefab = "Assets/SyntyStudios/PolygonKnights/Prefabs/Props/SM_Prop_Rowboat_01.prefab";
        const string SandLayer = "Assets/_Project/Features/Island/Terrain/Layers/Black_Sand.terrainlayer";
        const string WetLayer = "Assets/TerrainSampleAssets/TerrainLayers/Tidal_Pools_TerrainLayer.terrainlayer";
        const float SeaLevel = RoadBackStoryPass.SeaLevel;

        // The cove: the map's west edge (x = -20) to just short of the road verge, north of the coast road.
        const float CoveWestX = -20f, CoveEastX = 2f, CoveSouthZ = 31f, CoveNorthZ = 58f, Blend = 6f;
        const float InlandHeight = 2f, OffshoreHeight = -0.6f; // road level down to under the sea at the edge

        // Where you wake: dry sand a few metres above the waterline, facing the reef and the boat.
        static readonly Vector3 WakeXZ = new Vector3(-7f, 0f, 44f);
        const float WakeYaw = 270f;

        [MenuItem("Tools/FWF/RoadBack/Build shore cove and start")]
        public static void Build()
        {
            var terrain = Terrain.activeTerrain;
            var state = UnityEngine.Object.FindAnyObjectByType<RoadBackState>();
            var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            var story = GameObject.Find("FWF_Story");
            if (terrain == null || state == null || player == null || story == null)
                throw new InvalidOperationException("Open RoadBack_Graybox first (terrain, state, player or FWF_Story missing).");

            ShapeCove(terrain);
            PaintCove(terrain);
            int trees = ClearTrees(terrain);
            int hidden = HideDressing();
            int dropped = GroundPlants(terrain);

            var old = story.transform.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform;
            root.SetParent(story.transform, false);
            float waterX = WaterlineX();
            PlaceBoats(terrain, root, waterX);
            PlaceRocks(terrain, root, waterX);
            FenceCove(root);
            PolishStarterArea(terrain, root);
            var surf = new GameObject("Shore surf", typeof(AudioSource), typeof(ShoreSurfAudio));
            surf.transform.SetParent(root, false);
            surf.transform.position = new Vector3(waterX, SeaLevel, WakeXZ.z);

            Vector3 wake = Ground(terrain, WakeXZ);
            Undo.RecordObject(player.transform, "Shore start");
            player.transform.SetPositionAndRotation(wake, Quaternion.Euler(0f, WakeYaw, 0f));
            var so = new SerializedObject(state);
            so.FindProperty("wreckSpawn").vector3Value = wake;
            so.FindProperty("wreckYaw").floatValue = WakeYaw;
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            AssetDatabase.SaveAssets(); // terrain data and the road mesh are assets, not scene data
            Debug.Log($"[ShoreStart] Cove built. Wake {wake}, waterline x {waterX:0.0}, {trees} trees removed, {hidden} dressing objects hidden, {dropped} plants set back on the ground.");
        }

        // 0 outside the cove, 1 inside, smooth over Blend metres so the cove meets the woods without a step.
        static float Weight(float x, float z)
        {
            float wz = Mathf.SmoothStep(0f, 1f, (z - CoveSouthZ) / Blend) * Mathf.SmoothStep(0f, 1f, (CoveNorthZ - z) / Blend);
            float wx = Mathf.SmoothStep(0f, 1f, (CoveEastX - x) / Blend);
            return Mathf.Clamp01(wz * wx);
        }

        // The highway pass left a 3-5 m bank between the road and the cove. A ramp from the road's north verge
        // (road level) down to the beach profile replaces it, so you can walk up from the sand.
        const float RoadVergeZ = 28.7f, RoadLevel = 1.95f, RampEndZ = CoveSouthZ + Blend;

        static float CoveHeight(float x, float z)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RoadVergeZ, RampEndZ, z));
            return Mathf.Min(Mathf.Lerp(RoadLevel, Profile(x), t), RoadLevel);
        }

        static float RampWeight(float x, float z)
        {
            if (z < RoadVergeZ || z > RampEndZ) return 0f;
            return Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, (CoveEastX - x) / Blend));
        }

        static float Profile(float x) =>
            Mathf.Lerp(OffshoreHeight, InlandHeight, Mathf.InverseLerp(CoveWestX, CoveEastX, x));

        static float WaterlineX() => Mathf.Lerp(CoveWestX, CoveEastX, Mathf.InverseLerp(OffshoreHeight, InlandHeight, SeaLevel));

        static void ShapeCove(Terrain terrain)
        {
            var data = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(data, "Shore cove");
            int res = data.heightmapResolution;
            var origin = terrain.transform.position;
            var heights = data.GetHeights(0, 0, res, res);
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = origin.x + xi / (float)(res - 1) * data.size.x;
                float z = origin.z + zi / (float)(res - 1) * data.size.z;
                float w = Weight(x, z);
                float ramp = RampWeight(x, z);
                if (ramp > w) w = ramp;
                if (w <= 0f) continue;
                float target = (CoveHeight(x, z) - origin.y) / data.size.y;
                float lowered = Mathf.Min(heights[zi, xi], Mathf.Max(0f, target));
                heights[zi, xi] = Mathf.Lerp(heights[zi, xi], lowered, w);
            }
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
        }

        static void PaintCove(Terrain terrain)
        {
            var data = terrain.terrainData;
            int sand = EnsureLayer(data, SandLayer);
            int wet = EnsureLayer(data, WetLayer);
            int res = data.alphamapResolution, layers = data.alphamapLayers;
            var origin = terrain.transform.position;
            var maps = data.GetAlphamaps(0, 0, res, res);
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = origin.x + (xi + 0.5f) / res * data.size.x;
                float z = origin.z + (zi + 0.5f) / res * data.size.z;
                float w = Weight(x, z);
                if (w <= 0f) continue;
                float h = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
                float wetness = Mathf.InverseLerp(SeaLevel + 0.5f, SeaLevel - 0.2f, h); // wet at the waterline
                for (int l = 0; l < layers; l++) maps[zi, xi, l] *= 1f - w;
                maps[zi, xi, sand] += w * (1f - wetness);
                maps[zi, xi, wet] += w * wetness;
            }
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
        }

        static int EnsureLayer(TerrainData data, string path)
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null) throw new InvalidOperationException("Missing terrain layer " + path);
            var list = new List<TerrainLayer>(data.terrainLayers);
            int index = list.IndexOf(layer);
            if (index >= 0) return index;
            list.Add(layer);
            data.terrainLayers = list.ToArray();
            return list.Count - 1;
        }

        static bool InCove(Vector3 p, float margin = 0f) =>
            p.x < CoveEastX - 1f + margin && p.z > CoveSouthZ + 1f - margin && p.z < CoveNorthZ - 1f + margin;

        static int ClearTrees(Terrain terrain)
        {
            var data = terrain.terrainData;
            var origin = terrain.transform.position;
            var kept = new List<TreeInstance>();
            int removed = 0;
            foreach (var tree in data.treeInstances)
            {
                var p = Vector3.Scale(tree.position, data.size) + origin;
                if (InCove(p)) removed++;
                else kept.Add(tree);
            }
            if (removed > 0) data.treeInstances = kept.ToArray();
            return removed;
        }

        // Hide (not delete) plants and rocks of the woodland dressing that stand in the cove.
        static int HideDressing()
        {
            var dressing = GameObject.Find("VisualDressing");
            if (dressing == null) return 0;
            int hidden = 0;
            foreach (var renderer in dressing.GetComponentsInChildren<Renderer>())
            {
                var go = PrefabUtility.GetOutermostPrefabInstanceRoot(renderer.gameObject) ?? renderer.gameObject;
                if (!go.activeSelf || go == dressing) continue;
                if (renderer.bounds.size.magnitude > 25f) continue; // never a whole group or a building
                if (!IsPlant(renderer.transform)) continue;          // trees, ferns, grass only: never the road or the rain
                if (!InCove(renderer.bounds.center)) continue;
                Undo.RecordObject(go, "Shore cove");
                go.SetActive(false);
                hidden++;
            }
            return hidden;
        }

        /// <summary>Lists scene objects standing in the cove footprint, grouped by their root, before shaping it.</summary>
        [MenuItem("Tools/FWF/RoadBack/Report cove contents")]
        static void ReportContents()
        {
            var counts = new SortedDictionary<string, int>();
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || !InCove(renderer.bounds.center, Blend)) continue;
                var t = renderer.transform;
                string path = t.root.name + "/" + (t.parent != null && t.parent != t.root ? t.parent.name : t.name);
                counts[path] = counts.TryGetValue(path, out int n) ? n + 1 : 1;
            }
            var sb = new System.Text.StringBuilder("[ShoreStart] In the cove:\n");
            var route = new Bounds(new Vector3(5f, 3f, 38f), new Vector3(50f, 8f, 40f)); // cove to the wreck
            foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>())
                if (c.enabled && c.gameObject.activeInHierarchy && !(c is TerrainCollider) && route.Intersects(c.bounds))
                    sb.Append($"  collider: {c.name} ({c.GetType().Name}{(c.isTrigger ? ", trigger" : "")}) centre {c.bounds.center} size {c.bounds.size}\n");
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>())
                if (renderer.enabled && renderer.gameObject.activeInHierarchy && InCove(renderer.bounds.center, Blend) && !IsPlant(renderer.transform))
                    sb.Append($"  not a plant: {renderer.name} centre {renderer.bounds.center} size {renderer.bounds.size}\n");
            foreach (var kv in counts) sb.Append($"{kv.Value,4}  {kv.Key}\n");
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/FWF/RoadBack/Polish starter shore and wreck")]
        public static void PolishStarterArea()
        {
            var terrain = Terrain.activeTerrain;
            var root = GameObject.Find("FWF_Story/" + RootName)?.transform;
            if (EditorApplication.isPlaying || terrain == null || root == null)
                throw new InvalidOperationException("Open the authored RoadBack starter cove in Edit Mode first.");

            PolishStarterArea(terrain, root);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static void PolishStarterArea(Terrain terrain, Transform root)
        {
            RoadBackScenicHighway.RebuildWestApproach(terrain);
            var old = root.Find("Storm washout");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var washout = new GameObject("Storm washout").transform;
            washout.SetParent(root, false);
            Undo.RegisterCreatedObjectUndo(washout.gameObject, "Storm washout");
            const float x = RoadBackScenicHighway.WestEndX;
            float z = RoadBackScenicHighway.Center(x);
            var wood = RoadBackRoadWorks.Surface("WetPlanks");
            var reflector = RoadBackGroundCover.MaterialAsset("RB_AgedReflector");
            var roadBreak = Ground(terrain, new Vector3(x + .48f, 0f, z));
            RoadBackRoadWorks.Board(washout, "Broken closure rail", roadBreak + new Vector3(0f, .49f, -.75f),
                new Vector3(.12f, .20f, 4.55f), wood, -9f);
            RoadBackRoadWorks.Board(washout, "Fallen closure rail", roadBreak + new Vector3(-.62f, .15f, 1.81f),
                new Vector3(.16f, .17f, 2.16f), wood, 18f);
            foreach (float side in new[] { -1f, 1f })
            {
                var post = Ground(terrain, new Vector3(x + .47f, 0f, z + side * 2.7f));
                RoadBackRoadWorks.Board(washout, "Washout post", post + Vector3.up * .44f,
                    new Vector3(.15f, .88f, .15f), wood);
                RoadBackRoadWorks.Board(washout, "Washout reflector", post + new Vector3(.085f, .70f, 0f),
                    new Vector3(.03f, .14f, .14f), reflector);
                RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "Washed-up stone",
                    Ground(terrain, new Vector3(x - .94f, 0f, z + side * 2.5f)), side * 37f,
                    .64f, washout, true, false, .45f);
            }

            FixStarterPlants(terrain);
            PolishRoadsideDetails();
            RoadBackWreckJeep.SeatExistingWreck();
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        [MenuItem("Tools/FWF/RoadBack/Polish starter roadside details")]
        public static void PolishRoadsideDetails()
        {
            var highway = GameObject.Find("Scenic highway")?.transform;
            if (EditorApplication.isPlaying || highway == null)
                throw new InvalidOperationException("Open RoadBack in Edit Mode first.");

            // The bent guardrail already shows the impact. The old reflector post beside the Jeep
            // has no interaction; disabling its root also removes its collider and attached mesh.
            var crashPost = GameObject.Find("CrookedReflector_Wreck");
            if (crashPost != null)
            {
                Undo.RecordObject(crashPost, "Remove redundant wreck post");
                crashPost.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(crashPost);
            }

            var markers = new List<Transform>();
            foreach (Transform item in highway)
            {
                if (item.name != "Highway delineator" || !item.gameObject.activeInHierarchy) continue;
                var renderer = item.GetComponent<Renderer>();
                if (renderer != null && renderer.enabled) markers.Add(item);
            }

            foreach (Transform cap in highway)
            {
                if (cap.name != "Reflective cap" || !cap.gameObject.activeSelf) continue;
                Vector3 position = cap.position;
                if (markers.Exists(post => Mathf.Abs(post.position.x - position.x) < .05f &&
                    Mathf.Abs(post.position.z - position.z) < .05f)) continue;
                Undo.RecordObject(cap.gameObject, "Remove unsupported reflector");
                cap.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(cap.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(highway.gameObject.scene);
        }

        static bool StarterEdge(Vector3 p) => p.x < 4f && p.z >= 16f && p.z <= 62f;

        static bool HasDryGround(Terrain terrain, Vector3 p) =>
            p.x >= terrain.GetPosition().x && Ground(terrain, p).y > SeaLevel + .12f;

        static bool OnWestAsphalt(Vector3 p) =>
            p.x > RoadBackScenicHighway.WestEndX + 1f && p.x < 4f &&
            Mathf.Abs(p.z - RoadBackScenicHighway.Center(p.x)) < 2.72f;

        static void FixStarterPlants(Terrain terrain)
        {
            var dressing = GameObject.Find("VisualDressing");
            if (dressing != null)
            {
                foreach (var plant in dressing.GetComponentsInChildren<Transform>())
                {
                    if (!plant.gameObject.activeInHierarchy || !StarterEdge(plant.position) ||
                        !NameIsPlant(plant.name) || (plant.parent != null && IsPlant(plant.parent)))
                        continue;
                    if (!HasDryGround(terrain, plant.position) || OnWestAsphalt(plant.position))
                    {
                        Undo.RecordObject(plant.gameObject, "Ground starter vegetation");
                        plant.gameObject.SetActive(false);
                    }
                    else
                    {
                        var grounded = Ground(terrain, plant.position) - Vector3.up * .03f;
                        if (plant.position.y <= grounded.y + .12f) continue;
                        Undo.RecordObject(plant, "Ground starter vegetation");
                        plant.position = grounded;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
                    }
                }
            }

            var grass = UnityEngine.Object.FindAnyObjectByType<RoadBackGrassField>();
            if (grass != null)
            {
                Undo.RecordObject(grass, "Ground starter grass");
                grass.RefitGround(p => !StarterEdge(p) ||
                        (HasDryGround(terrain, p) && !OnWestAsphalt(p)),
                    p => StarterEdge(p) ? Ground(terrain, p).y - .018f : p.y);
                EditorUtility.SetDirty(grass);
            }

            var data = terrain.terrainData;
            var origin = terrain.GetPosition();
            var treeInstances = data.treeInstances;
            var trees = new List<TreeInstance>(treeInstances.Length);
            foreach (var tree in treeInstances)
            {
                var world = Vector3.Scale(tree.position, data.size) + origin;
                if (!StarterEdge(world) || (HasDryGround(terrain, world) && !OnWestAsphalt(world)))
                    trees.Add(tree);
            }
            Undo.RegisterCompleteObjectUndo(data, "Ground starter terrain vegetation");
            if (trees.Count != treeInstances.Length) data.treeInstances = trees.ToArray();

            int width = data.detailWidth, height = data.detailHeight;
            if (width > 0 && height > 0)
            {
                int left = Mathf.Clamp(Mathf.FloorToInt((RoadBackScenicHighway.WestEndX - 8f - origin.x) / data.size.x * width), 0, width - 1);
                int right = Mathf.Clamp(Mathf.CeilToInt((4f - origin.x) / data.size.x * width), left + 1, width);
                int bottom = Mathf.Clamp(Mathf.FloorToInt((16f - origin.z) / data.size.z * height), 0, height - 1);
                int top = Mathf.Clamp(Mathf.CeilToInt((62f - origin.z) / data.size.z * height), bottom + 1, height);
                for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
                {
                    var details = data.GetDetailLayer(left, bottom, right - left, top - bottom, layer);
                    bool changed = false;
                    for (int z = 0; z < top - bottom; z++)
                    for (int x = 0; x < right - left; x++)
                    {
                        if (details[z, x] == 0) continue;
                        var p = origin + new Vector3((left + x + .5f) * data.size.x / width, 0f,
                            (bottom + z + .5f) * data.size.z / height);
                        if (!StarterEdge(p) || (HasDryGround(terrain, p) && !OnWestAsphalt(p))) continue;
                        details[z, x] = 0;
                        changed = true;
                    }
                    if (changed) data.SetDetailLayer(left, bottom, layer, details);
                }
            }
            EditorUtility.SetDirty(data);
            terrain.Flush();
        }

        // The highway pass closed the road west with an invisible bank at x = 3 (BendBankWestEnd). The cove lies west
        // of it and the wreck east, so that wall would trap you on the beach. Turn it off and fence the cove instead:
        // in the shallows to the west (the road out over the sea stays closed), and north and south of the cove.
        static void FenceCove(Transform root)
        {
            var oldBank = GameObject.Find("BendBankWestEnd");
            var oldCollider = oldBank != null ? oldBank.GetComponent<BoxCollider>() : null;
            if (oldCollider != null && oldCollider.enabled)
            {
                Undo.RecordObject(oldCollider, "Shore cove");
                oldCollider.enabled = false;
            }
            var fence = new GameObject("Cove bounds").transform;
            fence.SetParent(root, false);
            Wall(fence, "West (shallows)", new Vector3(-14f, 3f, 39f), new Vector3(1.5f, 8f, 46f));
            Wall(fence, "North", new Vector3(-8.5f, 3f, 61.5f), new Vector3(24f, 8f, 1.5f));
            Wall(fence, "South", new Vector3(-8.5f, 3f, 16.5f), new Vector3(24f, 8f, 1.5f));
        }

        static void Wall(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.GetComponent<BoxCollider>().size = size;
        }

        // Play mode check: walk the real CharacterController from the wake point up to the road and on to the wreck.
        static readonly Vector3[] WalkRoute = { new Vector3(-5f, 0f, 36f), new Vector3(-3f, 0f, 27f), new Vector3(10f, 0f, 25.5f), new Vector3(17f, 0f, 27f) };
        static int walkLeg;
        static float walkLegTime;
        static CharacterController walker;

        [MenuItem("Tools/FWF/RoadBack/Story Debug/Walk shore to wreck (Play mode)")]
        static void WalkShoreToWreck()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            if (!EditorApplication.isPlaying || player == null) { Debug.LogWarning("[ShoreWalk] Enter Play mode first."); return; }
            var state = UnityEngine.Object.FindAnyObjectByType<RoadBackState>();
            state.GetCheckpointSpawn(out Vector3 wake, out _);
            walker = player.GetComponent<CharacterController>();
            walker.enabled = false;
            player.transform.position = wake + Vector3.up * 0.1f;
            walker.enabled = true;
            walkLeg = 0;
            walkLegTime = 0f;
            Debug.Log($"[ShoreWalk] Start at {wake}.");
            // Simulate in fixed steps right now: CharacterController.Move resolves collisions immediately, so the
            // check doesn't depend on the editor ticking (it stalls when Unity loses focus).
            for (int i = 0; i < 6000 && walker != null && walkLeg < WalkRoute.Length; i++)
            {
                if (!WalkTick(0.02f)) break;
            }
        }

        [MenuItem("Tools/FWF/RoadBack/Report route heights")]
        static void ReportRoute()
        {
            var terrain = Terrain.activeTerrain;
            var player = UnityEngine.Object.FindAnyObjectByType<RoadBackPlayerController>();
            var sb = new System.Text.StringBuilder($"[ShoreWalk] player at {player.transform.position}\n");
            for (float x = -10f; x <= 4f; x += 2f)
            {
                sb.Append($"x={x,4:0}: ");
                for (float z = 46f; z >= 24f; z -= 2f) sb.Append($"{Ground(terrain, new Vector3(x, 0f, z)).y,5:0.0}");
                sb.Append('\n');
            }
            sb.Append("(columns z = 46 down to 24, step 2)\n");
            Debug.Log(sb.ToString());
        }

        /// <summary>One step of the walk; false when it has finished (passed or failed).</summary>
        static bool WalkTick(float dt)
        {
            var target = WalkRoute[walkLeg];
            var pos = walker.transform.position;
            var flat = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
            walkLegTime += dt;
            if (flat.magnitude < 1.2f)
            {
                Debug.Log($"[ShoreWalk] Reached waypoint {walkLeg} {target} at {pos} after {walkLegTime:0.0}s.");
                walkLeg++;
                walkLegTime = 0f;
                if (walkLeg >= WalkRoute.Length) { Debug.Log("[ShoreWalk] PASS: shore to wreck is walkable."); return false; }
                return true;
            }
            if (walkLegTime > 15f)
            {
                Debug.LogWarning($"[ShoreWalk] FAIL: stuck at {pos} heading for waypoint {walkLeg} {target}.");
                return false;
            }
            walker.Move(flat.normalized * 4f * dt + Vector3.down * 4f * dt);
            return true;
        }

        // Plants left standing where the cove or its ramp lowered the ground would float: set them back down on it.
        static int GroundPlants(Terrain terrain)
        {
            var dressing = GameObject.Find("VisualDressing");
            if (dressing == null) return 0;
            int dropped = 0;
            foreach (var t in dressing.GetComponentsInChildren<Transform>())
            {
                if (!NameIsPlant(t.name) || (t.parent != null && IsPlant(t.parent)) || !IsPlant(t)) continue; // top-most plant only
                var p = t.position;
                if (Weight(p.x, p.z) <= 0f && RampWeight(p.x, p.z) <= 0f) continue;
                float ground = Ground(terrain, p).y;
                if (p.y <= ground + 0.1f) continue;
                Undo.RecordObject(t, "Shore cove");
                t.position = new Vector3(p.x, ground - 0.05f, p.z);
                dropped++;
            }
            return dropped;
        }

        static bool NameIsPlant(string name)
        {
            foreach (var n in PlantNames)
                if (name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Headless: -executeMethod FWF.RoadBack.EditorTools.RoadBackShoreStart.BuildHeadless</summary>
        public static void BuildHeadless()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/RoadBack_Graybox.unity", OpenSceneMode.Single);
            Build();
            EditorSceneManager.SaveScene(scene);
        }

        static readonly string[] PlantNames = { "Ash", "Birch", "Chestnut", "Spruce", "fern", "grass", "Leaves", "Bush", "Undergrowth" };

        static bool IsPlant(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                if (t.name.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("rain", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                foreach (var n in PlantNames)
                    if (t.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        static void PlaceBoats(Terrain terrain, Transform root, float waterX)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RowboatPrefab);
            if (prefab == null) return;
            // The boat that hit the reef: rolled on its side, half under water, a little offshore.
            Spawn(prefab, root, "Wrecked boat (reef)", new Vector3(waterX - 5f, SeaLevel - 0.3f, WakeXZ.z + 1.5f), Quaternion.Euler(10f, 200f, 40f), 1f);
            // A broken hull washed up on the sand, upside down, close to where you wake.
            var beached = Ground(terrain, new Vector3(waterX + 2.5f, 0f, WakeXZ.z - 4f)) + Vector3.up * 0.2f;
            Spawn(prefab, root, "Wrecked boat (beached)", beached, Quaternion.Euler(0f, 130f, 176f), 0.8f);
        }

        static void PlaceRocks(Terrain terrain, Transform root, float waterX)
        {
            var rocks = new GameObject("Shore rocks").transform;
            rocks.SetParent(root, false);
            // On the two arms of the cove, never between the wake point and the boat.
            var spots = new[] { (-4f, 11f, 1.6f), (-7f, -8f, 1.2f), (2f, 12f, 1.0f), (1f, -10f, 1.4f), (-9f, 8f, 0.8f), (-12f, -5f, 0.9f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var (dx, dz, size) = spots[i];
                var pos = Ground(terrain, new Vector3(waterX + dx, 0f, WakeXZ.z + dz));
                // Single boulders: the rock_moss sets are spread-out groups that crowd a small cove.
                RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", $"ShoreRock_{i}", pos, i * 67f, size, rocks, true, false, 0.45f); // shared material: keep its smoothness
            }
        }

        static GameObject Spawn(GameObject prefab, Transform parent, string name, Vector3 position, Quaternion rotation, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static Vector3 Ground(Terrain terrain, Vector3 p) =>
            new Vector3(p.x, terrain.SampleHeight(p) + terrain.transform.position.y, p.z);

        /// <summary>Renders the cove from a few fixed viewpoints to Temp/shore_*.png (edit mode, no Play needed).</summary>
        [MenuItem("Tools/FWF/RoadBack/Capture shore views")]
        static void CaptureViews()
        {
            var state = UnityEngine.Object.FindAnyObjectByType<RoadBackState>();
            state.GetCheckpointSpawn(out Vector3 wake, out _);
            Vector3 eye = wake + Vector3.up * 1.6f;
            var views = new (string, Vector3, Vector3)[]
            {
                ("sea", eye, new Vector3(8f, 270f, 0f)),
                ("road", eye, new Vector3(2f, 150f, 0f)),
                ("aerial", wake + new Vector3(16f, 20f, 0f), new Vector3(45f, 270f, 0f)),
            };
            var main = Camera.main;
            var go = new GameObject("ShoreCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 70f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            foreach (var (name, pos, euler) in views)
            {
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                System.IO.File.WriteAllBytes($"Temp/shore_{name}.png", tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[ShoreStart] Captured Temp/shore_sea.png, shore_road.png, shore_aerial.png");
        }
    }
}
