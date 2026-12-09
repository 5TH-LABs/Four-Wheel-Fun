using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Marks a clickable 3D sub-part inside RoadBack3DWorkbench (breaker toggle, padlock dial,
    /// battery clamp, hex bolt, radio PTT mic, etc.) for direct mouse raycast interaction.
    /// </summary>
    public sealed class RoadBackWorkbenchPart : MonoBehaviour
    {
        public string PartId { get; private set; }
        public int Index { get; private set; }
        public string HoverHint { get; private set; }
        public Renderer HighlightRenderer { get; private set; }

        public void Configure(string partId, int index, string hoverHint, Renderer highlightRenderer = null)
        {
            PartId = partId;
            Index = index;
            HoverHint = hoverHint;
            HighlightRenderer = highlightRenderer != null ? highlightRenderer : GetComponentInChildren<Renderer>();
        }
    }
}
