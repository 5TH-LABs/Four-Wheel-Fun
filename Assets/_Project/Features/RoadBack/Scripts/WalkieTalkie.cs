using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>Plays the voice lines one at a time when the story moves on.</summary>
    public class WalkieTalkie : MonoBehaviour
    {
        private readonly Queue<(string speaker, string text)> queue = new Queue<(string, string)>();
        private RoadBackHUD hud;
        private float nextLineTime;

        private void Start()
        {
            hud = FindAnyObjectByType<RoadBackHUD>();
            if (RoadBackState.Instance != null) RoadBackState.Instance.StateChanged += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (RoadBackState.Instance != null) RoadBackState.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(string key)
        {
            if (!RoadBackState.Instance.HasWalkie) return;
            var lines = VoiceLines.For(key, RoadBackState.LoopCount);
            if (lines == null) return;
            foreach (var line in lines) queue.Enqueue((VoiceLines.Speaker(key, RoadBackState.LoopCount), line));
        }

        private void Update()
        {
            if (hud == null || queue.Count == 0 || Time.time < nextLineTime) return;
            var (speaker, text) = queue.Dequeue();
            float duration = 2f + text.Length * 0.055f;
            nextLineTime = Time.time + duration;
            hud.ShowVoice(speaker, text, duration);
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.6f);
        }
    }
}
