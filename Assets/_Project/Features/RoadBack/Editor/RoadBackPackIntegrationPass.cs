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
    /// Re-runnable Unity import, URP material setup, and scene placement pass for
    /// Asset 08 (1991 Jeep Grand Wagoneer) and Packs 26-31 in RoadBack_Graybox.unity.
    /// Preserves FWF_Story (Sea, Official assets, Stalker_CableShed, Tower climb/beacon gameplay)
    /// and keeps all materials on Universal Render Pipeline/Lit with PC/WebGL texture overrides.
    /// </summary>
    public static class RoadBackPackIntegrationPass
    {
        public const string IntegrationRootName = "Pack26_31_Integration";
        private const string ModelsRoot = "Assets/_Project/Art/RoadBackModels";
        private const string PolyHavenRoot = "Assets/_Project/Art/PolyHaven/Textures";
        private const string TexExtractRoot = "Assets/_Project/Art/RoadBackModels/Textures_Packs26_31";
        private const string MatExtractRoot = "Assets/_Project/Features/RoadBack/Materials/Packs26_31";

        [Serializable]
        private class JeepMatEntry
        {
            public float[] baseColor;
            public float metallic;
            public float roughness;
            public string baseTex;
            public string normalTex;
        }

        private static readonly Dictionary<string, (string texPath, string phFolder, Color tint, float metallic, float smooth)> PackMaterialBindings =
            new Dictionary<string, (string, string, Color, float, float)>(StringComparer.OrdinalIgnoreCase)
            {
                // Pack 26 Guardrails
                ["M_Guardrail_GalvRust"]   = ($"{TexExtractRoot}/Custom/galvanized_rust_steel.png", "rusty_metal_04", Color.white, 0.62f, 0.36f),
                ["M_Guardrail_RustPost"]   = (null, "rusty_metal_04", new Color(0.62f, 0.42f, 0.32f, 1f), 0.68f, 0.28f),
                ["M_Guardrail_Bolts"]      = (null, "rusty_metal_04", new Color(0.45f, 0.35f, 0.30f, 1f), 0.72f, 0.30f),
                // Pack 27 Jersey Barriers & Roadblocks
                ["M_Jersey_RebarLoop"]     = (null, "rusty_metal_04", new Color(0.48f, 0.34f, 0.26f, 1f), 0.70f, 0.28f),
                ["M_Jersey_42_Side"]       = ($"{TexExtractRoot}/Custom/jersey_stripes_42.png", "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Jersey_42_End"]        = ($"{TexExtractRoot}/Custom/jersey_end_42.png",     "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Jersey_43_Side"]       = ($"{TexExtractRoot}/Custom/jersey_stripes_43.png", "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Jersey_43_End"]        = ($"{TexExtractRoot}/Custom/jersey_end_43.png",     "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Jersey_44_Side"]       = ($"{TexExtractRoot}/Custom/jersey_stripes_44.png", "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Jersey_44_End"]        = ($"{TexExtractRoot}/Custom/jersey_end_44.png",     "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_AFrame_Steel"]         = (null, "rusty_metal_04", new Color(0.65f, 0.48f, 0.38f, 1f), 0.65f, 0.30f),
                ["M_Sign_RoadClosed"]      = ($"{TexExtractRoot}/Custom/sign_road_closed.png",       "rusty_metal_04", Color.white, 0.16f, 0.40f),
                ["M_Sign_RedWhite"]        = ($"{TexExtractRoot}/Custom/sign_red_white_stripes.png", "rusty_metal_04", Color.white, 0.16f, 0.38f),
                ["M_Cone_RubberBase"]      = (null, "mud_forest", new Color(0.24f, 0.24f, 0.25f, 1f), 0.02f, 0.22f),
                ["M_Cone_OrangeDirty"]     = (null, "brushed_concrete_2", new Color(0.92f, 0.26f, 0.06f, 1f), 0.04f, 0.38f),
                ["M_Cone_WhiteReflective"] = (null, "brushed_concrete_2", new Color(0.88f, 0.88f, 0.85f, 1f), 0.08f, 0.45f),
                // Pack 28 Crouch-Only Blockade
                ["M_Blockade_ConcretePier"]     = (null, "cracked_concrete_wall", new Color(0.64f, 0.65f, 0.60f, 1f), 0.02f, 0.22f),
                ["M_Blockade_RustTruss"]        = (null, "rusty_metal_04", new Color(0.68f, 0.48f, 0.36f, 1f), 0.68f, 0.30f),
                ["M_Blockade_MainBeam"]         = (null, "rusty_metal_04", new Color(0.74f, 0.42f, 0.28f, 1f), 0.65f, 0.30f),
                ["M_Blockade_CorrugatedRoof"]   = (null, "rusty_corrugated_iron", Color.white, 0.58f, 0.32f),
                ["M_Blockade_LowClearanceSign"] = ($"{TexExtractRoot}/Custom/sign_low_clearance.png", "rusty_metal_04", Color.white, 0.14f, 0.42f),
                ["M_Blockade_MossyRock"]        = (null, "rock_wall_10", Color.white, 0.02f, 0.20f),
                ["M_Blockade_Ivy"]              = (null, "leaves_forest_ground", new Color(0.35f, 0.52f, 0.24f, 1f), 0.0f, 0.26f),
                ["M_Blockade_JerseySide"]       = ($"{TexExtractRoot}/Custom/jersey_stripes_42.png", "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Blockade_JerseyEnd"]        = ($"{TexExtractRoot}/Custom/jersey_end_42.png",     "cracked_concrete_wall", Color.white, 0.02f, 0.24f),
                ["M_Blockade_Loop"]             = (null, "rusty_metal_04", new Color(0.50f, 0.36f, 0.28f, 1f), 0.70f, 0.28f),
                // Pack 29 Climbable Radio Tower
                ["M_Tower_RustSteel"]    = (null, "rusty_metal_04", new Color(0.72f, 0.56f, 0.46f, 1f), 0.68f, 0.30f),
                ["M_Tower_GalvLadder"]   = ($"{TexExtractRoot}/Custom/galvanized_rust_steel.png", "rusty_metal_04", Color.white, 0.66f, 0.36f),
                ["M_Tower_GrateDeck"]    = (null, "rusty_corrugated_iron", new Color(0.78f, 0.62f, 0.52f, 1f), 0.64f, 0.32f),
                ["M_Tower_DishFace"]     = (null, "brushed_concrete_2", new Color(0.82f, 0.80f, 0.78f, 1f), 0.28f, 0.34f),
                ["M_Tower_ConcreteFoot"] = (null, "cracked_concrete_wall", Color.white, 0.02f, 0.22f),
                // Pack 30 Yard & Interior Clutter
                ["M_Clutter_OliveSteel"]       = ($"{TexExtractRoot}/Custom/olive_industrial_steel.png", "rusty_metal_04", Color.white, 0.48f, 0.36f),
                ["M_Clutter_RustSteel"]        = (null, "rusty_metal_04", new Color(0.68f, 0.48f, 0.38f, 1f), 0.68f, 0.28f),
                ["M_Clutter_GalvSteel"]        = ($"{TexExtractRoot}/Custom/galvanized_rust_steel.png", "rusty_metal_04", Color.white, 0.62f, 0.36f),
                ["M_Clutter_Concrete"]         = (null, "cracked_concrete_wall", Color.white, 0.02f, 0.22f),
                ["M_Clutter_WeatheredWood"]    = (null, "weathered_brown_planks", Color.white, 0.0f, 0.22f),
                ["M_Clutter_HVSign"]           = ($"{TexExtractRoot}/Custom/sign_high_voltage.png", "rusty_metal_04", Color.white, 0.16f, 0.42f),
                ["M_Clutter_CeramicInsulator"] = (null, "brushed_concrete_2", new Color(0.76f, 0.72f, 0.66f, 1f), 0.05f, 0.48f),
                ["M_Clutter_Sandbag"]          = (null, "mud_forest", new Color(0.42f, 0.44f, 0.34f, 1f), 0.0f, 0.18f),
                ["M_Clutter_TireRubber"]       = (null, "worn_asphalt", new Color(0.24f, 0.24f, 0.26f, 1f), 0.02f, 0.22f),
                ["M_Clutter_ArmoredCable"]     = (null, "worn_asphalt", new Color(0.30f, 0.31f, 0.34f, 1f), 0.12f, 0.30f),
                ["M_Clutter_DrumRed"]          = ($"{TexExtractRoot}/Custom/drum_red.png",  "rusty_metal_04", Color.white, 0.52f, 0.40f),
                ["M_Clutter_DrumBlue"]         = ($"{TexExtractRoot}/Custom/drum_blue.png", "rusty_metal_04", Color.white, 0.52f, 0.40f),
                ["M_Clutter_Cardboard"]        = (null, "weathered_brown_planks", new Color(0.95f, 0.88f, 0.68f, 1f), 0.0f, 0.18f),
                ["M_Clutter_OilSlick"]         = (null, null, new Color(0.015f, 0.018f, 0.022f, 1f), 0.08f, 0.92f),
                ["M_Clutter_RedCan"]           = (null, "rusty_metal_04", new Color(0.78f, 0.14f, 0.10f, 1f), 0.52f, 0.38f),
                ["M_Clutter_Toolbox"]          = (null, "rusty_metal_04", new Color(0.56f, 0.64f, 0.56f, 1f), 0.42f, 0.36f),
                // Pack 31 Horror Lights
                ["M_HorrorLight_RustIron"]   = (null, "rusty_metal_04", new Color(0.56f, 0.42f, 0.34f, 1f), 0.72f, 0.28f),
                ["M_HorrorLight_Galv"]       = ($"{TexExtractRoot}/Custom/galvanized_rust_steel.png", "rusty_metal_04", Color.white, 0.64f, 0.36f),
                ["M_HorrorLight_DeadGlass"]  = (null, null, new Color(0.06f, 0.07f, 0.07f, 1f), 0.10f, 0.72f),
                ["M_HorrorLight_YellowCord"] = (null, null, new Color(0.82f, 0.62f, 0.08f, 1f), 0.0f, 0.55f),
            };

        private static readonly string[] PackNames =
        {
            "08_Rescue_Utility_Truck",
            "26_Highway_Guardrail_Kit",
            "27_Jersey_Barriers_And_Roadblocks",
            "28_Crouch_Only_Roadway_Blockade",
            "29_Climbable_Radio_Relay_Tower",
            "30_Yard_And_Interior_Clutter_Kit",
            "31_Spooky_Horror_Lighting_Kit"
        };

        [MenuItem("Tools/FWF/RoadBack/Packs 26-31/1. Configure Imports & URP Materials")]
        public static string ConfigureImportsAndMaterials()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) throw new InvalidOperationException("URP Lit shader not found.");

            // Refresh first so Unity sees Custom/ (14 PNGs) and Jeep/ (109 PNGs + jeep_material_map.json)
            AssetDatabase.Refresh();

            int texConfigured = 0;
            string[] allTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexExtractRoot });
            foreach (var g in allTexGuids)
            {
                string tp = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
                if (ti == null) continue;

                bool isJeepTex = tp.IndexOf("/Jeep/", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isNormal = tp.IndexOf("_nor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                tp.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                tp.IndexOf("_nrm", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isNormal && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                }

                var pc = ti.GetPlatformTextureSettings("Standalone");
                pc.overridden = true;
                pc.maxTextureSize = isJeepTex ? 1024 : 2048;
                pc.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(pc);

                var web = ti.GetPlatformTextureSettings("WebGL");
                web.overridden = true;
                web.maxTextureSize = isJeepTex ? 256 : 512;
                web.textureCompression = TextureImporterCompression.Compressed;
                web.crunchedCompression = true;
                web.compressionQuality = 55;
                ti.SetPlatformTextureSettings(web);

                ti.SaveAndReimport();
                texConfigured++;
            }

            // Parse Jeep material map JSON cleanly (simple key-value parser for our generated JSON)
            var jeepMap = LoadJeepMaterialMap();

            int matsConfigured = 0;
            int matsTextured = 0;
            foreach (var pack in PackNames)
            {
                string fbxPath = $"{ModelsRoot}/{pack}/{pack}.fbx";
                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp == null)
                {
                    Debug.LogWarning($"[RoadBackPackIntegration] Missing FBX: {fbxPath}");
                    continue;
                }

                imp.meshCompression = ModelImporterMeshCompression.Medium;
                imp.isReadable = false;
                imp.importBlendShapes = false;
                imp.importCameras = false;
                imp.importLights = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.SaveAndReimport();

                string matDir = $"{MatExtractRoot}/{pack}";
                Directory.CreateDirectory(matDir);

                var subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
                foreach (var sub in subAssets)
                {
                    if (sub is Material mat)
                    {
                        string safeName = SanitizeFileName(mat.name);
                        string matPath = $"{matDir}/{safeName}.mat";
                        if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
                        {
                            AssetDatabase.ExtractAsset(mat, matPath);
                        }
                    }
                }

                AssetDatabase.WriteImportSettingsIfDirty(fbxPath);
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);

                string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { matDir });
                foreach (var g in matGuids)
                {
                    string mp = AssetDatabase.GUIDToAssetPath(g);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (m == null) continue;
                    bool bound = ConfigureUrpMaterial(m, urpLit, pack == "08_Rescue_Utility_Truck", jeepMap);
                    if (bound) matsTextured++;
                    EditorUtility.SetDirty(m);
                    matsConfigured++;
                }
            }

            AssetDatabase.SaveAssets();
            string msg = $"Configured {PackNames.Length} packs: {matsConfigured} URP materials ({matsTextured} with _BaseMap bound), {texConfigured} textures (PC+WebGL overrides).";
            Debug.Log("[RoadBackPackIntegration] " + msg);
            return msg;
        }

        private static Dictionary<string, JeepMatEntry> LoadJeepMaterialMap()
        {
            var dict = new Dictionary<string, JeepMatEntry>(StringComparer.OrdinalIgnoreCase);
            string path = $"{TexExtractRoot}/Jeep/jeep_material_map.json";
            if (!File.Exists(path)) return dict;
            string json = File.ReadAllText(path);
            // Parse top-level entries generated by our Blender script: "MatName": { ... }
            int idx = 0;
            while (idx < json.Length)
            {
                int q1 = json.IndexOf('"', idx);
                if (q1 < 0) break;
                int q2 = json.IndexOf('"', q1 + 1);
                if (q2 < 0) break;
                string key = json.Substring(q1 + 1, q2 - q1 - 1);
                int brace1 = json.IndexOf('{', q2);
                if (brace1 < 0) break;
                int brace2 = json.IndexOf('}', brace1);
                if (brace2 < 0) break;
                string objJson = json.Substring(brace1, brace2 - brace1 + 1);
                try
                {
                    var entry = JsonUtility.FromJson<JeepMatEntry>(objJson);
                    if (entry != null) dict[key] = entry;
                }
                catch { }
                idx = brace2 + 1;
            }
            return dict;
        }

        private static bool ConfigureUrpMaterial(Material m, Shader urpLit, bool isJeep, Dictionary<string, JeepMatEntry> jeepMap)
        {
            if (m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
            {
                m.shader = urpLit;
            }

            string lname = m.name.ToLowerInvariant();
            bool hasBaseMap = false;

            // 1. Emissive fixtures, reflectors, beacons & Jeep lights
            if (TryGetEmissionColor(lname, out Color emissive, out Color baseCol))
            {
                if (m.HasProperty("_BaseColor") && !isJeep) m.SetColor("_BaseColor", baseCol);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.78f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emissive);
                return false;
            }

            // 2. Jeep Grand Wagoneer exact material mapping from jeep_material_map.json
            if (isJeep)
            {
                if (jeepMap.TryGetValue(m.name, out var je))
                {
                    if (je.baseColor != null && je.baseColor.Length >= 3 && m.HasProperty("_BaseColor"))
                    {
                        float a = je.baseColor.Length >= 4 ? je.baseColor[3] : 1f;
                        m.SetColor("_BaseColor", new Color(je.baseColor[0], je.baseColor[1], je.baseColor[2], a));
                    }
                    if (!string.IsNullOrEmpty(je.baseTex))
                    {
                        var bt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexExtractRoot}/Jeep/{je.baseTex}");
                        if (bt != null)
                        {
                            m.SetTexture("_BaseMap", bt);
                            m.SetColor("_BaseColor", Color.white);
                            hasBaseMap = true;
                        }
                    }
                    if (!string.IsNullOrEmpty(je.normalTex))
                    {
                        var nt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexExtractRoot}/Jeep/{je.normalTex}");
                        if (nt != null)
                        {
                            m.SetTexture("_BumpMap", nt);
                            m.EnableKeyword("_NORMALMAP");
                        }
                    }
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Clamp01(je.metallic));
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Clamp(1f - je.roughness, 0.15f, 0.90f));
                }

                // Darken tire rubber cleanly so wheels look like wet off-road rubber in night storm
                if (lname.Contains("plastic_ridges") || lname.Contains("rubber"))
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.11f, 0.11f, 0.12f, 1f));
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
                }

                // Make Jeep windshield & cabin glass semi-transparent tinted URP glass
                if (lname.Contains("windshield") || lname.Contains("glass_window") || lname.Contains("rearglass"))
                {
                    m.SetFloat("_Surface", 1f); // Transparent
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    m.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.18f, 0.42f));
                    m.SetFloat("_Smoothness", 0.92f);
                }
                return hasBaseMap;
            }

            // 3. Packs 26-31 exact custom PNG + shared PolyHaven 2K PBR bindings (zero duplicate PolyHaven textures!)
            if (PackMaterialBindings.TryGetValue(m.name, out var spec))
            {
                Texture2D albedo = null;
                if (!string.IsNullOrEmpty(spec.texPath))
                {
                    albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.texPath);
                }
                else if (!string.IsNullOrEmpty(spec.phFolder))
                {
                    albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PolyHavenRoot}/{spec.phFolder}/{spec.phFolder}_diff_2k.jpg");
                }

                if (albedo != null)
                {
                    m.SetTexture("_BaseMap", albedo);
                    hasBaseMap = true;
                }

                if (!string.IsNullOrEmpty(spec.phFolder))
                {
                    var norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PolyHavenRoot}/{spec.phFolder}/{spec.phFolder}_nor_gl_2k.jpg");
                    if (norm != null)
                    {
                        m.SetTexture("_BumpMap", norm);
                        m.SetFloat("_BumpScale", 0.85f);
                        m.EnableKeyword("_NORMALMAP");
                    }
                }

                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", spec.tint);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", spec.metallic);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", spec.smooth);
            }
            return hasBaseMap;
        }

        private static bool TryGetEmissionColor(string lname, out Color emissive, out Color baseCol)
        {
            emissive = Color.black;
            baseCol = Color.white;
            if (lname.Contains("crimsonbeacon"))
            {
                baseCol = new Color(1.0f, 0.16f, 0.06f, 1f);
                emissive = new Color(3.2f, 0.32f, 0.10f, 1f);
                return true;
            }
            if (lname.Contains("pierlampglow"))
            {
                baseCol = new Color(1.0f, 0.36f, 0.10f, 1f);
                emissive = new Color(2.8f, 0.72f, 0.18f, 1f);
                return true;
            }
            if (lname.Contains("redreflector"))
            {
                baseCol = new Color(0.95f, 0.18f, 0.04f, 1f);
                emissive = new Color(1.35f, 0.24f, 0.05f, 1f);
                return true;
            }
            if (lname.Contains("flasherglow"))
            {
                baseCol = new Color(1.0f, 0.68f, 0.16f, 1f);
                emissive = new Color(2.6f, 1.45f, 0.24f, 1f);
                return true;
            }
            if (lname.Contains("coldfluorescent"))
            {
                baseCol = new Color(0.84f, 0.98f, 0.92f, 1f);
                emissive = new Color(2.2f, 2.7f, 2.4f, 1f);
                return true;
            }
            if (lname.Contains("warmbulkhead"))
            {
                baseCol = new Color(1.0f, 0.78f, 0.36f, 1f);
                emissive = new Color(2.6f, 1.65f, 0.45f, 1f);
                return true;
            }
            if (lname.Contains("coldhalogen"))
            {
                baseCol = new Color(0.94f, 0.98f, 1.0f, 1f);
                emissive = new Color(3.0f, 3.2f, 3.4f, 1f);
                return true;
            }
            if (lname.Contains("emitter_ch1.002"))
            {
                emissive = new Color(2.2f, 0.22f, 0.06f, 1f);
                return true;
            }
            if (lname.Contains("emitter_ch1") || lname.Contains("int_symbols_emissive"))
            {
                emissive = new Color(3.2f, 2.8f, 2.1f, 1f);
                return true;
            }
            return false;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Replace(' ', '_').Replace('/', '_').Replace('\\', '_');
        }

        [MenuItem("Tools/FWF/RoadBack/Packs 26-31/2. Place Assets in RoadBack Scene")]
        public static string PlaceAssetsInScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Leave Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != RoadBackGrayboxBuilder.ScenePath)
            {
                scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            }

            var visualDressing = GameObject.Find("VisualDressing");
            if (visualDressing == null) visualDressing = new GameObject("VisualDressing");

            var existing = visualDressing.transform.Find(IntegrationRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            var root = new GameObject(IntegrationRootName).transform;
            root.SetParent(visualDressing.transform, false);

            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var log = new List<string>();

            // 1. C9 — Asset 08: Replace 4 graybox cubes in RescueTruck with 1991 Jeep Grand Wagoneer
            PlaceAsset08RescueJeep(allTransforms, log);

            // 2. C3 — Pack 28: Replace ugly fallen log / stump / hop lane with Crouch-Only Roadway Blockade
            PlacePack28CrouchBlockade(root, allTransforms, log);

            // 3. C5 & M4 — Pack 26: W-Beam Highway Guardrails along Crash Road, Hairpin Bend & Rescue Switchback
            PlacePack26Guardrails(root, allTransforms, log);

            // 4. C6 & C1 — Pack 27: Jersey Barriers, Road Closed A-Frames, Cones & Wind Gate Flank Seal
            PlacePack27BarriersAndWindGateSeal(root, allTransforms, log);

            // 5. C8 — Pack 29: Climbable Radio Relay Tower aligned cleanly with FWF_Story climb/beacon interactables
            PlacePack29ClimbableTower(root, allTransforms, log);

            // 6. M1 & M4 — Pack 30: HV Transformer, Cable Drum & Lived-In Yard/Interior Clutter
            PlacePack30YardAndInteriorClutter(root, allTransforms, log);

            // 7. M2 — Pack 31: Spooky Horror Practical Light Fixtures + RoadBackHorrorLightFX
            PlacePack31HorrorLights(root, allTransforms, log);

            // 8. Runoff Crossing Kitbash: Replace piled CollapsedBankBoulder_1..11 with storm-washed barriers, bent guardrail & debris
            ReplaceRunoffBouldersWithKitbash(root, allTransforms, log);

            // 9. Stage DistantStalkerGlimpse grounded & active under Lookout lantern (zero pop-in, walks across Bridge into fog)
            ConfigureButcherGlimpseUnderLookout(allTransforms, log);

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save RoadBack_Graybox.unity");
            AssetDatabase.SaveAssets();

            string summary = string.Join("\n", log);
            Debug.Log("[RoadBackPackIntegration]\n" + summary);
            return summary;
        }

        private static void PlaceAsset08RescueJeep(Transform[] all, List<string> log)
        {
            var truck = all.FirstOrDefault(t => t.name == "RescueTruck");
            if (truck == null) { log.Add("C9: RescueTruck not found"); return; }

            var oldJeep = truck.Find("RescueJeepGrandWagoneer");
            if (oldJeep != null) UnityEngine.Object.DestroyImmediate(oldJeep.gameObject);

            // Hide legacy raw cube primitives under RescueTruck while preserving RescueTruckInteractable, collider & lights
            foreach (var r in truck.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
            foreach (var col in truck.GetComponentsInChildren<Collider>(true))
            {
                if (col.transform != truck && !col.isTrigger) col.enabled = false;
            }

            var prefab = LoadFbx("08_Rescue_Utility_Truck");
            if (prefab == null) { log.Add("C9: Missing 08_Rescue_Utility_Truck.fbx"); return; }

            var jeep = (GameObject)PrefabUtility.InstantiatePrefab(prefab, truck);
            jeep.name = "RescueJeepGrandWagoneer";
            // Face the Jeep eastward along the escape road (+X)
            jeep.transform.localPosition = Vector3.zero;
            jeep.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            jeep.transform.localScale = Vector3.one;

            // Ground all 4 tires flush onto road surface beneath RescueTruck
            if (TrySampleGround(truck.position, out float gndY, truck))
            {
                Bounds b = ComputeWorldBounds(jeep);
                float dy = gndY - b.min.y;
                jeep.transform.position += new Vector3(0f, dy, 0f);
            }

            // Add clean solid body collider so player can't walk through the Jeep (trigger on RescueTruck still lets E interact)
            var bodyCol = jeep.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.95f, 0f);
            bodyCol.size = new Vector3(1.92f, 1.85f, 4.65f);

            log.Add($"C9: Placed 1991 Jeep Grand Wagoneer inside RescueTruck at {jeep.transform.position:F2}");
        }

        private static void PlacePack28CrouchBlockade(Transform root, Transform[] all, List<string> log)
        {
            // Hide legacy ugly fallen trunk, cone-scaled stump, and bypassable hop section
            string[] hideNames = { "Storm_Fallen_Trunk", "LowTrunkHopSection", "tree_stump_02_2k", "FallenTrunkSpan" };
            int hidden = 0;
            foreach (var t in all)
            {
                if (t == null) continue;
                if (hideNames.Contains(t.name) && Vector3.Distance(t.position, new Vector3(44.5f, 3.0f, 43.0f)) < 8f)
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    foreach (var c in t.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) c.enabled = false;
                    hidden++;
                }
            }

            var prefab = LoadFbx("28_Crouch_Only_Roadway_Blockade");
            if (prefab == null) { log.Add("C3: Missing Pack 28 FBX"); return; }

            Vector3 anchor = new Vector3(44.8f, 2.5f, 43.0f);
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                anchor.y = terrain.SampleHeight(anchor) + terrain.transform.position.y;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            inst.name = "Pack28_Crouch_Only_Blockade";
            inst.transform.position = anchor;
            // Preserve Blender->Unity -90 X root rotation from FBX prefab (yaw=0 faces -Z, directly toward approaching player)!
            inst.transform.rotation = prefab.transform.localRotation;
            inst.transform.localScale = prefab.transform.localScale;

            // Ground flush onto road surface (use world bounds AFTER rotation)
            Bounds b = ComputeWorldBounds(inst);
            inst.transform.position += new Vector3(0f, anchor.y - b.min.y - 0.04f, 0f);

            // Attach collider & light children to a clean unrotated world-aligned wrapper so local axes are standard Unity Y-up!
            var colHost = new GameObject("Pack28_CollidersAndLight").transform;
            colHost.SetParent(root, false);
            colHost.position = new Vector3(anchor.x, anchor.y, anchor.z);
            AddBoxColliderChild(colHost, "Col_LeftFlank", new Vector3(-2.85f, 1.25f, 0f), new Vector3(3.60f, 2.50f, 1.55f));
            AddBoxColliderChild(colHost, "Col_RightFlank", new Vector3( 2.85f, 1.25f, 0f), new Vector3(3.60f, 2.50f, 1.55f));
            AddBoxColliderChild(colHost, "Col_OverheadBeam", new Vector3(0.0f, 1.88f, 0f), new Vector3(2.30f, 1.38f, 1.35f)); // bottom at Y = 1.19m

            // Align existing RootGapClearanceZone right inside the crouch tunnel (NEVER touch TubeCrawlZone!)
            var clearZone = all.FirstOrDefault(t => t != null && t.name == "RootGapClearanceZone");
            if (clearZone != null)
            {
                clearZone.position = new Vector3(anchor.x, anchor.y + 0.95f, anchor.z);
            }
            var tubeZone = all.FirstOrDefault(t => t != null && t.name == "TubeCrawlZone");
            if (tubeZone != null)
            {
                tubeZone.position = new Vector3(62.5f, 3.65f, 69.3f);
            }

            // Practical warm red-orange pier lamp light (epilepsy-safe DimmingBulkhead)
            AddPracticalLight(colHost, "BlockadePierLampLight", new Vector3(-1.04f, 1.18f, -0.72f),
                new Color(1.0f, 0.50f, 0.25f), 1.45f, 4.25f, HorrorLightMode.DimmingBulkhead, 1.1f);

            log.Add($"C3: Placed Pack 28 Crouch-Only Blockade at {inst.transform.position:F2} (hid {hidden} legacy log objects)");
        }

        private static void PlacePack26Guardrails(Transform root, Transform[] all, List<string> log)
        {
            var grp = new GameObject("Pack26_Highway_Guardrails").transform;
            grp.SetParent(root, false);

            // Hide retired roadside markers, including the caps that were separate objects.
            int hidDelineators = 0;
            foreach (var t in all)
            {
                if (t == null) continue;
                if (t.name.IndexOf("Highway delineator", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.name == "Reflective cap" || t.name == "CrookedReflector_RoadOut")
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    hidDelineators++;
                }
            }

            string fbx = "26_Highway_Guardrail_Kit";
            int placed = 0;

            // Opening Crash Road (West -> Crash T-Junction along Z ~ 21.5 south shoulder & Z ~ 29.5 north shoulder)
            float[] crashNorthXs = { 8f, 12f, 16f, 20f };
            foreach (float x in crashNorthXs)
            {
                SpawnSubMesh(fbx, "Guardrail_Straight_4m", grp, $"GR_CrashN_{x:0}", new Vector3(x, 2f, 29.8f), new Vector3(0, 0, 0), true, true);
                placed++;
            }
            // Crashed bent guardrail right beside the Vintage Coupe wreck!
            SpawnSubMesh(fbx, "Guardrail_Crashed_Bent_4m", grp, "GR_CrashWreck_Bent", new Vector3(24.5f, 2f, 29.7f), new Vector3(0, 4f, 0), true, true);
            SpawnSubMesh(fbx, "Guardrail_EndTerminal", grp, "GR_CrashN_End", new Vector3(27.4f, 2f, 29.7f), new Vector3(0, 0, 0), true, true);
            placed += 2;

            float[] crashSouthXs = { 8f, 12f, 16f, 20f, 24f, 28f, 32f };
            foreach (float x in crashSouthXs)
            {
                SpawnSubMesh(fbx, "Guardrail_Straight_4m", grp, $"GR_CrashS_{x:0}", new Vector3(x, 2f, 20.6f), new Vector3(0, 180f, 0), true, true);
                placed++;
            }

            // Hairpin Bend outer East shoulder (X ~ 39.2, Z = 29..41, strictly east of the U-turn asphalt!)
            foreach (float z in new[] { 30.5f, 34.5f, 38.5f })
            {
                SpawnSubMesh(fbx, "Guardrail_Straight_4m", grp, $"GR_HairpinE_{z:0}", new Vector3(39.9f, 2f, z), new Vector3(0, 90f, 0), true, true);
                placed++;
            }
            SpawnSubMesh(fbx, "Guardrail_Curved_4m", grp, "GR_HairpinCurve_NE", new Vector3(37.6f, 2f, 44.8f), new Vector3(0, 128f, 0), true, true);
            placed++;

            // Rescue Switchback Descent guardrails (Checkpoint 3 road toward Rescue Jeep at X=158..176, Z~35..44)
            foreach (float x in new[] { 158f, 162f, 166f, 170f })
            {
                SpawnSubMesh(fbx, "Guardrail_Straight_4m", grp, $"GR_RescueS_{x:0}", new Vector3(x, 2.5f, 35.0f), new Vector3(0, 180f, 0), true, true);
                placed++;
            }
            SpawnSubMesh(fbx, "Guardrail_EndTerminal", grp, "GR_RescueS_End", new Vector3(173.2f, 2.5f, 35.0f), new Vector3(0, 180f, 0), true, true);
            placed++;

            log.Add($"C5/M4: Placed {placed} Pack 26 W-Beam Guardrails (hid {hidDelineators} legacy delineators)");
        }

        private static void PlacePack27BarriersAndWindGateSeal(Transform root, Transform[] all, List<string> log)
        {
            var grp = new GameObject("Pack27_Barriers_And_Roadblocks").transform;
            grp.SetParent(root, false);
            string fbx = "27_Jersey_Barriers_And_Roadblocks";
            int placed = 0;

            // 1. Washout dead-end (strictly west of X = 19.5 so U-turn test sweep (32,2,46)->(20,2,46) is 100% unobstructed!)
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_42", grp, "Washout_Jersey_42", new Vector3(16.4f, 2.2f, 44.3f), new Vector3(0, 82f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_43", grp, "Washout_Jersey_43", new Vector3(16.6f, 2.2f, 46.0f), new Vector3(0, 92f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_44_Cracked", grp, "Washout_Jersey_44", new Vector3(16.4f, 2.2f, 47.7f), new Vector3(0, 102f, 0), true, true);
            SpawnSubMesh(fbx, "Roadblock_AFrame_RoadClosed", grp, "Washout_AFrame", new Vector3(17.9f, 2.2f, 46.0f), new Vector3(0, -90f, 0), true, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Upright", grp, "Washout_Cone1", new Vector3(18.6f, 2.2f, 44.6f), Vector3.zero, false, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Fallen", grp, "Washout_Cone2", new Vector3(18.8f, 2.2f, 47.2f), new Vector3(0, 35f, 0), false, true);
            placed += 6;

            // 2. Old Through Road closure (Closed through lane boundary at X=37.8, Z=24.4)
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_42", grp, "OldRoad_Jersey_42", new Vector3(36.8f, 2.0f, 23.0f), new Vector3(0, 86f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_44_Cracked", grp, "OldRoad_Jersey_44", new Vector3(36.9f, 2.0f, 24.8f), new Vector3(0, 94f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_43", grp, "OldRoad_Jersey_43", new Vector3(36.7f, 2.0f, 26.6f), new Vector3(0, 90f, 0), true, true);
            SpawnSubMesh(fbx, "Roadblock_AFrame_RoadClosed", grp, "OldRoad_AFrame", new Vector3(35.3f, 2.0f, 24.8f), new Vector3(0, 90f, 0), true, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Upright", grp, "OldRoad_Cone1", new Vector3(34.7f, 2.0f, 23.4f), Vector3.zero, false, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Tilted", grp, "OldRoad_Cone2", new Vector3(34.9f, 2.0f, 26.2f), new Vector3(0, 22f, 0), false, true);
            placed += 6;

            // 3. C1 — Wind Gate Flank Seal (South flank Z=55.5..58.2 & North flank Z=63.6..66.2 at X=114.2; leaves Stalker_CableShed patrol at 110..117, 62..72 clear on west side!)
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_42", grp, "WindGateSeal_S1", new Vector3(114.2f, 5.0f, 57.5f), new Vector3(0, 90f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_43", grp, "WindGateSeal_S2", new Vector3(114.2f, 5.0f, 55.8f), new Vector3(0, 88f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_44_Cracked", grp, "WindGateSeal_S3", new Vector3(114.5f, 5.0f, 54.1f), new Vector3(0, 78f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_43", grp, "WindGateSeal_N1", new Vector3(116.8f, 5.4f, 63.9f), new Vector3(0, 90f, 0), true, true);
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_42", grp, "WindGateSeal_N2", new Vector3(118.4f, 5.8f, 65.1f), new Vector3(0, 42f, 0), true, true);
            placed += 5;

            // 4. Checkpoint 3 roadblock flanking Rescue Jeep exit
            SpawnSubMesh(fbx, "Barrier_Jersey_YellowBlack_43", grp, "CP3_Jersey_N", new Vector3(163.5f, 2.2f, 43.2f), new Vector3(0, 12f, 0), true, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Upright", grp, "CP3_Cone1", new Vector3(164.8f, 2.2f, 42.4f), Vector3.zero, false, true);
            SpawnSubMesh(fbx, "Prop_TrafficCone_Fallen", grp, "CP3_Cone2", new Vector3(165.4f, 2.2f, 36.2f), new Vector3(0, -40f, 0), false, true);
            placed += 3;

            log.Add($"C1/C6: Placed {placed} Pack 27 Jersey barriers, Road Closed A-frames, and traffic cones");
        }

        private static void PlacePack29ClimbableTower(Transform root, Transform[] all, List<string> log)
        {
            var oldTower = all.FirstOrDefault(t => t != null && t.name == "Relay tower");
            var prefab = LoadFbx("29_Climbable_Radio_Relay_Tower");
            if (oldTower == null || prefab == null) { log.Add("C8: Missing Relay tower or Pack 29 FBX"); return; }

            // Hide ALL legacy tower mesh renderers (including old Tower_Aviation_Beacon so only Pack 29's summit beacon renders!)
            foreach (var r in oldTower.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
            var oldPack29 = oldTower.Find("Pack29_Climbable_Radio_Relay_Tower");
            if (oldPack29 != null) UnityEngine.Object.DestroyImmediate(oldPack29.gameObject);
            var oldLightHost = oldTower.Find("Pack29_LightHost");
            if (oldLightHost != null) UnityEngine.Object.DestroyImmediate(oldLightHost.gameObject);

            var towerInst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, oldTower);
            towerInst.name = "Pack29_Climbable_Radio_Relay_Tower";
            towerInst.transform.localPosition = Vector3.zero;
            // Preserve Blender->Unity -90 X root rotation from FBX prefab so tower stands upright along +Y!
            towerInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * prefab.transform.localRotation;
            towerInst.transform.localScale = prefab.transform.localScale;

            // Ground cleanly at Y = 8.0 (Station Yard plane)
            Bounds b = ComputeWorldBounds(towerInst);
            float baseY = 8.0f;
            towerInst.transform.position += new Vector3(0f, baseY - b.min.y, 0f);
            Vector3 towerBase = towerInst.transform.position;
            float deckY = baseY + 18.02f; // Exact top of Pack 29's open-grid steel grating deck!

            // Align FWF_Story's TowerDeck, TowerRail, Ladder*, TowerClimbUp, TowerClimbDown, BeaconSwitch cleanly onto Pack 29!
            var story = GameObject.Find(RoadBackStoryPass.RootName);
            if (story != null)
            {
                int railIdx = 0;
                var railOffsets = new[]
                {
                    (new Vector3(-1.72f, 0.60f, 0.0f), new Vector3(0.14f, 1.20f, 3.45f)),
                    (new Vector3( 1.72f, 0.60f, 0.0f), new Vector3(0.14f, 1.20f, 3.45f)),
                    (new Vector3( 0.0f,  0.60f, -1.72f), new Vector3(3.45f, 1.20f, 0.14f)),
                    (new Vector3( 0.0f,  0.60f,  1.72f), new Vector3(3.45f, 1.20f, 0.14f))
                };

                foreach (Transform ch in story.transform)
                {
                    if (ch.name == "TowerDeck")
                    {
                        ch.position = new Vector3(towerBase.x, deckY - 0.10f, towerBase.z);
                        ch.localScale = new Vector3(3.45f, 0.20f, 3.45f);
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false; // Show Pack 29's real open-grid perforated steel grate!
                    }
                    else if (ch.name == "TowerRail" && railIdx < railOffsets.Length)
                    {
                        var (off, sz) = railOffsets[railIdx++];
                        ch.position = new Vector3(towerBase.x, deckY, towerBase.z) + off;
                        ch.localScale = sz;
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false; // Show Pack 29's real steel guardrails!
                    }
                    else if (ch.name == "LadderRail" || ch.name == "LadderRung")
                    {
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false; // Show Pack 29's real caged galvanized ladder!
                    }
                    else if (ch.name == "TowerClimbUp")
                    {
                        var up = ch.GetComponent<ClimbInteractable>();
                        ch.position = new Vector3(towerBase.x + 0.35f, baseY + 1.1f, towerBase.z - 1.85f);
                        if (up != null)
                        {
                            up.Configure("Climb the signal tower", new Vector3(towerBase.x + 0.35f, deckY + 0.12f, towerBase.z - 0.85f), 0f, true);
                            EditorUtility.SetDirty(up);
                        }
                    }
                    else if (ch.name == "TowerClimbDown")
                    {
                        var down = ch.GetComponent<ClimbInteractable>();
                        ch.position = new Vector3(towerBase.x + 0.35f, deckY + 0.70f, towerBase.z - 1.35f);
                        if (down != null)
                        {
                            down.Configure("Climb down", new Vector3(towerBase.x + 0.35f, baseY + 0.10f, towerBase.z - 2.35f), 180f, false);
                            EditorUtility.SetDirty(down);
                        }
                    }
                    else if (ch.name == "BeaconSwitch")
                    {
                        // Sit invisible interactable collider cleanly over Pack 29's real summit relay cabinet!
                        ch.position = new Vector3(towerBase.x - 0.22f, deckY + 0.85f, towerBase.z + 0.15f);
                        ch.localScale = new Vector3(0.85f, 1.55f, 0.78f);
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false;
                    }
                }
            }

            // Position crimson summit aviation beacon light right inside Pack 29's beacon dome (on Y-up host!)
            var lightHost = new GameObject("Pack29_LightHost").transform;
            lightHost.SetParent(oldTower, false);
            lightHost.position = new Vector3(towerBase.x, baseY, towerBase.z);
            AddPracticalLight(lightHost, "Pack29_SummitCrimsonBeacon", new Vector3(-0.22f, 20.95f, 0.15f),
                new Color(1.0f, 0.12f, 0.05f), 8.5f, 26f, HorrorLightMode.CrimsonBeacon, 1.2f);

            log.Add($"C8: Replaced Relay tower with Pack 29 Climbable Radio Tower (deckY={deckY:F2}) & aligned FWF_Story climb/beacon interactables");
        }

        private static void PlacePack30YardAndInteriorClutter(Transform root, Transform[] all, List<string> log)
        {
            var grp = new GameObject("Pack30_Yard_And_Interior_Clutter").transform;
            grp.SetParent(root, false);
            string fbx = "30_Yard_And_Interior_Clutter_Kit";
            int placed = 0;

            // 1. Swap raw concrete cube YardNorthCoverWall (139.2, 9.3, 75.8) -> Yard_HV_Transformer_Sandbags (keep cover collider!)
            var coverWall = all.FirstOrDefault(t => t != null && t.name == "YardNorthCoverWall");
            if (coverWall != null)
            {
                foreach (var r in coverWall.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                SpawnSubMesh(fbx, "Yard_HV_Transformer_Sandbags", grp, "StationYard_HV_Transformer",
                    new Vector3(coverWall.position.x, 8.0f, coverWall.position.z), new Vector3(0, 0f, 0), false, true);
                placed++;
            }

            // 2. Swap raw cylinder CableReelStand (103.0, 4.45, 71.0) -> Clutter_Timber_Cable_Drum
            var reelStand = all.FirstOrDefault(t => t != null && t.name == "CableReelStand");
            if (reelStand != null)
            {
                foreach (var r in reelStand.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                SpawnSubMesh(fbx, "Clutter_Timber_Cable_Drum", grp, "CableShed_Timber_Cable_Drum",
                    new Vector3(reelStand.position.x, 4.0f, reelStand.position.z), new Vector3(0, 24f, 0), true, true);
                placed++;
            }

            // 3. Station Yard perimeter industrial clutter (strictly clear of Stalker yard waypoints & Radio Room doorway!)
            SpawnSubMesh(fbx, "Clutter_Tire_Stack_Muddy", grp, "Yard_Tires_SW", new Vector3(130.5f, 8.0f, 59.0f), new Vector3(0, 32f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_Rusted_Drums_OilSlick", grp, "Yard_Drums_SE", new Vector3(143.2f, 8.0f, 61.5f), new Vector3(0, -45f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_Pallet_Cinderblocks", grp, "Yard_Pallet_NW", new Vector3(131.0f, 8.0f, 79.5f), new Vector3(0, 18f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_Timber_Cable_Drum", grp, "Yard_CableDrum_NE", new Vector3(144.2f, 8.0f, 80.5f), new Vector3(0, -15f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_WorkTable_Metal", grp, "Yard_WorkTable_N", new Vector3(136.0f, 8.0f, 82.4f), new Vector3(0, 180f, 0), true, true);
            placed += 5;

            // 4. Radio Dispatch Cabin interior shelving along North wall (clear of desk & West/East doorways!)
            SpawnSubMesh(fbx, "Clutter_Workshop_Shelving_4Tier", grp, "RadioCabin_Shelving_N", new Vector3(148.5f, 8.0f, 80.2f), new Vector3(0, 180f, 0), true, true);
            placed++;

            // 5. Forestry Sorting Shelter (Camp) workshop clutter along back edge
            SpawnSubMesh(fbx, "Clutter_Workshop_Shelving_4Tier", grp, "Camp_Shelving", new Vector3(44.2f, 3.0f, 65.8f), new Vector3(0, 90f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_Rusted_Drums_OilSlick", grp, "Camp_Drums", new Vector3(51.8f, 3.0f, 57.5f), new Vector3(0, 28f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_Tire_Stack_Muddy", grp, "Camp_Tires", new Vector3(43.8f, 3.0f, 57.2f), new Vector3(0, -20f, 0), true, true);
            placed += 3;

            // 6. Cable Shed exterior clutter (safe distance from shed door & Stalker patrol)
            SpawnSubMesh(fbx, "Clutter_Pallet_Cinderblocks", grp, "CableShed_Pallet", new Vector3(105.6f, 4.0f, 72.8f), new Vector3(0, 42f, 0), true, true);
            SpawnSubMesh(fbx, "Clutter_WorkTable_Metal", grp, "CableShed_WorkTable", new Vector3(104.2f, 4.0f, 69.2f), new Vector3(0, -90f, 0), true, true);
            placed += 2;

            log.Add($"M1/M4: Placed {placed} Pack 30 yard & interior clutter props (swapped YardNorthCoverWall & CableReelStand)");
        }

        private static void PlacePack31HorrorLights(Transform root, Transform[] all, List<string> log)
        {
            var grp = new GameObject("Pack31_Horror_Lighting_Fixtures").transform;
            grp.SetParent(root, false);
            string fbx = "31_Spooky_Horror_Lighting_Kit";
            int placed = 0;

            // 1. Red Rotary Beacons (Wind Gate, Station Yard Entry, Radio Cabin West Entrance, Cable Store)
            var beaconSpecs = new[]
            {
                ("Beacon_WindGate",    new Vector3(114.0f, 7.35f, 62.65f), new Vector3(0, 0, 0)),
                ("Beacon_StationGate", new Vector3(129.8f, 10.25f, 66.8f), new Vector3(0, -90f, 0)),
                ("Beacon_RadioCabin",  new Vector3(144.85f, 10.65f, 76.0f), new Vector3(0, -90f, 0)),
                ("Beacon_CableStore",  new Vector3(100.4f, 6.45f, 70.5f), new Vector3(0, -90f, 0)),
            };
            foreach (var (name, pos, rot) in beaconSpecs)
            {
                var o = SpawnSubMesh(fbx, "HorrorLight_Red_Rotary_Beacon", grp, name, pos, rot, false, false);
                if (o != null)
                {
                    AddPracticalLight(o.transform, name + "_Light", new Vector3(0f, 0.22f, -0.22f),
                        new Color(1.0f, 0.14f, 0.06f), 4.2f, 10.5f, HorrorLightMode.CrimsonBeacon, 1.3f);
                    placed++;
                }
            }

            // 2. Flickering Twin-Tube Fluorescents (Radio Dispatch Cabin, Forestry Shelter, Cable Store)
            var fluorSpecs = new[]
            {
                ("Fluor_RadioCabin", new Vector3(149.0f, 10.85f, 77.0f), new Vector3(0, 0, 0)),
                ("Fluor_CampShelter", new Vector3(47.0f, 5.75f, 63.9f), new Vector3(0, 0, 0)),
                ("Fluor_CableStore",  new Vector3(102.5f, 6.65f, 70.5f), new Vector3(0, 90f, 0)),
            };
            foreach (var (name, pos, rot) in fluorSpecs)
            {
                var o = SpawnSubMesh(fbx, "HorrorLight_Flicker_Fluorescent", grp, name, pos, rot, false, false);
                if (o != null)
                {
                    AddPracticalLight(o.transform, name + "_Light", new Vector3(0f, -0.18f, 0f),
                        new Color(0.80f, 0.96f, 0.88f), 3.8f, 9.5f, HorrorLightMode.FlickerFluorescent, 1.8f);
                    placed++;
                }
            }

            // 3. Dimming Cast-Iron Bulkheads (Wind Gate interior & Lookout shelter)
            var bulkSpecs = new[]
            {
                ("Bulkhead_WindGate", new Vector3(114.0f, 6.85f, 59.05f), new Vector3(0, 180f, 0)),
                ("Bulkhead_Lookout",  new Vector3(73.5f, 6.25f, 68.0f), new Vector3(0, 90f, 0)),
            };
            foreach (var (name, pos, rot) in bulkSpecs)
            {
                var o = SpawnSubMesh(fbx, "HorrorLight_Dimming_Bulkhead", grp, name, pos, rot, false, false);
                if (o != null)
                {
                    AddPracticalLight(o.transform, name + "_Light", new Vector3(0f, 0f, -0.18f),
                        new Color(1.0f, 0.72f, 0.28f), 2.8f, 8.0f, HorrorLightMode.DimmingBulkhead, 1.2f);
                    placed++;
                }
            }

            // 4. Portable Storm Tripod Worklights (Station Yard Generator Bay & Washout Roadblock)
            var tripod1 = SpawnSubMesh(fbx, "HorrorLight_Tripod_Worklight", grp, "Tripod_GeneratorBay", new Vector3(135.2f, 8.0f, 60.2f), new Vector3(0, 38f, 0), true, true);
            if (tripod1 != null)
            {
                AddPracticalLight(tripod1.transform, "Tripod_Gen_Light", new Vector3(-0.20f, 2.15f, -0.25f),
                    new Color(0.90f, 0.96f, 1.0f), 4.6f, 13.0f, HorrorLightMode.FlickerFluorescent, 1.4f);
                placed++;
            }
            var tripod2 = SpawnSubMesh(fbx, "HorrorLight_Tripod_Worklight", grp, "Tripod_Washout", new Vector3(20.4f, 2.2f, 43.4f), new Vector3(0, -145f, 0), true, true);
            if (tripod2 != null)
            {
                AddPracticalLight(tripod2.transform, "Tripod_Washout_Light", new Vector3(-0.20f, 2.15f, -0.25f),
                    new Color(0.90f, 0.96f, 1.0f), 4.2f, 12.0f, HorrorLightMode.FlickerFluorescent, 1.5f);
                placed++;
            }

            log.Add($"M2: Placed {placed} Pack 31 spooky horror light fixtures wired with RoadBackHorrorLightFX");
        }

        private static void ReplaceRunoffBouldersWithKitbash(Transform root, Transform[] all, List<string> log)
        {
            // Hide legacy piled PolyHaven boulders across the flooded runoff bank (keep Collapsed bank blocker collider & NavMesh carve!)
            int hiddenBoulders = 0;
            foreach (var t in all)
            {
                if (t == null) continue;
                if (t.name.StartsWith("CollapsedBankBoulder_", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    hiddenBoulders++;
                }
            }

            var grp = new GameObject("Runoff_StormWashout_Kitbash").transform;
            grp.SetParent(root, false);

            // Slumped, cracked Jersey barriers wedged across the flooded runoff ditch (all capped below Y = 4.18m to preserve CampExit -> Butcher sightline!)
            SpawnSubMesh("27_Jersey_Barriers_And_Roadblocks", "Barrier_Jersey_YellowBlack_44_Cracked", grp, "Runoff_Jersey_44_Cracked",
                new Vector3(62.10f, 2.55f, 64.95f), new Vector3(6f, 84f, -8f), false, true);
            SpawnSubMesh("27_Jersey_Barriers_And_Roadblocks", "Barrier_Jersey_YellowBlack_42", grp, "Runoff_Jersey_42",
                new Vector3(62.45f, 2.55f, 66.55f), new Vector3(-5f, 96f, 10f), false, true);
            SpawnSubMesh("27_Jersey_Barriers_And_Roadblocks", "Barrier_Jersey_YellowBlack_43", grp, "Runoff_Jersey_43",
                new Vector3(62.05f, 2.60f, 67.85f), new Vector3(4f, 76f, -6f), false, true);

            // Snapped/bent galvanized W-beam guardrail jammed diagonally across the slumped barriers (posts anchored into the mud)
            SpawnSubMesh("26_Highway_Guardrail_Kit", "Guardrail_Crashed_Bent_4m", grp, "Runoff_Guardrail_Bent",
                new Vector3(61.75f, 2.70f, 66.15f), new Vector3(8f, 88f, -10f), false, false);

            // Storm-wedged timber cable drum, pallet + cinderblocks, and fallen traffic cones framing the washout
            SpawnSubMesh("30_Yard_And_Interior_Clutter_Kit", "Clutter_Timber_Cable_Drum", grp, "Runoff_CableDrum",
                new Vector3(61.55f, 2.60f, 64.05f), new Vector3(14f, 38f, -16f), false, true);
            SpawnSubMesh("30_Yard_And_Interior_Clutter_Kit", "Clutter_Pallet_Cinderblocks", grp, "Runoff_Pallet_Blocks",
                new Vector3(63.25f, 2.58f, 65.80f), new Vector3(-6f, 112f, 8f), false, true);
            SpawnSubMesh("27_Jersey_Barriers_And_Roadblocks", "Prop_TrafficCone_Fallen", grp, "Runoff_Cone_Fallen",
                new Vector3(60.65f, 2.85f, 65.55f), new Vector3(0f, 42f, 0f), false, true);
            SpawnSubMesh("27_Jersey_Barriers_And_Roadblocks", "Prop_TrafficCone_Tilted", grp, "Runoff_Cone_Tilted",
                new Vector3(60.55f, 2.85f, 67.85f), new Vector3(0f, -25f, 0f), false, true);

            // Subtle warm amber storm-marker bulkhead mounted on the culvert west headwall so players spot the DryDrainageTube crawl route
            var culvertLamp = SpawnSubMesh("31_Spooky_Horror_Lighting_Kit", "HorrorLight_Dimming_Bulkhead", grp, "Runoff_Culvert_Bulkhead",
                new Vector3(59.15f, 3.65f, 68.32f), new Vector3(0f, 90f, 0f), false, false);
            if (culvertLamp != null)
            {
                AddPracticalLight(culvertLamp.transform, "Runoff_Culvert_Light", new Vector3(0f, 0f, -0.18f),
                    new Color(1.0f, 0.68f, 0.24f), 2.4f, 6.8f, HorrorLightMode.DimmingBulkhead, 1.0f);
            }

            log.Add($"Runoff Kitbash: Hid {hiddenBoulders} legacy boulders and placed storm-washed barriers, bent guardrail, debris & culvert marker lamp");
        }

        private static void ConfigureButcherGlimpseUnderLookout(Transform[] all, List<string> log)
        {
            var glimpse = all.FirstOrDefault(t => t != null && t.name == "DistantStalkerGlimpse");
            if (glimpse == null) { log.Add("Butcher Glimpse: DistantStalkerGlimpse not found"); return; }

            // Place grounded under the warm Lookout Pavilion lantern (X=72.6, Y=4.00, Z=67.85), angled in silhouette
            // facing slightly SE so turning to face the player across the runoff ditch is unmistakable.
            // Kept active at startup so he is ALREADY standing there when the East Service Door opens (zero pop-in!).
            glimpse.position = new Vector3(72.60f, 4.00f, 67.85f);
            glimpse.rotation = Quaternion.Euler(0f, 150f, 0f);
            glimpse.gameObject.SetActive(true);
            EditorUtility.SetDirty(glimpse.gameObject);
            EditorUtility.SetDirty(glimpse);

            log.Add($"Butcher Glimpse: Staged active & grounded under Lookout lantern at {glimpse.position:F2}");
        }

        private static GameObject LoadFbx(string packName) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/{packName}/{packName}.fbx");

        private static GameObject SpawnSubMesh(
            string packName,
            string childName,
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            Vector3 eulerRot,
            bool addBoxCollider,
            bool groundToTerrain)
        {
            var fbx = LoadFbx(packName);
            if (fbx == null) return null;

            Transform src = string.IsNullOrEmpty(childName) ? fbx.transform : fbx.transform.Find(childName);
            if (src == null)
            {
                src = fbx.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == childName);
            }
            if (src == null)
            {
                Debug.LogWarning($"[RoadBackPackIntegration] Sub-mesh '{childName}' not found in {packName}");
                return null;
            }

            var mfSrc = src.GetComponent<MeshFilter>();
            var mrSrc = src.GetComponent<MeshRenderer>();
            if (mfSrc == null || mrSrc == null || mfSrc.sharedMesh == null) return null;

            var go = new GameObject(instanceName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(eulerRot) * src.localRotation;
            go.transform.localScale = src.localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mfSrc.sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mrSrc.sharedMaterials;

            if (groundToTerrain && TrySampleGround(worldPos, out float gndY, go.transform))
            {
                Bounds b = mr.bounds;
                go.transform.position += new Vector3(0f, gndY - b.min.y - 0.02f, 0f);
            }

            if (addBoxCollider)
            {
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        private static void AddBoxColliderChild(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void AddPracticalLight(
            Transform parent,
            string name,
            Vector3 localPos,
            Color color,
            float intensity,
            float range,
            HorrorLightMode mode,
            float hz)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None; // Keep within strict shadow-casting budget for WebGL & PC FPS!
            var fx = go.AddComponent<RoadBackHorrorLightFX>();
            fx.Configure(mode, l, color, intensity, 0.25f, hz, (localPos.x + localPos.z) * 0.37f);
        }

        private static bool TrySampleGround(Vector3 near, out float groundY, Transform ignoreRoot)
        {
            // Sample from just above expected ground level (+1.1m max) so roofs, overhead signs,
            // tree canopies, and tall cover walls are never mistaken for the floor.
            var terrain = Terrain.activeTerrain;
            float terrainY = terrain != null ? terrain.SampleHeight(near) + terrain.transform.position.y : near.y;
            float rayStartY = Mathf.Max(near.y, terrainY) + 0.85f;

            var hits = Physics.RaycastAll(new Vector3(near.x, rayStartY, near.z), Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (ignoreRoot != null && (h.collider.transform == ignoreRoot || h.collider.transform.IsChildOf(ignoreRoot))) continue;
                if (h.collider.GetComponentInParent<RoadBackPlayerController>() != null) continue;
                if (h.collider.GetComponentInParent<StalkerController>() != null) continue;

                // Accept TerrainCollider or genuine floor/road/slab surfaces near terrain elevation
                bool isTerrain = h.collider is TerrainCollider;
                string colName = h.collider.name;
                bool isWalkSurface = isTerrain ||
                    colName.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Asphalt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Slab", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Pad", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    colName.IndexOf("Foundation", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!isWalkSurface) continue;
                if (h.point.y > terrainY + 0.75f) continue;

                groundY = h.point.y;
                return true;
            }
            if (terrain != null)
            {
                groundY = terrainY;
                return true;
            }
            groundY = near.y;
            return false;
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
