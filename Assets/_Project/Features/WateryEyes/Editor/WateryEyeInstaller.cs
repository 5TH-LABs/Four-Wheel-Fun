using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FWF.WateryEyes.EditorTools
{
    /// <summary>Adds the watery-eye feature to every URP renderer in Assets/Settings. Safe to re-run.</summary>
    public static class WateryEyeInstaller
    {
        public const string ShaderPath = "Assets/_Project/Features/WateryEyes/Shaders/WateryEyeRain.shader";

        [MenuItem("Tools/FWF/Watery Eyes/Install renderer feature")]
        public static void Install()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data.rendererFeatures.Exists(f => f is WateryEyeRendererFeature)) continue;

                var feature = ScriptableObject.CreateInstance<WateryEyeRendererFeature>();
                feature.name = nameof(WateryEyeRendererFeature);
                var serializedFeature = new SerializedObject(feature);
                serializedFeature.FindProperty("shader").objectReferenceValue = shader;
                serializedFeature.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);

                var renderer = new SerializedObject(data);
                var features = renderer.FindProperty("m_RendererFeatures");
                var map = renderer.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                renderer.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
                Debug.Log("[FWF] Watery eyes added to " + data.name);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
