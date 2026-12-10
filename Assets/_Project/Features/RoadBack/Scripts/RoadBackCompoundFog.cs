using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Hides the structures the story is not ready to show — the walled forestry compound (front
    /// brick wall, locked gate, blind-corner ladder) and the crouch-only roadway blockade —
    /// behind banks of fog until the story reveals them.
    ///
    /// The structures themselves are never touched: every renderer stays on, every collider
    /// stays up, and the assets are exactly where the Pack passes put them. What stands between
    /// the player and each one is a fog curtain — a camera-facing plane, fog-coloured, feathered
    /// to nothing at the rim — parked just in front of that structure. Anything nearer the
    /// player (road, trees, props) draws over it as usual, because it is ordinary transparent
    /// geometry with a depth test. Only what is behind it is lost in the weather.
    ///
    /// Plain distance fog cannot do this on its own: fog thins as you walk toward a thing, so
    /// the wall would fade back in on approach. A curtain sits at a fixed place in the world
    /// instead, so closing in does not reveal it. The global fog is thickened a little alongside
    /// them, purely so the curtains blend into the weather instead of reading as grey discs.
    ///
    /// The reveal trigger is still open (see GDD §"Locked gate with a warning"). Call
    /// <see cref="Reveal"/> from whatever we settle on and the curtains fade out, leaving the
    /// structures lit and solid as they always were.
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
        /// <summary>Default compound volume, so placement can be checked without a scene.</summary>
        public static readonly Vector3 DefaultConcealCenter = new Vector3(48.93f, 4.50f, 61.80f);

        /// <summary>Default compound extents. Pairs with <see cref="DefaultConcealCenter"/>.</summary>
        public static readonly Vector3 DefaultConcealSize = new Vector3(20.0f, 9.0f, 19.0f);

        [SerializeField] private Vector3 concealCenter = DefaultConcealCenter;
        [SerializeField] private Vector3 concealSize = DefaultConcealSize;

        // Pack28_Crouch_Only_Blockade, as the Pack 26-31 pass places it. Its renderer bounds are
        // centred (44.74, 3.74, 43.03), 9.25 x 2.47 x 2.34. The volume is grown down and out so
        // the lit entrance and the overhead beam go with it, not just the mesh.
        [SerializeField] private Vector3 blockadeCenter = new Vector3(44.74f, 3.30f, 43.03f);
        [SerializeField] private Vector3 blockadeSize = new Vector3(12.5f, 7.0f, 6.0f);

        /// <summary>Distance from either concealed volume that parts the fog bank automatically in gameplay.</summary>
        public const float AutoRevealProximity = 14f;

        [Header("Fog bank")]
        // Alpha at the middle of a curtain. 1 = the structure is fully lost in it.
        [SerializeField, Range(0f, 1f)] private float curtainOpacity = 1f;
        // Where the feathered rim begins, as a fraction of the curtain's half-width. Everything
        // inside this is solid fog; beyond it the curtain fades to nothing so it has no edge.
        [SerializeField, Range(0.05f, 0.95f)] private float edgeStart = 0.26f;
        // Seconds the curtains and dense surrounding fog take to ease away on Reveal().
        [SerializeField] private float revealSeconds = 2.0f;
        // How close a curtain may ever come to the camera. The plane is tens of metres across,
        // so letting it near the lens would show its straight edge sweeping past as you turn.
        [SerializeField] private float minCurtainDistance = 6f;
        // Proximity fallback so a player approaching the blockade or compound never walks into
        // a solid fog wall or stands inside an opaque billboard quad.
        [SerializeField] private float revealProximity = AutoRevealProximity;

        [Header("Surrounding fog")]
        // The curtains do the hiding; this only keeps the weather around them consistent, so a
        // bank does not float in clear air. Much gentler than hiding by fog density alone.
        [SerializeField, Range(0.01f, 0.9f)] private float targetVisibility = 0.05f;
        [SerializeField] private float maxDensity = 0.17f;
        [SerializeField] private float minDistance = 2.5f;

        private readonly List<Shroud> shrouds = new List<Shroud>();
        private RoadBackStartFog startFog;
        private Camera view;
        private float fade = 1f;
        private float revealStartDensity = 0.082f;
        private float revealTargetDensity = 0.042f;
        private bool densityRevealActive;

        /// <summary>One structure's fog bank: the box it covers and the plane that covers it.</summary>
        private sealed class Shroud
        {
            public Bounds Volume;
            public Transform Curtain;
            public Renderer Renderer;
            public Material Material;
        }

        /// <summary>True while the fog banks are hiding their structures.</summary>
        public bool IsConcealing { get; private set; }

        /// <summary>The compound's box, in world space.</summary>
        public Bounds ConcealVolume => new Bounds(concealCenter, concealSize);

        /// <summary>The blockade's box, in world space.</summary>
        public Bounds BlockadeVolume => new Bounds(blockadeCenter, blockadeSize);

        /// <summary>Every box a curtain covers, so tests and tools can check them all.</summary>
        public Bounds[] Volumes => new[] { ConcealVolume, BlockadeVolume };

        /// <summary>The compound's curtain, so tests and tools can check where it sits.</summary>
        public Transform Curtain => shrouds.Count > 0 ? shrouds[0].Curtain : null;

        /// <summary>How many curtains are up. One per concealed structure.</summary>
        public int CurtainCount => shrouds.Count;

        /// <summary>One curtain's transform, for tests and tools. Null if the index is unused.</summary>
        public Transform GetCurtain(int index) =>
            index >= 0 && index < shrouds.Count ? shrouds[index].Curtain : null;

        /// <summary>How close a curtain is ever allowed to get to the camera.</summary>
        public float MinCurtainDistance => minCurtainDistance;

        /// <summary>How opaque the curtains are right now (1 while concealing, 0 once revealed).</summary>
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

        /// <summary>Raises a fog bank in front of each concealed structure.</summary>
        public void Conceal()
        {
            if (IsConcealing) return;
            if (shrouds.Count == 0) BuildShrouds();

            fade = 1f;
            foreach (var s in shrouds) s.Renderer.enabled = true;
            startFog = FindAnyObjectByType<RoadBackStartFog>();
            IsConcealing = true;
            PlaceCurtains();
        }

        /// <summary>
        /// Fades the banks away and eases global fog density back to the scene's authored
        /// gameplay visibility, keeping the calibrated dark storm fog colour untouched.
        /// </summary>
        public void Reveal()
        {
            if (!IsConcealing) return;
            IsConcealing = false;
            revealStartDensity = RenderSettings.fogDensity;
            revealTargetDensity = startFog != null ? startFog.AuthoredDensity : 0.042f;
            densityRevealActive = true;
        }

        /// <summary>Drops the banks immediately, with no fade. For tests and tools.</summary>
        public void RevealInstantly()
        {
            Reveal();
            fade = 0f;
            densityRevealActive = false;
            if (!ButcherFogBank.IsActive)
                RenderSettings.fogDensity = revealTargetDensity;
            foreach (var s in shrouds) if (s.Renderer != null) s.Renderer.enabled = false;
        }

        /// <summary>
        /// Distance from the viewer to the nearest face of the compound volume, 0 when inside.
        /// </summary>
        public float DistanceToVolume(Vector3 eye) => Mathf.Sqrt(ConcealVolume.SqrDistance(eye));

        /// <summary>Distance to whichever concealed structure is nearest, 0 when inside one.</summary>
        public float DistanceToNearestVolume(Vector3 eye)
        {
            float best = float.MaxValue;
            foreach (var s in shrouds) best = Mathf.Min(best, s.Volume.SqrDistance(eye));
            return best == float.MaxValue ? DistanceToVolume(eye) : Mathf.Sqrt(best);
        }

        private bool ShouldAutoReveal(Vector3 eye, out bool instant)
        {
            instant = false;
            // Bare rig test scenes have no RoadBack_Graybox progression and drive Reveal() manually.
            if (gameObject.scene.name != SceneName) return false;
            var state = RoadBackState.Instance;
            if (state == null) return false;

            // Loop 2 and checkpoint restores past the shore already know the island: clear immediately.
            if (RoadBackState.IsLastSignalLoop || state.ActiveCheckpoint >= RoadBackCheckpoint.Camp)
            {
                instant = true;
                return true;
            }

            if (state.RoadReturned || state.JeepDriving) return true;

            // Proximity safety net: part the fog bank before the player walks into a blind wall
            // or enters the compound where the billboard plane would slice through geometry.
            return DistanceToNearestVolume(eye) <= revealProximity;
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;

            if (IsConcealing && ShouldAutoReveal(view.transform.position, out bool instant))
            {
                if (instant) { RevealInstantly(); return; }
                Reveal();
            }

            if (!IsConcealing)
            {
                if (fade <= 0f && !densityRevealActive) return;
                fade = revealSeconds > 0f ? Mathf.Max(0f, fade - Time.deltaTime / revealSeconds) : 0f;
                ApplyFade();
                if (densityRevealActive && !ButcherFogBank.IsActive)
                {
                    float u = 1f - Mathf.SmoothStep(0f, 1f, fade);
                    RenderSettings.fogDensity = Mathf.Lerp(revealStartDensity, revealTargetDensity, u);
                }
                if (fade <= 0f)
                {
                    densityRevealActive = false;
                    foreach (var s in shrouds) if (s.Renderer != null) s.Renderer.enabled = false;
                }
                return;
            }

            PlaceCurtains();

            // Yield density control whenever the Butcher's rolling sea-fog reveal is active.
            if (ButcherFogBank.IsActive) return;

            // Keep the weather around the banks consistent so they do not float in clear air.
            float distance = Mathf.Max(DistanceToNearestVolume(view.transform.position), minDistance);
            float needed = DensityForVisibility(targetVisibility, distance);
            float floor = startFog != null && startFog.IsConcealing ? startFog.ConcealedDensity : 0f;
            RenderSettings.fogDensity = Mathf.Clamp(Mathf.Max(needed, floor), 0f, maxDensity);
        }

        private void PlaceCurtains()
        {
            foreach (var s in shrouds) PlaceCurtain(s);
            ApplyFade();
        }

        /// <summary>
        /// Parks one curtain just in front of its structure, square on to the camera and big
        /// enough that its solid core covers the whole silhouette.
        /// </summary>
        private void PlaceCurtain(Shroud s)
        {
            if (s.Curtain == null || view == null) return;

            Vector3 eye = view.transform.position;
            Vector3 away = s.Volume.center - eye;
            float toCenter = away.magnitude;

            // Standing inside the volume there is no "in front" to park on; fall back to the
            // way the camera is looking so the bank still reads as weather rather than snapping.
            Vector3 dir = toCenter > 0.0001f ? away / toCenter : view.transform.forward;

            // Radius of the volume's bounding sphere: the silhouette the curtain has to cover.
            float radius = s.Volume.extents.magnitude;
            // The core is solid only out to edgeStart, so oversize the plane to suit.
            float half = radius / Mathf.Max(edgeStart, 0.05f);

            // Sit at the near face, but never nearer the camera than minCurtainDistance. The
            // plane is tens of metres across: close to the lens it is seen as geometry — turn
            // and its straight edge sweeps the view as a line. It only ever moves along the
            // eye-to-structure line, so it always stays in front of what it is hiding.
            float standoff = Mathf.Clamp(toCenter - minCurtainDistance, 0f, radius);
            Vector3 pos = s.Volume.center - dir * standoff;

            s.Curtain.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            s.Curtain.localScale = new Vector3(half * 2f, half * 2f, 1f);
        }

        private void ApplyFade()
        {
            var c = RenderSettings.fogColor;
            c.a = Mathf.Clamp01(curtainOpacity) * Mathf.Clamp01(fade);
            foreach (var s in shrouds)
                if (s.Material != null) s.Material.SetColor("_BaseColor", c);
        }

        /// <summary>Builds the curtains in code, so there is no asset and no scene edit.</summary>
        private void BuildShrouds()
        {
            shrouds.Add(BuildShroud("CompoundFogCurtain", ConcealVolume));
            shrouds.Add(BuildShroud("BlockadeFogCurtain", BlockadeVolume));
        }

        private Shroud BuildShroud(string name, Bounds volume)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);

            go.AddComponent<MeshFilter>().sharedMesh = PlaneMesh(name);

            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Load our dedicated transparent URP shader from Resources so standalone/WebGL builds
            // can never strip _SURFACE_TYPE_TRANSPARENT (which would force OutputAlpha to 1.0
            // and turn the fog curtains into giant solid black quads).
            var shader = Resources.Load<Shader>("RoadBack/FogCurtain")
                ?? Shader.Find("Universal Render Pipeline/Road Back/Fog Curtain")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(shader)
            {
                name = "M_" + name,
                hideFlags = HideFlags.DontSave
            };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", FeatherTexture());
            r.sharedMaterial = m;

            return new Shroud { Volume = volume, Curtain = go.transform, Renderer = r, Material = m };
        }

        /// <summary>A 1x1 plane facing +Z, built in code so it needs no mesh asset.</summary>
        private static Mesh PlaneMesh(string owner)
        {
            var mesh = new Mesh { name = owner + "Plane", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f,  0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            });
            // Explicit white vertex colours so WebGL/GLES3 drivers never default COLOR to black.
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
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
            // 256 with mips: the plane is tens of metres across, so an 8-bit gradient spread
            // over it banded into faint rings that read as edges of their own.
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "T_RoadBackFogCurtain",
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
                    // Smoothstepped twice. One pass still leaves a corner where the solid core
                    // gives way to the fade; easing both the shoulder and the toe means there
                    // is no radius at which the curtain visibly starts or stops.
                    float t = 1f - Mathf.SmoothStep(edgeStart, 1f, r);
                    float a = t * t * (3f - 2f * t);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private void OnDestroy()
        {
            // EditMode tests tear this down outside play mode, where Destroy is an error.
            foreach (var s in shrouds)
            {
                if (s.Material == null) continue;
                if (Application.isPlaying) Destroy(s.Material);
                else DestroyImmediate(s.Material);
            }
            if (IsConcealing) Reveal();
        }
    }
}
