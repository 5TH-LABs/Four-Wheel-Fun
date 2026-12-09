using System;
using UnityEditor;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Configures the Labrador dog FBX and its PBR textures for URP and WebGL.
    /// Disables Built-in material generation so URP Lit materials are assigned cleanly at runtime,
    /// sets Generic rig + looping animation clips, and marks Normal / MetallicSmoothness maps properly.
    /// </summary>
    [InitializeOnLoad]
    public sealed class RoadBackLabradorImporter : AssetPostprocessor
    {
        private const string LabradorRoot = "Assets/_Project/Features/RoadBack/Resources/Labrador/";
        private const string TexturesRoot = LabradorRoot + "Textures/";
        private const string ModelPath = LabradorRoot + "LabradorDog.fbx";
        private const string NormalPath = TexturesRoot + "Labrador_Normal.png";
        private const string MetalSmoothPath = TexturesRoot + "Labrador_MetallicSmoothness.png";

        static RoadBackLabradorImporter()
        {
            // If assets were first imported before this postprocessor compiled, reimport them once cleanly.
            EditorApplication.delayCall += EnsureImportedCleanly;
        }

        private static void EnsureImportedCleanly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var modelImporter = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (modelImporter != null &&
                (modelImporter.materialImportMode != ModelImporterMaterialImportMode.None ||
                 modelImporter.animationType != ModelImporterAnimationType.Generic ||
                 !modelImporter.importAnimation ||
                 modelImporter.clipAnimations == null ||
                 modelImporter.clipAnimations.Length == 0 ||
                 !HasClip(modelImporter.clipAnimations, "Run_Gallop") ||
                 !HasClip(modelImporter.clipAnimations, "Bark_Alert")))
            {
                modelImporter.SaveAndReimport();
            }

            var normalImporter = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.SaveAndReimport();
            }

            var msImporter = AssetImporter.GetAtPath(MetalSmoothPath) as TextureImporter;
            if (msImporter != null && msImporter.sRGBTexture)
            {
                msImporter.SaveAndReimport();
            }
        }

        private static bool HasClip(ModelImporterClipAnimation[] clips, string token)
        {
            if (clips == null) return false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && !string.IsNullOrEmpty(clips[i].name) &&
                    clips[i].name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(LabradorRoot, StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.importBlendShapes = true;
            importer.importLights = false;
            importer.importCameras = false;
            importer.addCollider = false;
            importer.bakeAxisConversion = true;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(LabradorRoot, StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            var defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            var clips = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                c.loopTime = true;
                c.loopPose = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexturesRoot, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.mipmapEnabled = true;

            if (assetPath.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }
    }
}
