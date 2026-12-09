using System;
using UnityEditor;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Ensures Blender-generated runtime mini-game props, dial/gauge textures, and shared weathered
    /// PBR texture sets (_Albedo, _Normal, _MetallicSmoothness) import cleanly for URP and WebGL.
    /// </summary>
    [InitializeOnLoad]
    public sealed class RoadBackPropsImporter : AssetPostprocessor
    {
        private const string PropsFolder = "Assets/_Project/Features/RoadBack/Resources/Props";
        private const string PropsRoot = PropsFolder + "/";
        private const string TexturesFolder = PropsFolder + "/Textures";
        private const string TexturesRoot = TexturesFolder + "/";

        static RoadBackPropsImporter()
        {
            EditorApplication.delayCall += EnsureImportedCleanly;
        }

        private static void EnsureImportedCleanly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (AssetDatabase.IsValidFolder(PropsFolder))
            {
                string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { PropsFolder });
                for (int i = 0; i < modelGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(modelGuids[i]);
                    if (string.IsNullOrEmpty(path) || !path.StartsWith(PropsRoot, StringComparison.Ordinal))
                        continue;

                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null) continue;

                    if (importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                        !importer.bakeAxisConversion ||
                        importer.importAnimation ||
                        importer.importLights ||
                        importer.importCameras ||
                        importer.addCollider)
                    {
                        importer.SaveAndReimport();
                    }
                }
            }

            if (AssetDatabase.IsValidFolder(TexturesFolder))
            {
                string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder });
                for (int i = 0; i < texGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                    if (string.IsNullOrEmpty(path) || !path.StartsWith(TexturesRoot, StringComparison.Ordinal))
                        continue;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    bool needsReimport =
                        importer.maxTextureSize > 1024 ||
                        importer.textureCompression != TextureImporterCompression.Compressed ||
                        !importer.mipmapEnabled;

                    if (path.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
                    {
                        needsReimport |= importer.textureType != TextureImporterType.NormalMap;
                    }
                    else if (path.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase))
                    {
                        needsReimport |= importer.textureType != TextureImporterType.Default ||
                                         importer.sRGBTexture ||
                                         importer.alphaSource != TextureImporterAlphaSource.FromInput;
                    }
                    else
                    {
                        needsReimport |= importer.textureType != TextureImporterType.Default ||
                                         !importer.sRGBTexture;
                    }

                    if (needsReimport)
                    {
                        importer.SaveAndReimport();
                    }
                }
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(PropsRoot, StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.importLights = false;
            importer.importCameras = false;
            importer.addCollider = false;
            importer.bakeAxisConversion = true;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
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
