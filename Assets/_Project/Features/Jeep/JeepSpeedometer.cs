using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.Jeep
{
    public sealed class JeepSpeedometer : VisualElement
    {
        public const float MaxSpeedKmh = 140f;
        public const float RedlineKmh = 110f;
        private const float StartAngle = -135f;
        private const float EndAngle = 135f;
        private static readonly Color Ink = new Color32(225, 232, 226, 255);
        private static readonly Color Amber = new Color32(255, 211, 139, 255);
        private static readonly Color Red = new Color32(255, 104, 86, 255);
        private static readonly Color Rim = new Color32(89, 109, 102, 255);
        private static readonly Color Face = new Color32(13, 24, 25, 248);

        private readonly VisualElement dial;
        private readonly VisualElement pedal;
        private readonly Label digits;
        private readonly VisualElement brakePanel;
        private readonly Label brakeText;
        private float needleAngle = StartAngle;
        private int displayedKmh = -1;
        private int brakeStatus = -1;

        public static float SpeedToNeedleAngle(float speedKmh)
        {
            if (float.IsNaN(speedKmh) || float.IsInfinity(speedKmh)) speedKmh = 0f;
            return Mathf.Lerp(StartAngle, EndAngle, Mathf.Clamp01(speedKmh / MaxSpeedKmh));
        }

        public JeepSpeedometer()
        {
            name = "jeep-drive-hud";
            pickingMode = PickingMode.Ignore;
            Place(this, 26, 22, 200, 196, fromBottom: true);
            dial = new VisualElement { name = "jeep-gauge", pickingMode = PickingMode.Ignore };
            dial.style.flexGrow = 1f;
            Add(dial);
            dial.generateVisualContent += DrawDial;

            for (int speed = 0; speed <= MaxSpeedKmh; speed += 20)
            {
                Vector2 at = Point(SpeedToNeedleAngle(speed), 65f);
                var marker = Text(speed.ToString(), 18, speed >= RedlineKmh ? Red : Ink);
                Place(marker, at.x - 19, at.y - 11, 38, 22);
                dial.Add(marker);
            }

            digits = Text("", 25, Ink);
            digits.name = "jeep-speed";
            digits.style.unityFontStyleAndWeight = FontStyle.Bold;
            Place(digits, 45, 107, 110, 29);
            Add(digits);
            var unit = Text("km/h", 18, Ink);
            Place(unit, 48, 136, 104, 22);
            Add(unit);

            brakePanel = new VisualElement { name = "jeep-brake", pickingMode = PickingMode.Ignore };
            Place(brakePanel, 206, 27, 208, 46, fromBottom: true);
            brakePanel.style.backgroundColor = Face;
            brakePanel.style.borderBottomWidth = 2;
            brakePanel.style.borderBottomColor = Rim;
            Add(brakePanel);

            brakeText = Text("", 20, Ink);
            brakeText.name = "jeep-brake-text";
            brakeText.style.unityFontStyleAndWeight = FontStyle.Bold;
            brakeText.style.whiteSpace = WhiteSpace.NoWrap;
            Place(brakeText, 36, 5, 164, 34);
            brakePanel.Add(brakeText);

            pedal = new VisualElement { pickingMode = PickingMode.Ignore };
            pedal.style.backgroundColor = Rim;
            pedal.style.borderBottomLeftRadius = 2;
            pedal.style.borderBottomRightRadius = 2;
            pedal.style.borderTopLeftRadius = 2;
            pedal.style.borderTopRightRadius = 2;
            Place(pedal, 12, 13, 18, 15);
            brakePanel.Add(pedal);
        }

        public void SetSpeed(float speed, bool snap)
        {
            if (float.IsNaN(speed) || float.IsInfinity(speed)) speed = 0f;
            int kmh = Mathf.RoundToInt(Mathf.Max(0f, speed));
            if (displayedKmh != kmh)
            {
                displayedKmh = kmh;
                digits.text = kmh.ToString();
            }

            float target = SpeedToNeedleAngle(speed);
            float next = snap ? target : Mathf.MoveTowards(needleAngle, target, 850f * Time.deltaTime);
            if (Mathf.Approximately(next, needleAngle)) return;
            needleAngle = next;
            dial.MarkDirtyRepaint();
        }

        public void SetBrake(bool prompt, bool fault, float pedalTravel)
        {
            int status = fault ? 2 : prompt ? 1 : 0;
            if (status != brakeStatus)
            {
                brakeStatus = status;
                brakePanel.style.display = status > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                brakeText.text = fault ? "BRAKES" : "Brake [Space]";
                brakeText.style.color = fault ? Red : Ink;
                pedal.style.backgroundColor = fault ? Red : Rim;
            }
            pedal.style.translate = new Translate(0f, 8f * pedalTravel);
        }

        private void DrawDial(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            Vector2 center = new Vector2(100f, 100f);
            pen.fillColor = Face;
            pen.strokeColor = Rim;
            pen.lineWidth = 2f;
            pen.BeginPath();
            pen.Arc(center, 93f, 0f, 360f);
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();

            pen.strokeColor = Red;
            pen.lineWidth = 5f;
            pen.BeginPath();
            pen.Arc(center, 84f, SpeedToNeedleAngle(RedlineKmh) - 90f, EndAngle - 90f);
            pen.Stroke();

            for (int speed = 0; speed <= MaxSpeedKmh; speed += 10)
            {
                float angle = SpeedToNeedleAngle(speed);
                pen.strokeColor = speed >= RedlineKmh ? Red : Ink;
                pen.lineWidth = speed % 20 == 0 ? 2f : 1f;
                Line(pen, Point(angle, 82f), Point(angle, speed % 20 == 0 ? 74f : 78f));
            }

            pen.strokeColor = Amber;
            pen.lineWidth = 3f;
            Line(pen, Point(needleAngle, -4f), Point(needleAngle, 57f));
            pen.fillColor = Amber;
            pen.BeginPath();
            pen.Arc(center, 5f, 0f, 360f);
            pen.ClosePath();
            pen.Fill();
        }

        private static Vector2 Point(float degrees, float radius)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(100f + Mathf.Sin(radians) * radius, 100f - Mathf.Cos(radians) * radius);
        }

        private static void Line(Painter2D pen, Vector2 start, Vector2 end)
        {
            pen.BeginPath();
            pen.MoveTo(start);
            pen.LineTo(end);
            pen.Stroke();
        }

        private static Label Text(string text, int size, Color color) => new Label(text)
        {
            pickingMode = PickingMode.Ignore,
            style = { color = color, fontSize = size, unityTextAlign = TextAnchor.MiddleCenter }
        };

        private static void Place(VisualElement item, float x, float y, float width, float height, bool fromBottom = false)
        {
            item.style.position = Position.Absolute;
            item.style.left = x;
            if (fromBottom) item.style.bottom = y;
            else item.style.top = y;
            item.style.width = width;
            item.style.height = height;
        }
    }
}
