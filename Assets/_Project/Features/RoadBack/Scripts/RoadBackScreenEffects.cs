using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// Screen feedback drawn behind the HUD text: water drops in rain, a dark red edge after a hit,
    /// and a "Checkpoint saved" note. Everything is built in code, with no layout or scene changes.
    /// </summary>
    [RequireComponent(typeof(RoadBackHUD))]
    public class RoadBackScreenEffects : MonoBehaviour
    {
        const int DropCount = 36;
        const float DrizzleIntensity = 0.2f; // RainCycleController's calm phase: no drops then
        const float WetSeconds = 4f, DrySeconds = 3f;
        const float HurtSeconds = 3.5f, SavedSeconds = 3f;

        public float Wetness { get; private set; }
        public float HurtAmount => Mathf.Clamp01(hurtTimer / HurtSeconds);
        public string CheckpointNote => savedTimer > 0f ? saved.text : null;

        readonly VisualElement[] drops = new VisualElement[DropCount];
        readonly float[] dropY = new float[DropCount], dropSpeed = new float[DropCount];
        VisualElement rainLayer, hurtLayer;
        Label saved, health;
        Texture2D dropTexture, edgeTexture;
        RoadBackState state;
        RainCycleController rain;
        RoadBackCheckpoint checkpoint;
        float hurtTimer, savedTimer;

        /// <summary>How wet the screen is after dt seconds: builds in rain, dries when it eases or under a roof.</summary>
        public static float StepWetness(float wetness, float intensity, bool underRoof, float dt)
        {
            float target = underRoof ? 0f : Mathf.InverseLerp(DrizzleIntensity, 1f, intensity);
            return Mathf.MoveTowards(wetness, target, dt / (target > wetness ? WetSeconds : DrySeconds));
        }

        void Start()
        {
            state = RoadBackState.Instance;
            rain = FindAnyObjectByType<RainCycleController>();
            var root = GetComponent<RoadBackHUD>().Root;
            if (state == null || root == null) { enabled = false; return; }

            dropTexture = DropTexture();
            edgeTexture = EdgeTexture();

            rainLayer = Layer("rain-drops");
            var random = new System.Random(7);
            for (int i = 0; i < DropCount; i++)
            {
                var drop = new VisualElement { pickingMode = PickingMode.Ignore };
                float size = 14f + (float)random.NextDouble() * 34f;
                float x = (float)random.NextDouble();
                x = x < 0.5f ? x * x * 2f : 1f - (1f - x) * (1f - x) * 2f; // keep the middle clearer
                dropY[i] = (float)random.NextDouble() * 100f;
                dropSpeed[i] = i % 3 == 0 ? 3f + (float)random.NextDouble() * 9f : 0f; // percent per second
                drop.style.position = Position.Absolute;
                drop.style.left = Length.Percent(x * 98f);
                drop.style.top = Length.Percent(dropY[i]);
                drop.style.width = size;
                drop.style.height = size * 1.25f;
                drop.style.backgroundImage = dropTexture;
                rainLayer.Add(drop);
                drops[i] = drop;
            }

            hurtLayer = Layer("hurt-edge");
            hurtLayer.style.backgroundImage = edgeTexture;

            // Behind every HUD element and menu, so text always stays on top.
            root.Insert(0, rainLayer);
            root.Insert(1, hurtLayer);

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

            if (rain != null)
                Wetness = StepWetness(Wetness, rain.Intensity, rain.UnderRoof, Time.deltaTime);
            Show(rainLayer, !covered && Wetness > 0.01f);
            if (rainLayer.style.display == DisplayStyle.Flex)
            {
                rainLayer.style.opacity = Wetness;
                if (!state.ReduceCameraMotion) SlideDrops();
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
            Show(saved, savedTimer > 0f);
        }

        void SlideDrops()
        {
            for (int i = 0; i < DropCount; i++)
            {
                if (dropSpeed[i] <= 0f) continue;
                dropY[i] += dropSpeed[i] * Time.deltaTime;
                if (dropY[i] > 100f) dropY[i] = -6f;
                drops[i].style.top = Length.Percent(dropY[i]);
            }
        }

        static void Show(VisualElement element, bool show) =>
            element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        // A clear bead: faint body, darker rim and a highlight near the top.
        static Texture2D DropTexture()
        {
            return Paint(48, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                if (d >= 1f) return Color.clear;
                float rim = Mathf.SmoothStep(0.55f, 1f, d);
                var colour = Color.Lerp(new Color(0.75f, 0.82f, 0.88f, 0.12f), new Color(0.05f, 0.08f, 0.1f, 0.45f), rim);
                float glint = Mathf.Clamp01(1f - new Vector2(x + 0.25f, y - 0.4f).magnitude / 0.28f);
                colour = Color.Lerp(colour, new Color(1f, 1f, 1f, 0.75f), glint);
                colour.a *= Mathf.Clamp01((1f - d) * 8f);
                return colour;
            });
        }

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
            Destroy(dropTexture);
            Destroy(edgeTexture);
        }
    }
}
