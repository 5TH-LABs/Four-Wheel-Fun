using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Joins the Old through road to RescueRoad with an S-bend cut through the ridge, so the Jeep can drive to the
    /// foot of the switchback descent. Safe to run again. Run "Install Jeep drive" afterwards.
    /// </summary>
    public static class RoadBackRoadLink
    {
        public const string RoadName = "Rescue link road";
        public const float StartX = 105f;
        public const float EndX = 156f;   // a metre onto RescueRoad, so there is no seam
        private const float JoinX = 155f;
        private const float EndHeight = 2.02f; // RescueRoad's top is 2.0

        private const float ClearHalfWidth = 4.4f;  // nothing grows here
        private const float FlatHalfWidth = 3.9f;   // ground sits just under the road
        private const float WorkHalfWidth = 15f;    // banks and re-seated plants

        private static float Blend(float x) => Mathf.SmoothStep(0f, 1f, (x - StartX) / (JoinX - StartX));
        public static float Center(float x) => Mathf.Lerp(RoadBackScenicHighway.Center(StartX), 38f, Blend(x));
        public static float Grade(float x) => Mathf.Lerp(RoadBackScenicHighway.Grade(StartX), EndHeight, Blend(x));

        [MenuItem("Tools/FWF/RoadBack/Connect the rescue road")]
        public static void Apply()
        {
            var highway = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .FirstOrDefault(t => t.name == "Scenic highway");
            var terrain = Terrain.activeTerrain;
            if (highway == null || terrain == null) throw new System.InvalidOperationException("Open RoadBack_Graybox first.");

            foreach (var name in new[] { RoadName, RoadName + " paint" })
            {
                var old = highway.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            ShapeGround(terrain);
            ClearPlants(terrain);
            Ribbon(highway);
            Physics.SyncTransforms();
            RebuildNavMesh();
            EditorSceneManager.MarkSceneDirty(highway.gameObject.scene);
        }

        // Baked back into the scene's NavMesh asset. Left embedded, it turns the whole scene file binary.
        private static void RebuildNavMesh()
        {
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface == null) return;
            var asset = surface.navMeshData;
            surface.BuildNavMesh();
            if (asset == null || !EditorUtility.IsPersistent(asset)) return;
            var built = surface.navMeshData;
            surface.RemoveData();
            string name = asset.name;
            EditorUtility.CopySerialized(built, asset);
            asset.name = name;
            surface.navMeshData = asset;
            surface.AddData();
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(surface);
        }

        public static void ApplyAndSave()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            Apply();
            RoadBackJeepDrivePass.Apply();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Flat distance from the link's centre line, and the road height at the nearest point.</summary>
        private static float Distance(float x, float z, out float height)
        {
            float best = float.MaxValue;
            height = 0f;
            for (float s = StartX; s <= JoinX; s += 0.5f)
            {
                float dx = x - s, dz = z - Center(s), d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                height = Grade(s);
            }
            return Mathf.Sqrt(best);
        }

        // Only the stretch between the two roads is touched: both keep their own ground.
        private static bool InWork(float x, float z, float halfWidth, out float distance, out float height)
        {
            distance = 0f;
            height = 0f;
            if (x < StartX - 0.5f || x > JoinX + 0.5f) return false;
            distance = Distance(x, z, out height);
            return distance < halfWidth;
        }

        private static void ShapeGround(Terrain terrain)
        {
            var data = terrain.terrainData;
            Vector3 origin = terrain.GetPosition(), size = data.size;
            int res = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, res, res);
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float x = origin.x + i * size.x / (res - 1), z = origin.z + j * size.z / (res - 1);
                    if (!InWork(x, z, WorkHalfWidth, out float d, out float road)) continue;
                    float bed = road - 0.12f;
                    float now = origin.y + heights[j, i] * size.y;
                    float over = Mathf.Max(0f, d - FlatHalfWidth);
                    // Cut a bank into higher ground; fill a shoulder up to lower ground.
                    float ceiling = bed + Mathf.Pow(over, 1.5f) * 0.45f;
                    float floor = bed - over * 0.6f;
                    float target = Mathf.Clamp(now, Mathf.Min(floor, ceiling), ceiling);
                    heights[j, i] = (target - origin.y) / size.y;
                }
            data.SetHeights(0, 0, heights);
            EditorUtility.SetDirty(data);
            terrain.Flush();
        }

        private static void ClearPlants(Terrain terrain)
        {
            var data = terrain.terrainData;
            Vector3 origin = terrain.GetPosition(), size = data.size;
            float Ground(Vector3 p) => terrain.SampleHeight(p) + origin.y;

            data.SetTreeInstances(data.treeInstances.Where(t => !InWork(origin.x + t.position.x * size.x,
                origin.z + t.position.z * size.z, ClearHalfWidth, out _, out _)).ToArray(), true);

            int w = data.detailWidth, h = data.detailHeight;
            for (int k = 0; k < data.detailPrototypes.Length; k++)
            {
                var layer = data.GetDetailLayer(0, 0, w, h, k);
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                        if (InWork(origin.x + (i + 0.5f) * size.x / w, origin.z + (j + 0.5f) * size.z / h, ClearHalfWidth, out _, out _))
                            layer[j, i] = 0;
                data.SetDetailLayer(0, 0, k, layer);
            }

            var groups = new List<Transform>();
            foreach (var path in new[]
            {
                "VisualDressing/Woodland Art/Canopy", "VisualDressing/Woodland Art/UndergrowthBushes",
                "VisualDressing/Woodland Art/FernsAndGrass", "Night Road/Understorey and fixtures"
            })
            {
                var found = GameObject.Find(path);
                if (found != null) groups.Add(found.transform);
            }
            // The other loose dressing is found by name wherever it sits.
            var plants = groups.SelectMany(g => g.Cast<Transform>()).ToList();
            plants.AddRange(Object.FindObjectsByType<Transform>().Where(t =>
                t.name.StartsWith("Ash ") || t.name == "FernsAndGrass" || t.name == "UndergrowthBushes")
                .Where(t => t.childCount == 0 || t.name.StartsWith("Ash ")));

            foreach (var plant in plants.Distinct())
            {
                Vector3 p = plant.position;
                if (!InWork(p.x, p.z, WorkHalfWidth, out float d, out _)) continue;
                if (d < ClearHalfWidth + 0.8f) plant.gameObject.SetActive(false);
                else
                {
                    p.y = Mathf.Min(p.y, Ground(p) - 0.13f);
                    plant.position = p;
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
                PrefabUtility.RecordPrefabInstancePropertyModifications(plant.gameObject);
            }

            var field = Object.FindAnyObjectByType<RoadBackGrassField>();
            if (field != null)
                field.RefitGround(v => !InWork(v.x, v.z, ClearHalfWidth, out _, out _),
                    v => InWork(v.x, v.z, WorkHalfWidth, out _, out _) ? Ground(new Vector3(v.x, 0f, v.z)) - 0.018f : v.y);
        }

        // The same cross-section and surfaces as the highway, laid square to the bend so the width holds.
        private static void Ribbon(Transform root)
        {
            float[] widths = { -3.7f, -3.08f, -2.60f, 2.60f, 3.08f, 3.7f };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var road = new List<int>();
            var soil = new List<int>();
            var left = new List<Vector3>();
            var right = new List<Vector3>();
            int sections = Mathf.RoundToInt(EndX - StartX);
            for (int s = 0; s <= sections; s++)
            {
                float x = StartX + s;
                var centre = new Vector3(x, Grade(x), Center(x));
                var along = new Vector3(0.2f, 0f, Center(x + 0.1f) - Center(x - 0.1f));
                Vector3 side = new Vector3(-along.z, 0f, along.x).normalized;
                for (int j = 0; j < widths.Length; j++)
                {
                    float lift = j == 0 || j == 5 ? -0.51f : j == 1 || j == 4 ? -0.065f : 0f;
                    var point = centre + side * widths[j] + Vector3.up * lift;
                    vertices.Add(point);
                    uvs.Add(new Vector2(x * 0.25f, widths[j] * 0.25f));
                    if (j == 2) left.Add(point);
                    if (j == 3) right.Add(point);
                    if (s == 0 || j == 0) continue;
                    int n = vertices.Count - 1;
                    (j == 3 ? road : soil).AddRange(new[] { n - 7, n - 6, n, n - 7, n, n - 1 });
                }
            }

            var mesh = RoadBackGroundCover.MeshAsset(RoadName);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(road, 0);
            mesh.SetTriangles(soil, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var obj = RoadBackNightRoad.Child(root, RoadName).gameObject;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterials =
                new[] { RoadBackRoadWorks.Surface("WetAsphalt"), RoadBackRoadWorks.Surface("MudLeaves") };
            obj.AddComponent<MeshCollider>().sharedMesh = mesh;
            RoadBackNightRoad.Mark(root, RoadName + " paint", right.ToArray(), left.ToArray(),
                RoadBackGroundCover.MaterialAsset("RB_RoadPaint"));
        }
    }
}
