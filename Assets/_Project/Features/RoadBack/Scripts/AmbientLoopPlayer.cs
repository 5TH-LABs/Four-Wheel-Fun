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
        private bool proximityCaptionShown;
        private RoadBackPlayerController cachedPlayer;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (!started && RoadBackAudio.Instance != null && source != null)
            {
                started = true;
                source.clip = RoadBackAudio.Instance.WaterRumbleLoop;
                source.loop = true;
                source.volume = volume;
                source.Play();
            }

            if (!proximityCaptionShown && RoadBackState.Instance != null)
            {
                if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
                if (cachedPlayer != null && Vector3.Distance(cachedPlayer.transform.position, transform.position) <= 8.5f)
                {
                    proximityCaptionShown = true;
                    RoadBackState.Instance.AddCaption("[Rushing runoff water rumbles across the collapsed bank]", 3.4f);
                }
            }
        }
    }
}
