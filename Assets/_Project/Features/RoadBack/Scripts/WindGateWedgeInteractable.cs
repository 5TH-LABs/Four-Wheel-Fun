using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Wedge beside the wind gate hinge at (111,5,62) — E locks the swinging gate open permanently.
    /// Shows a subtle slot outline at the hinge so the player can spot where the timber wedge fits.
    /// </summary>
    public class WindGateWedgeInteractable : RoadBackInteractable
    {
        [SerializeField] private WindGateController gate;
        [SerializeField] private GameObject placedWedgeVisual;

        private bool used;
        private GameObject slotMarker;

        public void Configure(WindGateController controller, GameObject placedVisual)
        {
            gate = controller;
            placedWedgeVisual = placedVisual;
            SetPrompt("Wedge the wind gate open");
            if (placedWedgeVisual != null) placedWedgeVisual.SetActive(false);
        }

        private void Start()
        {
            if (placedWedgeVisual != null && !used)
            {
                BuildSubtleSlotMarker();
            }
        }

        private void BuildSubtleSlotMarker()
        {
            slotMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slotMarker.name = "WedgeSlotGuide";
            var col = slotMarker.GetComponent<Collider>();
            if (col != null) Destroy(col);
            slotMarker.transform.SetPositionAndRotation(
                placedWedgeVisual.transform.position + Vector3.up * 0.03f,
                placedWedgeVisual.transform.rotation);
            slotMarker.transform.localScale = new Vector3(0.32f, 0.035f, 0.14f);
            var mr = slotMarker.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.68f, 0.56f, 0.34f, 1f);
                    mat.SetColor("_EmissionColor", new Color(0.24f, 0.18f, 0.08f, 1f));
                    mat.EnableKeyword("_EMISSION");
                    mr.sharedMaterial = mat;
                }
            }
        }

        public override bool CanInteract => base.CanInteract && !used;

        public override void Interact(RoadBackPlayerController player)
        {
            if (used) return;
            used = true;

            if (slotMarker != null) slotMarker.SetActive(false);
            if (gate != null) gate.LockOpenWithWedge();
            if (placedWedgeVisual != null) placedWedgeVisual.SetActive(true);

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.65f, 16f, 0.9f);
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("Gate locked open with the timber wedge.");

            // Hide ALL renderers (including child Blender wedge mesh!) on the loose pickup wedge
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
        }
    }
}
