using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// The winged vitals emblem in the Road Back HUD: one wide badge with a compass dial in the
    /// middle, a red health wing sweeping out to both sides above the centre line and a blue
    /// stamina wing below it, each tapering to a point at its outer end.
    ///
    /// This element is presentation only. It never reads or changes health or stamina itself:
    /// RoadBackHUD pushes the already-computed values in through <see cref="SetVitals"/>.
    ///
    /// The wings are drawn with Painter2D rather than built from styled boxes, because the taper
    /// to a point is a polygon that USS cannot express. Geometry is in badge-local pixels and the
    /// badge is laid out at a fixed size, so the numbers below are the drawing exactly.
    /// </summary>
    public class RoadBackVitalsBadge : VisualElement
    {
        // Badge box. Centre of the dial sits at (BadgeWidth / 2, BadgeHeight / 2).
        public const float BadgeWidth = 560f;
        public const float BadgeHeight = 150f;

        // Dial.
        private const float DialRadius = 36f;
        private const float DialRingWidth = 3f;

        // Wings, measured from the dial centre outwards. Each wing is a quad that runs at full
        // thickness from InnerX to TaperX and then closes to a point on the centre-line side at
        // the outer tip. Stamina is the shorter of the two, as in the reference emblem.
        private const float WingGap = 5f;        // half the gap between the two wings
        private const float WingThickness = 26f;
        private const float HealthInnerX = 44f, HealthTaperX = 196f, HealthTipX = 268f;
        private const float StaminaInnerX = 44f, StaminaTaperX = 178f, StaminaTipX = 242f;

        // Colours. Kept in the project's salvaged-metal range: the empty track is the same
        // gunmetal well the other HUD bars sit in and the dial ring is the HUD amber.
        private static readonly Color Track = new Color(0.082f, 0.094f, 0.098f, 0.88f);
        private static readonly Color TrackEdge = new Color(0f, 0f, 0f, 0.65f);
        private static readonly Color HealthColor = new Color32(198, 62, 48, 255);
        private static readonly Color HealthLowColor = new Color32(146, 38, 30, 255);
        private static readonly Color StaminaColor = new Color32(78, 150, 196, 255);
        private static readonly Color DialFace = new Color(0.055f, 0.067f, 0.071f, 0.92f);
        private static readonly Color DialRing = new Color32(240, 150, 30, 255);

        /// <summary>Health warning pulse, well under the 1.2 Hz ceiling decision D-015 sets.</summary>
        public const float LowHealthPulseHz = 0.5f;

        private readonly Label healthPercent, staminaPercent, compass, compassDegrees;

        /// <summary>0..1 share of the health wing that is drawn filled.</summary>
        public float HealthFill { get; private set; } = 1f;

        /// <summary>0..1 share of the stamina wing that is drawn filled.</summary>
        public float StaminaFill { get; private set; } = 1f;

        /// <summary>Player heading in degrees, normalised to [0, 360).</summary>
        public float Heading { get; private set; }

        /// <summary>True while the health wing is drawn in the low-health warning colour.</summary>
        public bool LowHealth { get; private set; }

        /// <summary>The cardinal letters currently shown in the dial, e.g. "NE".</summary>
        public string CardinalText => compass.text;

        /// <summary>The percentage text above the dial, e.g. "100%".</summary>
        public string HealthText => healthPercent.text;

        /// <summary>The percentage text below the dial, e.g. "99%".</summary>
        public string StaminaText => staminaPercent.text;

        public RoadBackVitalsBadge()
        {
            name = "vitals-badge";
            pickingMode = PickingMode.Ignore;
            AddToClassList("vitals-badge");
            style.width = BadgeWidth;
            style.height = BadgeHeight;

            // RoadBackScreenEffects looks up "health" and grows it for a moment when the player is
            // hurt, so keep that name on the health readout. Both percentages are anchored on the
            // edge nearest the dial, so a larger font grows away from it instead of over it.
            healthPercent = Readout("health", "vitals-health-percent");
            healthPercent.style.bottom = BadgeHeight * 0.5f + DialRadius + 6f;
            Add(healthPercent);

            staminaPercent = Readout("stamina-percent", "vitals-stamina-percent");
            staminaPercent.style.top = BadgeHeight * 0.5f + DialRadius + 6f;
            Add(staminaPercent);

            compass = Readout("compass", "vitals-compass");
            compass.style.top = BadgeHeight * 0.5f - 28f;
            Add(compass);

            compassDegrees = Readout("compass-degrees", "vitals-compass-degrees");
            compassDegrees.style.top = BadgeHeight * 0.5f + 4f;
            Add(compassDegrees);

            generateVisualContent += Draw;
            SetVitals(1f, 1f, 0f, false);
        }

        private static Label Readout(string elementName, string className)
        {
            var label = new Label { name = elementName, pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.right = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            return label;
        }

        /// <summary>
        /// Pushes the current readings in. All four values are already-computed presentation
        /// inputs; nothing here feeds back into the health or stamina models.
        /// </summary>
        /// <param name="healthNormalized">0..1 health.</param>
        /// <param name="staminaNormalized">0..1 stamina.</param>
        /// <param name="headingDegrees">Player yaw in degrees, any range.</param>
        /// <param name="lowHealth">Draw the health wing in the warning colour.</param>
        public void SetVitals(float healthNormalized, float staminaNormalized, float headingDegrees, bool lowHealth)
        {
            HealthFill = Mathf.Clamp01(healthNormalized);
            StaminaFill = Mathf.Clamp01(staminaNormalized);
            Heading = NormalizeHeading(headingDegrees);
            LowHealth = lowHealth;

            healthPercent.text = Percent(HealthFill);
            staminaPercent.text = Percent(StaminaFill);
            compass.text = Cardinal(Heading);
            compassDegrees.text = Mathf.RoundToInt(Heading) % 360 + "°";
            MarkDirtyRepaint();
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
        /// The health wing colour for a moment in time. With reduce-motion on, or at normal
        /// health, this is a steady colour; the low-health warning is a slow fade between two
        /// reds at <see cref="LowHealthPulseHz"/> that never goes dark and never flashes.
        /// </summary>
        public static Color HealthWingColor(bool lowHealth, bool reduceMotion, float unscaledTime)
        {
            if (!lowHealth) return HealthColor;
            if (reduceMotion) return HealthLowColor;
            float phase = 0.5f - 0.5f * Mathf.Cos(unscaledTime * LowHealthPulseHz * 2f * Mathf.PI);
            return Color.Lerp(HealthLowColor, HealthColor, phase);
        }

        /// <summary>Health wing colour to paint with; set each frame by RoadBackHUD.</summary>
        public Color HealthPaintColor { get; set; } = HealthColor;

        private void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            float cx = BadgeWidth * 0.5f, cy = BadgeHeight * 0.5f;

            // Empty tracks first, then the filled share on top of them.
            PaintWing(painter, cx, cy, true, 1f, Track);
            PaintWing(painter, cx, cy, false, 1f, Track);
            PaintWing(painter, cx, cy, true, HealthFill, HealthPaintColor);
            PaintWing(painter, cx, cy, false, StaminaFill, StaminaColor);

            // Dial: a dark face so the compass letters stay readable over any background,
            // ringed in the HUD amber.
            painter.fillColor = DialFace;
            painter.BeginPath();
            painter.Arc(new Vector2(cx, cy), DialRadius, 0f, 360f);
            painter.ClosePath();
            painter.Fill();

            painter.strokeColor = DialRing;
            painter.lineWidth = DialRingWidth;
            painter.BeginPath();
            painter.Arc(new Vector2(cx, cy), DialRadius, 0f, 360f);
            painter.ClosePath();
            painter.Stroke();

            painter.strokeColor = TrackEdge;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.Arc(new Vector2(cx, cy), DialRadius + DialRingWidth, 0f, 360f);
            painter.ClosePath();
            painter.Stroke();
        }

        /// <summary>
        /// Paints one wing on both sides of the dial. <paramref name="fill"/> is the share of the
        /// wing's length drawn, measured outwards from the dial, so the wings grow and shrink from
        /// the centre like the reference emblem.
        /// </summary>
        private static void PaintWing(Painter2D painter, float cx, float cy, bool upper, float fill, Color color)
        {
            if (fill <= 0f) return;

            float innerX = upper ? HealthInnerX : StaminaInnerX;
            float taperX = upper ? HealthTaperX : StaminaTaperX;
            float tipX = upper ? HealthTipX : StaminaTipX;

            // yNear is the edge beside the centre line, yFar the outer edge of the band. The wing
            // closes to a point on yNear at the tip.
            float yNear = upper ? cy - WingGap : cy + WingGap;
            float yFar = upper ? yNear - WingThickness : yNear + WingThickness;

            float endX = Mathf.Lerp(innerX, tipX, Mathf.Clamp01(fill));
            painter.fillColor = color;

            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1f : -1f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(cx + sign * innerX, yFar));

                if (endX <= taperX)
                {
                    painter.LineTo(new Vector2(cx + sign * endX, yFar));
                }
                else
                {
                    painter.LineTo(new Vector2(cx + sign * taperX, yFar));
                    // Along the taper the far edge slides towards the near edge.
                    float t = (endX - taperX) / Mathf.Max(0.001f, tipX - taperX);
                    painter.LineTo(new Vector2(cx + sign * endX, Mathf.Lerp(yFar, yNear, t)));
                }

                painter.LineTo(new Vector2(cx + sign * endX, yNear));
                painter.LineTo(new Vector2(cx + sign * innerX, yNear));
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}
