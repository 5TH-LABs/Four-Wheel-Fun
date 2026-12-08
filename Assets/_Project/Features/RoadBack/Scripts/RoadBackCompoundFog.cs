using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Hides the walled forestry compound — its front brick wall, the locked gate and the
    /// blind-corner ladder — behind a bank of fog until the story reveals it.
    ///
    /// The compound itself is never touched: every renderer stays on, every collider stays up,
    /// and the asset is exactly where the Pack D pass put it. What stands between the player and
    /// the wall is a fog curtain — a camera-facing plane, fog-coloured, feathered at the rim —
    /// parked at the near face of the compound. Anything in front of it (road, trees, props)
    /// draws over it as usual, because it is ordinary transparent geometry with a depth test.
    /// Only what is behind it, the compound, is lost in the weather.
    ///
    /// Plain distance fog cannot do this on its own: fog thins as you walk toward a thing, so
    /// the wall would fade back in on approach. The curtain sits at a fixed place in the world
    /// instead, so closing in does not reveal it. The global fog is thickened a little alongside
    /// it, purely so the curtain blends into the weather instead of reading as a grey disc.
    ///
    /// The reveal trigger is still open (see GDD §"Locked gate with a warning"). Call
    /// <see cref="Reveal"/> from whatever we settle on and the curtain fades out, leaving the
    /// compound lit and solid as it always was.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackCompoundFog : MonoBehaviour
    {
        /// <summary>The scene this belongs to. Other scenes (tests, feature scenes) are left alone.</summary>
        public const string SceneName = RoadBackStartFog.SceneName;

        /// <summary>Root the Pack D pass parents the compound under.</summary>
        public const string GroupName = "Forestry yard and field equipment";

        // The compound as RoadBackPackDYard builds it: front wall at Z=54, west pier at X=40.24,
        // east pier at X=57.62, north wall at Z=69.60, parapet tops near Y=6.0.
        [SerializeField] private Vector3 concealCenter = new Vector3(48.93f, 4.50f, 61.80f);
        [SerializeField] private Vector3 concealSize = new Vector3(20.0f, 9.0f, 19.0f);

        [Header("Fog bank")]
        // Alpha at the middle of the curtain. 1 = the compound is fully lost in it.
        [SerializeField, Range(0f, 1f)] private float curtainOpacity = 1f;
        // Where the feathered rim begins, as a fraction of the curtain's half-width. Everything
        // inside this is solid fog; beyond it the curtain fades to nothing so it has no edge.
        [SerializeField, Range(0.2f, 0.95f)] private float edgeStart = 0.55f;
        // Seconds the curtain takes to fade away on Reveal().
        [SerializeField] private float revealSeconds = 2.5f;

        [Header("Surrounding fog")]
        // The curtain does the hiding; this only keeps the weather around it consistent, so the
        // bank does not float in clear air. Much gentler than hiding by fog density alone.
        [SerializeField, Range(0.01f, 0.9f)] private float targetVisibility = 0.08f;
        [SerializeField] private float maxDensity = 0.12f;
        [SerializeField] private float minDistance = 2.5f;

        private Transform curtain;
        private Renderer curtainRenderer;
        private Material curtainMaterial;
        private RoadBackStartFog startFog;
        private Camera view;
        private float fade = 1f;

        /// <summary>True while the fog bank is hiding the compound.</summary>
        public bool IsConcealing { get; private set; }

        /// <summary>The box the fog bank is sized and placed around, in world space.</summary>
        public Bounds ConcealVolume => new Bounds(concealCenter, concealSize);

        /// <summary>The fog curtain's transform, so tests and tools can check where it sits.</summary>
        public Transform Curtain => curtain;

        /// <summary>How opaque the curtain is right now (1 while concealing, 0 once revealed).</summary>
        public float CurtainFade => fade;

        /// <summary>
        /// Fog density needed to hold <paramref name="visibility"/> or less at
        /// <paramref name="metres"/>, for exponential-squared fog: exp(-(density * metres)^2).
        /// </summary>
        public static float DensityForVisibility(float visibility, float metres)
        {
            float v = Mathf.Clamp(visibility, 1e-6f, 0.999999f);
            return Mathf.Sqrt(-Mathf.Log(v)) / Mathf.Max(metres, 0.0001f);
        }

        /// <summary>
        /// Creates the controller on load, so no scene edit (and no 34 MB scene diff) is needed.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureFor(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

        private static void EnsureFor(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<RoadBackCompoundFog>() != null) return;
            new GameObject(nameof(RoadBackCompoundFog)).AddComponent<RoadBackCompoundFog>();
        }

        private void Awake() => Conceal();

        /// <summary>Raises the fog bank in front of the compound.</summary>
        public void Conceal()
        {
            if (IsConcealing) return;
            if (curtain == null) BuildCurtain();

            fade = 1f;
            curtainRenderer.enabled = true;
            startFog = FindAnyObjectByType<RoadBackStartFog>();
            IsConcealing = true;
            PlaceCurtain();
        }

        /// <summary>
        /// Fades the fog bank away, leaving the compound untouched and visible.
        /// Call this from whatever we decide the reveal should be.
        /// </summary>
        public void Reveal()
        {
            if (!IsConcealing) return;
            IsConcealing = false;

            // Hand the density back to the start fog, but only while it is still concealing —
            // if something else has already cleared it, leave the weather alone.
            if (startFog != null && startFog.IsConcealing) startFog.SetDensity(startFog.ConcealedDensity);
        }

        /// <summary>Drops the bank immediately, with no fade. For tests and tools.</summary>
        public void RevealInstantly()
        {
            Reveal();
            fade = 0f;
            if (curtainRenderer != null) curtainRenderer.enabled = false;
        }

        /// <summary>
        /// Distance from the viewer to the nearest face of the conceal volume, 0 when inside.
        /// </summary>
        public float DistanceToVolume(Vector3 eye) => Mathf.Sqrt(ConcealVolume.SqrDistance(eye));

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;

            if (!IsConcealing)
            {
                if (fade <= 0f) return;
                fade = revealSeconds > 0f ? Mathf.Max(0f, fade - Time.deltaTime / revealSeconds) : 0f;
                ApplyFade();
                if (fade <= 0f && curtainRenderer != null) curtainRenderer.enabled = false;
                return;
            }

            PlaceCurtain();

            // Keep the weather around the bank consistent so it does not float in clear air.
            float distance = Mathf.Max(DistanceToVolume(view.transform.position), minDistance);
            float needed = DensityForVisibility(targetVisibility, distance);
            float floor = startFog != null && startFog.IsConcealing ? startFog.ConcealedDensity : 0f;
            RenderSettings.fogDensity = Mathf.Clamp(Mathf.Max(needed, floor), 0f, maxDensity);
        }

        /// <summary>
        /// Parks the curtain at the near face of the compound, square on to the camera and big
        /// enough that its solid core covers the whole structure.
        /// </summary>
        private void PlaceCurtain()
        {
            if (curtain == null || view == null) return;

            var volume = ConcealVolume;
            Vector3 eye = view.transform.position;
            Vector3 away = volume.center - eye;

            // Standing inside the volume there is no "in front" to park on; fall back to the
            // way the camera is looking so the bank still reads as weather rather than snapping.
            Vector3 dir = away.sqrMagnitude > 0.0001f ? away.normalized : view.transform.forward;

            // Radius of the volume's bounding sphere: the silhouette the curtain has to cover.
            float radius = volume.extents.magnitude;
            // The core is solid only out to edgeStart, so oversize the plane to suit.
            float half = radius / Mathf.Max(edgeStart, 0.05f);

            Vector3 pos = volume.center - dir * radius;

            // Never let the plane cross the camera, or it would vanish behind the near clip.
            float ahead = Vector3.Dot(pos - eye, view.transform.forward);
            float minAhead = view.nearClipPlane + 0.5f;
            if (ahead < minAhead) pos = eye + dir * minAhead;

            curtain.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            curtain.localScale = new Vector3(half * 2f, half * 2f, 1f);

            ApplyFade();
        }

        private void ApplyFade()
        {
            if (curtainMaterial == null) return;
            var c = RenderSettings.fogColor;
            c.a = Mathf.Clamp01(curtainOpacity) * Mathf.Clamp01(fade);
            curtainMaterial.SetColor("_BaseColor", c);
        }

        /// <summary>Builds the curtain in code, so there is no asset and no scene edit.</summary>
        private void BuildCurtain()
        {
            var go = new GameObject("CompoundFogCurtain");
            go.transform.SetParent(transform, false);
            curtain = go.transform;

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = PlaneMesh();

            curtainRenderer = go.AddComponent<MeshRenderer>();
            curtainRenderer.shadowCastingMode = ShadowCastingMode.Off;
            curtainRenderer.receiveShadows = false;
            curtainRenderer.lightProbeUsage = LightProbeUsage.Off;
            curtainRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            curtainMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            {
                name = "M_CompoundFogCurtain",
                hideFlags = HideFlags.DontSave
            };
            // Transparent, alpha-blended, no depth write: it paints over what is behind it and
            // still lets anything nearer draw on top.
            curtainMaterial.SetFloat("_Surface", 1f);
            curtainMaterial.SetFloat("_Blend", 0f);
            curtainMaterial.SetFloat("_ZWrite", 0f);
            curtainMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            curtainMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            curtainMaterial.SetOverrideTag("RenderType", "Transparent");
            curtainMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            curtainMaterial.DisableKeyword("_ALPHATEST_ON");
            curtainMaterial.renderQueue = (int)RenderQueue.Transparent;
            curtainMaterial.SetTexture("_BaseMap", FeatherTexture());
            curtainRenderer.sharedMaterial = curtainMaterial;

            ApplyFade();
        }

        /// <summary>A 1x1 plane facing +Z, built in code so it needs no mesh asset.</summary>
        private static Mesh PlaneMesh()
        {
            var mesh = new Mesh { name = "CompoundFogCurtainPlane", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f,  0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            });
            // Wound so the face points back along -Z, toward the camera the plane is turned to.
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Solid in the middle, fading to nothing at the rim, so the bank has no visible edge.
        /// </summary>
        private Texture2D FeatherTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_CompoundFogCurtain",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = 1f - Mathf.SmoothStep(edgeStart, 1f, r);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private void OnDestroy()
        {
            // EditMode tests tear this down outside play mode, where Destroy is an error.
            if (curtainMaterial != null)
            {
                if (Application.isPlaying) Destroy(curtainMaterial);
                else DestroyImmediate(curtainMaterial);
            }
            if (IsConcealing) Reveal();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.45f, 0.65f, 0.75f, 0.35f);
            Gizmos.DrawCube(concealCenter, concealSize);
            Gizmos.color = new Color(0.45f, 0.65f, 0.75f, 0.9f);
            Gizmos.DrawWireCube(concealCenter, concealSize);
        }
    }
}
