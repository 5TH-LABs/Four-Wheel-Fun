using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>Interaction targets attached to the wreck's moving hull.</summary>
    public sealed class WreckInteraction : RoadBackInteractable
    {
        private WreckAmbience wreck;
        private bool isRadio;
        private Vector3 eyeOffset;
        private Vector3 facingOffset;

        public bool IsRadio => isRadio;
        public Vector3 EyePosition => transform.TransformPoint(eyeOffset);
        public Vector3 Facing => transform.TransformDirection(facingOffset);
        public override bool CanInteract => base.CanInteract && wreck != null && wreck.IsSettled &&
            (!isRadio || !RoadBackState.IsLastSignalLoop);
        public override string Prompt => isRadio
            ? (wreck.CabRadioOn ? "Turn off cab radio" : "Turn on cab radio")
            : "Sit on the bonnet";

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            if (isRadio) wreck.ToggleCabRadio();
            else if (player != null) player.TrySitOnWreck(this);
        }

        internal void StartRadio() => wreck.StartCabRadio();

        internal static void Install(WreckAmbience wreck, BoxCollider hull)
        {
            var body = hull.transform;
            var car = GameObject.Find("Vintage coupe")?.transform;
            // The wreck is the rescue Jeep (its "Hood" marker); the old coupe's bonnet is the fallback.
            var jeepHood = car != null ? car.Find("Wreck Jeep/Hood") : null;
            var hood = car != null ? car.Find("Hood")?.GetComponent<Renderer>() : null;
            Vector3 half = hull.size * 0.5f;
            Vector3 hoodLocal = jeepHood != null ? body.InverseTransformPoint(jeepHood.position)
                : hood != null ? body.InverseTransformPoint(hood.bounds.center)
                : hull.center + new Vector3(0f, half.y * 0.4f, half.z * 0.65f);
            float nose = hoodLocal.z < hull.center.z ? -1f : 1f;
            Vector3 front = hull.center + new Vector3(0f, half.y * 0.32f, (half.z + 0.16f) * nose);
            var seat = Create(wreck, body, "Bonnet seat", front, new Vector3(half.x * 1.75f, 1.15f, 0.24f), false);
            Vector3 eye = hoodLocal + new Vector3(0f, 0.87f, 0.19f * nose);
            seat.eyeOffset = eye - front;
            seat.facingOffset = Vector3.forward * nose;

            // Keep the radio toward the front of the driver's window, clear of the starter prompt.
            Vector3 window = hull.center + new Vector3(-half.x - 0.14f, half.y * 0.61f, half.z * 0.32f * nose);
            Create(wreck, body, "Cab radio switch", window, new Vector3(0.24f, 0.62f, 0.58f), true);
        }

        private static WreckInteraction Create(WreckAmbience wreck, Transform body, string label, Vector3 position, Vector3 size, bool radio)
        {
            var target = new GameObject(label);
            target.transform.SetParent(body, false);
            target.transform.localPosition = position;
            var trigger = target.AddComponent<BoxCollider>();
            trigger.size = size;
            trigger.isTrigger = true;

            var interaction = target.AddComponent<WreckInteraction>();
            interaction.wreck = wreck;
            interaction.isRadio = radio;
            return interaction;
        }
    }
}
