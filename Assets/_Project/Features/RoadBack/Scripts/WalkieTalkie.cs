using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Plays the tower and beacon voice lines one at a time, once the player carries the field-kit handset.
    /// Routes through RoadBackVoicePlayer so handset and Coast Guard lines never overlap with each other
    /// or with the player's own spoken Mayday.
    /// </summary>
    public class WalkieTalkie : MonoBehaviour
    {
        private readonly Queue<(string speaker, string text)> fallbackQueue = new Queue<(string, string)>();
        private RoadBackHUD hud;
        private RoadBackFieldKit kit;
        private float nextLineTime;

        private void Start()
        {
            hud = FindAnyObjectByType<RoadBackHUD>();
            kit = FindAnyObjectByType<RoadBackFieldKit>();
            if (RoadBackState.Instance != null) RoadBackState.Instance.StateChanged += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (RoadBackState.Instance != null) RoadBackState.Instance.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(string key)
        {
            if (kit != null && !kit.HasHandset) return;
            bool lastSignal = RoadBackState.RescueLoopCompleted;
            var lines = VoiceLines.For(key, RoadBackState.LoopCount, lastSignal);
            if (lines == null) return;
            var clipIds = VoiceLines.ClipIdsFor(key, RoadBackState.LoopCount, lastSignal);
            string speaker = VoiceLines.Speaker(key, RoadBackState.LoopCount, lastSignal);
            var voicePlayer = RoadBackVoicePlayer.Instance;

            for (int i = 0; i < lines.Length; i++)
            {
                string clipId = clipIds != null && i < clipIds.Length ? clipIds[i] : null;
                if (voicePlayer != null && !string.IsNullOrEmpty(clipId))
                    voicePlayer.EnqueueVoiceBanner(clipId, speaker, lines[i], playRadioClicks: true);
                else
                    fallbackQueue.Enqueue((speaker, lines[i]));
            }
        }

        /// <summary>True when no handset or queued voice line is showing or waiting.</summary>
        public bool IsIdle => fallbackQueue.Count == 0 && Time.time >= nextLineTime &&
            (RoadBackVoicePlayer.Instance == null || !RoadBackVoicePlayer.Instance.HasPendingOrActive);

        private void Update()
        {
            if (hud == null || fallbackQueue.Count == 0 || Time.time < nextLineTime) return;
            if (RoadBackVoicePlayer.IsAnyVoicePlaying) return;
            var (speaker, text) = fallbackQueue.Dequeue();
            float duration = 2f + text.Length * 0.055f;
            nextLineTime = Time.time + duration;
            hud.ShowVoice(speaker, text, duration);
            if (RoadBackAudio.Instance != null) RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.6f);
        }
    }
}
