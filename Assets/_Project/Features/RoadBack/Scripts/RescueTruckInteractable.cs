using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Roadside rescue truck at (171,2,40), interactable at (174,2,38).
    /// Idles with headlights guiding the final descent; pressing E starts the drive down.
    /// </summary>
    public class RescueTruckInteractable : RoadBackInteractable
    {
        [SerializeField] private AudioSource idleAudioSource;

        private bool idleStarted;

        public void Configure(AudioSource idleAudio)
        {
            idleAudioSource = idleAudio;
            SetPrompt("Step outside");
        }

        private void Update()
        {
            if (!idleStarted && idleAudioSource != null && RoadBackAudio.Instance != null)
            {
                idleStarted = true;
                idleAudioSource.clip = RoadBackAudio.Instance.TruckIdleLoop;
                idleAudioSource.loop = true;
                idleAudioSource.volume = 0.65f * RoadBackGraphicsSettings.CurrentSfxVolume;
                idleAudioSource.Play();
            }
            else if (idleStarted && idleAudioSource != null)
            {
                idleAudioSource.volume = 0.65f * RoadBackGraphicsSettings.CurrentSfxVolume;
            }
        }

        public override bool CanInteract
        {
            get
            {
                if (!base.CanInteract) return false;
                var state = RoadBackState.Instance;
                return state != null && state.BeaconActivated && !state.EndingPlayed && !state.JeepDriving;
            }
        }

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (state == null || state.JeepDriving) return;
            // The Jeep drive ends the loop itself. Without one in the scene, end at once.
            if (!state.RequestJeepDrive() && !state.TriggerEnding()) return;

            if (idleAudioSource != null) idleAudioSource.Stop();
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.CabTuneClip, 0.55f);
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.TruckAccelerateClip, 0.72f);
            }
            state.AddCaption("Cab radio  ·  \"...steering for the light on the cliffs...\" [The Jeep pulls away. Headlights swing over the sea below the curve.]", 6.2f);
        }
    }
}
