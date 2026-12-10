using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// The vitals gauge in the Road Back HUD: one narrow salvaged-metal plate in the bottom-left
    /// corner holding a compass dial and, beside it, the health and stamina bars stacked in their
    /// wells. The bars carry no written tag: the red one is health and the amber one is stamina,
    /// the same two colours the rest of the HUD already uses, and each carries its own
    /// percentage. Dropping the tags is what lets the wells run the full width of the plate.
    ///
    /// It is built from the same pieces as the rest of the HUD - the ui_plate frame the badges
    /// and pills use, the ui_well bar track the radio lock bar uses, the amber stencil eyebrow -
    /// so it reads as another piece of the salvaged kit rather than a separate overlay.
    ///
    /// Presentation only. It never reads or changes health or stamina itself: RoadBackHUD pushes
    /// the already-computed values in through <see cref="SetVitals"/>.
    /// </summary>
    public class RoadBackVitalsBadge : VisualElement
    {
        /// <summary>Health warning pulse, well under the 1.2 Hz ceiling decision D-015 sets.</summary>
        public const float LowHealthPulseHz = 0.5f;

        /// <summary>Segments drawn across the health bar, one per hit the player can take.</summary>
        public const int HealthSegments = RoadBackState.MaxHealth;

        // The two reds the health bar fades between when the next hit is the last one. They live
        // here rather than in USS because the fade is computed per frame; every other colour in
        // this element comes from RoadBackUI.uss.
        private static readonly Color HealthColor = new Color32(170, 48, 38, 255);
        private static readonly Color HealthLowColor = new Color32(116, 30, 24, 255);

        private readonly Label healthPercent, staminaPercent, compass, compassDegrees;
        private readonly VisualElement healthFill, staminaFill;

        /// <summary>0..1 share of the health bar that is drawn filled.</summary>
        public float HealthFill { get; private set; } = 1f;

        /// <summary>0..1 share of the stamina bar that is drawn filled.</summary>
        public float StaminaFill { get; private set; } = 1f;

        /// <summary>Player heading in degrees, normalised to [0, 360).</summary>
        public float Heading { get; private set; }

        /// <summary>True while the health bar is drawn in the low-health warning colour.</summary>
        public bool LowHealth { get; private set; }

        /// <summary>The cardinal letters currently shown in the dial, e.g. "NE".</summary>
        public string CardinalText => compass.text;

        /// <summary>The percentage beside the health bar, e.g. "100%".</summary>
        public string HealthText => healthPercent.text;

        /// <summary>The percentage beside the stamina bar, e.g. "99%".</summary>
        public string StaminaText => staminaPercent.text;

        public RoadBackVitalsBadge()
        {
            name = "vitals-badge";
            pickingMode = PickingMode.Ignore;
            AddToClassList("vitals-badge");

            var dial = Block("compass-dial", "vitals-dial");
            compass = Text("compass", "vitals-compass");
            compassDegrees = Text("compass-degrees", "vitals-degrees");
            dial.Add(compass);
            dial.Add(compassDegrees);
            Add(dial);

            var gauges = Block("vitals-gauges", "vitals-gauges");
            // RoadBackScreenEffects looks up "health" and grows it for a moment when the player is
            // hurt, so the health percentage keeps that name.
            healthFill = Gauge(gauges, "health", "vitals-health", HealthSegments, out healthPercent);
            staminaFill = Gauge(gauges, "stamina-percent", "vitals-stamina", 0, out staminaPercent);
            Add(gauges);

            SetVitals(1f, 1f, 0f, false, true);
        }

        /// <summary>One bar: a well holding its fill, and the percentage beside it.</summary>
        private static VisualElement Gauge(VisualElement parent, string percentName,
                                           string fillClass, int segments, out Label percent)
        {
            var row = Block(null, "vitals-row");

            var well = Block(null, "vitals-well");
            var fill = Block(null, "vitals-fill");
            fill.AddToClassList(fillClass);
            well.Add(fill);

            // Segment dividers sit over the fill, so the bar reads as "hits left" and not only as
            // a length. One fewer divider than segments: they mark the joins, not the ends.
            for (int i = 1; i < segments; i++)
            {
                var notch = Block(null, "vitals-notch");
                notch.style.left = Length.Percent(100f * i / segments);
                well.Add(notch);
            }
            row.Add(well);

            percent = Text(percentName, "vitals-percent");
            row.Add(percent);

            parent.Add(row);
            return fill;
        }

        private static VisualElement Block(string elementName, string className)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            if (elementName != null) element.name = elementName;
            element.AddToClassList(className);
            return element;
        }

        private static Label Text(string elementName, string className)
        {
            var label = new Label { name = elementName, pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        /// <summary>
        /// Pushes the current readings in. Everything here is an already-computed presentation
        /// input; nothing feeds back into the health or stamina models.
        /// </summary>
        /// <param name="healthNormalized">0..1 health.</param>
        /// <param name="staminaNormalized">0..1 stamina.</param>
        /// <param name="headingDegrees">Player yaw in degrees, any range.</param>
        /// <param name="lowHealth">Draw the health bar in the warning colour.</param>
        /// <param name="reduceMotion">The player's reduce-effects preference: hold the warning still.</param>
        public void SetVitals(float healthNormalized, float staminaNormalized, float headingDegrees,
                              bool lowHealth, bool reduceMotion)
        {
            HealthFill = Mathf.Clamp01(healthNormalized);
            StaminaFill = Mathf.Clamp01(staminaNormalized);
            Heading = NormalizeHeading(headingDegrees);
            LowHealth = lowHealth;

            healthFill.style.width = Length.Percent(HealthFill * 100f);
            staminaFill.style.width = Length.Percent(StaminaFill * 100f);
            healthFill.style.backgroundColor = HealthBarColor(lowHealth, reduceMotion, Time.unscaledTime);

            healthPercent.text = Percent(HealthFill);
            staminaPercent.text = Percent(StaminaFill);
            compass.text = Cardinal(Heading);
            compassDegrees.text = $"HDG {Mathf.RoundToInt(Heading) % 360}°";
        }

        /// <summary>Rounds a 0..1 value to a whole percentage, e.g. "67%".</summary>
        public static string Percent(float normalized) => Mathf.RoundToInt(Mathf.Clamp01(normalized) * 100f) + "%";

        /// <summary>Wraps any angle in degrees into [0, 360).</summary>
        public static float NormalizeHeading(float degrees)
        {
            float wrapped = degrees % 360f;
            if (wrapped < 0f) wrapped += 360f;
            return wrapped == 360f ? 0f : wrapped;
        }

        /// <summary>
        /// The eight-point cardinal letters for a heading in degrees (0 = north, clockwise).
        /// Each sector is 45 degrees wide and centred on its direction, so north runs from
        /// 337.5 through 0 to 22.5.
        /// </summary>
        public static string Cardinal(float degrees)
        {
            float wrapped = NormalizeHeading(degrees);
            int sector = Mathf.FloorToInt((wrapped + 22.5f) / 45f) % 8;
            switch (sector)
            {
                case 1: return "NE";
                case 2: return "E";
                case 3: return "SE";
                case 4: return "S";
                case 5: return "SW";
                case 6: return "W";
                case 7: return "NW";
                default: return "N";
            }
        }

        /// <summary>
        /// The health bar colour for a moment in time. At normal health, or with reduce-motion
        /// on, this is a steady colour; the low-health warning is a slow fade between two reds at
        /// <see cref="LowHealthPulseHz"/> that never goes dark and never flashes.
        /// </summary>
        public static Color HealthBarColor(bool lowHealth, bool reduceMotion, float unscaledTime)
        {
            if (!lowHealth) return HealthColor;
            if (reduceMotion) return HealthLowColor;
            float phase = 0.5f - 0.5f * Mathf.Cos(unscaledTime * LowHealthPulseHz * 2f * Mathf.PI);
            return Color.Lerp(HealthLowColor, HealthColor, phase);
        }
    }
}
