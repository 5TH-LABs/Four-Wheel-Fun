using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Drives the blinking amber hazard light, emissive hazard bulb, hazard click, and 3-note descending cab song at the wreck.
    /// </summary>
    public class WreckAmbience : MonoBehaviour
    {
        [SerializeField] private Light hazardLight;
        [SerializeField] private Renderer hazardLensRenderer;
        [SerializeField] private AudioSource cabTuneSource;
        [SerializeField] private AudioSource hazardClickSource;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private float blinkTimer;
        private bool hazardOn;
        private bool audioStarted;
        private float tuneCooldown;
        private bool cabCaptionShown;
        private bool hazardCaptionShown;
        private MaterialPropertyBlock lensBlock;
        private RoadBackPlayerController cachedPlayer;

        public void Configure(Light lightComp, Renderer lensRenderer, AudioSource tuneSrc, AudioSource clickSrc)
        {
            hazardLight = lightComp;
            hazardLensRenderer = lensRenderer;
            cabTuneSource = tuneSrc;
            hazardClickSource = clickSrc;
        }

        private void Awake()
        {
            lensBlock = new MaterialPropertyBlock();
            if (hazardLensRenderer != null && hazardLensRenderer.sharedMaterial != null)
            {
                hazardLensRenderer.material.EnableKeyword("_EMISSION");
            }
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            if (state != null && state.IsPaused) return;
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();

            if (!audioStarted && RoadBackAudio.Instance != null)
            {
                audioStarted = true;
                if (cabTuneSource != null)
                {
                    cabTuneSource.clip = RoadBackAudio.Instance.CabTuneClip;
                    cabTuneSource.loop = false;
                    cabTuneSource.Play();
                    tuneCooldown = 5.5f;
                    TryCaptionNearWreck(state, ref cabCaptionShown, "[Faint three-note tune plays from the coupe's cab radio.]");
                }
                if (hazardClickSource != null)
                {
                    hazardClickSource.clip = RoadBackAudio.Instance.HazardClickClip;
                }
            }

            blinkTimer += Time.deltaTime;
            if (blinkTimer >= 0.72f)
            {
                blinkTimer = 0f;
                hazardOn = !hazardOn;
                if (hazardLight != null) hazardLight.enabled = hazardOn;
                UpdateHazardLensGlow(hazardOn);
                if (hazardOn && hazardClickSource != null && hazardClickSource.isActiveAndEnabled && hazardClickSource.clip != null)
                {
                    hazardClickSource.PlayOneShot(hazardClickSource.clip, 0.55f);
                    TryCaptionNearWreck(state, ref hazardCaptionShown, "[Hazard relay clicks steadily inside the wrecked coupe.]");
                }
            }

            if (tuneCooldown > 0f)
            {
                tuneCooldown -= Time.deltaTime;
                if (tuneCooldown <= 0f && cabTuneSource != null && cabTuneSource.clip != null)
                {
                    cabTuneSource.Play();
                    tuneCooldown = 7.0f;
                }
            }
        }

        private void UpdateHazardLensGlow(bool lit)
        {
            if (hazardLensRenderer == null) return;
            if (lensBlock == null) lensBlock = new MaterialPropertyBlock();
            hazardLensRenderer.GetPropertyBlock(lensBlock);
            lensBlock.SetColor(BaseColorId, lit ? new Color(1f, 0.45f, 0.08f, 1f) : new Color(0.28f, 0.11f, 0.03f, 1f));
            lensBlock.SetColor(EmissionColorId, lit ? new Color(3.6f, 1.35f, 0.18f, 1f) : Color.black);
            hazardLensRenderer.SetPropertyBlock(lensBlock);
        }

        private void TryCaptionNearWreck(RoadBackState state, ref bool flag, string text)
        {
            if (flag || state == null || state.RoadReturned || cachedPlayer == null) return;
            if (Vector3.Distance(cachedPlayer.transform.position, transform.position) <= 13f)
            {
                flag = true;
                state.AddCaption(text, 3.6f);
            }
        }

        public void RestartCabPhrase()
        {
            if (cabTuneSource != null && cabTuneSource.clip != null)
            {
                cabTuneSource.Stop();
                cabTuneSource.Play();
                tuneCooldown = 7.0f;
            }
        }
    }
}
