using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>Surf breaking on the shore cove: loops the generated water rumble as a 3D sound at the waterline.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class ShoreSurfAudio : MonoBehaviour
    {
        [SerializeField] private float volume = 0.75f;
        private AudioSource source;

        private void Start()
        {
            source = GetComponent<AudioSource>();
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4f;
            source.maxDistance = 40f;
            source.volume = volume;
            source.pitch = 0.8f;
        }

        private void Update()
        {
            // Audio only after the first input (WebGL): wait until the run has started and the clip exists.
            if (RoadBackState.Instance != null && RoadBackState.Instance.IsInStartFlow) return;
            float duck = RoadBackAudio.Instance != null ? RoadBackAudio.Instance.WreckEffectsGain : 1f;
            if (source.isPlaying)
            {
                source.volume = volume * duck * RoadBackGraphicsSettings.CurrentSfxVolume;
                return;
            }
            if (RoadBackAudio.Instance == null || RoadBackAudio.Instance.WaterRumbleLoop == null) return;
            source.clip = RoadBackAudio.Instance.WaterRumbleLoop;
            source.volume = volume * duck * RoadBackGraphicsSettings.CurrentSfxVolume;
            source.Play();
        }
    }
}
