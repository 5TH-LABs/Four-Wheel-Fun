using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Wedge beside the wind gate hinge at (111,5,62) — E locks the swinging gate open permanently.
    /// </summary>
    public class WindGateWedgeInteractable : RoadBackInteractable
    {
        [SerializeField] private WindGateController gate;
        [SerializeField] private GameObject placedWedgeVisual;

        private bool used;

        public void Configure(WindGateController controller, GameObject placedVisual)
        {
            gate = controller;
            placedWedgeVisual = placedVisual;
            SetPrompt("Wedge the wind gate open");
            if (placedWedgeVisual != null) placedWedgeVisual.SetActive(false);
        }

        public override bool CanInteract => base.CanInteract && !used;

        public override void Interact(RoadBackPlayerController player)
        {
            if (used) return;
            used = true;

            if (gate != null) gate.LockOpenWithWedge();
            if (placedWedgeVisual != null) placedWedgeVisual.SetActive(true);

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.65f, 16f, 0.9f);
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("Gate locked open with the wedge.");

            // Hide the loose pickup wedge beside the wall
            var mesh = GetComponent<Renderer>();
            if (mesh != null) mesh.enabled = false;
        }
    }
}
