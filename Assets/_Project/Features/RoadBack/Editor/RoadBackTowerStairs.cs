using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Moves the relay tower into its own walled annex behind the radio room and wraps a walkable
    /// spiral staircase round it. Safe to run again: it rebuilds its own objects.
    /// </summary>
    public static class RoadBackTowerStairs
    {
        public const string RootName = "Tower annex";
        const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        const string StairMeshPath = "Assets/_Project/Features/RoadBack/Art/TowerStairs.asset";
        const string TowerMeshPath = "Assets/_Project/Features/RoadBack/Art/TowerOpenRail.asset";

        // Where the tower stands, and the heights of the yard floor and the tower deck.
        static readonly Vector3 Centre = new Vector3(149f, 8f, 88.4f);
        const float GroundY = 8f;
        const float DeckY = 26.02f;

        // The stair ring, measured from the tower centre.
        const float Inner = 2.9f;
        const float Width = 1.1f;
        const float Outer = Inner + Width;
        const float Mid = Inner + Width * 0.5f;
        const int Flights = 5;
        const int StepsPerFlight = 18;
        const int RailPieces = 6;
        const float RailHeight = 1.15f;
        const float DeckHalf = 1.72f;
        const float DeckGap = 0.7f; // half width of the opening in the deck rail

        // The walled annex around the foot.
        const float WestX = 143.45f, EastX = 155.2f, SouthZ = 84.2f, NorthZ = 93.2f;

        static readonly List<CombineInstance> Steel = new List<CombineInstance>();
        static Mesh cube;

        [MenuItem("Tools/FWF/RoadBack/Build tower stairs")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;

            var metal = AssetDatabase.FindAssets("M_RB_RustyMetal t:Material")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).First();

            MoveTower();
            OpenNorthWall(root);
            BuildFloor(scene.GetRootGameObjects());
            ClearGreenery();
            ClearGrass();
            BuildStairs(root, metal);
            TrimDeckRail();
            RetireLadder();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[TowerStairs] Built.");
        }

        static Transform Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).First(t => t.name == name);

        static void MoveTower()
        {
            var tower = Find("Relay tower");
            var shift = new Vector3(Centre.x - tower.position.x, 0f, Centre.z - tower.position.z);
            if (shift.sqrMagnitude < 0.0001f) return; // already moved

            tower.position += shift;
            var story = Find("FWF_Story");
            foreach (Transform child in story)
                if (child.name is "TowerDeck" or "TowerRail" or "BeaconSwitch" or "TowerClimbUp" or "TowerClimbDown" or "LadderRail" or "LadderRung")
                    child.position += shift;
        }

        // The yard's north wall ran straight through the new site: shorten it and wall in an annex.
        static void OpenNorthWall(Transform root)
        {
            var wall = Find("YardWallNorth");
            var box = wall.GetComponent<BoxCollider>();
            var bounds = box.bounds;
            float min = bounds.min.x, ratio = (WestX - min) / bounds.size.x;
            if (ratio < 0.999f)
            {
                var scale = wall.localScale;
                scale.x *= ratio;
                wall.localScale = scale;
                var position = wall.position;
                position.x = (min + WestX) * 0.5f;
                wall.position = position;
            }

            var panels = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.name == "Wall_Compound_Concrete_4m" && t.parent && t.parent.name != "Wall_Compound_Concrete_4m")
                .ToList();
            GameObject template = null;
            foreach (var panel in panels)
            {
                var renderer = panel.GetComponentInChildren<Renderer>(true);
                var c = renderer.bounds.center;
                if (Mathf.Abs(c.z - SouthZ) > 0.2f) continue;
                if (c.x < WestX) { template = panel.gameObject; continue; }
                panel.gameObject.SetActive(false);
            }

            Wall(root, template, new Vector3(WestX, GroundY, SouthZ), new Vector3(WestX, GroundY, NorthZ));
            Wall(root, template, new Vector3(WestX, GroundY, NorthZ), new Vector3(EastX, GroundY, NorthZ));
            Wall(root, template, new Vector3(EastX, GroundY, NorthZ), new Vector3(EastX, GroundY, SouthZ));
        }

        static void Wall(Transform root, GameObject template, Vector3 from, Vector3 to)
        {
            var along = to - from;
            float length = along.magnitude;
            var facing = Quaternion.FromToRotation(Vector3.right, along / length);

            var blocker = new GameObject("Annex wall");
            blocker.transform.SetParent(root, false);
            blocker.transform.SetPositionAndRotation((from + to) * 0.5f + Vector3.up * 1.7f, facing);
            blocker.AddComponent<BoxCollider>().size = new Vector3(length + 0.4f, 3.4f, 0.5f);

            int count = Mathf.CeilToInt(length / 3.9f);
            float piece = length / count;
            var source = template.GetComponentInChildren<Renderer>(true).bounds; // template runs along X
            for (int i = 0; i < count; i++)
            {
                var copy = Object.Instantiate(template);
                copy.name = "Annex wall panel";
                copy.SetActive(true);
                // Place by the template's visual centre, so the copy lands exactly on the line.
                var pivot = new GameObject("Annex wall slot").transform;
                pivot.SetParent(root, false);
                pivot.position = source.center;
                copy.transform.SetParent(pivot, true);
                pivot.localScale = new Vector3(piece / source.size.x, 1f, 1f);
                pivot.rotation = facing;
                var spot = from + along * ((i + 0.5f) / count);
                pivot.position = new Vector3(spot.x, source.center.y, spot.z);
            }
        }

        static void BuildFloor(GameObject[] roots)
        {
            var walkable = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "NavWalkable");
            var old = walkable.Find("TowerPad");
            if (old) Object.DestroyImmediate(old.gameObject);

            // A walkable box, so the phone map shows the annex too.
            var pad = new GameObject("TowerPad").transform;
            pad.SetParent(walkable, false);
            var size = new Vector3(EastX - WestX, 1f, NorthZ - SouthZ + 0.4f);
            pad.position = new Vector3((WestX + EastX) * 0.5f, GroundY - 0.5f, (SouthZ + NorthZ) * 0.5f - 0.2f);
            pad.gameObject.AddComponent<BoxCollider>().size = size;

            var terrain = Object.FindAnyObjectByType<Terrain>();
            var data = terrain.terrainData;
            var origin = terrain.transform.position;
            int res = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, res, res);
            float target = (GroundY - 0.1f - origin.y) / data.size.y;
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = origin.x + xi / (float)(res - 1) * data.size.x;
                float z = origin.z + zi / (float)(res - 1) * data.size.z;
                if (x < WestX - 0.5f || x > EastX + 0.2f || z < SouthZ - 0.5f || z > NorthZ + 0.2f) continue;
                heights[zi, xi] = Mathf.Min(heights[zi, xi], target); // only ever lower: the cliff stays
            }
            data.SetHeights(0, 0, heights);
            data.treeInstances = data.treeInstances.Where(tree =>
            {
                var p = Vector3.Scale(tree.position, data.size) + origin;
                return Flat(p - Centre) > 8f;
            }).ToArray();
            EditorUtility.SetDirty(data);

            // What the player sees underfoot.
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "Annex slab";
            Object.DestroyImmediate(slab.GetComponent<Collider>());
            slab.transform.SetParent(Find(RootName), false);
            slab.transform.position = new Vector3(pad.position.x, GroundY - 0.05f, pad.position.z);
            slab.transform.localScale = new Vector3(size.x, 0.12f, size.z);
            var concrete = AssetDatabase.FindAssets("M_RB_CrackedConcrete t:Material")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).First();
            slab.GetComponent<Renderer>().sharedMaterial = concrete;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // Hide (not delete) the trees and shrubs that would grow through the stairs.
        static void ClearGreenery()
        {
            var dressing = Find("VisualDressing");
            foreach (var group in dressing.GetComponentsInChildren<Transform>(true)
                         .Where(t => t.name is "Canopy" or "Fern and sedge banks" or "UndergrowthBushes" or "FernsAndGrass"))
                foreach (Transform plant in group)
                    if (Flat(plant.position - Centre) < 8.5f || InAnnex(plant.position.x, plant.position.z))
                        plant.gameObject.SetActive(false);
        }

        static bool InAnnex(float x, float z) => x > WestX - 0.4f && x < EastX + 0.4f && z > SouthZ - 0.4f && z < NorthZ + 0.4f;

        // Grass comes from two places: the instanced grass field and the terrain's detail layers.
        static void ClearGrass()
        {
            var field = Object.FindAnyObjectByType<RoadBackGrassField>();
            if (field)
            {
                var so = new SerializedObject(field);
                var patches = so.FindProperty("patches");
                for (int p = 0; p < patches.arraySize; p++)
                {
                    var plants = patches.GetArrayElementAtIndex(p).FindPropertyRelative("plants");
                    for (int i = plants.arraySize - 1; i >= 0; i--)
                    {
                        var plant = plants.GetArrayElementAtIndex(i).vector4Value;
                        if (InAnnex(plant.x, plant.z)) plants.DeleteArrayElementAtIndex(i);
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var terrain = Object.FindAnyObjectByType<Terrain>();
            var data = terrain.terrainData;
            var origin = terrain.transform.position;
            for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
            {
                var map = data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, layer);
                for (int zi = 0; zi < data.detailHeight; zi++)
                for (int xi = 0; xi < data.detailWidth; xi++)
                    if (InAnnex(origin.x + (xi + 0.5f) / data.detailWidth * data.size.x,
                            origin.z + (zi + 0.5f) / data.detailHeight * data.size.z))
                        map[zi, xi] = 0;
                data.SetDetailLayer(0, 0, layer, map);
            }
            EditorUtility.SetDirty(data);
        }

        static Vector3 Corner(int index)
        {
            // 0 south-west, 1 south-east, 2 north-east, 3 north-west.
            index %= 4;
            float x = index == 1 || index == 2 ? Mid : -Mid;
            float z = index >= 2 ? Mid : -Mid;
            return new Vector3(Centre.x + x, 0f, Centre.z + z);
        }

        static float Level(int landing) => Mathf.Lerp(GroundY, DeckY, landing / (float)Flights);

        static void BuildStairs(Transform root, Material metal)
        {
            var stairs = new GameObject("Tower stairs").transform;
            stairs.SetParent(root, false);
            var builtin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = builtin.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(builtin);
            Steel.Clear();

            for (int i = 0; i < Flights; i++)
            {
                var a = Corner(i) + Vector3.up * Level(i);
                var b = Corner(i + 1) + Vector3.up * Level(i + 1);
                var flat = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
                var low = a + flat * (Width * 0.5f);
                var high = b - flat * (Width * 0.5f);
                var slope = high - low;
                var tilt = Quaternion.LookRotation(slope.normalized, Vector3.up);
                var up = tilt * Vector3.up;
                var side = tilt * Vector3.right;
                var middle = (low + high) * 0.5f;

                // One smooth ramp to walk on; separate treads to look at.
                Solid(stairs, "Flight ramp", middle - up * 0.1f, tilt, new Vector3(Width, 0.2f, slope.magnitude + 0.05f));
                float run = new Vector2(slope.x, slope.z).magnitude / StepsPerFlight;
                for (int s = 0; s < StepsPerFlight; s++)
                {
                    var at = Vector3.Lerp(low, high, (s + 0.5f) / StepsPerFlight);
                    Plate(at + Vector3.down * 0.02f, Quaternion.LookRotation(flat), new Vector3(Width, 0.05f, run * 0.92f));
                }

                foreach (float edge in new[] { -1f, 1f })
                {
                    var offset = side * (edge * (Width * 0.5f));
                    // Upright pieces: one tilted box would lean back over the landing below and snag the player.
                    var heading = Quaternion.LookRotation(flat);
                    for (int r = 0; r < RailPieces; r++)
                    {
                        var from = Vector3.Lerp(low, high, r / (float)RailPieces) + offset;
                        var to = Vector3.Lerp(low, high, (r + 1) / (float)RailPieces) + offset;
                        float height = to.y - from.y + RailHeight;
                        Solid(stairs, "Flight rail", new Vector3((from.x + to.x) * 0.5f, from.y + height * 0.5f, (from.z + to.z) * 0.5f),
                            heading, new Vector3(0.06f, height, new Vector2(to.x - from.x, to.z - from.z).magnitude));
                    }
                    Plate(middle + offset + Vector3.up * RailHeight, tilt, new Vector3(0.07f, 0.07f, slope.magnitude)); // handrail
                    Plate(middle + offset - up * 0.1f, tilt, new Vector3(0.06f, 0.24f, slope.magnitude)); // stringer
                    for (int p = 0; p <= 4; p++)
                        Post(Vector3.Lerp(low, high, p / 4f) + offset, RailHeight);
                }
            }

            // Corner landings, with rails on the two outer edges.
            for (int i = 1; i <= Flights; i++)
            {
                var c = Corner(i) + Vector3.up * Level(i);
                Deck(stairs, "Landing", c, new Vector2(Width, Width));
                float x = Mathf.Sign(c.x - Centre.x), z = Mathf.Sign(c.z - Centre.z);
                Rail(stairs, c + new Vector3(x * Width * 0.5f, 0f, -Width * 0.5f), c + new Vector3(x * Width * 0.5f, 0f, Width * 0.5f));
                Rail(stairs, c + new Vector3(-Width * 0.5f, 0f, z * Width * 0.5f), c + new Vector3(Width * 0.5f, 0f, z * Width * 0.5f));
                // Braces back to the tower, so the landing does not float.
                var anchor = new Vector3(Centre.x + x * 1.35f, c.y - 1.6f, Centre.z + z * 1.35f);
                Strut(anchor, new Vector3(c.x, c.y - 0.15f, c.z));
            }

            // Walkway from the last landing along the south face to the opening in the deck rail.
            var end = Corner(Flights);
            float inner = Centre.z - Inner, deckEdge = Centre.z - DeckHalf;
            float west = Centre.x - DeckGap - 0.2f, east = Centre.x + Outer;
            Deck(stairs, "Walkway", new Vector3((west + east) * 0.5f, DeckY, (inner + deckEdge) * 0.5f), new Vector2(east - west, deckEdge - inner));
            Rail(stairs, new Vector3(west, DeckY, inner), new Vector3(end.x - Width * 0.5f, DeckY, inner));
            Rail(stairs, new Vector3(west, DeckY, inner), new Vector3(west, DeckY, deckEdge));
            Rail(stairs, new Vector3(Centre.x + DeckHalf, DeckY, deckEdge), new Vector3(east, DeckY, deckEdge));
            Rail(stairs, new Vector3(east, DeckY, inner), new Vector3(east, DeckY, deckEdge));

            // Deck rails: the tower model draws them, these just stop the player. The south one has the opening.
            var sw = new Vector3(Centre.x - DeckHalf, DeckY, Centre.z - DeckHalf);
            var se = new Vector3(Centre.x + DeckHalf, DeckY, Centre.z - DeckHalf);
            var nw = new Vector3(Centre.x - DeckHalf, DeckY, Centre.z + DeckHalf);
            var ne = new Vector3(Centre.x + DeckHalf, DeckY, Centre.z + DeckHalf);
            Rail(stairs, nw, ne, false);
            Rail(stairs, sw, nw, false);
            Rail(stairs, se, ne, false);
            Rail(stairs, sw, new Vector3(Centre.x - DeckGap, DeckY, sw.z));
            Rail(stairs, new Vector3(Centre.x + DeckGap, DeckY, se.z), se);

            BuildGate(stairs, metal);

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(StairMeshPath);
            if (!mesh)
            {
                mesh = new Mesh { name = "TowerStairs" };
                AssetDatabase.CreateAsset(mesh, StairMeshPath);
            }
            mesh.Clear();
            mesh.CombineMeshes(Steel.ToArray(), true, true);
            EditorUtility.SetDirty(mesh);

            var look = new GameObject("Stair steelwork", typeof(MeshFilter), typeof(MeshRenderer));
            look.transform.SetParent(stairs, false);
            look.GetComponent<MeshFilter>().sharedMesh = mesh;
            look.GetComponent<MeshRenderer>().sharedMaterial = metal;
        }

        static void BuildGate(Transform stairs, Material metal)
        {
            var start = Corner(0);
            float x = start.x + Width * 0.5f + 0.05f;
            var gate = new GameObject("Tower access gate").transform;
            gate.SetParent(stairs, false);
            gate.position = new Vector3(x, GroundY, start.z);

            var barrier = gate.gameObject.AddComponent<BoxCollider>();
            barrier.center = new Vector3(0f, 1.3f, 0f);
            barrier.size = new Vector3(0.12f, 2.6f, Width + 0.1f);

            var hinge = new GameObject("Gate hinge").transform;
            hinge.SetParent(gate, false);
            hinge.localPosition = new Vector3(0f, 0f, -Width * 0.5f);
            for (int i = 0; i <= 6; i++)
                Bar(hinge, new Vector3(0f, 1.1f, i * Width / 6f), new Vector3(0.05f, 2.2f, 0.05f), metal);
            foreach (float y in new[] { 0.15f, 1.15f, 2.2f })
                Bar(hinge, new Vector3(0f, y, Width * 0.5f), new Vector3(0.07f, 0.08f, Width), metal);

            gate.gameObject.AddComponent<TowerAccessGate>().Configure(hinge, barrier);
        }

        static void Bar(Transform parent, Vector3 local, Vector3 size, Material material)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Gate bar";
            Object.DestroyImmediate(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = local;
            bar.transform.localScale = size;
            bar.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Solid(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Plate(Vector3 position, Quaternion rotation, Vector3 size) =>
            Steel.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(position, rotation, size) });

        static void Post(Vector3 foot, float height) =>
            Plate(foot + Vector3.up * (height * 0.5f), Quaternion.identity, new Vector3(0.05f, height, 0.05f));

        static void Strut(Vector3 from, Vector3 to) =>
            Plate((from + to) * 0.5f, Quaternion.LookRotation(to - from), new Vector3(0.09f, 0.09f, (to - from).magnitude));

        static void Deck(Transform parent, string name, Vector3 top, Vector2 size)
        {
            Solid(parent, name, top + Vector3.down * 0.1f, Quaternion.identity, new Vector3(size.x, 0.2f, size.y));
            Plate(top + Vector3.down * 0.05f, Quaternion.identity, new Vector3(size.x, 0.08f, size.y));
        }

        static void Rail(Transform parent, Vector3 from, Vector3 to, bool visible = true)
        {
            var along = to - from;
            var turn = Quaternion.LookRotation(along.normalized);
            var middle = (from + to) * 0.5f;
            Solid(parent, "Rail", middle + Vector3.up * (RailHeight * 0.5f), turn, new Vector3(0.06f, RailHeight, along.magnitude));
            if (!visible) return;
            Plate(middle + Vector3.up * RailHeight, turn, new Vector3(0.07f, 0.07f, along.magnitude));
            Plate(middle + Vector3.up * (RailHeight * 0.55f), turn, new Vector3(0.04f, 0.04f, along.magnitude));
            Post(from, RailHeight);
            Post(to, RailHeight);
        }

        // The tower model has a rail right round the deck: save a copy of the mesh with the south side open.
        static void TrimDeckRail()
        {
            var filter = Find("Pack29_Climbable_Radio_Relay_Tower").GetComponentInChildren<MeshFilter>(true);
            var fbx = AssetDatabase.FindAssets("29_Climbable_Radio_Relay_Tower t:Model")
                .Select(AssetDatabase.GUIDToAssetPath).First();
            var source = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().OrderByDescending(m => m.vertexCount).First();

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(TowerMeshPath);
            if (!mesh)
            {
                mesh = new Mesh { name = "TowerOpenRail" };
                AssetDatabase.CreateAsset(mesh, TowerMeshPath);
            }
            mesh.Clear();
            mesh.indexFormat = source.indexFormat;
            var vertices = source.vertices;
            mesh.vertices = vertices;
            mesh.normals = source.normals;
            mesh.tangents = source.tangents;
            mesh.uv = source.uv;
            mesh.subMeshCount = source.subMeshCount;

            var matrix = filter.transform.localToWorldMatrix;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                var triangles = source.GetTriangles(s);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var c = matrix.MultiplyPoint3x4((vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f);
                    bool inOpening = c.y > DeckY + 0.08f && c.y < DeckY + 1.45f &&
                                     Mathf.Abs(c.x - Centre.x) < DeckGap + 0.2f &&
                                     c.z < Centre.z - 1.45f && c.z > Centre.z - 2.05f;
                    if (inOpening) continue;
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
                mesh.SetTriangles(kept, s);
            }
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            filter.sharedMesh = mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }

        // The old fade-and-teleport ladder is replaced by the stairs.
        static void RetireLadder()
        {
            foreach (Transform child in Find("FWF_Story"))
                if (child.name is "TowerClimbUp" or "TowerClimbDown" or "TowerRail" or "LadderRail" or "LadderRung")
                    child.gameObject.SetActive(false);
        }
    }
}
