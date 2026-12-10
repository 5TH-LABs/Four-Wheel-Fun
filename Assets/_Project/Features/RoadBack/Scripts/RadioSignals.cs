using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Audio behind tunable radio stations. Uses recorded ElevenLabs voice clips under
    /// Resources/RoadBack/Voices when present, falling back to procedural voice shapes so tests
    /// and stripped builds never break.
    /// </summary>
    public static class RadioSignals
    {
        const int Rate = 22050;
        static AudioClip human, perfect, pleading, figures;
        static readonly Dictionary<string, AudioClip> recordedCache = new Dictionary<string, AudioClip>(32);

        static readonly Dictionary<string, string[]> StationClipIds = new Dictionary<string, string[]>
        {
            { "camp-truth", new[] { "vo_wk_truth_01", "vo_wk_truth_02", "vo_wk_truth_03" } },
            { "camp-mimic", new[] { "vo_wk_mimic_01", "vo_wk_mimic_02", "vo_wk_mimic_03" } },
            { "intercept", new[] { "vo_wk_int_01", "vo_wk_int_02", "vo_wk_int_03" } },
            { "figures", new[] { "vo_wk_fig_01", "vo_wk_fig_02", "vo_wk_fig_03" } },
            { "lure", new[] { "vo_wk_lure_01", "vo_wk_lure_02", "vo_wk_lure_03" } },
            { "desk-mimic", new[] { "vo_desk_mimic_01", "vo_desk_mimic_02" } },
            { "rescue", new[] { "vo_desk_rescue_01", "vo_desk_rescue_02" } },
        };

        /// <summary>Returns the recorded spoken line clip for a station & line index, or falls back to procedural audio.</summary>
        public static AudioClip ForLine(RadioStation station, int lineIndex, out bool isRecordedLine)
        {
            isRecordedLine = false;
            if (station == null) return null;
            if (!string.IsNullOrEmpty(station.Id) && StationClipIds.TryGetValue(station.Id, out var ids) && ids.Length > 0)
            {
                string id = ids[Mathf.Clamp(lineIndex, 0, ids.Length - 1)];
                var clip = LoadRecorded(id);
                if (clip != null)
                {
                    isRecordedLine = true;
                    return clip;
                }
            }
            return For(station);
        }

        static AudioClip LoadRecorded(string clipId)
        {
            if (recordedCache.TryGetValue(clipId, out var cached)) return cached;
            var loaded = Resources.Load<AudioClip>(RoadBackVoicePlayer.ResourcePrefix + clipId);
            recordedCache[clipId] = loaded;
            return loaded;
        }

        public static AudioClip For(RadioStation station)
        {
            if (station == null) return null;
            switch (station.Kind)
            {
                case StationKind.Mimic: return perfect ? perfect : perfect = Voice("Mimic voice", 132f, 0f, 3);
                case StationKind.Lure: return pleading ? pleading : pleading = Voice("Pleading voice", 205f, 0f, 5);
                case StationKind.Clue when station.Id == "figures": return figures ? figures : figures = Pips();
                default: return human ? human : human = Voice("Human voice", 118f, 1f, 11);
            }
        }

        // Syllables of a buzzy tone with two vowel-like resonances. Fallback when no recorded voice is present.
        static AudioClip Voice(string name, float pitch, float jitter, int seed)
        {
            var random = new System.Random(seed);
            var data = new float[Rate * 4];
            int at = 0;
            while (at < data.Length)
            {
                float wander = 1f + jitter * ((float)random.NextDouble() - 0.5f);
                int length = Mathf.Min((int)(Rate * 0.17f * wander), data.Length - at);
                int gap = (int)(Rate * 0.07f * wander * (jitter > 0f && random.Next(6) == 0 ? 4f : 1f));
                float note = pitch * (1f + 0.12f * jitter * ((float)random.NextDouble() - 0.5f));
                float vowel = 500f + random.Next(5) * 130f;
                for (int i = 0; i < length; i++)
                {
                    float t = (at + i) / (float)Rate;
                    float sum = 0f;
                    for (int h = 1; h <= 12; h++)
                    {
                        float f = note * h;
                        float weight = 1f / (1f + Mathf.Abs(f - vowel) / 120f) + 0.5f / (1f + Mathf.Abs(f - vowel * 2.3f) / 160f);
                        sum += Mathf.Sin(2f * Mathf.PI * f * t) * weight;
                    }
                    data[at + i] = sum * 0.09f * Mathf.Sin(Mathf.PI * i / length);
                }
                at += length + gap;
            }
            return Clip(name, data);
        }

        // Two beeps, a pause, five beeps: the figures being read out.
        static AudioClip Pips()
        {
            var data = new float[Rate * 4];
            int beep = (int)(Rate * 0.1f);
            for (int n = 0; n < 7; n++)
            {
                int start = (int)(Rate * (0.2f + n * 0.25f + (n >= 2 ? 0.6f : 0f)));
                for (int i = 0; i < beep && start + i < data.Length; i++)
                    data[start + i] = Mathf.Sin(2f * Mathf.PI * 880f * i / Rate) * 0.3f * Mathf.Sin(Mathf.PI * i / beep);
            }
            return Clip("Figures", data);
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
