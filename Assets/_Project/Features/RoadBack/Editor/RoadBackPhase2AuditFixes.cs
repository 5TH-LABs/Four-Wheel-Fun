using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Re-runnable, non-destructive Phase 2 visual & grounding fixes for The Road Back:
    /// - C4: Exact asphalt + 0.5m shoulder mask clearing across all 5 vegetation systems
    /// - C7: Un-impale crash coupe hood reflector post & ground floating dashboard clipboard
    /// - C10: Ground floating Scenic highway trees, bury steep-bank trunks, fix road-overhanging/floating boulders
    /// - L2/L3/L4: Clamp Ash3_LOD3 billboard pop, serialize crimson tower beacon, murky dark RavineWater material
    /// - M2: Wire epilepsy-safe RoadBackHorrorLightFX onto key beacons, interiors, and bulkheads
    /// </summary>
    public static class RoadBackPhase2AuditFixes
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        private const string RavineWaterMatPath = "Assets/_Project/Features/RoadBack/Materials/RB_RavineWater.mat";

        private const float GridMinX = -120f;
        private const float GridMaxX = 220f;
        private const float GridMinZ = -30f;
        private const float GridMaxZ = 130f;
        private const float CellSize = 0.25f;

        [MenuItem("Tools/FWF/RoadBack/Phase 2/Run All Non-Blender Audit Fixes (C4, C7, C10, L2-L4, M2)")]
        public static void RunAll()
        {
            if (!EnsureSceneOpen(out Scene scene)) return;

            var roadMask = BuildRoadMask(out int gw, out int gh);
            int c4Removed = FixC4_ClearRoadVegetation(roadMask, gw, gh);
            int c7Fixed = FixC7_CrashSiteProps();
            int c10Fixed = FixC10_GroundTreesAndBoulders(roadMask, gw, gh);
            int c10bFixed = FixC10b_BridgeBouldersAndUTurnRocks();
            int lFixed = FixL2L3L4_Polish();
            int m2Wired = FixM2_WireHorrorLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[RoadBack Phase2] Complete: C4_vegCleared={c4Removed}, C7_crashFixed={c7Fixed}, C10_grounded={c10Fixed + c10bFixed}, L2L3L4_polished={lFixed}, M2_horrorLights={m2Wired}");
        }

        private static bool EnsureSceneOpen(out Scene scene)
        {
            scene = SceneManager.GetActiveScene();
            if (scene.path == ScenePath) return true;
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[RoadBack Phase2] Scene not found: {ScenePath}");
                return false;
            }
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return scene.isLoaded;
        }

        // =========================================================================
        // Exact 2D Road Asphalt + Shoulder Mask (0.25m resolution, +0.50m dilation)
        // =========================================================================
        private static bool[] BuildRoadMask(out int gw, out int gh)
        {
            gw = Mathf.CeilToInt((GridMaxX - GridMinX) / CellSize);
            gh = Mathf.CeilToInt((GridMaxZ - GridMinZ) / CellSize);
            var raw = new bool[gw * gh];

            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (mr == null || !mr.enabled) continue;
                if (!IsAsphaltRoadRenderer(mr)) continue;

                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh != null && mesh.isReadable)
                {
                    RasterizeMeshXZ(mesh, mr.transform.localToWorldMatrix, raw, gw, gh);
                }
                else
                {
                    var bc = mr.GetComponent<BoxCollider>();
                    if (bc != null) RasterizeBoxColliderXZ(bc, raw, gw, gh);
                    else RasterizeBoundsXZ(mr.bounds, raw, gw, gh);
                }
            }

            // Also include NavWalkable asphalt road colliders (HairpinRoad_Seg/Node, RescueRoad, RescueSwitchbackDescent)
            var navWalkable = GameObject.Find("NavWalkable");
            if (navWalkable != null)
            {
                foreach (var bc in navWalkable.GetComponentsInChildren<BoxCollider>(false))
                {
                    if (bc == null) continue;
                    string n = bc.name;
                    if (n.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Descent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Hairpin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Spur", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        RasterizeBoxColliderXZ(bc, raw, gw, gh);
                    }
                }
            }

            // Dilate by 2 cells (+0.50m shoulder margin) so grass never creeps over asphalt edges
            var dilated = new bool[gw * gh];
            const int r = 2;
            for (int z = 0; z < gh; z++)
            {
                for (int x = 0; x < gw; x++)
                {
                    if (!raw[z * gw + x]) continue;
                    int z0 = Mathf.Max(0, z - r), z1 = Mathf.Min(gh - 1, z + r);
                    int x0 = Mathf.Max(0, x - r), x1 = Mathf.Min(gw - 1, x + r);
                    for (int nz = z0; nz <= z1; nz++)
                        for (int nx = x0; nx <= x1; nx++)
                            dilated[nz * gw + nx] = true;
                }
            }
            return dilated;
        }

        private static bool IsAsphaltRoadRenderer(MeshRenderer mr)
        {
            string n = mr.name;
            if (n.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Barrier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Reflector", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Foliage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sign", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Scuff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Debris", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            string mat = mr.sharedMaterial != null ? mr.sharedMaterial.name : string.Empty;
            if (mat.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mat.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return n == "HairpinRoad Surface"
                || n == "West approach"
                || n == "Old through road"
                || n == "RescueRoad"
                || n.StartsWith("HairpinRoad_", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("RescueSwitchbackDescent", StringComparison.OrdinalIgnoreCase)
                || n.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RasterizeMeshXZ(Mesh mesh, Matrix4x4 l2w, bool[] grid, int gw, int gh)
        {
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var worldXZ = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = l2w.MultiplyPoint3x4(verts[i]);
                worldXZ[i] = new Vector2(w.x, w.z);
            }

            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector2 a = worldXZ[tris[i]];
                Vector2 b = worldXZ[tris[i + 1]];
                Vector2 c = worldXZ[tris[i + 2]];

                float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                float minZ = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                float maxZ = Mathf.Max(a.y, Mathf.Max(b.y, c.y));

                int x0 = Mathf.Clamp(Mathf.FloorToInt((minX - GridMinX) / CellSize), 0, gw - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX - GridMinX) / CellSize), 0, gw - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((minZ - GridMinZ) / CellSize), 0, gh - 1);
                int z1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - GridMinZ) / CellSize), 0, gh - 1);

                for (int gz = z0; gz <= z1; gz++)
                {
                    float wz = GridMinZ + (gz + 0.5f) * CellSize;
                    for (int gx = x0; gx <= x1; gx++)
                    {
                        if (grid[gz * gw + gx]) continue;
                        float wx = GridMinX + (gx + 0.5f) * CellSize;
                        if (PointInTriangle2D(new Vector2(wx, wz), a, b, c))
                            grid[gz * gw + gx] = true;
                    }
                }
            }
        }

        private static bool PointInTriangle2D(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static void RasterizeBoxColliderXZ(BoxCollider bc, bool[] grid, int gw, int gh)
        {
            Bounds b = bc.bounds;
            Matrix4x4 inv = bc.transform.worldToLocalMatrix;
            Vector3 center = bc.center;
            Vector3 half = bc.size * 0.5f;

            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - GridMinX) / CellSize), 0, gw - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - GridMinX) / CellSize), 0, gw - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - GridMinZ) / CellSize), 0, gh - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z - GridMinZ) / CellSize), 0, gh - 1);

            for (int gz = z0; gz <= z1; gz++)
            {
                float wz = GridMinZ + (gz + 0.5f) * CellSize;
                for (int gx = x0; gx <= x1; gx++)
                {
                    if (grid[gz * gw + gx]) continue;
                    float wx = GridMinX + (gx + 0.5f) * CellSize;
                    Vector3 local = inv.MultiplyPoint3x4(new Vector3(wx, b.center.y, wz)) - center;
                    if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z)
                        grid[gz * gw + gx] = true;
                }
            }
        }

        private static void RasterizeBoundsXZ(Bounds b, bool[] grid, int gw, int gh)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - GridMinX) / CellSize), 0, gw - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - GridMinX) / CellSize), 0, gw - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - GridMinZ) / CellSize), 0, gh - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z - GridMinZ) / CellSize), 0, gh - 1);
            for (int gz = z0; gz <= z1; gz++)
                for (int gx = x0; gx <= x1; gx++)
                    grid[gz * gw + gx] = true;
        }

        private static bool IsOnRoad(bool[] mask, int gw, int gh, float x, float z)
        {
            int gx = Mathf.FloorToInt((x - GridMinX) / CellSize);
            int gz = Mathf.FloorToInt((z - GridMinZ) / CellSize);
            if (gx < 0 || gx >= gw || gz < 0 || gz >= gh) return false;
            return mask[gz * gw + gx];
        }

        // =========================================================================
        // C4: Clear ALL 5 Vegetation Systems From Asphalt Roads + Shoulders
        // =========================================================================
        private static int FixC4_ClearRoadVegetation(bool[] roadMask, int gw, int gh)
        {
            int totalCleared = 0;

            // 1. RoadBackGrassField custom instanced grass
            foreach (var grassField in UnityEngine.Object.FindObjectsByType<RoadBackGrassField>(FindObjectsInactive.Include))
            {
                int removed = 0;
                grassField.RefitGround(
                    plant =>
                    {
                        if (IsOnRoad(roadMask, gw, gh, plant.x, plant.z))
                        {
                            removed++;
                            return false;
                        }
                        return true;
                    },
                    plant => plant.y);
                EditorUtility.SetDirty(grassField);
                totalCleared += removed;
                Debug.Log($"[RoadBack Phase2][C4] RoadBackGrassField cleared {removed} road-intruding tufts.");
            }

            // 2. TerrainData detail layers (Grass_B, Grass_C, Fern_A, etc.)
            var terrain = Terrain.activeTerrain ?? UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain != null && terrain.terrainData != null)
            {
                var td = terrain.terrainData;
                Vector3 origin = terrain.GetPosition();
                int dw = td.detailWidth;
                int dh = td.detailHeight;
                int detailCleared = 0;

                for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
                {
                    int[,] map = td.GetDetailLayer(0, 0, dw, dh, layer);
                    bool layerDirty = false;
                    for (int dz = 0; dz < dh; dz++)
                    {
                        float wz = origin.z + ((dz + 0.5f) / dh) * td.size.z;
                        for (int dx = 0; dx < dw; dx++)
                        {
                            if (map[dz, dx] == 0) continue;
                            float wx = origin.x + ((dx + 0.5f) / dw) * td.size.x;
                            if (IsOnRoad(roadMask, gw, gh, wx, wz))
                            {
                                map[dz, dx] = 0;
                                layerDirty = true;
                                detailCleared++;
                            }
                        }
                    }
                    if (layerDirty) td.SetDetailLayer(0, 0, layer, map);
                }

                if (detailCleared > 0) EditorUtility.SetDirty(td);
                totalCleared += detailCleared;
                Debug.Log($"[RoadBack Phase2][C4] TerrainData details cleared {detailCleared} road-intruding cells.");
            }

            // 3, 4, 5. Fern and sedge banks, UndergrowthBushes, FernsAndGrass
            foreach (string containerName in new[] { "Fern and sedge banks", "UndergrowthBushes", "FernsAndGrass" })
            {
                var root = GameObject.Find(containerName);
                if (root == null) continue;
                int removed = 0;
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var child = root.transform.GetChild(i);
                    if (!child.gameObject.activeSelf) continue;
                    Vector3 p = child.position;
                    if (IsOnRoad(roadMask, gw, gh, p.x, p.z))
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                        removed++;
                    }
                }
                totalCleared += removed;
                Debug.Log($"[RoadBack Phase2][C4] {containerName} cleared {removed} road-intruding props.");
            }

            return totalCleared;
        }

        // =========================================================================
        // C7: Un-Impale Crash Coupe Hood & Ground Floating Dashboard Clipboard
        // =========================================================================
        private static int FixC7_CrashSiteProps()
        {
            int fixedCount = 0;
            var terrain = Terrain.activeTerrain ?? UnityEngine.Object.FindAnyObjectByType<Terrain>();

            // Move CrookedReflector_Wreck and its attached visual post off the coupe hood onto the roadside verge
            Vector3 vergePos = new Vector3(21.15f, 2.02f, 28.55f);
            if (terrain != null)
            {
                vergePos.y = terrain.SampleHeight(vergePos) + terrain.GetPosition().y;
            }

            var reflectorRoot = GameObject.Find("CrookedReflector_Wreck");
            if (reflectorRoot != null)
            {
                reflectorRoot.transform.position = new Vector3(vergePos.x, vergePos.y + 0.56f, vergePos.z);
                EditorUtility.SetDirty(reflectorRoot.transform);
                fixedCount++;
            }

            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name == "Prop_Crooked_Reflector_Post" && t.position.x > 22f && t.position.x < 25f && t.position.z > 25.5f && t.position.z < 28f)
                {
                    t.position = new Vector3(vergePos.x, vergePos.y - 0.04f, vergePos.z);
                    EditorUtility.SetDirty(t);
                    fixedCount++;
                }
            }

            // Ground RoadClue_DeliverySlip + attached Dashboard clipboard + green pencil solidly FLAT on the coupe's front hood
            Vector3 hoodSeat = new Vector3(23.18f, 2.87f, 26.62f);
            Quaternion hoodFlatRot = Quaternion.Euler(4f, 292f, 0f);

            var slip = GameObject.Find("RoadClue_DeliverySlip");
            if (slip != null)
            {
                slip.transform.SetPositionAndRotation(hoodSeat, hoodFlatRot);
                EditorUtility.SetDirty(slip.transform);
                fixedCount++;
            }

            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name == "Dashboard clipboard")
                {
                    // Pick whichever Euler pitch lays the clipboard flattest (smallest vertical bounds.size.y)
                    Quaternion bestRot = hoodFlatRot;
                    float bestH = float.MaxValue;
                    var rend = t.GetComponentInChildren<Renderer>();
                    foreach (float rx in new[] { 0f, 90f, 180f, 270f })
                    {
                        var candidate = Quaternion.Euler(rx, 292f, 0f);
                        t.SetPositionAndRotation(hoodSeat, candidate);
                        float h = rend != null ? rend.bounds.size.y : 0f;
                        if (h < bestH) { bestH = h; bestRot = candidate; }
                    }
                    t.SetPositionAndRotation(hoodSeat, bestRot);
                    EditorUtility.SetDirty(t);
                    fixedCount++;
                }
                else if (t.name == "Prop_Delivery_Clipboard" && t.parent != null && t.parent.name == "Prop_Delivery_Clipboard")
                {
                    t.SetPositionAndRotation(hoodSeat, hoodFlatRot);
                    EditorUtility.SetDirty(t);
                    fixedCount++;
                }
                else if (t.name == "Prop_Green_Pencil" && t.parent != null && t.parent.name == "Prop_Green_Pencil")
                {
                    t.SetPositionAndRotation(hoodSeat + new Vector3(0.10f, 0.02f, -0.04f), Quaternion.Euler(0f, 315f, 0f));
                    EditorUtility.SetDirty(t);
                    fixedCount++;
                }
            }

            Debug.Log($"[RoadBack Phase2][C7] Crash site post moved to verge {vergePos:F2}; clipboard seated on hood {hoodSeat:F2} ({fixedCount} transforms updated).");
            return fixedCount;
        }

        // =========================================================================
        // C10: Ground 36 Highway Trees, Steep-Bank Trunks & Road-Overhanging/Floating Boulders
        // =========================================================================
        private static int FixC10_GroundTreesAndBoulders(bool[] roadMask, int gw, int gh)
        {
            int groundedCount = 0;
            var terrain = Terrain.activeTerrain ?? UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain == null) return 0;

            Vector3 tOrigin = terrain.GetPosition();
            Vector3 tSize = terrain.terrainData.size;

            bool InsideTerrain(float x, float z) =>
                x >= tOrigin.x + 0.5f && x <= tOrigin.x + tSize.x - 0.5f &&
                z >= tOrigin.z + 0.5f && z <= tOrigin.z + tSize.z - 0.5f;

            float SampleMinGroundY(Vector3 pos, float radius, out float slopeDelta)
            {
                float c = terrain.SampleHeight(pos) + tOrigin.y;
                float n = terrain.SampleHeight(pos + new Vector3(0f, 0f, radius)) + tOrigin.y;
                float s = terrain.SampleHeight(pos + new Vector3(0f, 0f, -radius)) + tOrigin.y;
                float e = terrain.SampleHeight(pos + new Vector3(radius, 0f, 0f)) + tOrigin.y;
                float w = terrain.SampleHeight(pos + new Vector3(-radius, 0f, 0f)) + tOrigin.y;
                float minY = Mathf.Min(c, Mathf.Min(Mathf.Min(n, s), Mathf.Min(e, w)));
                float maxY = Mathf.Max(c, Mathf.Max(Mathf.Max(n, s), Mathf.Max(e, w)));
                slopeDelta = maxY - minY;
                return minY;
            }

            // 1. Ground all 36 Scenic highway trees (on-terrain via 4-point terrain min; off-terrain via road verge raycast/clamping)
            var scenic = GameObject.Find("Scenic highway");
            if (scenic != null)
            {
                foreach (var lg in scenic.GetComponentsInChildren<LODGroup>(false))
                {
                    Vector3 p = lg.transform.position;
                    float targetY;
                    if (InsideTerrain(p.x, p.z))
                    {
                        float minY = SampleMinGroundY(p, 0.55f, out float slope);
                        targetY = minY - (slope > 0.35f ? 0.55f : 0.32f);
                    }
                    else
                    {
                        // Off-terrain West highway vista trees: clamp to nearest terrain edge height minus embedment
                        float clampedX = Mathf.Clamp(p.x, tOrigin.x + 0.5f, tOrigin.x + tSize.x - 0.5f);
                        float clampedZ = Mathf.Clamp(p.z, tOrigin.z + 0.5f, tOrigin.z + tSize.z - 0.5f);
                        float edgeY = terrain.SampleHeight(new Vector3(clampedX, 0f, clampedZ)) + tOrigin.y;
                        targetY = edgeY - 0.38f;
                    }

                    if (p.y > targetY + 0.08f)
                    {
                        lg.transform.position = new Vector3(p.x, targetY, p.z);
                        EditorUtility.SetDirty(lg.transform);
                        groundedCount++;
                    }
                }
            }

            // 2. Canopy steep-bank trunks & razor-lip Spruce 2 beside Cable Shed
            var canopy = GameObject.Find("Canopy");
            if (canopy != null)
            {
                foreach (var lg in canopy.GetComponentsInChildren<LODGroup>(false))
                {
                    Vector3 p = lg.transform.position;
                    if (lg.name == "Spruce 2" && Vector3.Distance(p, new Vector3(101.41f, 3.74f, 79.45f)) < 3f)
                    {
                        // Move off the steep ravine lip onto firmer ground behind Cable Shed
                        p = new Vector3(100.3f, p.y, 80.7f);
                        float lipMinY = SampleMinGroundY(p, 0.65f, out _);
                        lg.transform.position = new Vector3(p.x, lipMinY - 0.65f, p.z);
                        EditorUtility.SetDirty(lg.transform);
                        groundedCount++;
                        continue;
                    }

                    if (!InsideTerrain(p.x, p.z)) continue;
                    float minY = SampleMinGroundY(p, 0.60f, out float slope);
                    float desiredY = minY - (slope > 0.35f ? 0.60f : 0.28f);
                    if (p.y > desiredY + 0.14f)
                    {
                        lg.transform.position = new Vector3(p.x, desiredY, p.z);
                        EditorUtility.SetDirty(lg.transform);
                        groundedCount++;
                    }
                }
            }

            // 3. Relocate road-overhanging Old Through Road boulders & ground any floating boulders
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                string n = t.name;
                bool isRock = n.IndexOf("rock_face_01", StringComparison.OrdinalIgnoreCase) >= 0
                           || n.IndexOf("rock_moss_set_02", StringComparison.OrdinalIgnoreCase) >= 0
                           || n.IndexOf("rock_moss_set_01", StringComparison.OrdinalIgnoreCase) >= 0
                           || n.StartsWith("HeroRock_", StringComparison.OrdinalIgnoreCase);
                if (!isRock) continue;
                // Only adjust top-level rock objects (skip LOD child meshes)
                if (t.parent != null && (t.parent.name.StartsWith("HeroRock_", StringComparison.OrdinalIgnoreCase)
                                      || t.parent.GetComponent<LODGroup>() != null))
                    continue;

                Vector3 p = t.position;

                // Specific audit C10 boulder overhanging Old Through Road asphalt at (38.5, 28.0) / (39.2, 29.4)
                if (p.x > 37.5f && p.x < 40.2f && p.z > 27.0f && p.z < 30.2f && IsOnRoad(roadMask, gw, gh, p.x - 0.5f, p.z))
                {
                    p.x += 1.65f;
                    p.z += 0.45f;
                    t.position = p;
                    EditorUtility.SetDirty(t);
                    groundedCount++;
                }

                if (!InsideTerrain(p.x, p.z)) continue;
                var renderers = t.GetComponentsInChildren<MeshRenderer>(false);
                if (renderers.Length == 0) continue;

                float lowestY = float.MaxValue;
                foreach (var r in renderers)
                {
                    if (r.bounds.min.y < lowestY) lowestY = r.bounds.min.y;
                }

                float minGroundY = SampleMinGroundY(p, 0.75f, out _);
                if (lowestY > minGroundY - 0.08f)
                {
                    float drop = lowestY - (minGroundY - 0.28f);
                    t.position = new Vector3(p.x, p.y - drop, p.z);
                    EditorUtility.SetDirty(t);
                    groundedCount++;
                }
            }

            Debug.Log($"[RoadBack Phase2][C10] Grounded/relocated {groundedCount} trees & boulders.");
            return groundedCount;
        }

        // =========================================================================
        // C10b: Fix Floating Ravine/Bridge Boulders & Overlapping First U-Turn Rock
        // =========================================================================
        private static int FixC10b_BridgeBouldersAndUTurnRocks()
        {
            int count = 0;
            var terrain = Terrain.activeTerrain ?? UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain == null) return 0;
            Vector3 tOrig = terrain.GetPosition();

            float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + tOrig.y;

            // 1. First U-turn: keep TreeFunnelWestExt strictly east of the U-turn asphalt (X >= 39.8) so it never
            //    creates an invisible wall across HairpinRoad_Seg_3 (X 29.8..39.2), while reinforcing the bank seam.
            var westExt = GameObject.Find("TreeFunnelWestExt");
            if (westExt != null)
            {
                westExt.transform.position = new Vector3(41.3f, 3.4f, 43.0f);
                westExt.transform.rotation = Quaternion.identity;
                westExt.transform.localScale = Vector3.one;
                var bc = westExt.GetComponent<BoxCollider>();
                if (bc != null)
                {
                    bc.center = Vector3.zero;
                    bc.size = new Vector3(3.0f, 3.8f, 2.4f);
                    EditorUtility.SetDirty(bc);
                }
                EditorUtility.SetDirty(westExt.transform);
                count++;
            }

            //    Remove giant road-clipping / overlapping FallenTreeFlankBoulder_5 (TreeFunnelWestExt + BendBankOuterEast keep flank sealed)
            //    and neatly scale/bury FallenTreeFlankBoulder_4 + ground HeroRock_rock_moss_set_02_34 cleanly off asphalt.
            var flank5 = GameObject.Find("FallenTreeFlankBoulder_5");
            if (flank5 != null && flank5.activeSelf)
            {
                flank5.SetActive(false);
                EditorUtility.SetDirty(flank5);
                count++;
            }

            var flank4 = GameObject.Find("FallenTreeFlankBoulder_4");
            if (flank4 != null)
            {
                flank4.transform.localScale = new Vector3(1.55f, 1.45f, 1.55f);
                Vector3 fp = new Vector3(41.1f, GroundY(41.1f, 43.2f) - 0.55f, 43.2f);
                flank4.transform.position = fp;
                EditorUtility.SetDirty(flank4.transform);
                count++;
            }

            var uturnRock = GameObject.Find("HeroRock_rock_moss_set_02_34");
            if (uturnRock != null)
            {
                foreach (Transform child in uturnRock.transform)
                {
                    if (child.name == "rock_moss_set_02_rock11")
                    {
                        var r = child.GetComponent<Renderer>();
                        Vector3 cp = child.position;
                        // Nudge cleanly off the U-turn asphalt shoulder onto the grass berm and embed firmly
                        if (cp.x < 37.6f) cp.x = 37.8f;
                        child.position = cp;
                        if (r != null)
                        {
                            float minG = Mathf.Min(
                                GroundY(r.bounds.min.x, r.bounds.min.z),
                                Mathf.Min(GroundY(r.bounds.max.x, r.bounds.min.z),
                                Mathf.Min(GroundY(r.bounds.min.x, r.bounds.max.z),
                                          GroundY(r.bounds.max.x, r.bounds.max.z))));
                            float drop = r.bounds.min.y - (minG - 0.35f);
                            if (drop > 0.02f) child.position = new Vector3(cp.x, cp.y - drop, cp.z);
                        }
                        EditorUtility.SetDirty(child);
                        count++;
                    }
                }
            }

            // 2. Ground ALL floating ravine & bridge boulders (RavineCliffW/E, Woodland Art rock07, Single bridge cover stone, TrailBoulder1, FarBankCoverRock)
            var processed = new HashSet<Transform>();
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (mr == null || !mr.enabled) continue;
                Vector3 c = mr.bounds.center;
                if (c.x < 72f || c.x > 106f || c.z < 44f || c.z > 88f) continue;

                string n = mr.name;
                string pn = mr.transform.parent != null ? mr.transform.parent.name : string.Empty;
                string gpn = (mr.transform.parent != null && mr.transform.parent.parent != null)
                    ? mr.transform.parent.parent.name : string.Empty;

                bool isRavineBoulder =
                    n.StartsWith("RavineCliff", StringComparison.OrdinalIgnoreCase) ||
                    pn.StartsWith("RavineCliff", StringComparison.OrdinalIgnoreCase) ||
                    n == "Single bridge cover stone" ||
                    pn.StartsWith("TrailBoulder", StringComparison.OrdinalIgnoreCase) ||
                    pn == "FarBankCoverRock" ||
                    (pn == "rock_moss_set_02_rock07" && gpn == "Woodland Art");

                if (!isRavineBoulder) continue;

                // Move the individual rock transform (or parent rock wrapper if Mesh is a child of rock_moss_set_02_rock07)
                Transform moveTarget = (n == "Mesh" && mr.transform.parent != null) ? mr.transform.parent : mr.transform;
                if (!processed.Add(moveTarget)) continue;

                Bounds b = mr.bounds;
                float minCornerG = Mathf.Min(
                    GroundY(b.min.x, b.min.z),
                    Mathf.Min(GroundY(b.max.x, b.min.z),
                    Mathf.Min(GroundY(b.min.x, b.max.z),
                              GroundY(b.max.x, b.max.z))));
                float centerG = GroundY(b.center.x, b.center.z);

                // If overhanging the ravine water drop-off (water surface is Y=0.95), plunge base into the water/mudbank
                // so zero flat underside floats in mid-air from bridge or lookout sightlines!
                float targetMinY = minCornerG < 1.35f
                    ? Mathf.Min(0.65f, minCornerG - 0.15f)
                    : Mathf.Min(minCornerG, centerG) - 0.30f;

                // Keep Single bridge cover stone & FarBankCoverRock tall enough to still serve as stealth cover (~1.0m above pad)
                if (n == "Single bridge cover stone" || pn == "FarBankCoverRock")
                {
                    targetMinY = Mathf.Min(minCornerG, centerG) - 0.25f;
                }

                float dropNeeded = b.min.y - targetMinY;
                if (dropNeeded > 0.04f)
                {
                    // Cap excessive sinking for huge cliff faces so their tops stay visible along the bank
                    float maxDrop = Mathf.Max(0.4f, b.size.y * 0.72f);
                    float actualDrop = Mathf.Min(dropNeeded, maxDrop);
                    Vector3 mp = moveTarget.position;
                    moveTarget.position = new Vector3(mp.x, mp.y - actualDrop, mp.z);
                    EditorUtility.SetDirty(moveTarget);
                    count++;
                }
            }

            Debug.Log($"[RoadBack Phase2][C10b] Fixed U-turn overlapping boulders and grounded {count} ravine/bridge rocks.");
            return count;
        }

        // =========================================================================
        // L2 / L3 / L4: Billboard Pop Clamp, Edit-Mode Crimson Beacon, Murky Water
        // =========================================================================
        private static int FixL2L3L4_Polish()
        {
            int polished = 0;

            // L2: Clamp Ash3_LOD3 vertical billboard pop so distant billboards stay rooted to LOD0 base
            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include))
            {
                if (lg.name.IndexOf("Ash", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var lods = lg.GetLODs();
                if (lods.Length < 4 || lods[0].renderers.Length == 0 || lods[3].renderers.Length == 0) continue;

                var r0 = lods[0].renderers[0];
                var r3 = lods[3].renderers[0];
                if (r0 == null || r3 == null) continue;

                float delta = r3.bounds.min.y - r0.bounds.min.y;
                if (delta > 0.45f)
                {
                    Vector3 lp = r3.transform.localPosition;
                    float scaleY = Mathf.Max(0.01f, r3.transform.parent != null ? r3.transform.parent.lossyScale.y : 1f);
                    lp.y -= delta / scaleY;
                    r3.transform.localPosition = lp;
                    EditorUtility.SetDirty(r3.transform);
                    polished++;
                }
            }

            // L3: Serialize crimson red color & wider storm range directly on Relay aviation light in Edit Mode
            var relayLightGo = GameObject.Find("Relay aviation light");
            if (relayLightGo != null)
            {
                var light = relayLightGo.GetComponent<Light>();
                if (light != null)
                {
                    light.color = new Color(1f, 0.08f, 0.05f, 1f);
                    light.intensity = 4.5f;
                    light.range = 28f;
                    EditorUtility.SetDirty(light);
                    polished++;
                }
            }

            // L4: Create custom dark murky storm ravine water material using Universal Render Pipeline/Lit
            // (never modifying vendor IgniteCoders files, and satisfies RoadBackMaterials_AllUseUrpShaders)
            var ravineWater = GameObject.Find("RavineWater");
            if (ravineWater != null)
            {
                var mr = ravineWater.GetComponent<MeshRenderer>();
                var urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (mr != null && urpLit != null)
                {
                    var customMat = AssetDatabase.LoadAssetAtPath<Material>(RavineWaterMatPath);
                    if (customMat == null)
                    {
                        customMat = new Material(urpLit);
                        AssetDatabase.CreateAsset(customMat, RavineWaterMatPath);
                    }
                    else
                    {
                        customMat.shader = urpLit;
                    }
                    customMat.SetColor("_BaseColor", new Color(0.03f, 0.075f, 0.09f, 1f));
                    customMat.SetFloat("_Metallic", 0.14f);
                    customMat.SetFloat("_Smoothness", 0.90f);
                    customMat.SetFloat("_Surface", 0f);
                    customMat.enableInstancing = true;
                    EditorUtility.SetDirty(customMat);

                    mr.sharedMaterial = customMat;
                    EditorUtility.SetDirty(mr);
                    polished++;
                }
            }

            Debug.Log($"[RoadBack Phase2][L2/L3/L4] Polished {polished} items.");
            return polished;
        }

        // =========================================================================
        // M2: Wire Epilepsy-Safe RoadBackHorrorLightFX Onto Key Scene Lights
        // =========================================================================
        private static int FixM2_WireHorrorLighting()
        {
            int wired = 0;

            wired += WireLight("Relay aviation light", HorrorLightMode.CrimsonBeacon,
                new Color(1f, 0.08f, 0.05f), 4.5f, 0.18f, 0.65f, 0.0f);
            wired += WireLight("ShedBeaconLamp", HorrorLightMode.CrimsonBeacon,
                new Color(1f, 0.16f, 0.07f), 3.3f, 0.25f, 0.85f, 0.2f);
            wired += WireLight("PumpRoomExitLamp", HorrorLightMode.CrimsonBeacon,
                new Color(1f, 0.15f, 0.07f), 3.3f, 0.22f, 0.95f, 0.5f);
            wired += WireLight("GeneratorStatusLight", HorrorLightMode.CrimsonBeacon,
                new Color(0.95f, 0.20f, 0.10f), 5.6f, 0.28f, 0.72f, 0.75f);

            wired += WireLight("RadioRoomInteriorLamp", HorrorLightMode.FlickerFluorescent,
                new Color(0.86f, 0.94f, 0.88f), 6.8f, 0.38f, 1.45f, 0.1f);

            wired += WireLight("CampLight", HorrorLightMode.DimmingBulkhead,
                new Color(1f, 0.66f, 0.28f), 3.2f, 0.72f, 0.42f, 0.0f);
            wired += WireLight("WindGateLight", HorrorLightMode.DimmingBulkhead,
                new Color(1f, 0.74f, 0.34f), 3.1f, 0.55f, 0.58f, 0.35f);
            wired += WireLight("LookoutOilLampLight", HorrorLightMode.DimmingBulkhead,
                new Color(1f, 0.68f, 0.34f), 2.0f, 0.76f, 0.85f, 0.6f);
            wired += WireLight("TubeExitLight", HorrorLightMode.DimmingBulkhead,
                new Color(0.66f, 0.86f, 0.96f), 2.4f, 0.62f, 0.52f, 0.8f);

            Debug.Log($"[RoadBack Phase2][M2] Wired RoadBackHorrorLightFX onto {wired} lights.");
            return wired;
        }

        private static int WireLight(string objectName, HorrorLightMode mode, Color color,
            float intensity, float minScale, float hz, float phase)
        {
            var go = GameObject.Find(objectName);
            if (go == null) return 0;
            var light = go.GetComponent<Light>();
            if (light == null) return 0;

            var fx = go.GetComponent<RoadBackHorrorLightFX>();
            if (fx == null) fx = go.AddComponent<RoadBackHorrorLightFX>();
            fx.Configure(mode, light, color, intensity, minScale, hz, phase);
            EditorUtility.SetDirty(fx);
            EditorUtility.SetDirty(light);
            return 1;
        }
    }
}
