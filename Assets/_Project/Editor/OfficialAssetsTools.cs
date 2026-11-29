using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.EditorTools
{
    /// <summary>
    /// Sets up the organizer-provided asset pack: texture/model import settings, URP materials,
    /// one prefab per model and a showcase scene. Menu: Tools > FWF > Setup Official Assets.
    /// Safe to re-run: materials, prefabs and the scene are only created when missing,
    /// so hand edits are never overwritten (delete an asset to rebuild it).
    /// </summary>
    public static class OfficialAssetsTools
    {
        public const string Root = "Assets/_Project/Art/Official";
        const string ScenePath = Root + "/OfficialAssets_TestScene.unity";

        // The crate is authored 0.24 m wide; scale it to a believable supply crate (0.8 m).
        const float CrateScale = 0.8f / 0.24f;

        [MenuItem("Tools/FWF/Setup Official Assets")]
        public static void Setup()
        {
            ConfigureTextures();
            var shared = CreateSharedMaterials();

            var prefabs = new List<GameObject>
            {
                BuildBridge(shared),
                BuildProp("Crate", "Crate", "OC_Crate", Textured("Crate", "Crate_Albedo.png", "Crate_Normal.png",
                    "Crate_MetallicSmoothness.png", "Crate_AO.png"), CrateScale, lightmapUvs: true),
                BuildProp("PowerCable", "Power_Cable_vgyiea1aw_High", "OC_PowerCable", Textured("PowerCable",
                    "PowerCable_BaseColor.jpg", "PowerCable_Normal.jpg", "PowerCable_MetallicSmoothness.png",
                    "PowerCable_AO.jpg")),
            };

            foreach (var path in Directory.GetFiles(Root + "/RadioKit/Models", "*.fbx").OrderBy(p => p))
            {
                var model = Path.GetFileNameWithoutExtension(path);
                var prefabName = "OC_" + model.Substring("SM_".Length).Replace("Wailkie", "Walkie");
                prefabs.Add(BuildProp("RadioKit", model, prefabName, name => RadioMaterial(shared, name)));
            }

            BuildTestScene(prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log($"[FWF] official assets ready: {prefabs.Count} prefabs");
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var file = Path.GetFileNameWithoutExtension(path);
                importer.maxTextureSize = 1024;
                importer.textureType = file.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // Data maps (not colours) must be read as linear.
                importer.sRGBTexture = file.EndsWith("_BaseColor") || file.EndsWith("_Albedo");
                importer.SaveAndReimport();
            }
        }

        // The bridge and radio kit arrived without textures, so they use flat colours (GDD §10 palette).
        static Dictionary<string, Material> CreateSharedMaterials()
        {
            return new Dictionary<string, Material>
            {
                { "Wood", Flat("Bridge", "M_Bridge_Wood", "#4A4038", 0f, 0.1f) },
                { "Bucket", Flat("Bridge", "M_Bridge_Bucket", "#3C4043", 0.6f, 0.35f) },
                { "Earth", Flat("Bridge", "M_Bridge_Earth", "#2B2724", 0f, 0.05f) },
                { "Water", Flat("Bridge", "M_Bridge_Water", "#14232B", 0f, 0.8f) },
                { "Casing", Flat("RadioKit", "M_Radio_Casing", "#4D5645", 0.1f, 0.3f) },
                { "Dark", Flat("RadioKit", "M_Radio_Dark", "#222426", 0.1f, 0.4f) },
                { "Metal", Flat("RadioKit", "M_Radio_Metal", "#8A8D8F", 0.8f, 0.45f) },
            };
        }

        static Material RadioMaterial(Dictionary<string, Material> shared, string source)
        {
            switch (source)
            {
                case "Ampfilter_First":
                case "Corpus_high":
                case "HandRadio":
                case "HandheltRadio": return shared["Casing"];
                case "HeadphoneHolder": return shared["Metal"];
                default: return shared["Dark"];
            }
        }

        static System.Func<string, Material> Textured(string folder, string baseMap, string normal, string mask, string occlusion)
        {
            var material = LoadOrCreate($"{Root}/{folder}/Materials/M_{folder}.mat", m =>
            {
                Texture2D Load(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/{folder}/Textures/{file}");
                m.SetTexture("_BaseMap", Load(baseMap));
                m.SetTexture("_BumpMap", Load(normal));
                m.SetTexture("_MetallicGlossMap", Load(mask));
                m.SetTexture("_OcclusionMap", Load(occlusion));
                m.SetFloat("_Smoothness", 1f); // the mask's alpha holds the real smoothness
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
            });
            return _ => material;
        }

        static Material Flat(string folder, string name, string hex, float metallic, float smoothness)
        {
            return LoadOrCreate($"{Root}/{folder}/Materials/{name}.mat", m =>
            {
                ColorUtility.TryParseHtmlString(hex, out var colour);
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
            });
        }

        static Material LoadOrCreate(string path, System.Action<Material> configure)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(path));
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            configure(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Imports a model and points each of its material slots at one of our URP materials.</summary>
        static GameObject ImportModel(string path, System.Func<string, Material> materialFor, bool lightmapUvs)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.generateSecondaryUV = lightmapUvs;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();

            var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
            foreach (var m in embedded)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), materialFor(m.name));
            if (embedded.Length > 0) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static GameObject BuildProp(string folder, string modelName, string prefabName,
            System.Func<string, Material> materialFor, float scale = 1f, bool lightmapUvs = false)
        {
            var model = ImportModel($"{Root}/{folder}/Models/{modelName}.fbx", materialFor, lightmapUvs);
            return BuildPrefab(folder, prefabName, model, scale, (root, instance) =>
            {
                // Slots the FBX left empty get the fallback material instead of Unity's default one.
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = renderer.sharedMaterials
                        .Select(m => m != null && AssetDatabase.GetAssetPath(m).StartsWith(Root) ? m : materialFor(""))
                        .ToArray();

                var bounds = RenderBounds(root);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            });
        }

        static GameObject BuildBridge(Dictionary<string, Material> shared)
        {
            var model = ImportModel($"{Root}/Bridge/Models/bridge.fbx", name =>
                shared[name == "bucket" ? "Bucket" : name == "earth" ? "Earth" : name == "water" ? "Water" : "Wood"],
                lightmapUvs: true);

            return BuildPrefab("Bridge", "OC_Bridge", model, 1f, (root, instance) =>
            {
                // Walkable surfaces need their real shape; the water stays non-solid.
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.name == "Water") continue;
                    if (filter.name == "Bucket") filter.gameObject.AddComponent<BoxCollider>();
                    else filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
            });
        }

        static GameObject BuildPrefab(string folder, string prefabName, GameObject model, float scale,
            System.Action<GameObject, GameObject> configure)
        {
            var path = $"{Root}/{folder}/Prefabs/{prefabName}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(path));

            var root = new GameObject(prefabName);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                instance.transform.localScale *= scale;
                configure(root, instance);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Lines every prefab up on the ground so the pack can be checked at a glance.</summary>
        static void BuildTestScene(List<GameObject> prefabs)
        {
            if (File.Exists(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            const float gap = 0.25f, rowWidth = 5f;
            float x = 0f, z = 0f, rowDepth = 0f;
            foreach (var prefab in prefabs)
            {
                var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var b = RenderBounds(item);
                if (x > 0f && x + b.size.x > rowWidth) { x = 0f; z -= rowDepth + gap; rowDepth = 0f; }
                // Place the bounds' front-left-bottom corner on the cursor, whatever the model's pivot is.
                item.transform.position = new Vector3(x - b.min.x, -b.min.y, z - b.max.z);
                x += b.size.x + gap;
                rowDepth = Mathf.Max(rowDepth, b.size.z);
            }
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        public static Bounds RenderBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent.Replace('\\', '/'), Path.GetFileName(folder));
        }
    }
}
