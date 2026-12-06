using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Configures Poly Haven CC0 textures, normal maps, HDRI cubemap, URP Lit PBR materials,
    /// Resident Evil-style ACES post-processing VolumeProfile, and model auto-fitting helpers.
    /// </summary>
    public static class RoadBackAssetPipeline
    {
        public const string PolyHavenRoot = "Assets/_Project/Art/PolyHaven";
        public const string MaterialsDir = "Assets/_Project/Features/RoadBack/Materials/PBR";
        public const string ProfilePath = "Assets/_Project/Features/RoadBack/Materials/RoadBack_HorrorVolume.asset";
        public const string SkyboxMatPath = "Assets/_Project/Features/RoadBack/Materials/M_RB_StormSkybox.mat";

        private static readonly Dictionary<string, Material> ModelMaterialCache = new Dictionary<string, Material>();

        public static void PreparePolyHavenImporters()
        {
            // Ensure all normal maps & HDRI cubemap have proper Unity import settings
            string[] allGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { PolyHavenRoot });
            bool changed = false;

            foreach (var guid in allGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                string lower = path.ToLowerInvariant();
                bool dirty = false;

                if (lower.EndsWith(".hdr") || lower.EndsWith(".exr"))
                {
                    if (lower.Contains("/hdri/"))
                    {
                        if (importer.textureShape != TextureImporterShape.TextureCube)
                        {
                            importer.textureShape = TextureImporterShape.TextureCube;
                            importer.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                            importer.sRGBTexture = false;
                            importer.maxTextureSize = 2048;
                            dirty = true;
                        }
                    }
                    else if (lower.Contains("_nor_gl"))
                    {
                        if (importer.textureType != TextureImporterType.NormalMap)
                        {
                            importer.textureType = TextureImporterType.NormalMap;
                            importer.maxTextureSize = 1024;
                            dirty = true;
                        }
                    }
                }
                else
                {
                    if (lower.Contains("_nor_gl") && importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }
                    if (importer.maxTextureSize > 2048)
                    {
                        importer.maxTextureSize = 2048;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    changed = true;
                }
            }

            if (changed) AssetDatabase.Refresh();
        }

        public static Dictionary<string, Material> CreatePbrMaterials()
        {
            Directory.CreateDirectory(MaterialsDir);
            ModelMaterialCache.Clear();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpLit == null)
            {
                throw new System.InvalidOperationException("Universal Render Pipeline/Lit shader not found.");
            }

            var d = new Dictionary<string, Material>();

            // Surface PBR materials using Poly Haven 2K maps (tuned for wet rain-slick horror look)
            d["Road"] = BuildTexturePbrMat("M_RB_WetAsphalt", urpLit, "worn_asphalt",
                new Color(0.58f, 0.62f, 0.65f), 0.72f, 0.04f, new Vector2(1.5f, 1.5f));
            d["Earth"] = BuildTexturePbrMat("M_RB_MudLeaves", urpLit, "brown_mud_leaves_01",
                new Color(0.66f, 0.68f, 0.64f), 0.56f, 0.0f, new Vector2(1.6f, 1.6f));
            d["BaseGround"] = BuildTexturePbrMat("M_RB_ForestMud", urpLit, "mud_forest",
                new Color(0.55f, 0.58f, 0.54f), 0.45f, 0.0f, new Vector2(24f, 16f));
            d["Pad"] = BuildTexturePbrMat("M_RB_ConcretePad", urpLit, "brushed_concrete_2",
                new Color(0.68f, 0.72f, 0.70f), 0.52f, 0.0f, new Vector2(3f, 3f));
            d["Wall"] = BuildTexturePbrMat("M_RB_MossyRock", urpLit, "mossy_rock",
                new Color(0.65f, 0.72f, 0.66f), 0.42f, 0.0f, new Vector2(1.5f, 1.5f));
            d["RockCliff"] = BuildTexturePbrMat("M_RB_RockCliff", urpLit, "rock_wall_10",
                new Color(0.62f, 0.68f, 0.65f), 0.38f, 0.0f, new Vector2(2f, 1.5f));
            d["Structure"] = BuildTexturePbrMat("M_RB_CrackedConcrete", urpLit, "cracked_concrete_wall",
                new Color(0.64f, 0.68f, 0.66f), 0.35f, 0.0f, new Vector2(2f, 1.2f));
            d["CorrugatedRust"] = BuildTexturePbrMat("M_RB_CorrugatedRust", urpLit, "rusty_corrugated_iron",
                new Color(0.74f, 0.74f, 0.72f), 0.48f, 0.55f, new Vector2(2f, 1.2f));
            d["CorrugatedWorn"] = BuildTexturePbrMat("M_RB_CorrugatedWorn", urpLit, "worn_corrugated_iron",
                new Color(0.70f, 0.74f, 0.74f), 0.52f, 0.58f, new Vector2(2f, 1.2f));
            d["Metal"] = BuildTexturePbrMat("M_RB_RustyMetal", urpLit, "rusty_metal_04",
                new Color(0.72f, 0.72f, 0.70f), 0.52f, 0.68f, new Vector2(1.5f, 1.5f));
            d["Wood"] = BuildTexturePbrMat("M_RB_WetPlanks", urpLit, "weathered_brown_planks",
                new Color(0.68f, 0.66f, 0.62f), 0.55f, 0.0f, new Vector2(1.4f, 1.4f));
            d["CreakyWood"] = BuildTexturePbrMat("M_RB_CreakyPlanks", urpLit, "weathered_brown_planks",
                new Color(0.84f, 0.76f, 0.62f), 0.46f, 0.0f, new Vector2(1.6f, 1.6f));

            // Water (prefer IgniteCoders Simple Water Shader URP material if present!)
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/IgniteCoders/Simple Water Shader/Resources/Water_mat_01.mat");
            if (waterMat == null)
            {
                waterMat = EnsureSolidMat("M_RB_WaterFallback", urpLit, new Color(0.08f, 0.22f, 0.28f), 0.88f, 0.1f);
            }
            d["Water"] = waterMat;

            // Tarp, lights, paper, signage, and subtle stalker accents
            d["TarpOrange"] = BuildTexturePbrMat("M_RB_TarpOrange", urpLit, "cracked_concrete_wall",
                new Color(0.82f, 0.34f, 0.10f), 0.44f, 0.0f, new Vector2(2f, 2f));
            d["Amber"] = EnsureSolidMat("M_RB_AmberEmissive", urpLit, new Color(1.0f, 0.62f, 0.12f), 0.6f, 0.1f, true, 2.2f);
            d["AccentGreen"] = EnsureSolidMat("M_RB_GreenEmissive", urpLit, new Color(0.22f, 0.85f, 0.45f), 0.5f, 0.1f, true, 1.4f);
            d["AccentRed"] = EnsureSolidMat("M_RB_RedSignal", urpLit, new Color(0.82f, 0.14f, 0.10f), 0.45f, 0.15f, true, 1.2f);
            d["StalkerBody"] = BuildTexturePbrMat("M_RB_StalkerCoat", urpLit, "mud_forest",
                new Color(0.16f, 0.18f, 0.19f), 0.48f, 0.0f, new Vector2(2f, 2f));
            d["StalkerStripe"] = EnsureSolidMat("M_RB_StalkerStripeCloth", urpLit, new Color(0.88f, 0.86f, 0.78f), 0.2f, 0.0f, true, 0.35f);
            d["Paper"] = BuildTexturePbrMat("M_RB_WeatheredPaper", urpLit, "brushed_concrete_2",
                new Color(0.88f, 0.84f, 0.74f), 0.18f, 0.0f, new Vector2(1f, 1f));
            d["RainDrop"] = EnsureSolidMat("M_RB_RainDrop", urpUnlit != null ? urpUnlit : urpLit,
                new Color(0.75f, 0.85f, 0.92f, 0.45f), 0.1f, 0.0f);

            // Upgrade flat placeholder materials for Official Bridge & Official RadioKit (non-destructive scene overrides)
            d["OfficialRadioMetal"] = BuildTexturePbrMat("M_RB_OfficialRadioMetal", urpLit, "rusty_metal_04",
                new Color(0.32f, 0.36f, 0.35f), 0.48f, 0.72f, new Vector2(2f, 2f));
            d["OfficialRadioDark"] = BuildTexturePbrMat("M_RB_OfficialRadioDark", urpLit, "brushed_concrete_2",
                new Color(0.18f, 0.20f, 0.21f), 0.38f, 0.35f, new Vector2(2f, 2f));

            return d;
        }

        public static Material CreateStormSkyboxMaterial()
        {
            Shader skyShader = Shader.Find("Skybox/Cubemap");
            if (skyShader == null) return null;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (mat == null)
            {
                mat = new Material(skyShader);
                AssetDatabase.CreateAsset(mat, SkyboxMatPath);
            }
            else
            {
                mat.shader = skyShader;
            }

            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>($"{PolyHavenRoot}/HDRI/approaching_storm/approaching_storm_2k.hdr");
            if (cube != null && mat.HasProperty("_Tex"))
            {
                mat.SetTexture("_Tex", cube);
            }
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(0.34f, 0.42f, 0.45f, 1f));
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 0.68f);
            if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", 140f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static VolumeProfile CreateHorrorVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out ColorAdjustments color)) color = profile.Add<ColorAdjustments>(true);
            color.postExposure.overrideState = true;
            color.postExposure.value = -0.15f;
            color.contrast.overrideState = true;
            color.contrast.value = 18f;
            color.saturation.overrideState = true;
            color.saturation.value = -16f;
            color.colorFilter.overrideState = true;
            color.colorFilter.value = new Color(0.87f, 0.95f, 0.96f, 1f);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.48f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.34f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.46f;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.02f, 0.05f, 0.05f, 1f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        public static Material GetOrCreateModelMaterial(string modelId, bool alphaCutout = false, float smoothness = 0.42f, float metallic = 0.0f)
        {
            string key = $"{modelId}_{alphaCutout}";
            if (ModelMaterialCache.TryGetValue(key, out var cached) && cached != null) return cached;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            string matPath = $"{MaterialsDir}/M_PH_{modelId}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            string texDir = $"{PolyHavenRoot}/Models/{modelId}/textures";
            Texture2D diff = FindFirstTexture(texDir, "_diff_");
            Texture2D norm = FindFirstTexture(texDir, "_nor_gl_");
            Texture2D ao = FindFirstTexture(texDir, "_ao_");
            Texture2D emis = FindFirstTexture(texDir, "_emissive_");

            if (diff != null) mat.SetTexture("_BaseMap", diff);
            mat.SetColor("_BaseColor", alphaCutout ? new Color(0.76f, 0.82f, 0.74f) : new Color(0.82f, 0.85f, 0.83f));
            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.0f);
            }
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.85f);
            }
            if (emis != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emis);
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.35f) * 1.4f);
            }

            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;

            if (alphaCutout)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.38f);
                mat.SetFloat("_Cull", 0f); // Double-sided foliage
                mat.EnableKeyword("_ALPHATEST_ON");
            }

            EditorUtility.SetDirty(mat);
            ModelMaterialCache[key] = mat;
            return mat;
        }

        public static GameObject SpawnPolyHavenModel(
            string modelId,
            string instanceName,
            Vector3 groundPos,
            float yawDeg,
            float targetMaxHeightOrSize,
            Transform parent,
            bool stripColliders = true,
            bool alphaCutout = false,
            float smoothness = 0.45f,
            float metallic = 0.0f,
            bool uniformByHeight = true)
        {
            string modelDir = $"{PolyHavenRoot}/Models/{modelId}";
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { modelDir });
            if (guids.Length == 0) return null;

            string fbxPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return null;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.name = instanceName;
            inst.transform.SetParent(parent);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var mat = GetOrCreateModelMaterial(modelId, alphaCutout, smoothness, metallic);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }

            if (stripColliders)
            {
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(c);
                }
            }

            Bounds b = CalculateBounds(inst);
            if (b.size.sqrMagnitude > 0.0001f && targetMaxHeightOrSize > 0f)
            {
                float denom = uniformByHeight ? Mathf.Max(0.05f, b.size.y) : Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.z));
                float s = targetMaxHeightOrSize / denom;
                inst.transform.localScale = Vector3.one * s;
            }

            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Bounds after = CalculateBounds(inst);
            Vector3 offset = new Vector3(groundPos.x - after.center.x, groundPos.y - after.min.y, groundPos.z - after.center.z);
            inst.transform.position += offset;
            return inst;
        }

        public static GameObject SpawnPrefabAtGround(
            string assetPath,
            string instanceName,
            Vector3 groundPos,
            float yawDeg,
            float scale,
            Transform parent,
            bool stripColliders = true,
            float sinkY = 0f)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) return null;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.name = instanceName;
            inst.transform.SetParent(parent);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = Vector3.one * scale;

            if (stripColliders)
            {
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(c);
                }
            }

            Bounds b = CalculateBounds(inst);
            if (b.size.sqrMagnitude > 0.0001f)
            {
                Vector3 offset = new Vector3(groundPos.x - b.center.x, groundPos.y - b.min.y - sinkY, groundPos.z - b.center.z);
                inst.transform.position += offset;
            }
            else
            {
                inst.transform.position = groundPos - new Vector3(0f, sinkY, 0f);
            }
            return inst;
        }

        public static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static Material BuildTexturePbrMat(
            string matName,
            Shader shader,
            string polyHavenTexId,
            Color tint,
            float smoothness,
            float metallic,
            Vector2 tiling)
        {
            string matPath = $"{MaterialsDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            string dir = $"{PolyHavenRoot}/Textures/{polyHavenTexId}";
            Texture2D diff = FindFirstTexture(dir, "_diff_");
            Texture2D norm = FindFirstTexture(dir, "_nor_gl_");
            Texture2D ao = FindFirstTexture(dir, "_ao_");

            if (diff != null) mat.SetTexture("_BaseMap", diff);
            mat.SetColor("_BaseColor", tint);
            mat.SetTextureScale("_BaseMap", tiling);

            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.1f);
            }
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.85f);
            }

            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureSolidMat(
            string matName,
            Shader shader,
            Color color,
            float smoothness,
            float metallic,
            bool emissive = false,
            float emissionIntensity = 1.0f)
        {
            string matPath = $"{MaterialsDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emissionIntensity);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D FindFirstTexture(string dir, string containsToken)
        {
            if (!Directory.Exists(dir)) return null;
            string[] files = Directory.GetFiles(dir);
            foreach (var f in files)
            {
                string lower = Path.GetFileName(f).ToLowerInvariant();
                if (lower.EndsWith(".meta")) continue;
                if (lower.Contains(containsToken))
                {
                    string assetPath = f.Replace('\\', '/');
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                }
            }
            return null;
        }
    }
}
