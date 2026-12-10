using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Picks a medic pack out of the dark. A 30 cm case on a night road is almost impossible to
    /// spot, so each one carries its own small pool of light and a lit panel on the case itself.
    /// The glow goes out the moment the pack is taken.
    ///
    /// The scene's bloom is turned down to nothing, so the glow cannot lean on post-processing:
    /// a real point light is what makes the case findable, and the emission only keeps the case
    /// from looking unlit inside its own light.
    /// </summary>
    [RequireComponent(typeof(MedkitPickupInteractable))]
    public sealed class MedkitGlow : MonoBehaviour
    {
        /// <summary>
        /// How slowly the glow breathes. Well under the 1.2 Hz ceiling decision D-015 sets, and
        /// slower again than the health warning, because this one is on screen for minutes at a
        /// time rather than during a crisis.
        /// </summary>
        public const float PulseHz = 0.25f;

        /// <summary>The light's range and its brightest and dimmest points through a breath.</summary>
        public const float Range = 2.6f, BrightIntensity = 1.5f, DimIntensity = 0.9f;

        /// <summary>The glow's colour: clinical white leaning red, so it reads as medical.</summary>
        public static readonly Color GlowColor = new Color(1f, 0.82f, 0.76f);

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Light glow;
        private Renderer[] cases;
        private MaterialPropertyBlock block;

        /// <summary>True while the pack is still lit.</summary>
        public bool Lit => glow != null && glow.enabled;

        /// <summary>The light this put on the pack, for the tests.</summary>
        public Light Glow => glow;

        private void Awake()
        {
            var holder = new GameObject("Glow");
            holder.transform.SetParent(transform, false);
            // Sat just above the case, so the light spills onto the ground around it.
            holder.transform.localPosition = new Vector3(0f, 0.22f, 0f);

            glow = holder.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = GlowColor;
            glow.range = Range;
            glow.intensity = BrightIntensity;
            glow.shadows = LightShadows.None;   // four of these, and none of them needs to cast
            glow.renderMode = LightRenderMode.ForceVertex;

            cases = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (glow == null || !glow.enabled) return;

            var state = RoadBackState.Instance;
            bool still = state != null && state.ReduceCameraMotion;
            float phase = still ? 1f : 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * PulseHz * 2f * Mathf.PI);
            float intensity = Mathf.Lerp(DimIntensity, BrightIntensity, phase);

            glow.intensity = intensity;
            Emit(GlowColor * (intensity * 0.35f));
        }

        /// <summary>
        /// Turns the glow on or off. Taking the pack puts it out: the light belongs to the thing
        /// lying in the road, not to the one in the player's bag.
        /// </summary>
        public void SetLit(bool lit)
        {
            if (glow != null) glow.enabled = lit;
            if (!lit) Emit(Color.black);
        }

        /// <summary>
        /// Pushes an emission colour at the case without making a material instance per pack.
        /// </summary>
        private void Emit(Color colour)
        {
            if (cases == null || block == null) return;
            foreach (var part in cases)
            {
                if (part == null) continue;
                part.GetPropertyBlock(block);
                block.SetColor(EmissionColorId, colour);
                part.SetPropertyBlock(block);
            }
        }
    }
}
