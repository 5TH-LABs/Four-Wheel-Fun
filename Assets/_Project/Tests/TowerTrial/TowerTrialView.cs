using FWF.Cipher;
using FWF.Core;
using FWF.Finale;
using FWF.Radio;
using UnityEngine;

namespace FWF.TowerTrial
{
    // Standalone controls to exercise tower systems while the island's pickups and checkpoint are built.
    public sealed class TowerTrialView : MonoBehaviour
    {
        [SerializeField] private TowerCipher cipher;
        [SerializeField] private RescueTransmitter transmitter;
        [SerializeField] private RadioReceiver trace;
        [SerializeField] private Transform player;

        private static readonly string[] PartIds = { "relay", "wreck", "jungle" };
        private static readonly string[] PartNames = { "Relay", "Wreck", "Jungle" };
        private readonly bool[] found = new bool[CipherPuzzle.DialCount];
        private bool powered;
        private int traces;
        private int downs;
        private string message = "";
        private GameEvents events;
        private Vector2 scroll;

        private void OnEnable()
        {
            events = GameState.Instance?.Events;
            if (events == null) return;
            cipher.Rejected.AddListener(trace.ApplyCipherRejection);
            events.MessageRequested += ShowMessage;
            events.TraceTriggered += OnTrace;
            if (transmitter == null) return;
            cipher.Accepted.AddListener(transmitter.AuthorizeCipher);
            transmitter.BroadcastChanged.AddListener(trace.SetPowered);
            transmitter.FirstBroadcast.AddListener(MaximumAlert);
            transmitter.Respawn.AddListener(Respawn);
        }

        private void OnDisable()
        {
            if (events == null) return;
            cipher.Rejected.RemoveListener(trace.ApplyCipherRejection);
            events.MessageRequested -= ShowMessage;
            events.TraceTriggered -= OnTrace;
            if (transmitter == null) return;
            cipher.Accepted.RemoveListener(transmitter.AuthorizeCipher);
            transmitter.BroadcastChanged.RemoveListener(trace.SetPowered);
            transmitter.FirstBroadcast.RemoveListener(MaximumAlert);
            transmitter.Respawn.RemoveListener(Respawn);
        }

        private void ShowMessage(MessageRequest request) => message = request.Text;

        private void OnTrace(Vector3 position)
        {
            traces++;
            message = transmitter == null ? "Trace resolved." : "Trace resolved at the tower.";
        }

        private void MaximumAlert() => trace.SetAlert(3);

        private void Respawn()
        {
            downs++;
            player.position = transmitter.transform.position + Vector3.forward * 2f;
            message = "Back at the tower. Half the transmission remains.";
        }

        private void OnGUI()
        {
            // A script reload during Play Mode clears the trial's nonserialized runtime state.
            if (events == null || !cipher.IsReady || !trace.IsReady)
            {
                GUI.Label(new Rect(16, 16, 400, 30), "Restart Play Mode to reinitialize the tower trial.");
                return;
            }
            float width = Mathf.Min(520f, Screen.width - 32f);
            float height = Mathf.Min(406f, Screen.height - 32f);
            GUILayout.BeginArea(new Rect(16, 16, width, height), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(transmitter == null ? "TOWER CIPHER TRIAL" : "RESCUE TRANSMISSION TRIAL");
            if (transmitter != null)
            {
                string state = transmitter.IsComplete ? "Rescue confirmed" : transmitter.IsOn ? "Broadcasting" : "Signal off";
                GUILayout.Label($"{state}   ·   {Mathf.RoundToInt(transmitter.SentSeconds)} / 90 seconds");
            }
            GUILayout.Label("Recover the three plates. Advance each glyph by the intercepted shift.");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < found.Length; i++)
            {
                using (new DisabledButtons(found[i]))
                {
                    if (!GUILayout.Button(found[i] ? PartNames[i] + " recovered" : "Recover " + PartNames[i])) continue;
                    found[i] = true;
                    events.RaisePartCollected(PartIds[i]);
                    if (transmitter != null && cipher.HasAllClues) transmitter.SetRepaired(true);
                }
            }
            GUILayout.EndHorizontal();

            for (int i = 0; i < found.Length; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Plate {i + 1} · {cipher.PlateLabel(i)}");
                using (new DisabledButtons(!cipher.CanInteract))
                {
                    if (GUILayout.Button($"Dial {i + 1} · {cipher.DialLabel(i)}"))
                    {
                        cipher.SelectDial(i);
                        cipher.Interact();
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label(cipher.HasAllClues ? $"Intercept · {cipher.Shift} steps early" : "Intercept unlocks after the third plate.");
            using (new DisabledButtons(!cipher.CanInteract))
            {
                if (GUILayout.Button("Submit cipher")) cipher.Submit();
            }
            if (cipher.IsSolved) GUILayout.Label("Cipher accepted.");
            if (cipher.LastAttemptRejected) GUILayout.Label("Code rejected. Check the plates and try again.");
            GUILayout.Label($"Trace {Mathf.RoundToInt(trace.Trace)} / 100    Alert {trace.Alert} / 3");
            if (transmitter != null) DrawTransmitter();
            GUILayout.Label(message);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawTransmitter()
        {
            if (transmitter.IsComplete)
            {
                GUILayout.Label($"Traced {traces}   ·   Caught {downs}");
                return;
            }

            if (!powered && GUILayout.Button("Restore tower power"))
            {
                powered = true;
                transmitter.SetPowerRestored(true);
            }

            using (new DisabledButtons(!transmitter.CanInteract))
            {
                if (GUILayout.Button(transmitter.Prompt)) transmitter.Interact();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(transmitter.IsInRange ? "Step out of range" : "Return to tower"))
                player.position = transmitter.transform.position + Vector3.forward * (transmitter.IsInRange ? 15f : 2f);
            if (GUILayout.Button("Simulate getting caught")) events.RaisePlayerDowned();
            GUILayout.EndHorizontal();
        }

        private readonly struct DisabledButtons : System.IDisposable
        {
            private readonly bool previous;

            public DisabledButtons(bool disabled)
            {
                previous = GUI.enabled;
                GUI.enabled = previous && !disabled;
            }

            public void Dispose() => GUI.enabled = previous;
        }
    }
}
