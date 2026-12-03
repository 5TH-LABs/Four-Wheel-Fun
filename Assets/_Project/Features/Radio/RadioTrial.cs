using FWF.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FWF.Radio
{
    // Temporary controls and feedback for the standalone radio scene.
    public sealed class RadioTrial : MonoBehaviour
    {
        [SerializeField] private RadioReceiver receiver;
        [SerializeField] private SignalSource target;
        [SerializeField] private Rigidbody player;
        [SerializeField] private GameObject investigationMarker;

        private GameEvents events;
        private Vector3 startPosition;
        private string message = "";
        private bool inReach;
        private bool collected;
        private GUIStyle heading;
        private GUIStyle label;
        private int shownPower = -1;
        private string powerLabel = "";

        private static readonly Color Panel = new Color(0.045f, 0.065f, 0.08f, 0.96f);
        private static readonly Color Quiet = new Color(0.68f, 0.75f, 0.78f);
        private static readonly Color Signal = new Color(0.38f, 0.86f, 0.76f);
        private static readonly Color Trace = new Color(1f, 0.67f, 0.30f);

        private void Awake() => startPosition = player.position;

        private void OnEnable()
        {
            events = GameState.Instance?.Events;
            if (events == null) return;
            events.MessageRequested += OnMessage;
            events.TraceTriggered += ShowInvestigation;
        }

        private void OnDisable()
        {
            if (events == null) return;
            events.MessageRequested -= OnMessage;
            events.TraceTriggered -= ShowInvestigation;
        }

        private void Update()
        {
            if (events == null || !receiver.IsReady || !Application.isFocused || Time.timeScale <= 0f) return;
            inReach = !collected && (target.Position - player.position).sqrMagnitude <= 2.5f * 2.5f;
            if (inReach && (Keyboard.current?.eKey.wasPressedThisFrame == true
                || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)) Collect();
            if (Keyboard.current?.rKey.wasPressedThisFrame == true) Restart();
        }

        private void Collect()
        {
            collected = true;
            target.gameObject.SetActive(false);
            receiver.SetPowered(false);
            events.RaisePartCollected("radio-test-part");
        }

        private void Restart()
        {
            player.position = startPosition;
            player.linearVelocity = Vector3.zero;
            player.angularVelocity = Vector3.zero;
            target.gameObject.SetActive(true);
            investigationMarker.SetActive(false);
            receiver.ResetTrial();
            collected = false;
            inReach = false;
            message = "";
        }

        private void OnMessage(MessageRequest request)
        {
            message = request.Text;
        }

        private void ShowInvestigation(Vector3 position)
        {
            investigationMarker.transform.position = new Vector3(position.x, 0.15f, position.z);
            investigationMarker.SetActive(true);
            message = "Trace resolved. The orange marker shows the search point.";
        }

        private void OnGUI()
        {
            if (events == null || !receiver.IsReady)
            {
                GUI.Label(new Rect(16, 16, 400, 30), "Restart Play Mode to reinitialize the radio trial.");
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            heading ??= new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 15 };

            float width = Mathf.Min(460f, Screen.width - 32f);
            Fill(new Rect(16, 16, width, 206), Panel);
            Write(new Rect(32, 25, width - 32, 30), collected ? "Part recovered" : "Find the missing radio part", heading, Color.white);
            Write(new Rect(32, 60, 160, 22), receiver.Powered ? "SIGNAL  /  ON" : "SIGNAL  /  OFF", label, Quiet);
            if (receiver.RemainingPowerSeconds is float powerSeconds)
            {
                int remaining = Mathf.CeilToInt(powerSeconds);
                if (shownPower != remaining)
                {
                    shownPower = remaining;
                    powerLabel = $"BATTERY  {remaining}s";
                }
                Write(new Rect(214, 60, 140, 22), powerLabel, label, Quiet);
            }
            Bar(new Rect(32, 85, width - 32, 8), receiver.Strength, Signal);
            Write(new Rect(32, 103, 155, 22), "TRACE", label, Quiet);
            Write(new Rect(128, 103, 185, 22), AlertLabel(receiver.Alert), label, Trace);
            Bar(new Rect(32, 128, width - 32, 8), receiver.Trace / 100f, Trace);
            Write(new Rect(32, 146, width - 32, 25), message, label, receiver.IsTracePending ? Trace : Color.white);
            Write(new Rect(32, 182, width - 32, 24),
                collected ? "R   Try again" : inReach ? "E / A   Take part" : "Q / Right click / LT   Radio     ·     R   Reset",
                label, Quiet);
        }

        private static string AlertLabel(int alert) => alert switch
        {
            1 => "ALERT 1",
            2 => "ALERT 2",
            3 => "ALERT 3",
            _ => "ALERT 0"
        };

        private static void Bar(Rect rect, float fraction, Color color)
        {
            Fill(rect, new Color(0.19f, 0.23f, 0.26f));
            rect.width *= Mathf.Clamp01(fraction);
            if (rect.width > 0f) Fill(rect, color);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Write(Rect rect, string value, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, value, style);
        }
    }
}
