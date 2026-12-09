using FWF.WateryEyes;
using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// Screen feedback: rain in the player's eyes (see Features/WateryEyes), a dark red edge after a hit,
    /// and a "Checkpoint saved" note. Everything is set up in code, with no layout or scene changes.
    /// </summary>
    [RequireComponent(typeof(RoadBackHUD))]
    public class RoadBackScreenEffects : MonoBehaviour
    {
        const float HurtSeconds = 3.5f, SavedSeconds = 3f;

        public WateryEyeController Eyes { get; private set; }
        public float HurtAmount => Mathf.Clamp01(hurtTimer / HurtSeconds);
        public string CheckpointNote => savedTimer > 0f ? saved.text : null;

        VisualElement hurtLayer;
        Label saved, health;
        Texture2D edgeTexture;
        RoadBackState state;
        RainCycleController rain;
        RoadBackCheckpoint checkpoint;
        float hurtTimer, savedTimer;

        void Start()
        {
            state = RoadBackState.Instance;
            rain = FindAnyObjectByType<RainCycleController>();
            var root = GetComponent<RoadBackHUD>().Root;
            if (state == null || root == null) { enabled = false; return; }

            edgeTexture = EdgeTexture();

            var player = FindAnyObjectByType<RoadBackPlayerController>();
            if (player != null && player.PlayerCamera != null)
            {
                Eyes = player.PlayerCamera.GetComponent<WateryEyeController>();
                if (Eyes == null) Eyes = player.PlayerCamera.gameObject.AddComponent<WateryEyeController>();
            }

            hurtLayer = Layer("hurt-edge");
            hurtLayer.style.backgroundImage = edgeTexture;

            // Behind every HUD element and menu, so text always stays on top.
            root.Insert(0, hurtLayer);

            saved = new Label { name = "checkpoint-saved", pickingMode = PickingMode.Ignore };
            saved.AddToClassList("pill");
            saved.style.position = Position.Absolute;
            saved.style.right = 32;
            saved.style.bottom = 96; // above the field kit badge
            saved.style.display = DisplayStyle.None;
            root.Q("hud")?.Add(saved);

            health = root.Q<Label>("health");
            checkpoint = state.ActiveCheckpoint;
            state.Damaged += HandleDamaged;
        }

        static VisualElement Layer(string name)
        {
            var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0;
            layer.style.display = DisplayStyle.None;
            return layer;
        }

        void HandleDamaged() => hurtTimer = HurtSeconds;

        void Update()
        {
            if (state == null) return;
            bool covered = state.IsPaused || state.IsInModalPanel || state.IsInStartFlow || state.EndingPlayed;

            if (Eyes != null)
            {
                if (rain != null)
                {
                    Eyes.RainIntensity = rain.Intensity;
                    Eyes.ForceSheltered = rain.UnderRoof;
                }
                Eyes.Suppressed = covered;
                Eyes.ReduceMotion = state.ReduceCameraMotion;
            }

            hurtTimer = Mathf.Max(0f, hurtTimer - Time.deltaTime);
            Show(hurtLayer, !covered && hurtTimer > 0f);
            hurtLayer.style.opacity = HurtAmount; // a single slow fade, never a flash
            if (health != null)
                health.style.fontSize = hurtTimer > 0f ? new StyleLength(28f) : new StyleLength(StyleKeyword.Null);

            if (state.ActiveCheckpoint > checkpoint)
            {
                saved.text = "Checkpoint saved";
                savedTimer = SavedSeconds;
            }
            checkpoint = state.ActiveCheckpoint;
            savedTimer = Mathf.Max(0f, savedTimer - Time.deltaTime);
            Show(saved, savedTimer > 0f && !state.JeepDriveActive);
        }

        static void Show(VisualElement element, bool show) =>
            element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        static Texture2D EdgeTexture()
        {
            return Paint(128, (x, y) =>
            {
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.3f, Mathf.Sqrt(x * x + y * y)));
                return new Color(0.35f, 0f, 0f, edge * 0.85f);
            });
        }

        // x and y run from -1 to 1, with y upwards.
        static Texture2D Paint(int size, System.Func<float, float, Color> colourAt)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
                for (int column = 0; column < size; column++)
                    pixels[row * size + column] = colourAt((column + 0.5f) / size * 2f - 1f, (row + 0.5f) / size * 2f - 1f);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void OnDestroy()
        {
            if (state != null) state.Damaged -= HandleDamaged;
            Destroy(edgeTexture);
        }
    }
}
