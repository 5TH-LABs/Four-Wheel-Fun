using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    public enum StationKind { Clue, Mimic, Lure, Intercept, Rescue }

    /// <summary>Where the story is, so stations can come on and off the air.</summary>
    public struct RadioProgress
    {
        public bool FuseCollected, CableCollected, SosAcknowledged;

        public static RadioProgress From(RoadBackState state) => !state ? default : new RadioProgress
        {
            FuseCollected = state.FuseCollected,
            CableCollected = state.CableCollected,
            SosAcknowledged = state.SosAcknowledged
        };
    }

    public sealed class RadioStation
    {
        public string Id;
        public float Frequency;              // MHz
        public StationKind Kind;
        public float Drift;                  // MHz the carrier wanders either side
        public string[] Lines;
        public System.Predicate<RadioProgress> OnAir;

        /// <summary>The one rule the player learns: nothing on this island is clean. A clean voice is a mimic.</summary>
        public bool Clean => Kind == StationKind.Mimic || Kind == StationKind.Lure;

        public float CentreAt(float time)
        {
            if (Drift <= 0f) return Frequency;
            float a = time * (Mathf.PI * 2f / RadioBand.DriftPeriod);
            // Gusty double-harmonic drift: 0 at t=0, full peak at t=0.25*DriftPeriod, unpredictable surges in between.
            return Frequency + Drift * (0.70f * Mathf.Sin(a) + 0.30f * Mathf.Sin(a * 5f));
        }

        public bool IsOnAir(RadioProgress progress) => OnAir == null || OnAir(progress);
    }

    /// <summary>A stretch of dial with stations on it. Pure logic, shared by the walkie-talkie and the desk.</summary>
    public sealed class RadioBand
    {
        public const float DriftPeriod = 10f;
        /// <summary>Both dials only ever stop on multiples of 5 kHz.</summary>
        public const float DialStep = 0.005f;

        public readonly float Min, Max, Plateau, Width;
        public readonly IReadOnlyList<RadioStation> Stations;

        public RadioBand(float min, float max, float plateau, float width, IReadOnlyList<RadioStation> stations)
        {
            Min = min;
            Max = max;
            Plateau = plateau;
            Width = width;
            Stations = stations;
        }

        public float Clamp(float frequency) => Mathf.Clamp(frequency, Min, Max);

        public static float Snap(float frequency) => Mathf.Round(frequency * 200f) / 200f; // 200 = 1 / DialStep

        /// <summary>
        /// Turns a dial by any amount and lands on the nearest step. <paramref name="slack"/> carries the part
        /// too small to show yet, so a slow drag still adds up instead of being rounded away every frame.
        /// </summary>
        public float Turn(float frequency, float delta, ref float slack)
        {
            float target = frequency + slack + delta;
            float snapped = Snap(target);
            slack = target - snapped;
            return Clamp(snapped);
        }

        /// <summary>The strongest station at this frequency and how clearly it comes in (0..1). Null off every carrier.</summary>
        public RadioStation Tune(float frequency, float time, RadioProgress progress, out float clarity)
        {
            RadioStation best = null;
            clarity = 0f;
            for (int i = 0; i < Stations.Count; i++)
            {
                var station = Stations[i];
                if (!station.IsOnAir(progress)) continue;
                float off = Mathf.Abs(frequency - station.CentreAt(time));
                float heard = 1f - Mathf.Clamp01((off - Plateau) / (Width - Plateau));
                if (heard <= clarity) continue;
                clarity = heard;
                best = station;
            }
            return best;
        }

        /// <summary>Half-decrypted text: the weaker the signal, the more letters drop out. Same input, same output.</summary>
        public static string Garble(string text, float clarity, int seed)
        {
            if (string.IsNullOrEmpty(text) || clarity >= 0.9f) return text;
            float lost = Mathf.Clamp01(1f - clarity / 0.9f);
            var chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i])) continue;
                uint hash = unchecked((uint)((i + 1) * 73856093) ^ (uint)(seed * 19349663));
                hash ^= hash >> 13;
                hash = unchecked(hash * 1274126177u);
                if ((hash >> 8) % 1000u < lost * 1000f) chars[i] = '·';
            }
            return new string(chars);
        }
    }
}
