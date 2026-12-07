using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Re-runnable, non-destructive performance optimizer for The Road Back.
    /// Keeps one single scene while applying PC (Standalone) vs WebGL texture overrides,
    /// FBX mesh compression, foliage/decal shadow pruning, and Occlusion Culling.
    /// </summary>
    public static class RoadBackPerformanceOptimizer
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        private static readonly string[] ArtRoots = { "Assets/_Project/Art" };

        private static readonly string[] HeroKeywords =
        {
            "00_Vintage_Crash_Car",
            "07_Radio_Relay_Tower",
            "08_Rescue",
            "25_Compound",
            "24_compound",
            "RoadWorks",
            "Official",
            "asphalt",
            "coupe",
            "brick_base",
            "brick_albedo"
        };

        private static readonly string[] NoShadowKeywords =
        {
            "fern_02",
            "grass_medium",
            "weed_plant",
            "moss_01",
            "UndergrowthBushes",
            "Fern and sedge",
            "FernsAndGrass",
            "Impact debris",
            "Interrupted tyre scuff",
            "Decal",
            "OilSlick",
            "Puddle",
            "RoadPaint",
            "Road Paint",
            "paint"
        };

        [MenuItem("Tools/FWF/RoadBack/Performance/Run Full Optimization Pass (PC + WebGL)")]
        public static void RunAll()
        {
            OptimizeArtTexturesForPcAndWebGL();
            OptimizeArtMeshes();
            OptimizeGrassTuftMeshes();
            OptimizeRoadBackScene();
            Debug.Log("[RoadBack Perf] Full performance optimization pass complete.");
        }

        [MenuItem("Tools/FWF/RoadBack/Performance/1. Optimize Art Textures (PC + WebGL Overrides)")]
        public static void OptimizeArtTexturesForPcAndWebGL()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", ArtRoots);
            int modified = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path)) continue;
                    if (path.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase)
                        || path.IndexOf("/HDRI/", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    bool isHero = IsHeroAsset(path);
                    bool isNormal = importer.textureType == TextureImporterType.NormalMap
                                    || path.IndexOf("_normal", StringComparison.OrdinalIgnoreCase) >= 0
                                    || path.IndexOf("_nor_", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isMask = path.IndexOf("_mask", StringComparison.OrdinalIgnoreCase) >= 0
                                  || path.IndexOf("_arm", StringComparison.OrdinalIgnoreCase) >= 0
                                  || path.IndexOf("_rough", StringComparison.OrdinalIgnoreCase) >= 0
                                  || path.IndexOf("_ao", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isExr = path.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);

                    int pcMaxSize = isMask ? 1024 : 2048;
                    int webMaxSize = isHero && !isMask && !isNormal ? 1024 : (isMask ? 256 : 512);

                    bool dirty = false;

                    if (isNormal && importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        dirty = true;
                    }

                    if (!importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = true;
                        dirty = true;
                    }

                    if (importer.isReadable)
                    {
                        importer.isReadable = false;
                        dirty = true;
                    }

                    if (importer.maxTextureSize != pcMaxSize)
                    {
                        importer.maxTextureSize = pcMaxSize;
                        dirty = true;
                    }

                    if (importer.textureCompression != TextureImporterCompression.Compressed)
                    {
                        importer.textureCompression = TextureImporterCompression.Compressed;
                        dirty = true;
                    }

                    // PC / Standalone: full crisp 2K diffuse & normals (1K masks), hardware-compressed (BC7/BC5)
                    dirty |= ApplyPlatformOverride(importer, "Standalone", pcMaxSize,
                        crunch: false, compressionQuality: 100,
                        format: TextureImporterFormat.Automatic);

                    // WebGL: compact 256-1024 textures with Crunch compression for browser download/VRAM limits
                    dirty |= ApplyPlatformOverride(importer, "WebGL", webMaxSize,
                        crunch: !isNormal, compressionQuality: 50,
                        format: TextureImporterFormat.Automatic);

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                        modified++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[RoadBack Perf] Texture optimization complete: updated {modified}/{guids.Length} art textures (PC 1024-2048 crisp, WebGL 256-1024 Crunched).");
        }

        [MenuItem("Tools/FWF/RoadBack/Performance/2b. Optimize Grass Tuft Meshes")]
        public static void OptimizeGrassTuftMeshes()
        {
            // Slims RB_SedgeNear (240 -> 48 tris) and RB_SedgeFar (85 -> 18 tris) with slightly wider blades
            // so silhouette stays lush while cutting ~4M grass triangles per frame across all presets.
            RebuildTuftMesh("Assets/_Project/Features/RoadBack/Materials/RB_SedgeNear.asset", blades: 16, widthScale: 1.55f);
            RebuildTuftMesh("Assets/_Project/Features/RoadBack/Materials/RB_SedgeFar.asset", blades: 6, widthScale: 2.15f);
            AssetDatabase.SaveAssets();
            Debug.Log("[RoadBack Perf] Rebuilt RB_SedgeNear (48 tris) and RB_SedgeFar (18 tris) grass tuft meshes.");
        }

        private static void RebuildTuftMesh(string assetPath, int blades, float widthScale)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null) return;

            var rng = new System.Random(815);
            float Rand() => (float)rng.NextDouble();
            var v = new List<Vector3>(blades * 5);
            var uv = new List<Vector2>(blades * 5);
            var norm = new List<Vector3>(blades * 5);
            var tris = new List<int>(blades * 9);

            for (int b = 0; b < blades; b++)
            {
                float a = Rand() * Mathf.PI * 2f;
                float radius = 0.34f * Mathf.Sqrt(Rand());
                float heading = a + (Rand() - 0.5f) * 2f;
                var root = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                var dir = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
                var side = Vector3.Cross(Vector3.up, dir);
                float h = 0.24f + Rand() * 0.48f;
                float reach = 0.14f + Rand() * 0.36f;
                float w = (0.012f + Rand() * 0.014f) * widthScale;
                float band = rng.Next(8) / 8f;
                float u = band + 0.0625f;

                int idx = v.Count;
                for (int j = 0; j < 2; j++)
                {
                    float t = j * 0.48f;
                    var axis = root + Vector3.up * (h * t) + dir * (reach * t * t);
                    float width = w * (1f - t * 0.52f);
                    v.Add(axis - side * width);
                    v.Add(axis + side * width);
                    uv.Add(new Vector2(u - 0.055f, t));
                    uv.Add(new Vector2(u + 0.055f, t));
                    norm.Add((Vector3.up * 0.85f + dir * 0.33f - side * 0.13f).normalized);
                    norm.Add((Vector3.up * 0.85f + dir * 0.33f + side * 0.13f).normalized);
                }
                v.Add(root + Vector3.up * (h * 0.94f) + dir * reach);
                uv.Add(new Vector2(u, 1f));
                norm.Add(Vector3.up);

                // 3 triangles per blade (base quad + tapered tip)
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
            }

            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetNormals(norm);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }

        [MenuItem("Tools/FWF/RoadBack/Performance/2. Optimize FBX Mesh Compression")]
        public static void OptimizeArtMeshes()
        {
            var guids = AssetDatabase.FindAssets("t:Model", ArtRoots);
            int modified = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path)) continue;
                    if (path.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase)
                        || path.IndexOf("/HDRI/", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null) continue;

                    bool dirty = false;
                    if (importer.meshCompression != ModelImporterMeshCompression.Medium)
                    {
                        importer.meshCompression = ModelImporterMeshCompression.Medium;
                        dirty = true;
                    }
                    if (!importer.optimizeMeshPolygons)
                    {
                        importer.optimizeMeshPolygons = true;
                        dirty = true;
                    }
                    if (!importer.optimizeMeshVertices)
                    {
                        importer.optimizeMeshVertices = true;
                        dirty = true;
                    }
                    if (importer.isReadable)
                    {
                        importer.isReadable = false;
                        dirty = true;
                    }

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                        modified++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[RoadBack Perf] Mesh optimization complete: updated {modified}/{guids.Length} models (Medium compression + vertex/poly optimize).");
        }

        [MenuItem("Tools/FWF/RoadBack/Performance/3. Optimize Scene Shadows & Bake Occlusion")]
        public static void OptimizeRoadBackScene()
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[RoadBack Perf] Scene not found: {ScenePath}");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            int shadowsDisabled = 0;
            int markedStatic = 0;

            // 1. Keep LOD0/LOD1 tree leaf shadows enabled for full High-preset atmosphere; only disable shadows on far LOD2+.
            // Also restore boulder_01 LODGroup overrides to prefab defaults so High keeps crisp hero rock shading.
            var lodGroups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include);
            var nearLeafRenderers = new HashSet<Renderer>();
            foreach (var lg in lodGroups)
            {
                if (lg.name.IndexOf("boulder_01", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(lg))
                    {
                        PrefabUtility.RevertObjectOverride(lg, InteractionMode.AutomatedAction);
                    }
                    else
                    {
                        var blods = lg.GetLODs();
                        if (blods.Length >= 3)
                        {
                            blods[0].screenRelativeTransitionHeight = 0.25f;
                            blods[1].screenRelativeTransitionHeight = 0.12f;
                            blods[2].screenRelativeTransitionHeight = 0.05f;
                            if (blods.Length >= 4) blods[3].screenRelativeTransitionHeight = 0.01f;
                            lg.SetLODs(blods);
                            EditorUtility.SetDirty(lg);
                        }
                    }
                }

                var lods = lg.GetLODs();
                for (int level = 0; level < lods.Length; level++)
                {
                    foreach (var r in lods[level].renderers)
                    {
                        if (r == null) continue;
                        if (level < 2)
                        {
                            nearLeafRenderers.Add(r);
                            if (r is MeshRenderer lmr && IsTreeLeafShader(lmr) && lmr.shadowCastingMode == ShadowCastingMode.Off)
                            {
                                lmr.shadowCastingMode = ShadowCastingMode.On;
                                EditorUtility.SetDirty(lmr);
                            }
                        }
                        else if (r.shadowCastingMode != ShadowCastingMode.Off)
                        {
                            r.shadowCastingMode = ShadowCastingMode.Off;
                            EditorUtility.SetDirty(r);
                            shadowsDisabled++;
                        }
                    }
                }
            }

            // 2. Prune shadow casting on small foliage, decals, and tiny props; mark large immobile scenery for Occlusion Culling
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
            foreach (var mr in renderers)
            {
                if (mr == null) continue;
                var go = mr.gameObject;

                if (mr.shadowCastingMode != ShadowCastingMode.Off && ShouldDisableShadows(mr))
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    EditorUtility.SetDirty(mr);
                    shadowsDisabled++;
                }

                if (CanMarkForOcclusion(go, mr))
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(go);
                    var desired = flags | StaticEditorFlags.OccludeeStatic;
                    // Only large opaque structures act as occluders (avoid thin foliage/fences causing pop-in)
                    if (mr.bounds.size.magnitude >= 3.2f && !IsFoliageOrTransparent(mr))
                    {
                        desired |= StaticEditorFlags.OccluderStatic;
                    }
                    if (desired != flags)
                    {
                        GameObjectUtility.SetStaticEditorFlags(go, desired);
                        EditorUtility.SetDirty(go);
                        markedStatic++;
                    }
                }
            }

            // 3. Optimize terrain shadow casting & fog-matched tree draw distances (solid night fog hides >55m)
            foreach (var terrain in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                if (terrain.shadowCastingMode == ShadowCastingMode.TwoSided)
                    terrain.shadowCastingMode = ShadowCastingMode.On;
                if (terrain.treeDistance > 62f)
                    terrain.treeDistance = 62f;
                if (terrain.treeBillboardDistance > 36f)
                    terrain.treeBillboardDistance = 36f;
                if (terrain.treeMaximumFullLODCount > 18)
                    terrain.treeMaximumFullLODCount = 18;
                EditorUtility.SetDirty(terrain);
            }

            // 4. Match main camera far clip to night fog extinction (~55m opaque black fog)
            var mainCam = Camera.main;
            if (mainCam != null && mainCam.farClipPlane > 70f)
            {
                mainCam.farClipPlane = 70f;
                EditorUtility.SetDirty(mainCam);
            }

            // Disable empty PostProcess Volume with 0 active overrides so URP skips redundant post passes
            foreach (var vol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include))
            {
                if (vol.enabled && (vol.profile == null || vol.profile.components.Count == 0 || !vol.profile.components.Any(c => c.active)))
                {
                    vol.enabled = false;
                    EditorUtility.SetDirty(vol);
                }
            }

            // 5. Bake Occlusion Culling
            StaticOcclusionCulling.smallestOccluder = 4.5f;
            StaticOcclusionCulling.smallestHole = 0.35f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            bool baked = StaticOcclusionCulling.Compute();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // Report live scene metrics after pass
            int activeShadowCasters = renderers.Count(r => r != null && r.gameObject.activeInHierarchy && r.shadowCastingMode != ShadowCastingMode.Off);
            long texBytes = EstimateSceneTextureBytes(renderers);
            Debug.Log($"[RoadBack Perf] Scene pass complete: disabledShadows={shadowsDisabled}, activeShadowCasters={activeShadowCasters}/{renderers.Length}, markedOcclusion={markedStatic}, occlusionBaked={baked} (umbraBytes={StaticOcclusionCulling.umbraDataSize}), estTexVRAM={texBytes / (1024f * 1024f):F1} MB");
        }

        private static bool ApplyPlatformOverride(TextureImporter importer, string platform, int maxSize,
            bool crunch, int compressionQuality, TextureImporterFormat format)
        {
            var current = importer.GetPlatformTextureSettings(platform);
            bool needsChange = !current.overridden
                               || current.maxTextureSize != maxSize
                               || current.crunchedCompression != crunch
                               || (crunch && current.compressionQuality != compressionQuality)
                               || current.format != format;
            if (!needsChange) return false;

            current.name = platform;
            current.overridden = true;
            current.maxTextureSize = maxSize;
            current.format = format;
            current.textureCompression = TextureImporterCompression.Compressed;
            current.crunchedCompression = crunch;
            current.compressionQuality = compressionQuality;
            importer.SetPlatformTextureSettings(current);
            return true;
        }

        private static bool IsHeroAsset(string path)
        {
            for (int i = 0; i < HeroKeywords.Length; i++)
            {
                if (path.IndexOf(HeroKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool ShouldDisableShadows(MeshRenderer mr)
        {
            string name = mr.gameObject.name;
            string parentName = mr.transform.parent != null ? mr.transform.parent.name : string.Empty;
            var mf = mr.GetComponent<MeshFilter>();
            string meshName = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : string.Empty;

            for (int i = 0; i < NoShadowKeywords.Length; i++)
            {
                string kw = NoShadowKeywords[i];
                if (name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                    || parentName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                    || meshName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            // Tiny non-interactive decorative clutter (< 0.65m diagonal) rarely contributes meaningful shadows
            if (mr.bounds.size.magnitude < 0.65f && mr.GetComponentInParent<RoadBackInteractable>() == null)
            {
                return true;
            }

            return false;
        }

        private static bool IsTreeLeafShader(MeshRenderer mr)
        {
            foreach (var mat in mr.sharedMaterials)
            {
                if (mat != null && mat.shader != null &&
                    mat.shader.name.IndexOf("Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsFoliageOrTransparent(MeshRenderer mr)
        {
            foreach (var mat in mr.sharedMaterials)
            {
                if (mat == null || mat.shader == null) continue;
                string sh = mat.shader.name;
                if (sh.IndexOf("Leaves", StringComparison.OrdinalIgnoreCase) >= 0
                    || sh.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0
                    || sh.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0
                    || mat.renderQueue >= (int)RenderQueue.AlphaTest)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool CanMarkForOcclusion(GameObject go, MeshRenderer mr)
        {
            if (go == null || !go.activeInHierarchy) return false;
            if (go.GetComponentInParent<RoadBackPlayerController>() != null) return false;
            if (go.GetComponentInParent<StalkerController>() != null) return false;
            if (go.GetComponentInParent<NavMeshAgent>() != null) return false;
            if (go.GetComponentInParent<WindGateController>() != null) return false;
            if (go.GetComponentInParent<RadioRoomDoorLatch>() != null) return false;
            if (go.GetComponentInParent<HangingTinTag>() != null) return false;
            if (go.GetComponentInParent<RoadBackInteractable>() != null) return false;
            if (go.GetComponentInParent<Light>() != null) return false;
            if (go.GetComponentInParent<ParticleSystem>() != null) return false;

            string name = go.name;
            if (name.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (mr.transform.parent != null && mr.transform.parent.name == "Map-wide rainfall") return false;

            return true;
        }

        private static long EstimateSceneTextureBytes(MeshRenderer[] renderers)
        {
            var textures = new HashSet<Texture>();
            foreach (var mr in renderers)
            {
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                foreach (var mat in mr.sharedMaterials)
                {
                    if (mat == null || mat.shader == null) continue;
                    int count = mat.shader.GetPropertyCount();
                    for (int p = 0; p < count; p++)
                    {
                        if (mat.shader.GetPropertyType(p) != ShaderPropertyType.Texture) continue;
                        var tex = mat.GetTexture(mat.shader.GetPropertyNameId(p));
                        if (tex != null) textures.Add(tex);
                    }
                }
            }

            long total = 0;
            foreach (var tex in textures) total += Profiler.GetRuntimeMemorySizeLong(tex);
            return total;
        }
    }
}
