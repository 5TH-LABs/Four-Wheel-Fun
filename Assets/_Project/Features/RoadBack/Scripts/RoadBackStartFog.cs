using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// Owns the fog while the run starts, so the forestry camp — and anything else past roughly
    /// 35 m — stays hidden behind weather instead of sitting on the skyline from the wreck.
    ///
    /// Four editor passes each bake a different RenderSettings.fogDensity (the graybox builder
    /// 0.0145, the woodland pass 0.027, the night pass 0.031, ground-and-light 0.042), so what
    /// ends up in the scene depends on whichever ran last. Rather than add a fifth, this applies
    /// the concealing values at runtime and remembers the authored ones, so the reveal can put
    /// them back whenever we decide the trigger.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackStartFog : MonoBehaviour
    {
        /// <summary>The scene this belongs to. Other scenes (tests, feature scenes) are left alone.</summary>
        public const string SceneName = "RoadBack_Graybox";

        // Visibility through exponential-squared fog is exp(-(density * metres)^2).
        // At 0.055: ~74% at 10 m, ~30% at 20 m, ~5% at 32 m, ~0.5% at 42 m (the camp).
        // The wreck and the first stretch of road stay readable; the camp does not.
        // Half visibility at roughly 10 m (was ~15 m). Thick enough to close the world in,
        // still inside the torch's 22 m reach so the player can read the road ahead.
        [SerializeField] private float concealedDensity = 0.082f;
        // Fog colour does not scale with the lighting grade, so it stays dialled in by eye
        // rather than derived: a fog that reads fine by day becomes the brightest thing on
        // screen once the scene is graded down, a pale sheet the torch and lightning cannot
        // beat. This is the F9 calibrator's "Fog colour 2" (twice the first pass's value),
        // pulled roughly halfway off its blue cast so it reads as weather rather than as a
        // tint. Grayscale ~0.05, still well inside the <0.1 the storm tests hold it to.
        [SerializeField] private Color concealedColor = new Color(0.046f, 0.052f, 0.056f);

        private bool authoredCaptured;
        private bool authoredFog;
        private FogMode authoredMode;
        private float authoredDensity;
        private Color authoredColor;

        /// <summary>True while the start fog is hiding the camp.</summary>
        public bool IsConcealing { get; private set; }

        /// <summary>The density this applies while concealing. The floor other fog may raise.</summary>
        public float ConcealedDensity => concealedDensity;

        /// <summary>The scene's authored gameplay fog density captured before start concealment.</summary>
        public float AuthoredDensity => authoredCaptured ? authoredDensity : 0.042f;

        /// <summary>Fraction of an object's own colour that survives the fog at this distance.</summary>
        public static float VisibilityAt(float metres)
        {
            float dz = RenderSettings.fogDensity * metres;
            return RenderSettings.fogMode == FogMode.ExponentialSquared
                ? Mathf.Exp(-dz * dz)
                : Mathf.Exp(-dz);
        }

        /// <summary>
        /// Creates the controller on load, so no scene edit (and no 34 MB scene diff) is needed.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // Covers both routes in: starting directly in the scene, and loading it later
            // (from Main.unity, a loop restart, or a PlayMode test).
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureFor(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

        private static void EnsureFor(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<RoadBackStartFog>() != null) return;
            new GameObject(nameof(RoadBackStartFog)).AddComponent<RoadBackStartFog>();
        }

        private void Awake() => Conceal();

        /// <summary>Thickens the fog so the camp is not readable from the wreck.</summary>
        public void Conceal()
        {
            if (!authoredCaptured)
            {
                authoredCaptured = true;
                authoredFog = RenderSettings.fog;
                authoredMode = RenderSettings.fogMode;
                authoredDensity = RenderSettings.fogDensity;
                authoredColor = RenderSettings.fogColor;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = concealedDensity;
            RenderSettings.fogColor = concealedColor;
            IsConcealing = true;
        }

        /// <summary>
        /// Puts the authored fog back. Call this from whatever we decide the reveal should be.
        /// </summary>
        public void Reveal()
        {
            if (!authoredCaptured || !IsConcealing) return;
            RenderSettings.fog = authoredFog;
            RenderSettings.fogMode = authoredMode;
            RenderSettings.fogDensity = authoredDensity;
            RenderSettings.fogColor = authoredColor;
            IsConcealing = false;
        }

        /// <summary>Lets the reveal be eased in over time rather than snapping.</summary>
        /// <summary>The fog colour this applies while concealing.</summary>
        public Color ConcealedColor => concealedColor;

        /// <summary>
        /// Changes the fog colour while concealing. The storm re-samples the weather's colour
        /// at the start of each strike, so a change made here survives the next flash.
        /// </summary>
        public void SetConcealedColor(Color color)
        {
            concealedColor = color;
            if (IsConcealing) RenderSettings.fogColor = color;
        }

        public void SetDensity(float density)
        {
            RenderSettings.fogDensity = Mathf.Max(0f, density);
        }

        private void OnDestroy()
        {
            if (IsConcealing) Reveal();
        }
    }
}
