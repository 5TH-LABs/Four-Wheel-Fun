using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.Jeep
{
    /// <summary>
    /// Salvaged-metal Jeep instrument cluster matching Road Back's UI plates, hazard tabs,
    /// recessed wells, and BlackOpsOne stencil typography.
    /// </summary>
    public sealed class JeepSpeedometer : VisualElement
    {
        public const float MaxSpeedKmh = 140f;
        public const float RedlineKmh = 110f;
        private const float WarmSpeedKmh = 85f;
        private const float StartAngle = -135f;
        private const float EndAngle = 135f;
        private const float DialSize = 240f;
        private const float DialCenter = DialSize * 0.5f;

        private static readonly Color Ink = new Color32(236, 230, 214, 255);
        private static readonly Color Muted = new Color32(176, 168, 150, 255);
        private static readonly Color Amber = new Color32(240, 150, 30, 255);
        private static readonly Color Red = new Color32(255, 104, 86, 255);
        private static readonly Color FaultRed = new Color32(188, 42, 30, 255);
        private static readonly Color DarkInk = new Color32(24, 14, 10, 255);
        private static readonly Color SteelArc = new Color32(96, 100, 92, 160);
        private static readonly Color PedalMetal = new Color32(160, 158, 148, 255);
        private static readonly Color NeedleShadow = new Color32(0, 0, 0, 145);
        private static readonly Color NeedleHighlight = new Color32(255, 240, 200, 175);
        private static readonly Color HubOuter = new Color32(16, 18, 18, 255);
        private static readonly Color HubInner = new Color32(68, 72, 70, 255);
        private static readonly Color HubRivet = new Color32(146, 144, 134, 255);
        private static readonly Color TickGuide = new Color32(176, 168, 150, 130);

        private readonly VisualElement pod;
        private readonly Label headerTab;
        private readonly VisualElement dial;
        private readonly VisualElement odoWell;
        private readonly Label digits;
        private readonly Label brkLamp;
        private readonly VisualElement brakePanel;
        private readonly VisualElement pedalWell;
        private readonly VisualElement pedal;
        private readonly VisualElement hazardIcon;
        private readonly Label brakeText;
        private readonly Label spaceCap;
        private readonly Label brakeSub;
        private readonly VisualElement stripeEdge;

        private float needleAngle = StartAngle;
        private int displayedKmh = -1;
        private int brakeStatus = -1;
        private bool isRedline;
        private float faultPulsePhase;

        public static float SpeedToNeedleAngle(float speedKmh)
        {
            if (float.IsNaN(speedKmh) || float.IsInfinity(speedKmh)) speedKmh = 0f;
            return Mathf.Lerp(StartAngle, EndAngle, Mathf.Clamp01(speedKmh / MaxSpeedKmh));
        }

        public JeepSpeedometer()
        {
            name = "jeep-drive-hud";
            pickingMode = PickingMode.Ignore;
            AddToClassList("jeep-hud");

            // Main riveted gunmetal instrument pod
            pod = Element("jeep-pod", "jeep-pod");
            Add(pod);

            // Overlapping hazard-striped stencil tab
            headerTab = MakeLabel("STATION 3 · JEEP", "jeep-header-tab", "jeep-tab");
            Add(headerTab);

            // Recessed weathered circular gauge
            dial = Element("jeep-gauge", "jeep-dial");
            pod.Add(dial);
            dial.generateVisualContent += DrawDial;

            for (int speed = 0; speed <= MaxSpeedKmh; speed += 20)
            {
                float radius = speed == 0 || speed == (int)MaxSpeedKmh ? 80f : 74f;
                Vector2 at = Point(SpeedToNeedleAngle(speed), radius);
                var marker = MakeLabel(speed.ToString(), null, "jeep-tick-num");
                marker.style.color = speed >= RedlineKmh ? Red : Ink;
                Place(marker, at.x - 22f, at.y - 11f, 44f, 22f);
                dial.Add(marker);
            }

            // Recessed digital odometer readout well
            odoWell = Element("jeep-odo-well", "jeep-odo-well");
            dial.Add(odoWell);

            digits = MakeLabel("0", "jeep-speed", "jeep-speed");
            odoWell.Add(digits);

            var unit = MakeLabel("KM/H", null, "jeep-unit");
            odoWell.Add(unit);

            // Dashboard telltale lamps along bottom of pod
            var lampRow = Element(null, "jeep-lamp-row");
            pod.Add(lampRow);

            var batLamp = MakeLabel("● BAT OK", "jeep-bat-lamp", "jeep-lamp");
            batLamp.AddToClassList("jeep-lamp-bat");
            lampRow.Add(batLamp);

            brkLamp = MakeLabel("BRK", "jeep-brk-lamp", "jeep-lamp");
            lampRow.Add(brkLamp);

            // Docked salvaged-steel brake module (hidden during normal cruise)
            brakePanel = Element("jeep-brake", "jeep-brake");
            Add(brakePanel);

            pedalWell = Element("jeep-pedal-well", "jeep-pedal-well");
            pedalWell.generateVisualContent += DrawPedalTrack;
            brakePanel.Add(pedalWell);

            pedal = Element("jeep-pedal", null);
            pedal.style.backgroundColor = PedalMetal;
            pedal.style.borderTopLeftRadius = 3;
            pedal.style.borderTopRightRadius = 3;
            pedal.style.borderBottomLeftRadius = 3;
            pedal.style.borderBottomRightRadius = 3;
            pedal.style.borderTopWidth = 2;
            pedal.style.borderBottomWidth = 2;
            pedal.style.borderTopColor = DarkInk;
            pedal.style.borderBottomColor = DarkInk;
            Place(pedal, 10f, 8f, 24f, 18f);
            pedalWell.Add(pedal);

            var brakeBody = Element(null, "jeep-brake-body");
            brakePanel.Add(brakeBody);

            var topRow = Element(null, "jeep-brake-top");
            brakeBody.Add(topRow);

            hazardIcon = Element("jeep-hazard-icon", "jeep-hazard-tri");
            hazardIcon.generateVisualContent += DrawHazardTriangle;
            topRow.Add(hazardIcon);

            brakeText = MakeLabel("", "jeep-brake-text", "jeep-brake-text");
            topRow.Add(brakeText);

            var bottomRow = Element(null, "jeep-brake-bottom");
            brakeBody.Add(bottomRow);

            spaceCap = MakeLabel("SPACE", "jeep-space-key", "jeep-keycap");
            bottomRow.Add(spaceCap);

            brakeSub = MakeLabel("", "jeep-brake-sub", "jeep-brake-sub");
            bottomRow.Add(brakeSub);

            stripeEdge = Element(null, "jeep-stripe-edge");
            stripeEdge.generateVisualContent += DrawHazardStripes;
            brakePanel.Add(stripeEdge);
        }

        public void SetSpeed(float speed, bool snap)
        {
            if (float.IsNaN(speed) || float.IsInfinity(speed)) speed = 0f;
            float clamped = Mathf.Max(0f, speed);
            int kmh = Mathf.RoundToInt(clamped);
            if (displayedKmh != kmh)
            {
                displayedKmh = kmh;
                digits.text = kmh.ToString();
                bool red = clamped >= RedlineKmh;
                digits.style.color = red ? Red : clamped >= WarmSpeedKmh ? Amber : Ink;
                odoWell.EnableInClassList("jeep-odo-well-red", red);
                if (isRedline != red)
                {
                    isRedline = red;
                    dial.MarkDirtyRepaint();
                }
            }

            float target = SpeedToNeedleAngle(clamped);
            float next = snap ? target : Mathf.MoveTowards(needleAngle, target, 850f * Time.deltaTime);
            if (Mathf.Approximately(next, needleAngle)) return;
            needleAngle = next;
            dial.MarkDirtyRepaint();
        }

        public void SetBrake(bool prompt, bool fault, float pedalTravel, bool reduceEffects = false)
        {
            int status = fault ? 2 : prompt ? 1 : 0;
            if (status != brakeStatus)
            {
                brakeStatus = status;
                brakePanel.style.display = status > 0 ? DisplayStyle.Flex : DisplayStyle.None;

                // Exact text contract preserved for PlayMode tests: "Brake [Space]" and "BRAKES".
                brakeText.text = fault ? "BRAKES" : "Brake [Space]";
                brakeText.EnableInClassList("jeep-brake-text-fault", fault);
                brakePanel.EnableInClassList("jeep-brake-fault", fault);
                pedalWell.EnableInClassList("jeep-pedal-well-fault", fault);
                pod.EnableInClassList("jeep-pod-fault", fault);

                headerTab.text = fault ? "FAULT · BRAKES" : "STATION 3 · JEEP";
                headerTab.EnableInClassList("jeep-tab-fault", fault);

                brkLamp.text = fault ? "! BRK ERR" : prompt ? "● BRAKE" : "BRK";
                brkLamp.EnableInClassList("jeep-lamp-cue", prompt && !fault);
                brkLamp.EnableInClassList("jeep-lamp-fault", fault);

                hazardIcon.style.display = fault ? DisplayStyle.Flex : DisplayStyle.None;
                spaceCap.style.display = prompt && !fault ? DisplayStyle.Flex : DisplayStyle.None;
                brakeSub.text = fault ? "NO PRESSURE" : "HOLD CURVE";
                brakeSub.EnableInClassList("jeep-brake-sub-fault", fault);

                pedal.style.backgroundColor = fault ? Red : PedalMetal;
                faultPulsePhase = 0f;
                brkLamp.style.opacity = 1f;
                dial.MarkDirtyRepaint();
                stripeEdge.MarkDirtyRepaint();
            }

            pedal.style.translate = new Translate(0f, 30f * Mathf.Clamp01(pedalTravel));

            // Gentle non-flashing emphasis pulse in fault state (disabled when Reduce effects is on).
            if (fault && !reduceEffects)
            {
                faultPulsePhase += Time.deltaTime * 3.8f;
                brkLamp.style.opacity = 0.78f + 0.22f * Mathf.Sin(faultPulsePhase);
            }
            else if (fault)
            {
                brkLamp.style.opacity = 1f;
            }
        }

        private void DrawDial(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            var center = new Vector2(DialCenter, DialCenter);

            // Outer steel scale arc (0..110) and distressed redline arc (110..140)
            pen.strokeColor = SteelArc;
            pen.lineWidth = 4f;
            pen.BeginPath();
            pen.Arc(center, 102f, StartAngle - 90f, SpeedToNeedleAngle(RedlineKmh) - 90f);
            pen.Stroke();

            pen.strokeColor = Red;
            pen.lineWidth = 7f;
            pen.BeginPath();
            pen.Arc(center, 102f, SpeedToNeedleAngle(RedlineKmh) - 90f, EndAngle - 90f);
            pen.Stroke();

            // Redline inner hazard ticks (non-color redundancy)
            pen.strokeColor = Red;
            pen.lineWidth = 2f;
            for (int speed = (int)RedlineKmh; speed <= MaxSpeedKmh; speed += 5)
            {
                float angle = SpeedToNeedleAngle(speed);
                Line(pen, Point(angle, 92f), Point(angle, 98f));
            }

            // Major & minor graduation ticks
            for (int speed = 0; speed <= MaxSpeedKmh; speed += 10)
            {
                float angle = SpeedToNeedleAngle(speed);
                bool major = speed % 20 == 0;
                pen.strokeColor = speed >= RedlineKmh ? Red : major ? Ink : Muted;
                pen.lineWidth = major ? 3f : 2f;
                Line(pen, Point(angle, 103f), Point(angle, major ? 90f : 95f));
            }

            // Tapered analog needle with soft drop shadow
            Color needleColor = brakeStatus == 2 || isRedline ? Red : Amber;
            Vector2 tip = Point(needleAngle, 82f);
            Vector2 tail = Point(needleAngle + 180f, 14f);
            Vector2 left = Point(needleAngle - 90f, 4.5f);
            Vector2 right = Point(needleAngle + 90f, 4.5f);
            var drop = new Vector2(2f, 3f);

            pen.fillColor = NeedleShadow;
            pen.BeginPath();
            pen.MoveTo(tip + drop);
            pen.LineTo(right + drop);
            pen.LineTo(tail + drop);
            pen.LineTo(left + drop);
            pen.ClosePath();
            pen.Fill();

            pen.fillColor = needleColor;
            pen.BeginPath();
            pen.MoveTo(tip);
            pen.LineTo(right);
            pen.LineTo(tail);
            pen.LineTo(left);
            pen.ClosePath();
            pen.Fill();

            pen.strokeColor = NeedleHighlight;
            pen.lineWidth = 1.2f;
            Line(pen, Point(needleAngle, 10f), tip);

            // Riveted center cap
            FillCircle(pen, center, 10f, HubOuter);
            FillCircle(pen, center, 7.5f, HubInner);
            pen.strokeColor = needleColor;
            pen.lineWidth = 1.8f;
            pen.BeginPath();
            pen.Arc(center, 7.5f, 0f, 360f);
            pen.ClosePath();
            pen.Stroke();
            FillCircle(pen, center, 3f, HubRivet);
        }

        private void DrawPedalTrack(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            pen.strokeColor = TickGuide;
            pen.lineWidth = 1.5f;
            for (int i = 0; i < 4; i++)
            {
                float y = 14f + i * 14f;
                Line(pen, new Vector2(5f, y), new Vector2(11f, y));
                Line(pen, new Vector2(33f, y), new Vector2(39f, y));
            }
        }

        private void DrawHazardTriangle(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            pen.fillColor = Red;
            pen.BeginPath();
            pen.MoveTo(new Vector2(14f, 1f));
            pen.LineTo(new Vector2(27f, 24f));
            pen.LineTo(new Vector2(1f, 24f));
            pen.ClosePath();
            pen.Fill();

            // Bold "!" inside triangle
            pen.strokeColor = DarkInk;
            pen.lineWidth = 2.8f;
            Line(pen, new Vector2(14f, 8f), new Vector2(14f, 16.5f));
            FillCircle(pen, new Vector2(14f, 20.5f), 1.7f, DarkInk);
        }

        private void DrawHazardStripes(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            float w = stripeEdge.resolvedStyle.width;
            float h = stripeEdge.resolvedStyle.height;
            if (w <= 0f || h <= 0f) return;

            pen.fillColor = DarkInk;
            pen.BeginPath();
            pen.MoveTo(Vector2.zero);
            pen.LineTo(new Vector2(w, 0f));
            pen.LineTo(new Vector2(w, h));
            pen.LineTo(new Vector2(0f, h));
            pen.ClosePath();
            pen.Fill();

            pen.fillColor = brakeStatus == 2 ? FaultRed : Amber;
            const float step = 12f;
            for (float y = -w; y < h + w; y += step)
            {
                pen.BeginPath();
                pen.MoveTo(new Vector2(0f, Mathf.Clamp(y, 0f, h)));
                pen.LineTo(new Vector2(w, Mathf.Clamp(y - w * 0.7f, 0f, h)));
                pen.LineTo(new Vector2(w, Mathf.Clamp(y - w * 0.7f + 5.5f, 0f, h)));
                pen.LineTo(new Vector2(0f, Mathf.Clamp(y + 5.5f, 0f, h)));
                pen.ClosePath();
                pen.Fill();
            }
        }

        private static Vector2 Point(float degrees, float radius)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(DialCenter + Mathf.Sin(radians) * radius, DialCenter - Mathf.Cos(radians) * radius);
        }

        private static void Line(Painter2D pen, Vector2 start, Vector2 end)
        {
            pen.BeginPath();
            pen.MoveTo(start);
            pen.LineTo(end);
            pen.Stroke();
        }

        private static void FillCircle(Painter2D pen, Vector2 center, float radius, Color color)
        {
            pen.fillColor = color;
            pen.BeginPath();
            pen.Arc(center, radius, 0f, 360f);
            pen.ClosePath();
            pen.Fill();
        }

        private static VisualElement Element(string elementName, string styleClass)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(elementName)) item.name = elementName;
            if (!string.IsNullOrEmpty(styleClass)) item.AddToClassList(styleClass);
            return item;
        }

        private static Label MakeLabel(string text, string elementName, string styleClass)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(elementName)) label.name = elementName;
            if (!string.IsNullOrEmpty(styleClass)) label.AddToClassList(styleClass);
            return label;
        }

        private static void Place(VisualElement item, float x, float y, float width, float height)
        {
            item.style.position = Position.Absolute;
            item.style.left = x;
            item.style.top = y;
            item.style.width = width;
            item.style.height = height;
        }
    }
}
