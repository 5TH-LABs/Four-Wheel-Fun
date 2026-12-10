using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// Thin diegetic HUD bridge for RoadBack3DWorkbench.
    /// All flat UI modal panels, timing sliders, and progress bars have been replaced by live,
    /// tactile, weathered PBR 3D props right in front of the player's camera; this component only
    /// renders a minimal translucent single-line bottom cue strip while inspecting a 3D mechanism.
    /// </summary>
    public sealed class RoadBackMiniGameOverlay : MonoBehaviour
    {
        private RoadBack3DWorkbench workbench;
        private VisualElement cueStrip;
        private VisualElement bottomLeftBar;
        private VisualElement captionBand;
        private VisualElement voiceBand;
        private Label primaryLabel;
        private Label statusLabel;
        private Label hoverLabel;
        private bool hudShiftedForWorkbench;

        public bool IsOpen => workbench != null && workbench.IsOpen;
        public RoadBack3DWorkbench Workbench => workbench;

        public void Bind(VisualElement rootElement, VisualElement hudElement)
        {
            workbench = GetComponent<RoadBack3DWorkbench>();
            if (workbench == null) workbench = gameObject.AddComponent<RoadBack3DWorkbench>();
            bottomLeftBar = hudElement?.Q(className: "bottom-left");
            captionBand = hudElement?.Q(className: "caption-band");
            voiceBand = hudElement?.Q(className: "voice-band");
            BuildMinimalCueBar(rootElement);
        }

        private void BuildMinimalCueBar(VisualElement parent)
        {
            if (parent == null) return;

            cueStrip = new VisualElement { name = "workbench-cue-bar", pickingMode = PickingMode.Ignore };
            cueStrip.style.position = Position.Absolute;
            cueStrip.style.left = 24;
            cueStrip.style.right = 24;
            cueStrip.style.bottom = 18;
            cueStrip.style.flexDirection = FlexDirection.Row;
            cueStrip.style.alignItems = Align.Center;
            cueStrip.style.justifyContent = Justify.SpaceBetween;
            cueStrip.style.paddingLeft = 18;
            cueStrip.style.paddingRight = 18;
            cueStrip.style.paddingTop = 10;
            cueStrip.style.paddingBottom = 10;
            cueStrip.style.backgroundColor = new Color(0.03f, 0.04f, 0.05f, 0.88f);
            cueStrip.style.borderTopWidth = 1;
            cueStrip.style.borderBottomWidth = 1;
            cueStrip.style.borderLeftWidth = 1;
            cueStrip.style.borderRightWidth = 1;
            Color rim = new Color(0.76f, 0.56f, 0.28f, 0.45f);
            cueStrip.style.borderTopColor = rim;
            cueStrip.style.borderBottomColor = rim;
            cueStrip.style.borderLeftColor = rim;
            cueStrip.style.borderRightColor = rim;
            cueStrip.style.display = DisplayStyle.None;

            var textCol = new VisualElement { pickingMode = PickingMode.Ignore };
            textCol.style.flexShrink = 1;

            primaryLabel = new Label { name = "wb-primary", pickingMode = PickingMode.Ignore };
            primaryLabel.AddToClassList("eyebrow");
            primaryLabel.style.marginBottom = 2;
            textCol.Add(primaryLabel);

            statusLabel = new Label { name = "wb-status", pickingMode = PickingMode.Ignore };
            statusLabel.AddToClassList("body");
            statusLabel.style.marginBottom = 0;
            textCol.Add(statusLabel);

            hoverLabel = new Label { name = "wb-hover", pickingMode = PickingMode.Ignore };
            hoverLabel.AddToClassList("eyebrow");
            hoverLabel.style.color = new Color(0.95f, 0.76f, 0.36f, 1f);
            hoverLabel.style.marginTop = 2;
            textCol.Add(hoverLabel);

            cueStrip.Add(textCol);

            var backBtn = new Button(Close) { name = "wb-close", text = "Step back  [Esc]" };
            backBtn.AddToClassList("button");
            backBtn.AddToClassList("small");
            backBtn.style.marginLeft = 16;
            cueStrip.Add(backBtn);

            parent.Add(cueStrip);
        }

        public void OpenCratePuzzle(CampCrateInteractable crate) => workbench?.OpenCrate(crate);
        public void OpenGeneratorBreakerPanel(GeneratorPanelController panel) => workbench?.OpenGenerator(panel);
        public void OpenDispatchRadio(RadioDeskInteractable desk) => workbench?.OpenDispatchRadio(desk);
        public void OpenTornNoteMatch(Action onMatched) => workbench?.OpenTornNoteMatch(onMatched);
        public void OpenJeepBatteryWiring(Vector3 worldPos, Action onComplete) => workbench?.OpenJeepBattery(worldPos, onComplete);
        public void OpenJeepRadioBolts(Vector3 worldPos, Action onComplete) => workbench?.OpenJeepRadioBolts(worldPos, onComplete);

        public void Close()
        {
            workbench?.Close();
            if (cueStrip != null) cueStrip.style.display = DisplayStyle.None;
            ApplyHudClearance(false);
        }

        private void OnDestroy()
        {
            ApplyHudClearance(false);
        }

        private void ApplyHudClearance(bool open)
        {
            if (hudShiftedForWorkbench == open) return;
            hudShiftedForWorkbench = open;

            if (bottomLeftBar != null)
                bottomLeftBar.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;

            if (captionBand != null)
                captionBand.style.bottom = open ? new StyleLength(118f) : StyleKeyword.Null;

            if (voiceBand != null)
                voiceBand.style.bottom = open ? new StyleLength(272f) : StyleKeyword.Null;
        }

        private void Update()
        {
            if (cueStrip == null || workbench == null) return;
            bool open = workbench.IsOpen;
            cueStrip.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            ApplyHudClearance(open);
            if (!open) return;

            if (primaryLabel != null) primaryLabel.text = workbench.PrimaryHint;
            if (statusLabel != null)
            {
                bool hasStatus = !string.IsNullOrEmpty(workbench.StatusHint);
                statusLabel.style.display = hasStatus ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasStatus) statusLabel.text = workbench.StatusHint;
            }
            if (hoverLabel != null)
            {
                bool hasHover = !string.IsNullOrEmpty(workbench.HoverHint);
                hoverLabel.style.display = hasHover ? DisplayStyle.Flex : DisplayStyle.None;
                if (hasHover) hoverLabel.text = "▶ " + workbench.HoverHint;
            }
        }
    }
}
