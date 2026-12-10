using System;
using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Shared runtime URP Lit PBR material library and lightweight 3D spark/dust FX helper
    /// for all 16 weathered post-apocalyptic mini-game props under Resources/Props/.
    /// Reuses cached Material instances and MaterialPropertyBlock overrides to avoid leaks
    /// and per-frame allocations on WebGL and Windows64.
    /// </summary>
    public static class RoadBackPropVisuals
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicGlossMapId = Shader.PropertyToID("_MetallicGlossMap");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static readonly MaterialPropertyBlock SharedBlock = new MaterialPropertyBlock();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            MaterialCache.Clear();
        }

        public static GameObject LoadPropPrefab(string propName)
        {
            return Resources.Load<GameObject>("Props/" + propName);
        }

        public static Transform FindChildDeep(Transform root, string exactName)
        {
            if (root == null || string.IsNullOrEmpty(exactName)) return null;
            if (string.Equals(root.name, exactName, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildDeep(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        public static Material GetPbrMaterial(
            string cacheKey,
            string textureSetPrefix,
            Color tint,
            float uvScale = 1.6f,
            float bumpScale = 1.15f,
            float smoothnessMultiplier = 0.85f)
        {
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "FWF_" + cacheKey };
            mat.SetColor(BaseColorId, tint);

            var albedo = Resources.Load<Texture2D>("Props/Textures/" + textureSetPrefix + "_Albedo");
            var normal = Resources.Load<Texture2D>("Props/Textures/" + textureSetPrefix + "_Normal");
            var metalSmooth = Resources.Load<Texture2D>("Props/Textures/" + textureSetPrefix + "_MetallicSmoothness");

            if (albedo != null)
            {
                mat.SetTexture(BaseMapId, albedo);
                mat.SetTextureScale(BaseMapId, new Vector2(uvScale, uvScale));
            }
            if (normal != null)
            {
                mat.SetTexture(BumpMapId, normal);
                mat.SetTextureScale(BumpMapId, new Vector2(uvScale, uvScale));
                mat.SetFloat(BumpScaleId, bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metalSmooth != null)
            {
                mat.SetTexture(MetallicGlossMapId, metalSmooth);
                mat.SetTextureScale(MetallicGlossMapId, new Vector2(uvScale, uvScale));
                mat.SetFloat(MetallicId, 1f);
                mat.SetFloat(SmoothnessId, smoothnessMultiplier);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetFloat(MetallicId, 0.55f);
                mat.SetFloat(SmoothnessId, 0.35f);
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        public static Material GetDialMaterial(string textureName, float emissionIntensity = 0.45f, float metallic = 0.05f, float smoothness = 0.65f)
        {
            string key = "Dial_" + textureName + "_" + Mathf.RoundToInt(emissionIntensity * 100f);
            if (MaterialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "FWF_" + key };
            var tex = Resources.Load<Texture2D>("Props/Textures/" + textureName);
            mat.SetColor(BaseColorId, Color.white);
            mat.SetFloat(MetallicId, metallic);
            mat.SetFloat(SmoothnessId, smoothness);
            if (tex != null)
            {
                mat.SetTexture(BaseMapId, tex);
                if (emissionIntensity > 0.01f)
                {
                    mat.SetTexture(EmissionMapId, tex);
                    mat.SetColor(EmissionColorId, Color.white * emissionIntensity);
                    mat.EnableKeyword("_EMISSION");
                }
            }

            MaterialCache[key] = mat;
            return mat;
        }

        public static Material GetEmissiveMaterial(string cacheKey, Color baseColor, Color emissionColor, float smoothness = 0.85f)
        {
            if (MaterialCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "FWF_" + cacheKey };
            mat.SetColor(BaseColorId, baseColor);
            mat.SetFloat(MetallicId, 0.08f);
            mat.SetFloat(SmoothnessId, smoothness);
            if (emissionColor.maxColorComponent > 0.001f)
            {
                mat.SetColor(EmissionColorId, emissionColor);
                mat.EnableKeyword("_EMISSION");
            }

            MaterialCache[cacheKey] = mat;
            return mat;
        }

        public static Material IronMat => GetPbrMaterial("Iron", "Mat_RustedSteel", new Color(0.84f, 0.85f, 0.88f), 1.6f, 1.25f, 0.88f);
        public static Material RustMat => GetPbrMaterial("Rust", "Mat_RustedSteel", new Color(0.95f, 0.62f, 0.44f), 2.0f, 1.45f, 0.55f);
        public static Material SteelMat => GetPbrMaterial("Steel", "Mat_RustedSteel", new Color(1.15f, 1.18f, 1.22f), 1.4f, 0.95f, 0.96f);
        public static Material DarkMetalMat => GetPbrMaterial("DarkMetal", "Mat_RustedSteel", new Color(0.58f, 0.60f, 0.64f), 1.5f, 1.15f, 0.82f);
        public static Material OliveMetalMat => GetPbrMaterial("OliveMetal", "Mat_OliveMilitaryMetal", Color.white, 1.4f, 1.30f, 0.82f);
        public static Material BrassMat => GetPbrMaterial("Brass", "Mat_TarnishedBrass", Color.white, 1.6f, 1.15f, 0.92f);
        public static Material CopperMat => GetPbrMaterial("Copper", "Mat_TarnishedBrass", new Color(1.08f, 0.72f, 0.52f), 1.7f, 1.20f, 0.92f);
        public static Material RedIronMat => GetPbrMaterial("RedIron", "Mat_ChippedRedIron", Color.white, 1.5f, 1.30f, 0.80f);
        public static Material WoodMat => GetPbrMaterial("Wood", "Mat_WeatheredWood", Color.white, 1.5f, 1.45f, 0.60f);
        public static Material TwineMat => GetPbrMaterial("Twine", "Mat_WeatheredWood", new Color(1.45f, 1.32f, 1.05f), 3.2f, 1.35f, 0.35f);
        public static Material BakeliteMat => GetPbrMaterial("Bakelite", "Mat_GrimyBakelite", new Color(0.92f, 0.92f, 0.94f), 1.8f, 1.05f, 0.78f);
        public static Material SlateMat => GetPbrMaterial("Slate", "Mat_GrimyBakelite", new Color(1.05f, 1.12f, 1.18f), 1.3f, 0.95f, 0.42f);
        public static Material BatteryCaseMat => GetPbrMaterial("BatteryCase", "Mat_GrimyBakelite", new Color(0.16f, 0.17f, 0.19f), 1.4f, 0.85f, 0.28f);
        public static Material BatteryRedClampMat => GetEmissiveMaterial("BatteryRedClamp", new Color(0.88f, 0.12f, 0.09f), new Color(0.45f, 0.04f, 0.02f), 0.44f);
        public static Material BatteryBlackClampMat => GetEmissiveMaterial("BatteryBlackClamp", new Color(0.09f, 0.10f, 0.12f), Color.black, 0.36f);

        public static Material NeedleRedMat => GetEmissiveMaterial("NeedleRed", new Color(0.90f, 0.14f, 0.08f), new Color(0.85f, 0.16f, 0.08f) * 0.9f, 0.55f);
        public static Material GlowAmberMat => GetEmissiveMaterial("GlowAmber", new Color(0.96f, 0.62f, 0.16f), new Color(1.0f, 0.58f, 0.12f) * 2.2f);
        public static Material GlowGreenMat => GetEmissiveMaterial("GlowGreen", new Color(0.24f, 0.88f, 0.36f), new Color(0.22f, 0.95f, 0.36f) * 2.2f);
        public static Material GlowRedMat => GetEmissiveMaterial("GlowRed", new Color(0.94f, 0.16f, 0.12f), new Color(1.0f, 0.18f, 0.12f) * 2.4f);
        public static Material LampOffMat => GetEmissiveMaterial("LampOff", new Color(0.11f, 0.10f, 0.09f), Color.black, 0.78f);

        /// <summary>
        /// Assigns exact hyper-realistic weathered URP PBR materials to every sub-mesh of any of
        /// the 16 Blender props based on its articulated child name.
        /// </summary>
        public static void ApplyPbrMaterials(GameObject root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.sharedMaterial = ResolveMaterialForPart(r.name, root.name);
            }
        }

        private static Material ResolveMaterialForPart(string partName, string rootName)
        {
            string n = partName ?? string.Empty;

            // Dedicated textured dial, gauge, and torn-note faces
            if (n.IndexOf("Padlock_DialFace", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_PadlockDial", 0.08f, 0.50f, 0.62f);
            if (n.IndexOf("Ammeter_Face", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_AmmeterGauge", 0.55f, 0.05f, 0.82f);
            if (n.IndexOf("Walkie_DialFace", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_WalkieFreqDial", 0.85f, 0.05f, 0.82f);
            if (n.IndexOf("Dial_Face", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("CabRadio_Dial", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_RadioFreqDial", 0.85f, 0.05f, 0.82f);
            if (n.IndexOf("VU_Face", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Meter_Face", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_RadioVUMeter", 0.55f, 0.05f, 0.82f);
            if (n.IndexOf("Note_LeftHalf", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_TornNoteLeft", 0.14f, 0.0f, 0.14f);
            if (n.IndexOf("Note_RightHalf", StringComparison.OrdinalIgnoreCase) >= 0)
                return GetDialMaterial("Prop_TornNoteRight", 0.14f, 0.0f, 0.14f);

            // High-contrast color-coded Jeep battery casing & insulated clamps (must run BEFORE Lamp_ so "Clamp_" never matches "Lamp_"!)
            if (n.IndexOf("Battery_Case", StringComparison.OrdinalIgnoreCase) >= 0)
                return BatteryCaseMat;
            if (n.IndexOf("Collar_Positive", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Clamp_Red", StringComparison.OrdinalIgnoreCase) >= 0)
                return BatteryRedClampMat;
            if (n.IndexOf("Collar_Negative", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Clamp_Black", StringComparison.OrdinalIgnoreCase) >= 0)
                return BatteryBlackClampMat;

            // Glowing indicators & needles
            if (n.IndexOf("Needle", StringComparison.OrdinalIgnoreCase) >= 0) return NeedleRedMat;
            if (n.IndexOf("CrackGlow", StringComparison.OrdinalIgnoreCase) >= 0) return GlowAmberMat;
            if (n.IndexOf("RescueAmber", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Walkie_Led_1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Walkie_Led_2", StringComparison.OrdinalIgnoreCase) >= 0) return GlowAmberMat;
            if (n.IndexOf("MimicGreen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Walkie_Led_3", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("PowerLED", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Button_Transmit", StringComparison.OrdinalIgnoreCase) >= 0) return GlowGreenMat;
            if (n.IndexOf("Surge_Beacon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Lamp_Load_5A", StringComparison.OrdinalIgnoreCase) >= 0) return GlowRedMat;
            if (n.StartsWith("Lamp_", StringComparison.OrdinalIgnoreCase)) return LampOffMat;

            // Red painted iron parts
            if (n.IndexOf("RedGrip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("IndexMarker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("StopPin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Start_Lever", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Breaker_YardFault", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Breaker_DispatchRoute", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Breaker_Load_5A", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Mic_PTT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Guard_FlipCover", StringComparison.OrdinalIgnoreCase) >= 0)
                return RedIronMat;

            // Olive military metal enclosures
            if (n.IndexOf("Cabinet_Chassis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Box_Housing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Transmitter_Chassis", StringComparison.OrdinalIgnoreCase) >= 0)
                return OliveMetalMat;

            // Brass & Copper
            if (n.IndexOf("Lever_KnifeBlade", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Conduit_Lugs", StringComparison.OrdinalIgnoreCase) >= 0)
                return CopperMat;
            if (n.IndexOf("Padlock_Dial", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bell_Dome", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bell_Crank", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Breaker_Load_", StringComparison.OrdinalIgnoreCase) >= 0)
                return BrassMat;

            // Wood, twine & slate
            if (n.IndexOf("Wedge_Timber", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("ChalkPlate_Frame", StringComparison.OrdinalIgnoreCase) >= 0)
                return WoodMat;
            if (n.IndexOf("Twine_", StringComparison.OrdinalIgnoreCase) >= 0)
                return TwineMat;
            if (n.IndexOf("ChalkPlate_Board", StringComparison.OrdinalIgnoreCase) >= 0)
                return SlateMat;

            // Bakelite / rubber
            if (n.IndexOf("Socket_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Knob", StringComparison.OrdinalIgnoreCase) >= 0)
                return BakeliteMat;

            // Heavy rust
            if (n.IndexOf("Cracked", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Snapped", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("PryBar_Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("WireLoop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Wedge_IronCap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("CenterRusted", StringComparison.OrdinalIgnoreCase) >= 0)
                return RustMat;

            // Bright brushed/weathered steel
            if (n.IndexOf("Shackle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Spring", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Striker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("TinTag_Plate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Dial_Bezel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Mic_Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Terminal_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bolt_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Wrench", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (rootName != null && rootName.IndexOf("Wrench", StringComparison.OrdinalIgnoreCase) >= 0))
                return SteelMat;

            // Dark metal housings
            if (n.IndexOf("Radio_Chassis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("CabRadio_Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ammeter_Bezel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Walkie_DialHousing", StringComparison.OrdinalIgnoreCase) >= 0)
                return DarkMetalMat;

            return IronMat;
        }

        /// <summary>Updates a single renderer's color/emission cleanly via MaterialPropertyBlock (zero GC/material leaks).</summary>
        public static void SetRendererGlow(Renderer renderer, Color baseColor, Color emissionColor)
        {
            if (renderer == null) return;
            if (renderer.sharedMaterial != null)
                renderer.sharedMaterial.EnableKeyword("_EMISSION");
            renderer.GetPropertyBlock(SharedBlock);
            SharedBlock.SetColor(BaseColorId, baseColor);
            SharedBlock.SetColor(EmissionColorId, emissionColor);
            renderer.SetPropertyBlock(SharedBlock);
        }

        /// <summary>Clears any hover/glow property block override on a renderer.</summary>
        public static void ClearRendererOverride(Renderer renderer)
        {
            if (renderer == null) return;
            SharedBlock.Clear();
            renderer.SetPropertyBlock(SharedBlock);
        }

        /// <summary>Spawns a short self-cleaning 3D URP spark or wood-splinter burst at a world point.</summary>
        public static void SpawnSparks(Vector3 worldPos, Color color, int count = 18, float speed = 2.6f, float size = 0.018f)
        {
            var go = new GameObject("PropSparkBurst");
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            // A new system auto-plays; its duration can only be set while stopped.
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startColor = color;
            main.gravityModifier = 1.45f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 4, 48)) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.025f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
                Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (particleShader != null)
                {
                    string key = "SparkMat_" + ColorUtility.ToHtmlStringRGB(color);
                    if (!MaterialCache.TryGetValue(key, out var mat) || mat == null)
                    {
                        mat = new Material(particleShader) { name = "FWF_" + key };
                        mat.SetColor(BaseColorId, color * 2.2f);
                        MaterialCache[key] = mat;
                    }
                    psr.sharedMaterial = mat;
                }
            }

            ps.Play();
        }
    }
}
