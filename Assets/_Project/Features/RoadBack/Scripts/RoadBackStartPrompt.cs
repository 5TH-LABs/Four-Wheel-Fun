using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack
{
    /// <summary>
    /// "Click to start" prompt: blinks like a car's turn signal and, rarely, glitches. Style writes only,
    /// so it allocates nothing per frame.
    /// </summary>
    public sealed class RoadBackStartPrompt
    {
        private const float BlinkPeriod = 0.75f; // about 80 flashes a minute, like a real indicator
        private const float LampRise = 0.06f, LampFall = 0.12f, DimOpacity = 0.12f;
        private const float GlitchLength = 0.18f, GlitchMinGap = 9f, GlitchMaxGap = 20f;

        private readonly VisualElement main, red, cyan;
        private float start = -1f, nextGlitch;

        public RoadBackStartPrompt(VisualElement prompt)
        {
            main = prompt.Q(className: "start-main");
            red = prompt.Q(className: "start-ghost-red");
            cyan = prompt.Q(className: "start-ghost-cyan");
        }

        /// <summary>Lamp brightness: on for the first half of each period, with a short filament rise and fall.</summary>
        public static float Brightness(float time)
        {
            float phase = Mathf.Repeat(time, BlinkPeriod);
            float half = BlinkPeriod * 0.5f;
            float lit = phase < half ? Mathf.Clamp01(phase / LampRise) : 1f - Mathf.Clamp01((phase - half) / LampFall);
            return Mathf.Lerp(DimOpacity, 1f, lit);
        }

        public void Tick(float now, bool allowGlitch)
        {
            if (start < 0f)
            {
                start = now;
                nextGlitch = now + Random.Range(GlitchMinGap, GlitchMaxGap);
            }
            if (now > nextGlitch + GlitchLength) nextGlitch = now + Random.Range(GlitchMinGap, GlitchMaxGap);
            bool glitch = allowGlitch && now >= nextGlitch;

            main.style.opacity = Brightness(now - start);
            float jump = glitch ? Random.Range(-10f, 10f) : 0f;
            main.style.translate = new Translate(jump, 0f);
            red.style.opacity = cyan.style.opacity = glitch ? 0.8f : 0f;
            red.style.translate = new Translate(jump - 8f, glitch ? Random.Range(-4f, 4f) : 0f);
            cyan.style.translate = new Translate(jump + 8f, glitch ? Random.Range(-4f, 4f) : 0f);
        }
    }
}
