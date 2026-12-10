using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Procedural audio behind tunable radio stations.
    /// Real stations carry warm, irregular jittering cadence (plus telemetry pips for the rescue figures)
    /// that breaks up through storm static; Mimic and Lure stations transmit an eerily clean,
    /// zero-jitter synthetic carrier tone with no static crackle.
    /// </summary>
    public static class RadioSignals
    {
        const int Rate = 22050;
        static AudioClip human, perfect, pleading, figures;

        /// <summary>Returns the procedural transmission clip for a station (no external TTS clips).</summary>
        public static AudioClip ForLine(RadioStation station, int lineIndex, out bool isRecordedLine)
        {
            isRecordedLine = false;
            return For(station);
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
