using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("FWF.RoadBack.Tests.PlayMode")]
[assembly: InternalsVisibleTo("FWF.RoadBack.Tests.EditMode")]

namespace FWF.RoadBack
{
    internal sealed class RoadBackGraphicsSettings : IDisposable
    {
        internal enum Preset
        {
            Low,
            Medium,
            High,
            Custom
        }

        // How a lower render resolution is scaled back up to the screen.
        internal enum Upscaler
        {
            Bilinear,
            Fsr,
            Dlss
        }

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
        internal const string PresetPreferenceKey = "FWF.RoadBack.GraphicsPreset";
        internal const string VolumePreferenceKey = "FWF.RoadBack.MasterVolume";
        internal const string MusicVolumePreferenceKey = "FWF.RoadBack.MusicVolume";
        internal const string SfxVolumePreferenceKey = "FWF.RoadBack.SfxVolume";
        internal const string ShowFpsPreferenceKey = "FWF.RoadBack.ShowFps";
        internal const string UpscalerPreferenceKey = "FWF.RoadBack.Upscaler";

        private const Option PerformanceOptions = Option.DirectionalShadows | Option.FullRenderScale |
            Option.FullVegetationDistance;
        private const Option LowPresetDisabled = Option.DirectionalShadows | Option.LocalShadows |
            Option.FullRenderScale | Option.FullVegetationDistance;
        // Personal-taste toggles. They never change the preset or the quality tier, so switching
        // grass off on Low no longer turns the game into "Custom" with Medium/High tree settings.
        private const Option TasteOptions = Option.Grass | Option.Rain;

        private const float ShadowBudgetInterval = 0.25f;
        private const float MaxShadowLightDistance = 34f;
        private const float LowTreeDistance = 40f;
        private const float MediumTreeDistance = 56f;

        private readonly (Light light, LightShadows original, bool isPriority)[] lights;
        private readonly RoadBackGrassField[] grass;
        private readonly (RoadBackVegetationGrid grid, bool originallyEnabled)[] vegetationGrids;
        private readonly (Renderer renderer, bool originallyHidden)[] rain;
        private readonly (Renderer renderer, bool originallyHidden)[] distantStarterTrees;
        private readonly (GameObject group, bool originallyActive)[] extraFoliageGroups;
        private readonly (Terrain terrain, float trees, float billboards, float details, int maxFullLod)[] terrainDistances;
        private readonly Camera mainCamera;
        private readonly UniversalAdditionalCameraData mainCameraData;
        private readonly float originalFarClip;
        private readonly bool originalPostProcessing;
        private readonly float originalLodBias;
        private readonly int originalMaxLodLevel;
        private readonly int originalMipmapLimit;
        private readonly RenderPipelineAsset originalQualityPipeline;
        private readonly UniversalRenderPipelineAsset originalUrp;
        private UniversalRenderPipelineAsset reducedUrp;
        private Option disabled;
        private Preset activePreset;
        private float shadowBudgetTimer;
        private float masterVolume = 1f;
        private static float musicVolume = -1f;
        private static float sfxVolume = -1f;
        private bool showFpsCounter = true;
        private readonly Upscaler[] upscalers = AvailableUpscalers(DlssSupported(), FsrSupported());
        private Upscaler upscaler;

        private static readonly int RainDensityPropId = Shader.PropertyToID("_RoadRainDensityScale");

        internal Preset CurrentPreset => activePreset;
        // The Low/Medium/High budget the game actually runs at. Unlike CurrentPreset it is never
        // Custom: it comes from the performance flags only.
        internal Preset QualityTier => TierFor(disabled);
        internal static bool IsLowTierActive { get; private set; }
        internal float MasterVolume => masterVolume;
        internal static float CurrentMusicVolume => musicVolume >= 0f ? musicVolume : (musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumePreferenceKey, 1f)));
        internal static float CurrentSfxVolume => sfxVolume >= 0f ? sfxVolume : (sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePreferenceKey, 1f)));
        internal float MusicVolume => CurrentMusicVolume;
        internal float SfxVolume => CurrentSfxVolume;
        internal bool ShowFpsCounter => showFpsCounter;
        internal Upscaler ActiveUpscaler => upscaler;

        internal string UpscalingLabel
        {
            get
            {
                if (IsEnabled(Option.FullRenderScale)) return "Off";
                if (upscaler == Upscaler.Dlss) return "DLSS";
                return upscaler == Upscaler.Fsr ? "FSR" : "On";
            }
        }

        internal RoadBackGraphicsSettings(Scene scene)
        {
            lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                .Where(light => light.gameObject.scene == scene && light.shadows != LightShadows.None)
                .Select(light => (light, light.shadows, IsPriorityShadowLight(light)))
                .ToArray();
            grass = UnityEngine.Object.FindObjectsByType<RoadBackGrassField>(FindObjectsInactive.Include)
                .Where(field => field.gameObject.scene == scene && field.enabled)
                .ToArray();
            vegetationGrids = UnityEngine.Object.FindObjectsByType<RoadBackVegetationGrid>(FindObjectsInactive.Include)
                .Where(grid => grid.gameObject.scene == scene)
                .Select(grid => (grid, grid.enabled))
                .ToArray();

            // Hide the renderers only. Rain timing, audio and footstep masking continue to run.
            var sceneObjects = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .ToArray();
            rain = sceneObjects.Where(node => node.name == "Map-wide rainfall" || node.name == "RainParticles")
                .SelectMany(node => node.GetComponentsInChildren<Renderer>(true))
                .Distinct()
                .Select(renderer => (renderer, renderer.forceRenderingOff))
                .ToArray();
            distantStarterTrees = FindDistantStarterTrees(sceneObjects)
                .Select(renderer => (renderer, renderer.forceRenderingOff))
                .ToArray();

            // Redundant dense fern/undergrowth groups that overlap RoadBackGrassField & Terrain details;
            // disabled on Low (WebGL) to keep FPS locked >= 60 near dense areas like Forestry Camp.
            // Only the undergrowth groups, never their DenseVegetation parent (it also holds ForestCanopy).
            extraFoliageGroups = sceneObjects
                .Where(node => node.name == "Fern and sedge banks"
                            || node.name == "UndergrowthBushes"
                            || node.name == "FernsAndGrass")
                .Select(node => (node.gameObject, node.gameObject.activeSelf))
                .ToArray();

            terrainDistances = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include)
                .Where(terrain => terrain.gameObject.scene == scene)
                .Select(terrain => (terrain, terrain.treeDistance, terrain.treeBillboardDistance,
                    terrain.detailObjectDistance, terrain.treeMaximumFullLODCount))
                .ToArray();

            mainCamera = Camera.main;
            if (mainCamera != null)
            {
                originalFarClip = mainCamera.farClipPlane;
                mainCameraData = mainCamera.GetUniversalAdditionalCameraData();
                if (mainCameraData != null) originalPostProcessing = mainCameraData.renderPostProcessing;
            }

            originalLodBias = QualitySettings.lodBias;
            originalMaxLodLevel = QualitySettings.maximumLODLevel;
            originalMipmapLimit = QualitySettings.globalTextureMipmapLimit;
            originalQualityPipeline = QualitySettings.renderPipeline;
            originalUrp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (PlayerPrefs.HasKey(PreferenceKey))
            {
                disabled = (Option)PlayerPrefs.GetInt(PreferenceKey, 0);
                activePreset = InferPreset(disabled);
            }
            else
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                disabled = LowPresetDisabled;
                activePreset = Preset.Low;
#else
                disabled = 0;
                activePreset = Preset.High;
#endif
            }

            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreferenceKey, 1f));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumePreferenceKey, 1f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumePreferenceKey, 1f));
            showFpsCounter = PlayerPrefs.GetInt(ShowFpsPreferenceKey, 1) != 0;
            AudioListener.volume = masterVolume;
            upscaler = ResolveUpscaler((Upscaler)PlayerPrefs.GetInt(UpscalerPreferenceKey, (int)upscalers[0]), upscalers);
            if (!Application.isEditor) Debug.Log($"[FWF] upscalers: {string.Join(", ", upscalers)} on {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
            Apply();
        }

        private static Renderer[] FindDistantStarterTrees(Transform[] sceneObjects)
        {
            var canopy = sceneObjects.FirstOrDefault(node => node.name == "Canopy" &&
                node.parent != null && node.parent.name == "Woodland Art" &&
                node.parent.parent != null && node.parent.parent.name == "VisualDressing");
            if (canopy == null) return Array.Empty<Renderer>();

            return canopy.GetComponentsInChildren<LODGroup>(true)
                .Where(group =>
                {
                    Vector3 position = group.transform.position;
                    // The west approach from the shoreline through the Jeep bend.
                    return position.x > -11f && position.x < 42f &&
                        position.z > 13f && position.z < 43f;
                })
                .Select(group => group.GetLODs())
                .Where(levels => levels.Length >= 4)
                .SelectMany(levels => levels[levels.Length - 1].renderers.Except(
                    levels.Take(levels.Length - 1).SelectMany(level => level.renderers)))
                .Where(renderer => renderer != null)
                .Distinct()
                .ToArray();
        }

        // Best first. Plain bilinear scaling is only offered where neither upscaler runs (WebGL).
        internal static Upscaler[] AvailableUpscalers(bool dlss, bool fsr)
        {
            if (dlss) return fsr ? new[] { Upscaler.Dlss, Upscaler.Fsr } : new[] { Upscaler.Dlss };
            return new[] { fsr ? Upscaler.Fsr : Upscaler.Bilinear };
        }

        // A saved choice can come from another machine or GPU; fall back to the best one here.
        internal static Upscaler ResolveUpscaler(Upscaler saved, Upscaler[] available) =>
            Array.IndexOf(available, saved) >= 0 ? saved : available[0];

        private static bool DlssSupported()
        {
#if ENABLE_UPSCALER_FRAMEWORK && ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE
            if (!SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia")) return false;
            if (!UnityEngine.NVIDIA.NVUnityPlugin.IsLoaded()) return false;
            var device = UnityEngine.NVIDIA.GraphicsDevice.CreateGraphicsDevice();
            return device != null && device.IsFeatureAvailable(UnityEngine.NVIDIA.GraphicsDeviceFeature.DLSS);
#else
            return false;
#endif
        }

        // By default DLSS chooses its own, lower render size (about 0.67) and looks softer than FSR.
        // URP reads these options when it builds the pipeline, so add them before the copy is first used.
        internal static void AddDlssOptions(UniversalRenderPipelineAsset pipeline)
        {
#if ENABLE_UPSCALER_FRAMEWORK && ENABLE_NVIDIA && ENABLE_NVIDIA_MODULE
            var options = ScriptableObject.CreateInstance<DLSSOptions>();
            options.hideFlags = HideFlags.HideAndDontSave;
            options.upscalerName = "Deep Learning Super Sampling 4";
            options.resolutionMode = UpscalerResolutionMode.CustomScaling;
            pipeline.upscalerOptions.RemoveAll(existing => existing is DLSSOptions);
            pipeline.upscalerOptions.Add(options);
#endif
        }

        private static bool FsrSupported()
        {
#if ENABLE_UPSCALER_FRAMEWORK
            return SystemInfo.graphicsShaderLevel >= 45;
#else
            return false;
#endif
        }

        // Off -> each available upscaler in turn -> Off.
        internal void CycleUpscaling()
        {
            bool off = IsEnabled(Option.FullRenderScale);
            int next = off ? 0 : Array.IndexOf(upscalers, upscaler) + 1;
            if (next >= upscalers.Length)
            {
                SetEnabled(Option.FullRenderScale, true);
                return;
            }

            upscaler = upscalers[next];
            PlayerPrefs.SetInt(UpscalerPreferenceKey, (int)upscaler);
            PlayerPrefs.Save();
            if (off) SetEnabled(Option.FullRenderScale, false);
            else Apply();
        }

        // Light.lightmapBakeType is editor-only; bakingOutput is what a player build can read.
        private static bool IsBaked(Light light) =>
            light.bakingOutput.isBaked && light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked;

        private static bool IsPriorityShadowLight(Light light)
        {
            if (light == null) return false;
            return light.name == "PlayerFlashlight" || light.type == LightType.Spot;
        }

        internal static Preset InferPreset(Option disabledFlags)
        {
            disabledFlags &= ~TasteOptions;
            if (disabledFlags == 0) return Preset.High;
            if (disabledFlags == PerformanceOptions) return Preset.Medium;
            if (disabledFlags == LowPresetDisabled) return Preset.Low;
            return Preset.Custom;
        }

        internal static Preset TierFor(Option disabledFlags)
        {
            if ((disabledFlags & LowPresetDisabled) == LowPresetDisabled) return Preset.Low;
            if ((disabledFlags & PerformanceOptions) == PerformanceOptions) return Preset.Medium;
            return Preset.High;
        }

        internal bool IsEnabled(Option option) => (disabled & option) == 0;

        internal void SetEnabled(Option option, bool enabled)
        {
            SetDisabled(enabled ? disabled & ~option : disabled | option);
        }

        internal void SetMasterVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            if (Mathf.Approximately(masterVolume, clamped)) return;
            masterVolume = clamped;
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(VolumePreferenceKey, masterVolume);
            PlayerPrefs.Save();
        }

        internal void SetMusicVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            if (Mathf.Approximately(CurrentMusicVolume, clamped)) return;
            musicVolume = clamped;
            PlayerPrefs.SetFloat(MusicVolumePreferenceKey, musicVolume);
            PlayerPrefs.Save();
        }

        internal void SetSfxVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            if (Mathf.Approximately(CurrentSfxVolume, clamped)) return;
            sfxVolume = clamped;
            PlayerPrefs.SetFloat(SfxVolumePreferenceKey, sfxVolume);
            PlayerPrefs.Save();
        }

        internal void SetShowFpsCounter(bool show)
        {
            if (showFpsCounter == show) return;
            showFpsCounter = show;
            PlayerPrefs.SetInt(ShowFpsPreferenceKey, show ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal void ApplyPreset(Preset preset)
        {
            switch (preset)
            {
                case Preset.Low:
                    activePreset = Preset.Low;
                    SetDisabled(LowPresetDisabled, Preset.Low);
                    break;
                case Preset.Medium:
                    activePreset = Preset.Medium;
                    SetDisabled(PerformanceOptions, Preset.Medium);
                    break;
                case Preset.High:
                    activePreset = Preset.High;
                    SetDisabled(0, Preset.High);
                    break;
            }
        }

        internal void ApplyPerformance() => SetDisabled(disabled | PerformanceOptions);

        internal void ApplyDefaults() => SetDisabled(0, Preset.High);

        internal void TickDynamicBudgets(Vector3 cameraPosition, float unscaledDeltaTime)
        {
            shadowBudgetTimer -= unscaledDeltaTime;
            if (shadowBudgetTimer > 0f) return;
            shadowBudgetTimer = ShadowBudgetInterval;

            if (!IsEnabled(Option.LocalShadows)) return;

            var tier = QualityTier;
            int maxNonPriorityShadowLights = tier == Preset.High ? 3 : (tier == Preset.Medium ? 1 : 0);
            float maxDistSq = MaxShadowLightDistance * MaxShadowLightDistance;

            int activeClosest1 = -1, activeClosest2 = -1, activeClosest3 = -1;
            float distSq1 = maxDistSq, distSq2 = maxDistSq, distSq3 = maxDistSq;

            for (int i = 0; i < lights.Length; i++)
            {
                var (light, original, isPriority) = lights[i];
                if (light == null || light.type == LightType.Directional) continue;
                if (IsBaked(light)) continue;

                if (isPriority)
                {
                    if (light.shadows != original) light.shadows = original;
                    continue;
                }

                if (!light.gameObject.activeInHierarchy || !light.enabled)
                {
                    if (light.shadows != LightShadows.None) light.shadows = LightShadows.None;
                    continue;
                }

                float dSq = (light.transform.position - cameraPosition).sqrMagnitude;
                if (dSq < distSq1)
                {
                    distSq3 = distSq2; activeClosest3 = activeClosest2;
                    distSq2 = distSq1; activeClosest2 = activeClosest1;
                    distSq1 = dSq; activeClosest1 = i;
                }
                else if (dSq < distSq2)
                {
                    distSq3 = distSq2; activeClosest3 = activeClosest2;
                    distSq2 = dSq; activeClosest2 = i;
                }
                else if (dSq < distSq3)
                {
                    distSq3 = dSq; activeClosest3 = i;
                }
            }

            for (int i = 0; i < lights.Length; i++)
            {
                var (light, original, isPriority) = lights[i];
                if (light == null || light.type == LightType.Directional || isPriority) continue;
                if (IsBaked(light)) continue;

                bool allowShadow = (maxNonPriorityShadowLights >= 1 && i == activeClosest1)
                                || (maxNonPriorityShadowLights >= 2 && i == activeClosest2)
                                || (maxNonPriorityShadowLights >= 3 && i == activeClosest3);
                LightShadows target = allowShadow ? original : LightShadows.None;
                if (light.shadows != target) light.shadows = target;
            }
        }

        private void SetDisabled(Option options, Preset? explicitPreset = null)
        {
            Preset targetPreset = explicitPreset ?? InferPreset(options);
            if (disabled == options && activePreset == targetPreset) return;
            disabled = options;
            activePreset = targetPreset;
            Apply();
            PlayerPrefs.SetInt(PreferenceKey, (int)disabled);
            PlayerPrefs.SetInt(PresetPreferenceKey, (int)activePreset);
            PlayerPrefs.Save();
        }

        private void Apply()
        {
            IsLowTierActive = QualityTier == Preset.Low;
            foreach (var (light, original, _) in lights)
            {
                if (light == null) continue;
                var option = light.type == LightType.Directional ? Option.DirectionalShadows : Option.LocalShadows;
                light.shadows = IsEnabled(option) ? original : LightShadows.None;
            }

            ApplyGrassQuality();
            ApplyRainQuality();
            ApplyVegetationDistance(IsEnabled(Option.FullVegetationDistance));
            ApplyCameraAndPipeline();

            // The grid hides trees behind the camera, which would also remove their sun shadows.
            bool gridOn = !IsEnabled(Option.DirectionalShadows);
            foreach (var (grid, originallyEnabled) in vegetationGrids)
            {
                if (grid != null) grid.enabled = originallyEnabled && gridOn;
            }

            // Reset budget timer so ApplyDefaults() synchronously preserves original shadow modes for callers/tests
            shadowBudgetTimer = ShadowBudgetInterval;
        }

        private void ApplyCameraAndPipeline()
        {
            bool isLow = QualityTier == Preset.Low;
            bool fullRender = IsEnabled(Option.FullRenderScale);
            bool fullVeg = IsEnabled(Option.FullVegetationDistance);

            if (mainCamera != null)
            {
                mainCamera.farClipPlane = fullVeg
                    ? originalFarClip
                    : Mathf.Min(originalFarClip, isLow ? 42f : 56f);
            }
            // FSR and DLSS run inside post-processing, so it stays on while either is in use.
            bool needsPost = !fullRender && upscaler != Upscaler.Bilinear;
            if (mainCameraData != null)
            {
                mainCameraData.renderPostProcessing = needsPost || (!isLow && originalPostProcessing);
            }

            // High & Medium keep full native 2K PC textures; Low (WebGL) halves texture mip level for speed/VRAM
            QualitySettings.globalTextureMipmapLimit = isLow ? Mathf.Max(originalMipmapLimit, 1) : originalMipmapLimit;

            if (fullRender)
            {
                RestoreRenderScale();
            }
            else if (originalUrp != null)
            {
                float scaleFactor = isLow ? 0.60f : 0.80f;
                if (reducedUrp == null)
                {
                    reducedUrp = UnityEngine.Object.Instantiate(originalUrp);
                    reducedUrp.hideFlags = HideFlags.HideAndDontSave;
                    AddDlssOptions(reducedUrp);
                }
                // DLSS and FSR both start from this scale, so they work from the same number of pixels.
                reducedUrp.renderScale = originalUrp.renderScale * scaleFactor;
#if ENABLE_UPSCALER_FRAMEWORK
                reducedUrp.upscalerName = upscaler == Upscaler.Dlss ? "Deep Learning Super Sampling 4"
                    : upscaler == Upscaler.Fsr ? "FidelityFX Super Resolution 1.0" : "Bilinear";
#endif
                // The extra savings belong to the Low and Medium presets (short plant range),
                // not to choosing an upscaler on its own.
                bool lighten = !fullVeg;
                reducedUrp.supportsCameraDepthTexture = !lighten && originalUrp.supportsCameraDepthTexture;
                reducedUrp.supportsCameraOpaqueTexture = !lighten && originalUrp.supportsCameraOpaqueTexture;
                reducedUrp.supportsHDR = lighten ? !isLow : originalUrp.supportsHDR;
                reducedUrp.shadowCascadeCount = lighten ? 1 : originalUrp.shadowCascadeCount;
                reducedUrp.shadowDistance = !lighten ? originalUrp.shadowDistance
                    : isLow ? 0f : Mathf.Min(originalUrp.shadowDistance, 24f);
                QualitySettings.renderPipeline = reducedUrp;
            }
        }

        private void ApplyGrassQuality()
        {
            bool grassOn = IsEnabled(Option.Grass);
            var tier = QualityTier;
            float maxDist = tier == Preset.Low ? 22f : (tier == Preset.Medium ? 34f : 44f);
            float nearDist = tier == Preset.Low ? 7f : (tier == Preset.Medium ? 11f : 15f);
            float density = tier == Preset.Low ? 0.30f : (tier == Preset.Medium ? 0.60f : 1.0f);

            foreach (var field in grass)
            {
                if (field == null) continue;
                field.enabled = grassOn;
                field.SetQuality(maxDist, nearDist, density);
            }
        }

        private void ApplyRainQuality()
        {
            bool rainOn = IsEnabled(Option.Rain);
            var tier = QualityTier;
            float rainDensity = tier == Preset.Low ? 0.40f : (tier == Preset.Medium ? 0.70f : 1.0f);
            Shader.SetGlobalFloat(RainDensityPropId, rainOn ? rainDensity : 0f);

            foreach (var (renderer, originallyHidden) in rain)
            {
                if (renderer != null) renderer.forceRenderingOff = originallyHidden || !rainOn;
            }
        }

        private void ApplyVegetationDistance(bool full)
        {
            bool isLow = QualityTier == Preset.Low;
            // Fog is exp2 with density 0.042: about 90% at 36 m. Trees must appear behind that, or
            // they pop in where the player can see it (the old 22 m was only 57% fogged).
            foreach (var (terrain, trees, billboards, details, maxFullLod) in terrainDistances)
            {
                if (terrain == null) continue;
                terrain.treeDistance = full ? trees : Mathf.Min(trees, isLow ? LowTreeDistance : MediumTreeDistance);
                terrain.treeBillboardDistance = full ? billboards : Mathf.Min(billboards, isLow ? 30f : 36f);
                terrain.detailObjectDistance = full ? details : Mathf.Min(details, isLow ? 8f : 16f);
                terrain.treeMaximumFullLODCount = full ? maxFullLod : (isLow ? 6 : 12);
            }
            foreach (var (group, originallyActive) in extraFoliageGroups)
            {
                if (group != null) group.SetActive(originallyActive && !isLow);
            }
            // At Low's earlier transition, the coarsest roadside meshes read as disconnected foliage.
            foreach (var (renderer, originallyHidden) in distantStarterTrees)
            {
                if (renderer != null) renderer.forceRenderingOff = originallyHidden || (isLow && !full);
            }
            // Note: PC QualitySettings.lodBias is 2.0, so target explicit absolute values on Low/Medium.
            // Below ~0.8 trees switch to flat billboard LODs right next to the road.
            QualitySettings.lodBias = full ? originalLodBias : Mathf.Min(originalLodBias, isLow ? 0.8f : 1.2f);
            // maximumLODLevel stays untouched: the terrain tree prefabs have a single LOD, and
            // skipping LOD0 left them with nothing to draw on Low.
            QualitySettings.maximumLODLevel = originalMaxLodLevel;
        }

        private void RestoreRenderScale()
        {
            if (reducedUrp != null && QualitySettings.renderPipeline == reducedUrp)
                QualitySettings.renderPipeline = originalQualityPipeline;
        }

        public void Dispose()
        {
            IsLowTierActive = false;
            foreach (var (light, original, _) in lights)
            {
                if (light != null) light.shadows = original;
            }
            foreach (var field in grass)
            {
                if (field != null)
                {
                    field.enabled = true;
                    field.SetQuality(44f, 15f, 1.0f);
                }
            }
            Shader.SetGlobalFloat(RainDensityPropId, 1.0f);
            foreach (var (renderer, originallyHidden) in rain)
            {
                if (renderer != null) renderer.forceRenderingOff = originallyHidden;
            }
            if (mainCamera != null) mainCamera.farClipPlane = originalFarClip;
            if (mainCameraData != null) mainCameraData.renderPostProcessing = originalPostProcessing;
            ApplyVegetationDistance(true);
            // After ApplyVegetationDistance, which would switch the undergrowth off again on Low.
            foreach (var (group, originallyActive) in extraFoliageGroups)
            {
                if (group != null) group.SetActive(originallyActive);
            }
            foreach (var (grid, originallyEnabled) in vegetationGrids)
            {
                if (grid != null) grid.enabled = originallyEnabled;
            }
            QualitySettings.maximumLODLevel = originalMaxLodLevel;
            QualitySettings.globalTextureMipmapLimit = originalMipmapLimit;
            RestoreRenderScale();
            #if ENABLE_UPSCALER_FRAMEWORK
            if (reducedUrp != null)
            {
                foreach (var options in reducedUrp.upscalerOptions) UnityEngine.Object.Destroy(options);
            }
#endif
            if (reducedUrp != null) UnityEngine.Object.Destroy(reducedUrp);
        }
    }
}
