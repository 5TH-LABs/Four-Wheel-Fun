using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Roadside rescue truck at (171,2,40), interactable at (174,2,38).
    /// Idles with headlights guiding the final descent; pressing E finishes the run.
    /// </summary>
    public class RescueTruckInteractable : RoadBackInteractable
    {
        [SerializeField] private AudioSource idleAudioSource;

        private bool idleStarted;

        public void Configure(AudioSource idleAudio)
        {
            idleAudioSource = idleAudio;
            SetPrompt("Board Rescue Truck");
        }

        private void Update()
        {
            if (!idleStarted && idleAudioSource != null && RoadBackAudio.Instance != null)
            {
                idleStarted = true;
                idleAudioSource.clip = RoadBackAudio.Instance.TruckIdleLoop;
                idleAudioSource.loop = true;
                idleAudioSource.volume = 0.65f;
                idleAudioSource.Play();
            }
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract) return false;
                var state = RoadBackState.Instance;
                return state != null && state.SosAcknowledged && !state.EndingPlayed;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (state == null || !state.TriggerEnding()) return;

            if (idleAudioSource != null) idleAudioSource.Stop();
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.CabTuneClip, 0.55f);
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.TruckAccelerateClip, 0.72f);
            }
            state.AddCaption("Cab radio  ·  \"Station Three, anyone copy? My coupe went off the road—\" [the three-note tune echoes as the truck pulls away]", 6.2f);
        }
    }
}
