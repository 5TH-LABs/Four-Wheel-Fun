using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack
{
    /// <summary>
    /// An in-game panel for dialling in how dark the Road Back is, while you are standing in it.
    ///
    /// Grading a night scene by typing numbers and pressing play is slow and misleading: the
    /// same values read completely differently on another monitor, and the only question that
    /// matters — can you still read the road by torchlight? — can only be answered while moving
    /// through the place. So this puts the three values that decide the darkness on sliders:
    /// the sun grade, the ambient fill, and the fog colour the weather is painted in.
    ///
    /// It is a tuning tool, not a setting. Nothing here is saved: when you find a look you like,
    /// the panel shows you the exact numbers to paste into <see cref="RoadBackStorm"/> and
    /// <see cref="RoadBackStartFog"/>, so the code stays the single source of truth and the rest
    /// of the team gets the same scene you tuned. It only builds itself in the editor and in
    /// development builds, so players never meet it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackLightingCalibrator : MonoBehaviour
    {
        /// <summary>The scene this belongs to.</summary>
        public const string SceneName = RoadBackStartFog.SceneName;

        /// <summary>Shown to whoever is tuning, so the key is never a secret.</summary>
        public const string ToggleHint = "F9";

        private RoadBackStorm storm;
        private RoadBackStartFog startFog;
        private RoadBackTorch torch;

        // Live values, driven by the sliders.
        private float sunGrade;
        private float ambientGrade;
        private float fogBrightness = 1f;
        private float torchPitch;
        private float torchYaw;

        // What the code shipped with, so Reset always gets back to a known place.
        private float defaultSun;
        private float defaultAmbient;
        private Color authoredFogColor = Color.black;
        private float defaultPitch;
        private float defaultYaw;

        // Any id unique among the IMGUI windows on screen; this is the only one we draw.
        private const int WindowId = 920_117;

        private bool open;
        private Rect window = new Rect(16f, 16f, 340f, 0f);

        /// <summary>True while the panel is on screen.</summary>
        public bool IsOpen => open;

        /// <summary>The fog colour multiplier currently dialled in.</summary>
        public float FogBrightness => fogBrightness;

        /// <summary>
        /// Builds itself in the editor and development builds only. A release build has no
        /// calibrator in it at all, so there is no panel for a player to stumble into.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureFor(SceneManager.GetActiveScene());
#endif
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

        private static void EnsureFor(Scene scene)
        {
            if (scene.name != SceneName) return;
            if (FindAnyObjectByType<RoadBackLightingCalibrator>() != null) return;
            new GameObject(nameof(RoadBackLightingCalibrator)).AddComponent<RoadBackLightingCalibrator>();
        }

        private void Start() => Rebind();

        /// <summary>Finds the components being tuned and reads their shipped values.</summary>
        public void Rebind()
        {
            storm = FindAnyObjectByType<RoadBackStorm>();
            startFog = FindAnyObjectByType<RoadBackStartFog>();

            if (storm != null)
            {
                defaultSun = sunGrade = storm.Darkness;
                defaultAmbient = ambientGrade = storm.AmbientDarkness;
            }
            if (startFog != null) authoredFogColor = startFog.ConcealedColor;
            fogBrightness = 1f;

            torch = FindAnyObjectByType<RoadBackTorch>();
            if (torch != null)
            {
                defaultPitch = torchPitch = torch.BeamPitch;
                defaultYaw = torchYaw = torch.BeamYaw;
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame) Toggle();
        }

        /// <summary>Shows or hides the panel.</summary>
        public void Toggle()
        {
            open = !open;
            if (open && storm == null) Rebind();
        }

        /// <summary>
        /// Pushes the dialled-in values onto the scene. Public so a test can drive the panel
        /// without going through IMGUI.
        /// </summary>
        public void Apply()
        {
            if (storm != null) storm.SetGrade(sunGrade, ambientGrade);
            if (startFog != null) startFog.SetConcealedColor(authoredFogColor * fogBrightness);
            if (torch != null) torch.SetAim(torchPitch, torchYaw);
        }

        /// <summary>
        /// Sets the three values and applies them, as moving the sliders would. For tests and
        /// tools; the sliders themselves stay private so the panel owns its own state.
        /// </summary>
        public void SetValues(float sun, float ambient, float fog)
        {
            sunGrade = Mathf.Clamp01(sun);
            ambientGrade = Mathf.Clamp01(ambient);
            fogBrightness = Mathf.Max(0f, fog);
            Apply();
        }

        /// <summary>Sets the beam angles and applies them, as moving those sliders would.</summary>
        public void SetTorchAim(float pitch, float yaw)
        {
            torchPitch = pitch;
            torchYaw = yaw;
            Apply();
        }

        /// <summary>Puts the shipped values back.</summary>
        public void ResetToShipped()
        {
            sunGrade = defaultSun;
            ambientGrade = defaultAmbient;
            fogBrightness = 1f;
            torchPitch = defaultPitch;
            torchYaw = defaultYaw;
            Apply();
        }

        private void OnGUI()
        {
            if (!open) return;
            window = GUILayout.Window(WindowId, window, DrawWindow,
                $"Lighting calibrator  ({ToggleHint} to close)");
        }

        private void DrawWindow(int id)
        {
            if (storm == null || startFog == null)
            {
                GUILayout.Label("Storm or start fog not in this scene.");
                if (GUILayout.Button("Look again")) Rebind();
                GUI.DragWindow();
                return;
            }

            // Lower is darker on every slider, so the whole panel pulls the same way.
            sunGrade = Row("Sun", sunGrade, 0f, 1f);
            ambientGrade = Row("Ambient fill", ambientGrade, 0f, 1f);
            fogBrightness = Row("Fog colour", fogBrightness, 0f, 2f);

            if (torch != null)
            {
                GUILayout.Space(6f);
                GUILayout.Label("Torch beam");
                // Pitch is what turns the pool from a circle in the middle of the screen into
                // an oval on the ground ahead.
                torchPitch = Row("Down", torchPitch, 0f, 35f);
                torchYaw = Row("Sideways", torchYaw, -20f, 20f);
            }

            Apply();

            GUILayout.Space(6f);
            GUILayout.Label("Ambient is the one that decides whether the torch reads. " +
                            "Keep it below the sun.");

            GUILayout.Space(6f);
            GUILayout.Label("Paste into the code to keep it:");
            Color fog = authoredFogColor * fogBrightness;
            GUILayout.TextField($"darkness = {sunGrade:0.00}f;  ambientDarkness = {ambientGrade:0.00}f;");
            GUILayout.TextField($"concealedColor = new Color({fog.r:0.000}f, {fog.g:0.000}f, {fog.b:0.000}f);");
            if (torch != null)
                GUILayout.TextField($"beamPitch = {torchPitch:0.0}f;  beamYaw = {torchYaw:0.0}f;");

            GUILayout.Space(6f);
            if (GUILayout.Button("Reset to shipped values")) ResetToShipped();

            GUI.DragWindow();
        }

        private static float Row(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(96f));
            float v = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(v.ToString("0.00"), GUILayout.Width(40f));
            GUILayout.EndHorizontal();
            return v;
        }
    }
}
