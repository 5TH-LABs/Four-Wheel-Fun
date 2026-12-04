using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FWF.Island.EditorTools
{
    /// <summary>
    /// First dressing pass (GDD 8, 9): gives the grey boxes a shape and scatters palms, dead trees, rocks and
    /// dry grass. The grey colliders stay where they are, so sight lines and cover do not change. Runs once;
    /// after that, move things by hand. Fixed seed: the same draft every time.
    /// </summary>
    public static class IslandDressingBuilder
    {
        public const string RootName = "Dressing";
        const string Root = "Assets/_Project/Features/Island";
        const string IslandPath = Root + "/Prefabs/Island.prefab";
        const string MaterialFolder = Root + "/Materials/Dressing";
        const string Adventure = "Assets/SyntyStudios/PolygonAdventure/Prefabs/";
        const string Prototype = "Assets/SyntyStudios/PolygonPrototype/Prefabs/";
        const string Knights = "Assets/SyntyStudios/PolygonKnights/Prefabs/";
        static readonly Color Dim = new Color(0.55f, 0.52f, 0.48f);
        // The palm is bright orange: pull it towards dead wood.
        static readonly Color DeadPalm = new Color(0.32f, 0.42f, 0.5f);

        static readonly string[] Palms = { Prototype + "Props/SM_Prop_Tree_Palm_02" };
        static readonly string[] DeadTrees = { Adventure + "Environments/SM_Env_TreeDead_01", Adventure + "Environments/SM_Env_TreeDead_02" };
        static readonly string[] Rocks =
        {
            Adventure + "Environments/SM_Env_Rock_01", Adventure + "Environments/SM_Env_Rock_07",
            Adventure + "Environments/SM_Env_Rock_010"
        };
        static readonly string[] Grass = { Adventure + "Environments/SM_Env_Grass_01", Adventure + "Environments/SM_Env_Grass_02" };
        static readonly string[] Crates = { Adventure + "Props/SM_Prop_Crate_01", Adventure + "Props/SM_Prop_Crate_02" };
        static readonly string[] Walls = { Adventure + "Buildings/SM_Bld_Wall_01" };
        static readonly string[] Boats = { Knights + "Props/SM_Prop_Rowboat_01" };
        static readonly string[] Plane = { "Assets/SyntyStudios/PolygonStarter/Prefabs/SM_Veh_Plane_Stunt_01" };

        static readonly Dictionary<(Material, string), Material> dimmed = new Dictionary<(Material, string), Material>();

        [MenuItem("Tools/FWF/Island/Apply Dressing")]
        public static void Apply()
        {
            var island = PrefabUtility.LoadPrefabContents(IslandPath);
            if (island.transform.Find(RootName) != null)
            {
                PrefabUtility.UnloadPrefabContents(island);
                Debug.Log("[FWF] the island is already dressed: nothing changed");
                return;
            }
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            dimmed.Clear();

            var root = new GameObject(RootName).transform;
            root.SetParent(island.transform, false);
            var random = new System.Random(11);
            SkinGreyBoxes(island.transform, root, random);
            Scatter(island.transform, root, random);

            PrefabUtility.SaveAsPrefabAsset(island, IslandPath);
            PrefabUtility.UnloadPrefabContents(island);
            IslandBlockoutBuilder.RebakeNavMesh();
            Debug.Log("[FWF] island dressed");
        }

        // ---- grey boxes: keep the collider, swap the look ----

        static void SkinGreyBoxes(Transform island, Transform root, System.Random random)
        {
            foreach (var box in island.GetComponentsInChildren<MeshRenderer>().Select(r => r.transform).ToArray())
            {
                switch (box.name)
                {
                    case "RuinWall": Fit(box, root, Walls[0]); break;
                    case "Rock": Fit(box, root, Pick(Rocks, random)); break;
                    case "Hull":
                    case "HullBroken": Fit(box, root, Boats[0]); break;
                    case "Debris": Fit(box, root, Pick(Crates, random)); break;
                    case "Fuselage": Fit(box, root, Plane[0]); break;
                    case "DeadTree": Tree(box, root, Pick(DeadTrees, random), random); break;
                    case "TallGrass": Tuft(box, root, random); break;
                    default: continue;
                }
                box.GetComponent<MeshRenderer>().enabled = false;
            }
        }

        /// <summary>Stretches a model over the box, turning it so the long sides line up.</summary>
        static void Fit(Transform box, Transform root, string path)
        {
            var model = Model(path, root);
            var size = box.lossyScale;
            var bounds = Measure(model);
            bool turn = bounds.size.x > bounds.size.z != size.x > size.z;
            var wanted = turn ? new Vector3(size.z, size.y, size.x) : size;

            var holder = new GameObject(box.name + "_Look").transform;
            holder.SetParent(root, false);
            holder.SetPositionAndRotation(box.position, box.rotation);
            var stretch = new GameObject("Fit").transform;
            stretch.SetParent(holder, false);
            stretch.localRotation = Quaternion.Euler(0f, turn ? 90f : 0f, 0f);
            stretch.localScale = new Vector3(wanted.x / bounds.size.x, wanted.y / bounds.size.y, wanted.z / bounds.size.z);
            model.transform.SetParent(stretch, false);
            model.transform.localPosition = -bounds.center;
        }

        static void Tree(Transform trunk, Transform root, string path, System.Random random)
        {
            var model = Model(path, root);
            var bounds = Measure(model);
            model.transform.localScale *= Range(random, 4.5f, 6f) / bounds.size.y;
            var foot = trunk.position - trunk.up * trunk.lossyScale.y;
            model.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
        }

        static void Tuft(Transform area, Transform root, System.Random random)
        {
            var size = area.lossyScale;
            var clump = new GameObject("GrassClump").transform;
            clump.SetParent(root, false);
            clump.position = new Vector3(area.position.x, area.position.y - size.y / 2f, area.position.z);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var model = Model(Pick(Grass, random), clump);
                var bounds = Measure(model);
                model.transform.localScale *= size.y * Range(random, 0.9f, 1.15f) / bounds.size.y;
                model.transform.localPosition = new Vector3(x * size.x / 3f + Range(random, -0.3f, 0.3f), 0f, z * size.z / 3f + Range(random, -0.3f, 0.3f));
                model.transform.localRotation = Quaternion.Euler(0f, Range(random, 0f, 360f), 0f);
            }
        }

        // ---- the open land ----

        static void Scatter(Transform island, Transform root, System.Random random)
        {
            var settings = IslandTerrainBuilder.Settings();
            var data = island.Find("Terrain").GetComponent<Terrain>().terrainData;
            var taken = new List<Vector2>();

            void Spread(string[] paths, int count, float gap, float minHeight, float maxHeight, float margin, System.Action<GameObject> finish)
            {
                for (int tries = 0, placed = 0; tries < count * 30 && placed < count; tries++)
                {
                    var at = new Vector2(Range(random, -118f, 118f), Range(random, -118f, 118f));
                    if (!IsOpen(at, settings, margin) || taken.Any(other => Vector2.Distance(other, at) < gap)) continue;
                    var model = Model(Pick(paths, random), root);
                    float height = IslandTerrainBuilder.Sample(data, at.x, at.y);
                    var bounds = Measure(model);
                    model.transform.localScale *= Range(random, minHeight, maxHeight) / bounds.size.y;
                    model.transform.SetPositionAndRotation(new Vector3(at.x, height - 0.1f, at.y), Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
                    finish?.Invoke(model);
                    taken.Add(at);
                    placed++;
                }
            }

            Spread(Palms, 70, 7f, 5f, 8f, 3f, model => Trunk(model, 0.3f));
            Spread(DeadTrees, 35, 6f, 3.5f, 5.5f, 3f, model => Trunk(model, 0.3f));
            Spread(Rocks, 70, 4f, 0.5f, 2.2f, 3f, Solid);
            Spread(Grass, 220, 1.5f, 0.5f, 1.1f, 0f, null);
        }

        /// <summary>Away from the paths, zones, fires and hill top, so walking and sight lines stay as built.</summary>
        public static bool IsOpen(Vector2 point, IslandTerrainSettings settings, float margin)
        {
            if (point.magnitude < settings.hillTopRadius + 6f + margin) return false;
            foreach (var pad in settings.pads)
                if (Vector2.Distance(point, pad.centre) < pad.radius + margin) return false;
            foreach (var end in settings.pathEnds)
            {
                float along = Mathf.Clamp01(Vector2.Dot(point, end) / end.sqrMagnitude);
                if (Vector2.Distance(point, end * along) < settings.pathHalfWidth + 1f + margin) return false;
            }
            return true;
        }

        // ---- helpers ----

        /// <summary>A vendor model without its colliders, in dimmed materials (GDD 9: dead and dim).</summary>
        static GameObject Model(string path, Transform parent)
        {
            bool palm = path.Contains("Palm");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            if (prefab == null) throw new FileNotFoundException("missing " + path);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.SetParent(parent, false);
            model.transform.position = Vector3.zero;
            model.transform.rotation = Quaternion.identity;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => palm ? Dimmed(m, DeadPalm, "Palm") : Dimmed(m, Dim, "Dim")).ToArray();
            return model;
        }

        static Material Dimmed(Material source, Color tint, string kind)
        {
            if (source == null) return null;
            if (dimmed.TryGetValue((source, kind), out var known)) return known;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long _);
            string path = $"{MaterialFolder}/{source.name}_{kind}_{guid.Substring(0, 6)}.mat";
            var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (copy == null)
            {
                copy = new Material(source) { enableInstancing = true };
                foreach (var property in new[] { "_BaseColor", "_Color" })
                    if (copy.HasProperty(property)) copy.SetColor(property, copy.GetColor(property) * tint);
                AssetDatabase.CreateAsset(copy, path);
            }
            dimmed[(source, kind)] = copy;
            return copy;
        }

        /// <summary>Size of an unrotated model, with the centre measured from its pivot.</summary>
        static Bounds Measure(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            bounds.center -= model.transform.position;
            return bounds;
        }

        static void Trunk(GameObject model, float radius)
        {
            var trunk = new GameObject("Trunk");
            trunk.transform.SetParent(model.transform, false);
            float scale = model.transform.lossyScale.y;
            var capsule = trunk.AddComponent<CapsuleCollider>();
            capsule.radius = radius / scale;
            capsule.height = 3f / scale;
            capsule.center = Vector3.up * (1.5f / scale);
        }

        static void Solid(GameObject model)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }

        static string Pick(string[] options, System.Random random) => options[random.Next(options.Length)];

        static float Range(System.Random random, float low, float high) => low + (float)random.NextDouble() * (high - low);
    }
}
