using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace FWF.RoadBack
{
    /// <summary>
    /// Spawns a dense, URP-safe rolling bank of sea fog around a world point and surges
    /// RenderSettings.fogDensity briefly so the Butcher is completely obscured before relocating
    /// back to his Ravine patrol (zero visible pop-out or vanishing).
    /// </summary>
    public sealed class ButcherFogBank : MonoBehaviour
    {
        private static ButcherFogBank activeInstance;
        private static Texture2D cachedMistTexture;

        private bool fogCaptured;
        private bool originalFogEnabled;
        private float originalFogDensity;
        private ParticleSystem coreMist;
        private ParticleSystem veilMist;
        private Material mistMaterial;

        public static bool IsActive => activeInstance != null;
        public bool IsAtPeakOpacity { get; private set; }

        public static ButcherFogBank Spawn(Vector3 center, Vector3 viewerPosition, Action onFullyHidden, Action onCleared = null)
        {
            if (activeInstance != null) activeInstance.CleanupAndDestroy();

            var go = new GameObject("ButcherRollingFogBank");
            go.transform.position = center;
            var bank = go.AddComponent<ButcherFogBank>();
            activeInstance = bank;
            bank.StartSequence(center, viewerPosition, onFullyHidden, onCleared);
            return bank;
        }

        public static void ClearActive()
        {
            if (activeInstance != null) activeInstance.CleanupAndDestroy();
        }

        private void StartSequence(Vector3 center, Vector3 viewerPosition, Action onFullyHidden, Action onCleared)
        {
            originalFogEnabled = RenderSettings.fog;
            originalFogDensity = RenderSettings.fogDensity;
            fogCaptured = true;

            mistMaterial = CreateMistMaterial();
            coreMist = CreateMistEmitter("CoreFogCloud", center + Vector3.up * 1.4f, new Vector3(6.5f, 3.2f, 6.5f), 5.6f, 8.8f);

            // Place a foreground mist curtain directly between the viewer and the Butcher so no silhouette leaks through
            Vector3 toViewer = viewerPosition - center;
            toViewer.y = 0f;
            Vector3 veilPos = toViewer.sqrMagnitude > 1f
                ? center + toViewer.normalized * Mathf.Min(3.2f, toViewer.magnitude * 0.35f) + Vector3.up * 1.6f
                : center + new Vector3(-2.6f, 1.6f, 0f);
            veilMist = CreateMistEmitter("ForegroundFogVeil", veilPos, new Vector3(5.5f, 3.6f, 7.5f), 6.2f, 9.2f);

            StartCoroutine(RollRoutine(onFullyHidden, onCleared));
        }

        private IEnumerator RollRoutine(Action onFullyHidden, Action onCleared)
        {
            const float buildSeconds = 1.65f;
            const float holdSeconds = 1.15f;
            const float clearSeconds = 2.4f;
            const float extraDensity = 0.055f;

            // Immediate thick rolling burst so the mist bank swells quickly across the lookout
            coreMist.Emit(24);
            veilMist.Emit(26);
            RenderSettings.fog = true;

            // 1. Build to full opacity
            for (float t = 0f; t < buildSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / buildSeconds));
                RenderSettings.fogDensity = originalFogDensity + extraDensity * u;
                yield return null;
            }

            // 2. Peak opacity — Butcher is completely obscured inside the mist bank
            IsAtPeakOpacity = true;
            coreMist.Emit(16);
            veilMist.Emit(18);
            onFullyHidden?.Invoke();

            for (float t = 0f; t < holdSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                yield return null;
            }

            // 3. Stop emitting and let the fog bank drift away & thin smoothly
            SetEmission(coreMist, 0f);
            SetEmission(veilMist, 0f);
            IsAtPeakOpacity = false;

            for (float t = 0f; t < clearSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / clearSeconds));
                RenderSettings.fogDensity = Mathf.Lerp(originalFogDensity + extraDensity, originalFogDensity, u);
                yield return null;
            }

            RestoreFog();
            onCleared?.Invoke();

            // Wait briefly for remaining wispy puffs to finish fading before destroying
            yield return new WaitForSeconds(2.0f);
            CleanupAndDestroy();
        }

        private ParticleSystem CreateMistEmitter(string childName, Vector3 worldPos, Vector3 boxSize, float minSize, float maxSize)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Color stormTint = RenderSettings.fog
                ? Color.Lerp(RenderSettings.fogColor, new Color(0.24f, 0.28f, 0.31f), 0.52f)
                : new Color(0.24f, 0.28f, 0.31f);
            main.startColor = new Color(stormTint.r, stormTint.g, stormTint.b, 0.88f);
            main.maxParticles = 160;

            var emission = ps.emission;
            emission.rateOverTime = 28f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.4f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(stormTint, 0f), new GradientColorKey(stormTint * 0.82f, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.22f),
                    new GradientAlphaKey(0.86f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.72f, 1f, 1.38f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = mistMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            ps.Play();
            return ps;
        }

        private static void SetEmission(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var e = ps.emission;
            e.rateOverTime = rate;
        }

        private static Material CreateMistMaterial()
        {
            var shader = Resources.Load<Shader>("RoadBack/FogCurtain")
                ?? Shader.Find("Universal Render Pipeline/Road Back/Fog Curtain")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.SetTexture("_BaseMap", GetMistTexture());
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
            return mat;
        }

        private static Texture2D GetMistTexture()
        {
            if (cachedMistTexture != null) return cachedMistTexture;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ProceduralFogPuff",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float soft = Mathf.Clamp01(1f - r);
                    // Wispy organic variation using smooth trig harmonics
                    float wisp = 0.85f + 0.15f * Mathf.Sin(dx * 5.2f + dy * 3.8f) * Mathf.Cos(dy * 4.7f - dx * 2.9f);
                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(soft * soft * wisp * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedMistTexture = tex;
            return tex;
        }

        private static bool IsPaused() => RoadBackState.Instance != null && RoadBackState.Instance.IsPaused;

        private void RestoreFog()
        {
            if (!fogCaptured) return;
            RenderSettings.fog = originalFogEnabled;
            RenderSettings.fogDensity = originalFogDensity;
            fogCaptured = false;
        }

        private void CleanupAndDestroy()
        {
            RestoreFog();
            if (activeInstance == this) activeInstance = null;
            if (mistMaterial != null) Destroy(mistMaterial);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            RestoreFog();
            if (activeInstance == this) activeInstance = null;
            if (mistMaterial != null) Destroy(mistMaterial);
        }
    }
}
