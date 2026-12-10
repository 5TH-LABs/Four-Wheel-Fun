using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace FWF.RoadBack
{
    /// <summary>
    /// Spawns a localized, URP-safe ground-hugging rolling fog pocket around a world point
    /// (plus a foreground mist curtain toward the viewer) so the Labrador can run into the fog
    /// and vanish only once completely concealed. Designed to blend cleanly with permanent area
    /// fog added later without abruptly altering global RenderSettings.fogDensity.
    /// </summary>
    public sealed class LabradorFogVeil : MonoBehaviour
    {
        private static Texture2D cachedMistTexture;
        private static Material cachedMistMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            cachedMistTexture = null;
            cachedMistMaterial = null;
        }

        /// <summary>Builds & caches the procedural mist texture and URP particle material ahead of gameplay (M-8).</summary>
        public static void Prewarm()
        {
            _ = GetSharedMistMaterial();
        }

        private ParticleSystem coreMist;
        private ParticleSystem veilMist;
        private Material mistMaterial;
        private bool finished;

        public bool IsAtPeakOpacity { get; private set; }

        public static LabradorFogVeil Spawn(
            Vector3 center,
            Vector3 viewerPosition,
            float radius,
            Action onFullyHidden,
            Action onCleared = null)
        {
            var go = new GameObject("LabradorFogVeil");
            go.transform.position = center;
            var veil = go.AddComponent<LabradorFogVeil>();
            veil.StartSequence(center, viewerPosition, Mathf.Max(2.2f, radius), onFullyHidden, onCleared);
            return veil;
        }

        private void StartSequence(Vector3 center, Vector3 viewerPosition, float radius, Action onFullyHidden, Action onCleared)
        {
            mistMaterial = GetSharedMistMaterial();

            // Sample existing scene fog tint so this localized bank blends seamlessly with future area fog
            Color baseTint = RenderSettings.fog
                ? Color.Lerp(RenderSettings.fogColor, new Color(0.64f, 0.70f, 0.74f), 0.52f)
                : new Color(0.58f, 0.65f, 0.70f);

            coreMist = CreateMistEmitter(
                "CoreGroundMist",
                center + Vector3.up * 0.9f,
                new Vector3(radius * 1.4f, 1.9f, radius * 1.4f),
                radius * 0.95f,
                radius * 1.55f,
                baseTint);

            // Foreground mist curtain between viewer and center so no silhouette pops out
            Vector3 toViewer = viewerPosition - center;
            toViewer.y = 0f;
            Vector3 veilPos = toViewer.sqrMagnitude > 1f
                ? center + toViewer.normalized * Mathf.Min(radius * 0.65f, toViewer.magnitude * 0.35f) + Vector3.up * 1.05f
                : center + new Vector3(-radius * 0.45f, 1.05f, -radius * 0.45f);

            veilMist = CreateMistEmitter(
                "ForegroundMistCurtain",
                veilPos,
                new Vector3(radius * 1.5f, 2.2f, radius * 1.5f),
                radius * 1.05f,
                radius * 1.65f,
                baseTint);

            StartCoroutine(RollRoutine(onFullyHidden, onCleared));
        }

        private IEnumerator RollRoutine(Action onFullyHidden, Action onCleared)
        {
            const float buildSeconds = 0.78f;
            const float holdSeconds = 1.45f;
            const float clearSeconds = 2.8f;

            // Sudden, dense burst of ground-hugging mist so the dog vanishes cleanly inside it
            coreMist.Emit(36);
            veilMist.Emit(38);

            // 1. Swell rapidly into thick ground-hugging fog
            for (float t = 0f; t < buildSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                yield return null;
            }

            // 2. Peak concealment — safe to hide the Labrador completely out of sight
            IsAtPeakOpacity = true;
            coreMist.Emit(24);
            veilMist.Emit(26);
            onFullyHidden?.Invoke();

            for (float t = 0f; t < holdSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                yield return null;
            }

            // 3. Stop emitting and let the fog pocket drift and dissipate softly
            SetEmission(coreMist, 0f);
            SetEmission(veilMist, 0f);
            IsAtPeakOpacity = false;

            for (float t = 0f; t < clearSeconds;)
            {
                if (IsPaused()) { yield return null; continue; }
                t += Time.deltaTime;
                yield return null;
            }

            finished = true;
            onCleared?.Invoke();
            Destroy(gameObject);
        }

        private ParticleSystem CreateMistEmitter(string childName, Vector3 worldPos, Vector3 boxSize, float minSize, float maxSize, Color tint)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(tint.r, tint.g, tint.b, 0.94f);
            main.maxParticles = 160;

            var emission = ps.emission;
            emission.rateOverTime = 34f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.55f);
            vel.y = new ParticleSystem.MinMaxCurve(0.02f, 0.16f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.35f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint * 0.88f, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.20f),
                    new GradientAlphaKey(0.88f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.72f, 1f, 1.32f));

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

        private static Material GetSharedMistMaterial()
        {
            if (cachedMistMaterial != null) return cachedMistMaterial;
            var shader = Resources.Load<Shader>("RoadBack/FogCurtain")
                ?? Shader.Find("Universal Render Pipeline/Road Back/Fog Curtain")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "FWF_LabradorMistShared" };
            mat.SetTexture("_BaseMap", GetMistTexture());
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 12;
            cachedMistMaterial = mat;
            return mat;
        }

        private static Texture2D GetMistTexture()
        {
            if (cachedMistTexture != null) return cachedMistTexture;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LabradorProceduralFogPuff",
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
                    float wisp = 0.85f + 0.15f * Mathf.Sin(dx * 5.0f + dy * 3.6f) * Mathf.Cos(dy * 4.5f - dx * 2.8f);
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

        private void OnDestroy()
        {
            finished = true;
        }

        public bool IsFinished => finished;
    }
}
