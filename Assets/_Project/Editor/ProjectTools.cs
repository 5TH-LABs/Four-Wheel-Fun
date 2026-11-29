using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FWF.EditorTools
{
    /// <summary>
    /// Re-runnable, non-destructive project maintenance (also callable headless via -executeMethod).
    /// Menu: Tools > FWF. See AGENTS.md "Console errors & warnings policy".
    /// </summary>
    public static class ProjectTools
    {
        const string PcRpAsset = "Assets/Settings/PC_RPAsset.asset";

        [MenuItem("Tools/FWF/Report Material Shaders")]
        public static void ReportMaterials()
        {
            var counts = new SortedDictionary<string, int>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                var name = mat == null ? "<unloadable>" : mat.shader == null ? "<missing>" : mat.shader.name;
                counts[name] = counts.TryGetValue(name, out var c) ? c + 1 : 1;
            }
            foreach (var kv in counts) Debug.Log($"[FWF] shader '{kv.Key}': {kv.Value} material(s)");
            Debug.Log($"[FWF] material report done: {counts.Values.Sum()} materials, {counts.Count} distinct shaders");
        }

        /// <summary>Same upgraders the Render Pipeline Converter window runs (Built-in/Legacy -> URP).</summary>
        [MenuItem("Tools/FWF/Upgrade Materials To URP")]
        public static void UpgradeMaterials()
        {
            var upgraders = MaterialUpgrader.FetchAllUpgradersForPipeline(typeof(UniversalRenderPipelineAsset));
            Debug.Log($"[FWF] running {upgraders.Count} URP material upgraders");
            MaterialUpgrader.UpgradeProjectFolder(upgraders, "FWF: upgrade materials to URP",
                MaterialUpgrader.UpgradeFlags.LogMessageWhenNoUpgraderFound);
            AssetDatabase.SaveAssets();
            ConvertLegacyParticleMaterials();
            ConvertHdrpOnlyMaterials();
            Debug.Log("[FWF] material upgrade done");
        }

        /// <summary>
        /// Some asset packs ship HDRP materials. HDRP is not installed, so they render pink.
        /// Move them to URP Lit as alpha-clipped, two-sided cut-outs (leaf cards), keeping the textures.
        /// </summary>
        public static void ConvertHdrpOnlyMaterials()
        {
            var target = Shader.Find("Universal Render Pipeline/Lit");
            if (target == null) { Debug.LogError("[FWF] URP Lit shader not found"); return; }
            int converted = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null || mat.shader.name != "Hidden/InternalErrorShader") continue;

                // The HDRP shader is gone, so read the saved texture slots straight from the asset.
                var baseMap = SavedTexture(mat, "_BaseColorMap");
                if (baseMap == null) continue; // not an HDRP material: leave it for a human to look at
                var normalMap = SavedTexture(mat, "_NormalMap");

                mat.shader = target;
                mat.shaderKeywords = new string[0];
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetColor("_BaseColor", Color.white);
                if (normalMap != null) { mat.SetTexture("_BumpMap", normalMap); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetFloat("_Surface", 0f);   // Opaque
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.SetFloat("_Cull", 0f);      // leaf cards are two-sided
                mat.SetFloat("_Smoothness", 0.1f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                EditorUtility.SetDirty(mat);
                converted++;
                Debug.Log($"[FWF] converted HDRP material {path}");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[FWF] HDRP materials converted: {converted}");
        }

        static Texture SavedTexture(Material mat, string property)
        {
            var slots = new SerializedObject(mat).FindProperty("m_SavedProperties.m_TexEnvs");
            for (int i = 0; i < slots.arraySize; i++)
            {
                var slot = slots.GetArrayElementAtIndex(i);
                if (slot.FindPropertyRelative("first").stringValue == property)
                    return slot.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
            }
            return null;
        }

        /// <summary>
        /// URP's ParticleUpgrader only knows "Particles/Standard *" (needs a _Mode property), so the old
        /// "Legacy Shaders/Particles/*" are converted here: keep texture + tint, map the blend mode.
        /// </summary>
        public static void ConvertLegacyParticleMaterials()
        {
            var target = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (target == null) { Debug.LogError("[FWF] URP Particles/Unlit shader not found"); return; }
            int converted = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null || !mat.shader.name.StartsWith("Legacy Shaders/Particles/")) continue;

                var name = mat.shader.name;
                var tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                var scale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                var offset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
                var tint = mat.HasProperty("_TintColor") ? mat.GetColor("_TintColor") : new Color(0.5f, 0.5f, 0.5f, 0.5f);

                // Legacy particle shaders multiply by 2 * tint (so the default grey tint = neutral).
                var color = new Color(Mathf.Min(tint.r * 2f, 1f), Mathf.Min(tint.g * 2f, 1f), Mathf.Min(tint.b * 2f, 1f), tint.a);

                // URP blend enum: 0 Alpha, 1 Premultiply, 2 Additive, 3 Multiply
                int blend = name.Contains("Additive") ? 2 : name.Contains("Premultiply") ? 1 : name.Contains("Multiply") ? 3 : 0;
                UnityEngine.Rendering.BlendMode src, dst;
                switch (blend)
                {
                    case 2: src = UnityEngine.Rendering.BlendMode.SrcAlpha; dst = UnityEngine.Rendering.BlendMode.One; break;
                    case 1: src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; break;
                    case 3: src = UnityEngine.Rendering.BlendMode.DstColor; dst = UnityEngine.Rendering.BlendMode.Zero; break;
                    default: src = UnityEngine.Rendering.BlendMode.SrcAlpha; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; break;
                }

                mat.shader = target;
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", scale);
                mat.SetTextureOffset("_BaseMap", offset);
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Surface", 1f);                 // Transparent
                mat.SetFloat("_Blend", blend);
                mat.SetFloat("_SrcBlend", (float)src);
                mat.SetFloat("_DstBlend", (float)dst);
                mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)(blend == 2 ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", 0f);                    // particles are two-sided
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (blend == 1) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                if (blend == 3) mat.EnableKeyword("_ALPHAMODULATE_ON");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(mat);
                converted++;
                Debug.Log($"[FWF] converted legacy particle material {path} ('{name}')");
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[FWF] legacy particle materials converted: {converted}");
        }

        /// <summary>Idempotent: URP default pipeline + WebGL/itch.io friendly player settings.</summary>
        [MenuItem("Tools/FWF/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            var rp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PcRpAsset);
            if (rp != null) GraphicsSettings.defaultRenderPipeline = rp;
            else Debug.LogWarning($"[FWF] {PcRpAsset} not found; default render pipeline unchanged");

            // WebGL for itch.io: itch does not reliably send Content-Encoding headers -> Gzip + JS decompression fallback.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            AssetDatabase.SaveAssets();
            Debug.Log("[FWF] project settings applied");
        }
    }
}
