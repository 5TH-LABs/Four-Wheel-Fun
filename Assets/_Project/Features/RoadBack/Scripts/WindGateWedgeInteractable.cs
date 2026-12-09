using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Weathered 3D HeavyTimberWedge beside the wind gate hinge at (111,5,62).
    /// Displays a subtle 3D wedge placement ghost beneath the hinge sill during the safe OpenHold window,
    /// drives the oak wedge physically into the sill when placed, and tumbles/clangs if fumbled mid-slam.
    /// </summary>
    public class WindGateWedgeInteractable : RoadBackInteractable
    {
        [SerializeField] private WindGateController gate;
        [SerializeField] private GameObject placedWedgeVisual;

        private bool used;
        private GameObject slotMarker;
        private Renderer[] slotRenderers;
        private Transform looseWedge3D;
        private Transform placedWedge3D;
        private Vector3 placedTargetLocalPos;
        private float jamInLerp = 1f;
        private float fumbleBounceTimer;
        private Vector3 looseBaseLocalPos;
        private Quaternion looseBaseLocalRot;

        public void Configure(WindGateController controller, GameObject placedVisual)
        {
            gate = controller;
            placedWedgeVisual = placedVisual;
            SetPrompt("Wedge the wind gate open");
            if (placedWedgeVisual != null) placedWedgeVisual.SetActive(false);
        }

        private void Start()
        {
            Mount3DWedgeModels();
            if (placedWedgeVisual != null && !used)
            {
                BuildSubtleSlotMarker();
            }
        }

        private void Mount3DWedgeModels()
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("HeavyTimberWedge");
            if (prefab == null) return;

            // Replace plain loose pickup wedge geometry with weathered HeavyTimberWedge.fbx
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var loose = Instantiate(prefab, transform);
            loose.name = "HeavyTimberWedge_Loose3D";
            RoadBackPropVisuals.ApplyPbrMaterials(loose);
            loose.transform.localPosition = Vector3.zero;
            loose.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            loose.transform.localScale = Vector3.one * 1.55f;
            looseWedge3D = loose.transform;
            looseBaseLocalPos = looseWedge3D.localPosition;
            looseBaseLocalRot = looseWedge3D.localRotation;

            // Upgrade placed wedge visual under the hinge sill
            if (placedWedgeVisual != null)
            {
                foreach (var r in placedWedgeVisual.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                var placed = Instantiate(prefab, placedWedgeVisual.transform);
                placed.name = "HeavyTimberWedge_Placed3D";
                RoadBackPropVisuals.ApplyPbrMaterials(placed);
                placed.transform.localPosition = Vector3.zero;
                placed.transform.localRotation = Quaternion.identity;
                placed.transform.localScale = Vector3.one * 1.65f;
                placedWedge3D = placed.transform;
                placedTargetLocalPos = placedWedge3D.localPosition;
            }
        }

        private void BuildSubtleSlotMarker()
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("HeavyTimberWedge");
            if (prefab != null)
            {
                slotMarker = Instantiate(prefab);
                slotMarker.name = "WedgeSlotGuide3D";
                slotMarker.transform.SetPositionAndRotation(
                    placedWedgeVisual.transform.position + Vector3.up * 0.02f,
                    placedWedgeVisual.transform.rotation);
                slotMarker.transform.localScale = Vector3.one * 1.68f;
            }
            else
            {
                slotMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slotMarker.name = "WedgeSlotGuide";
                var col = slotMarker.GetComponent<Collider>();
                if (col != null) Destroy(col);
                slotMarker.transform.SetPositionAndRotation(
                    placedWedgeVisual.transform.position + Vector3.up * 0.03f,
                    placedWedgeVisual.transform.rotation);
                slotMarker.transform.localScale = new Vector3(0.32f, 0.035f, 0.14f);
            }

            slotRenderers = slotMarker.GetComponentsInChildren<Renderer>(true);
            var ghostMat = RoadBackPropVisuals.GetEmissiveMaterial(
                "WedgeSlotGhost",
                new Color(0.85f, 0.65f, 0.28f),
                new Color(0.75f, 0.52f, 0.14f) * 1.1f,
                0.35f);
            for (int i = 0; i < slotRenderers.Length; i++)
            {
                slotRenderers[i].sharedMaterial = ghostMat;
            }
        }

        public override bool CanInteract => base.CanInteract && !used;

        public bool IsSafeWindow => gate == null || gate.Phase == WindGatePhase.OpenHold || gate.Phase == WindGatePhase.Opening;

        public override string Prompt => IsSafeWindow
            ? "Jam 3D timber wedge under hinge [OPEN WINDOW]"
            : "Wind gate rattling/moving — wait for open window!";

        public override void Interact(RoadBackPlayerController player)
        {
            if (used) return;
            if (!IsSafeWindow)
            {
                fumbleBounceTimer = 0.55f;
                RoadBackPropVisuals.SpawnSparks(transform.position + Vector3.up * 0.08f, new Color(0.88f, 0.72f, 0.36f), 14, 2.2f, 0.012f);
                if (RoadBackAudio.Instance != null)
                {
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateSlamClip, transform.position, 0.78f, 20f, 1.1f);
                }
                RoadBackState.Instance?.EmitNoise(transform.position, 16f, "Wind gate wedge fumble");
                RoadBackState.Instance?.AddCaption("[The slamming gate knocks the timber wedge back — wait for it to swing open!]", 2.8f);
                var warnHud = FindAnyObjectByType<RoadBackHUD>();
                if (warnHud != null) warnHud.ShowToast("Wait for the open hold window to jam the wedge!", 2.4f);
                if (gate != null && gate.Phase == WindGatePhase.Slamming && player != null)
                {
                    gate.OnPlayerStruck(player);
                }
                return;
            }

            used = true;
            jamInLerp = 0f;

            if (slotMarker != null) slotMarker.SetActive(false);
            if (gate != null) gate.LockOpenWithWedge();
            if (placedWedgeVisual != null)
            {
                placedWedgeVisual.SetActive(true);
                RoadBackPropVisuals.SpawnSparks(placedWedgeVisual.transform.position + Vector3.up * 0.04f, new Color(0.65f, 0.52f, 0.34f), 14, 1.4f, 0.014f);
            }

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.65f, 16f, 0.9f);
            }

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null) hud.ShowToast("Timber wedge driven firmly under the gate hinge.");

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
        }

        private void Update()
        {
            if (slotMarker != null && !used)
            {
                bool safe = IsSafeWindow;
                if (slotMarker.activeSelf != safe) slotMarker.SetActive(safe);
                if (safe && slotRenderers != null)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 5.5f);
                    Color baseC = new Color(0.88f, 0.68f, 0.30f);
                    Color emitC = new Color(0.95f, 0.62f, 0.16f) * (1.25f * pulse);
                    for (int i = 0; i < slotRenderers.Length; i++)
                        RoadBackPropVisuals.SetRendererGlow(slotRenderers[i], baseC, emitC);
                }
            }

            if (fumbleBounceTimer > 0f && looseWedge3D != null && !used)
            {
                fumbleBounceTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(fumbleBounceTimer / 0.55f);
                float arc = Mathf.Sin(t * Mathf.PI) * 0.18f;
                looseWedge3D.localPosition = looseBaseLocalPos + new Vector3(0f, arc, -arc * 0.5f);
                looseWedge3D.localRotation = looseBaseLocalRot * Quaternion.Euler(t * 360f, t * 180f, 0f);
                if (fumbleBounceTimer <= 0f)
                {
                    looseWedge3D.localPosition = looseBaseLocalPos;
                    looseWedge3D.localRotation = looseBaseLocalRot;
                }
            }

            if (used && jamInLerp < 1f && placedWedge3D != null)
            {
                jamInLerp = Mathf.MoveTowards(jamInLerp, 1f, Time.deltaTime * 6.5f);
                float ease = 1f - (1f - jamInLerp) * (1f - jamInLerp);
                placedWedge3D.localPosition = placedTargetLocalPos + new Vector3(0f, 0f, Mathf.Lerp(-0.22f, 0f, ease));
            }
        }
    }
}
