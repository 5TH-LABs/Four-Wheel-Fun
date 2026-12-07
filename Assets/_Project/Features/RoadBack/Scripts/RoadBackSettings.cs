using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Player options kept between launches in PlayerPrefs.
    /// Volume and graphics live in RoadBackGraphicsSettings; reduce effects and FOV live in RoadBackState.
    /// </summary>
    public static class RoadBackSettings
    {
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

        public static void Apply(RoadBackState state)
        {
            if (state == null) return;
            state.MouseSensitivity = Sensitivity;
            state.SubtitlesEnabled = Captions;
        }
    }
}
