using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Optional hanging tin tag at the cable shed entrance (99.5,5,68.6).
    /// Brushing it rings a 10m sound event (multiplied by heavy rain).
    /// Pressing E ties it against the post permanently.
    /// </summary>
    public class HangingTinTag : RoadBackInteractable
    {
        [SerializeField] private Transform swingPivot;
        [SerializeField] private float bumpNoiseRadius = 10f;
        [SerializeField] private float settleCooldown = 3.5f;

        private bool tiedOff;
        private float swingEnergy;
        private float cooldownTimer;
        private float phase;

        private void Start() => DelayedShedBell.Install(this);

        public bool IsTiedOff => tiedOff;

        public void Configure(Transform pivot)
        {
            swingPivot = pivot;
            SetPrompt("Tie tin tag against post");
        }

        public override bool CanInteract => base.CanInteract && !tiedOff;

        public override void Interact(RoadBackPlayerController player)
        {
            if (tiedOff) return;
            tiedOff = true;
            swingEnergy = 0f;

            if (swingPivot != null)
            {
                swingPivot.localRotation = Quaternion.Euler(0f, 0f, 38f);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.MarkTinTagTied();
                RoadBackState.Instance.AddCaption("[Tin tag secured silently]");
            }

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.InteractChimeClip, transform.position, 0.35f, 10f, 0.9f);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (tiedOff || cooldownTimer > 0f) return;
            if (other.GetComponentInParent<RoadBackPlayerController>() == null) return;

            RingTag();
        }

        public void RingTag()
        {
            if (tiedOff || cooldownTimer > 0f) return;
            cooldownTimer = settleCooldown;
            swingEnergy = 1f;

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.78f, 22f);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.EmitNoise(transform.position, bumpNoiseRadius, "Hanging tin tag");
                RoadBackState.Instance.AddCaption("[Tin tag rattles loudly at the shed door]");
            }
        }

        private void Update()
        {
            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            if (tiedOff || swingPivot == null) return;

            phase += Time.deltaTime * (swingEnergy > 0.05f ? 8.5f : 2.1f);
            swingEnergy = Mathf.MoveTowards(swingEnergy, 0f, Time.deltaTime * 0.32f);
            float angle = Mathf.Sin(phase) * Mathf.Lerp(5f, 34f, swingEnergy);
            swingPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
