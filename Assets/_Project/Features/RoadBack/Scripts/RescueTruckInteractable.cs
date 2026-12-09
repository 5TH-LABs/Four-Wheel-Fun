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
        [SerializeField] private JeepLeg leg = JeepLeg.Down;

        private bool idleStarted;

        public void Configure(AudioSource idleAudio, JeepLeg driveLeg = JeepLeg.Down)
        {
            idleAudioSource = idleAudio;
            leg = driveLeg;
            SetPrompt(leg == JeepLeg.Up ? "Drive up to the station" : "Drive down to the shore");
        }

        public override string Prompt => leg == JeepLeg.Up ? "Drive up to the station" : "Drive down to the shore";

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

        public override bool CanInteract => base.CanInteract && RoadBackState.Instance != null &&
            RoadBackState.Instance.CanDriveJeep(leg);

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            if (state == null || !state.CanDriveJeep(leg) || !state.RequestJeepDrive()) return;

            if (idleAudioSource != null) idleAudioSource.Stop();
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.CabTuneClip, 0.55f);
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.TruckAccelerateClip, 0.72f);
            }
        }
    }
}
