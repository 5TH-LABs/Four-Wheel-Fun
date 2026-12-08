using UnityEngine;

namespace FWF.WateryEyes
{
    /// <summary>
    /// What the renderer feature draws this frame. WateryEyeController writes it; the arrays are
    /// allocated once, so nothing here creates garbage.
    /// </summary>
    public static class WateryEyeState
    {
        public const int SplashCount = 8;

        public static readonly Vector4[] Splashes = new Vector4[SplashCount]; // xy position, z radius, w opacity
        public static readonly Vector4[] Shapes = new Vector4[SplashCount];   // x smear, y seed, z distortion

        public static Camera Owner;
        public static bool Visible;
        public static float GlobalWetness, DistortionStrength, BlurRadius, ChromaticAberration, Time;
        public static Vector4 Wipe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            System.Array.Clear(Splashes, 0, SplashCount);
            System.Array.Clear(Shapes, 0, SplashCount);
            Owner = null;
            Visible = false;
            GlobalWetness = 0f;
            Wipe = Vector4.zero;
        }
    }
}
