using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("FWF.RoadBack.Tests.PlayMode")]

namespace FWF.RoadBack
{
    internal sealed class RoadBackGraphicsSettings : IDisposable
    {
        [Flags]
        internal enum Option
        {
            DirectionalShadows = 1,
            LocalShadows = 2,
            Grass = 4,
            Rain = 8,
            FullRenderScale = 16,
            FullVegetationDistance = 32
        }

        internal const string PreferenceKey = "FWF.RoadBack.DisabledGraphics";
        private const Option PerformanceOptions = Option.DirectionalShadows | Option.FullRenderScale |
            Option.FullVegetationDistance;
        private readonly (Light light, LightShadows original)[] lights;
        private readonly RoadBackGrassField[] grass;
        private readonly (Renderer renderer, bool originallyHidden)[] rain;
        private readonly (Terrain terrain, float trees, float billboards, float details)[] terrainDistances;
        private readonly float originalLodBias;
        private readonly RenderPipelineAsset originalQualityPipeline;
        private readonly UniversalRenderPipelineAsset originalUrp;
        private UniversalRenderPipelineAsset reducedUrp;
        private Option disabled;

        internal RoadBackGraphicsSettings(Scene scene)
        {
            lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .Where(light => light.gameObject.scene == scene && light.shadows != LightShadows.None)
                .Select(light => (light, light.shadows))
                .ToArray();
            grass = UnityEngine.Object.FindObjectsByType<RoadBackGrassField>(FindObjectsInactive.Include)
                .Where(field => field.gameObject.scene == scene && field.enabled)
                .ToArray();

            // Hide the renderers only. Rain timing, audio and footstep masking continue to run.
            var sceneObjects = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true));
            rain = sceneObjects.Where(node => node.name == "Map-wide rainfall" || node.name == "RainParticles")
                .SelectMany(node => node.GetComponentsInChildren<Renderer>(true))
                .Distinct()
                .Select(renderer => (renderer, renderer.forceRenderingOff))
                .ToArray();

            terrainDistances = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include)
                .Where(terrain => terrain.gameObject.scene == scene)
                .Select(terrain => (terrain, terrain.treeDistance, terrain.treeBillboardDistance, terrain.detailObjectDistance))
                .ToArray();
            originalLodBias = QualitySettings.lodBias;
            originalQualityPipeline = QualitySettings.renderPipeline;
            originalUrp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            disabled = (Option)PlayerPrefs.GetInt(PreferenceKey, 0);
            Apply();
        }

        internal bool IsEnabled(Option option) => (disabled & option) == 0;

        internal void SetEnabled(Option option, bool enabled)
        {
            SetDisabled(enabled ? disabled & ~option : disabled | option);
        }

        internal void ApplyPerformance() => SetDisabled(disabled | PerformanceOptions);

        internal void ApplyDefaults() => SetDisabled(0);

        private void SetDisabled(Option options)
        {
            if (disabled == options) return;
            disabled = options;
            Apply();
            PlayerPrefs.SetInt(PreferenceKey, (int)disabled);
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            foreach (var (light, original) in lights)
            {
                if (light == null) continue;
                var option = light.type == LightType.Directional ? Option.DirectionalShadows : Option.LocalShadows;
                light.shadows = IsEnabled(option) ? original : LightShadows.None;
            }
            foreach (var field in grass)
            {
                if (field != null) field.enabled = IsEnabled(Option.Grass);
            }
            foreach (var (renderer, originallyHidden) in rain)
            {
                if (renderer != null) renderer.forceRenderingOff = originallyHidden || !IsEnabled(Option.Rain);
            }

            ApplyVegetationDistance(IsEnabled(Option.FullVegetationDistance));

            if (IsEnabled(Option.FullRenderScale))
            {
                RestoreRenderScale();
            }
            else if (originalUrp != null)
            {
                if (reducedUrp == null)
                {
                    reducedUrp = UnityEngine.Object.Instantiate(originalUrp);
                    reducedUrp.hideFlags = HideFlags.HideAndDontSave;
                    reducedUrp.renderScale = originalUrp.renderScale * 0.8f;
                }
                QualitySettings.renderPipeline = reducedUrp;
            }
        }

        private void ApplyVegetationDistance(bool full)
        {
            foreach (var (terrain, trees, billboards, details) in terrainDistances)
            {
                if (terrain == null) continue;
                terrain.treeDistance = full ? trees : Mathf.Min(trees, 90f);
                terrain.treeBillboardDistance = full ? billboards : Mathf.Min(billboards, 35f);
                terrain.detailObjectDistance = full ? details : Mathf.Min(details, 20f);
            }
            QualitySettings.lodBias = full ? originalLodBias : Mathf.Min(1f, originalLodBias * 0.65f);
        }

        private void RestoreRenderScale()
        {
            if (reducedUrp != null && QualitySettings.renderPipeline == reducedUrp)
                QualitySettings.renderPipeline = originalQualityPipeline;
        }

        public void Dispose()
        {
            foreach (var (light, original) in lights)
            {
                if (light != null) light.shadows = original;
            }
            foreach (var field in grass)
            {
                if (field != null) field.enabled = true;
            }
            foreach (var (renderer, originallyHidden) in rain)
            {
                if (renderer != null) renderer.forceRenderingOff = originallyHidden;
            }
            ApplyVegetationDistance(true);
            RestoreRenderScale();
            if (reducedUrp != null) UnityEngine.Object.Destroy(reducedUrp);
        }
    }
}
