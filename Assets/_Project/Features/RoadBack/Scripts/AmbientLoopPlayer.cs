using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Plays the procedural water rumble loop at the runoff once RoadBackAudio is ready.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AmbientLoopPlayer : MonoBehaviour
    {
        [SerializeField] private float volume = 0.55f;

        private AudioSource source;
        private bool started;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (started || RoadBackAudio.Instance == null || source == null) return;
            started = true;
            source.clip = RoadBackAudio.Instance.WaterRumbleLoop;
            source.loop = true;
            source.volume = volume;
            source.Play();
        }
    }
}
