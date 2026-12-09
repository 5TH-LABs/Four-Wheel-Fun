using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Inspectable note, clue card, Easter egg decal, handwriting reveal, or optional warning copy slip.
    /// </summary>
    public class RoadBackNoteInteractable : RoadBackInteractable
    {
        [SerializeField] private string clueId = "clue";
        [SerializeField] private string title = "Note";
        [SerializeField, TextArea(3, 8)] private string body = "";
        [SerializeField, TextArea(3, 8)] private string rightColumnBody = "";
        [SerializeField] private bool marksCampWarning;
        [SerializeField] private bool isOptionalCopySlip;

        private bool copied;

        public void Configure(
            string id,
            string prompt,
            string noteTitle,
            string noteBody,
            string sideBySideBody = "",
            bool isCampWarning = false,
            bool copySlip = false)
        {
            clueId = id;
            SetPrompt(prompt);
            title = noteTitle;
            body = noteBody;
            rightColumnBody = sideBySideBody;
            marksCampWarning = isCampWarning;
            isOptionalCopySlip = copySlip;
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract) return false;
                if (isOptionalCopySlip)
                {
                    return !copied && RoadBackState.Instance != null && RoadBackState.Instance.SosAcknowledged;
                }
                return true;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();

            if (isOptionalCopySlip)
            {
                copied = true;
                if (state != null) state.MarkWarningCopied();
                if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.InteractChimeClip, 0.55f);
                if (hud != null)
                {
                    hud.OpenNotePanel(title, body);
                }
                return;
            }

            // Keep the camp half in its own clue record until the player compares both pages.
            bool stationLog = clueId == "station_handwriting_reveal" && !string.IsNullOrEmpty(rightColumnBody);
            string shownTitle = stationLog ? "Station Three log" : title;
            string shownBody = stationLog ? rightColumnBody : body;
            if (stationLog && !RoadBackState.IsLastSignalLoop)
                shownBody += "\n\nSpare battery under the boat-ramp tarp.";
            string otherColumn = stationLog || string.IsNullOrEmpty(rightColumnBody) ? null : rightColumnBody;
            if (state != null)
            {
                state.RecordClue(clueId, shownTitle, shownBody, otherColumn);
                if (marksCampWarning) state.MarkCampWarningRead();
            }

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.InteractChimeClip, 0.45f);
            }

            if (hud != null)
            {
                hud.OpenNotePanel(shownTitle, shownBody, otherColumn);
            }
        }
    }
}
