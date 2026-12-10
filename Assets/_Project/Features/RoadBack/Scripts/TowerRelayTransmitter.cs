using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The weathered 3D MainlandTransmitterUnit beside the 5-relay rack: flips its red safety guard
    /// open and sweeps its analog power meter into LOCK once all 5 relays are in phase.
    /// </summary>
    public class TowerRelayTransmitter : RoadBackInteractable
    {
        private TowerRelayPuzzle puzzle;
        private Transform guardCover;
        private Transform meterNeedle;
        private Transform transmitButton;
        private Quaternion guardBaseRot = Quaternion.identity;
        private Quaternion needleBaseRot = Quaternion.identity;
        private Renderer buttonRenderer;
        private Vector3 buttonBasePos;
        private float guardOpenDeg;
        private float needleDeg = 42f;
        private bool transmitted;

        public void Configure(
            TowerRelayPuzzle owner,
            Transform flipGuard = null,
            Transform powerNeedle = null,
            Transform button = null)
        {
            puzzle = owner;
            guardCover = flipGuard;
            meterNeedle = powerNeedle;
            transmitButton = button;
            if (guardCover != null) guardBaseRot = guardCover.localRotation;
            if (meterNeedle != null) needleBaseRot = meterNeedle.localRotation;
            if (transmitButton != null)
            {
                buttonBasePos = transmitButton.localPosition;
                buttonRenderer = transmitButton.GetComponent<Renderer>();
            }
            SetPrompt("Press Mainland Transmit Button (send the last signal)");
        }

        public override bool CanInteract => base.CanInteract && puzzle != null && puzzle.Solved &&
            RoadBackState.Instance != null && !RoadBackState.Instance.EndingPlayed;

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (!CanInteract) return;
            var voicePlayer = RoadBackVoicePlayer.Instance;
            if (voicePlayer != null) voicePlayer.TriggerMayday();
            if (!state.TransmitToMainland()) return;
            transmitted = true;
            if (transmitButton != null)
            {
                transmitButton.localPosition = buttonBasePos + new Vector3(0f, 0f, 0.012f);
                RoadBackPropVisuals.SpawnSparks(transmitButton.position, new Color(0.28f, 0.96f, 0.44f), 20, 2.0f, 0.014f);
            }
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.7f);
            if (voicePlayer == null)
                state.AddCaption("You  ·  \"Mayday. Station Three. Small boat off the north reef. Don't let it steer for the cliff lights.\"", 6f);
        }

        private void Update()
        {
            if (puzzle == null) return;
            bool armed = puzzle.Solved;

            if (guardCover != null)
            {
                float targetGuard = armed ? -76f : 0f;
                guardOpenDeg = Mathf.MoveTowards(guardOpenDeg, targetGuard, Time.deltaTime * 220f);
                guardCover.localRotation = Quaternion.Euler(guardOpenDeg, 0f, 0f) * guardBaseRot;
            }

            if (meterNeedle != null)
            {
                int lit = 0;
                for (int i = 0; i < puzzle.LampCount; i++)
                    if (puzzle.IsLampOn(i)) lit++;
                float fill = armed ? 1f : (lit / (float)Mathf.Max(1, puzzle.LampCount)) * 0.68f;
                float targetNeedle = Mathf.Lerp(42f, -34f, fill);
                needleDeg = Mathf.Lerp(needleDeg, targetNeedle, Time.deltaTime * 8f);
                meterNeedle.localRotation = Quaternion.Euler(0f, 0f, needleDeg) * needleBaseRot;
            }

            if (buttonRenderer != null)
            {
                if (armed && !transmitted)
                {
                    float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 6f);
                    Color c = new Color(0.24f, 0.95f, 0.40f);
                    RoadBackPropVisuals.SetRendererGlow(buttonRenderer, c, c * (2.6f * pulse));
                }
                else if (transmitted)
                {
                    Color c = new Color(0.35f, 1.0f, 0.55f);
                    RoadBackPropVisuals.SetRendererGlow(buttonRenderer, c, c * 3.4f);
                }
                else
                {
                    RoadBackPropVisuals.SetRendererGlow(buttonRenderer, new Color(0.12f, 0.16f, 0.13f), Color.black);
                }
            }
        }
    }
}
