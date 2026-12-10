using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Diegetic one-way Forestry Service Logging Boom Gate blocking early on-foot forest/Jeep-track
    /// bypasses around Camp (Puzzle 1) and the Ravine Butcher during Loop 1.
    /// Automatically unlatches and swings smoothly open once the player secures the Radio Room /
    /// takes the Station Battery (or immediately in Loop 2), leaving the track clear for carrying
    /// the battery down and for the Jeep drive!
    /// </summary>
    public sealed class ForestTrackGateController : RoadBackInteractable
    {
        [SerializeField] private Transform boomArmPivot;
        [SerializeField] private Collider blockingCollider;
        [SerializeField] private Light beaconLight;

        private bool isOpen;
        private float openLerp;

        public bool IsOpen => isOpen;

        public void Configure(Transform armPivot, Collider blocker, Light beacon)
        {
            boomArmPivot = armPivot;
            blockingCollider = blocker;
            beaconLight = beacon;
            SetPrompt("Check padlocked logging gate");
        }

        public override bool CanInteract => base.CanInteract && !isOpen;
        public override string Prompt => "Check padlocked logging gate";

        private bool ShouldBeOpen(RoadBackState state)
        {
            if (RoadBackState.IsLastSignalLoop) return true;
            if (state == null) return false;
            return state.RadioRoomLatched
                || state.JeepParts >= JeepPartsStage.BatteryCarried
                || state.JeepDriving;
        }

        private void Start()
        {
            if (ShouldBeOpen(RoadBackState.Instance))
            {
                isOpen = true;
                openLerp = 1f;
                ApplyArmState(1f);
                if (blockingCollider != null) blockingCollider.enabled = false;
                if (beaconLight != null) beaconLight.color = new Color(0.28f, 0.90f, 0.45f);
            }
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (!isOpen && ShouldBeOpen(state))
            {
                isOpen = true;
                if (blockingCollider != null) blockingCollider.enabled = false;
                if (beaconLight != null) beaconLight.color = new Color(0.28f, 0.90f, 0.45f);
            }

            if (isOpen && openLerp < 1f)
            {
                openLerp = Mathf.MoveTowards(openLerp, 1f, Time.deltaTime * 1.8f);
                ApplyArmState(openLerp);
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            if (isOpen) return;
            if (RoadBackAudio.Instance != null)
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.48f, 12f, 0.72f);

            var voice = RoadBackVoicePlayer.Instance;
            if (voice != null)
            {
                voice.EnqueueDialogue("vo_track_gate_locked", "YOU",
                    "Padlocked logging barrier. Bolted from the station side. Have to take the forestry yard route.",
                    DialogueAudioTone.PlayerThought, cooldownSeconds: 6f);
            }
            else
            {
                RoadBackState.Instance?.AddCaption("[Padlocked logging barrier. Bolted from the station side.]", 3.2f);
            }
        }

        private void ApplyArmState(float t)
        {
            if (boomArmPivot != null)
                boomArmPivot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -76f, Mathf.SmoothStep(0f, 1f, t)), 0f, 0f);
        }
    }
}
