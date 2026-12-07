using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>Player options, kept between launches in PlayerPrefs.</summary>
    public static class RoadBackSettings
    {
        public static float Volume
        {
            get => PlayerPrefs.GetFloat("rb.volume", 1f);
            set { PlayerPrefs.SetFloat("rb.volume", value); AudioListener.volume = value; }
        }

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("rb.sensitivity", 0.16f);
            set => PlayerPrefs.SetFloat("rb.sensitivity", value);
        }

        public static bool Captions
        {
            get => PlayerPrefs.GetInt("rb.captions", 1) == 1;
            set => PlayerPrefs.SetInt("rb.captions", value ? 1 : 0);
        }

        public static bool ReduceEffects
        {
            get => PlayerPrefs.GetInt("rb.reduceEffects", 0) == 1;
            set => PlayerPrefs.SetInt("rb.reduceEffects", value ? 1 : 0);
        }

        public static void Apply(RoadBackState state)
        {
            AudioListener.volume = Volume;
            if (state == null) return;
            state.MouseSensitivity = Sensitivity;
            state.SubtitlesEnabled = Captions;
            state.ReduceCameraMotion = ReduceEffects;
        }
    }
}
