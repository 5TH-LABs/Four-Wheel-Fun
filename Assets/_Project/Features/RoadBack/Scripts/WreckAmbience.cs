using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Drives the blinking amber hazard light, hazard click, and 3-note descending cab song at the wreck (20,2,29).
    /// </summary>
    public class WreckAmbience : MonoBehaviour
    {
        [SerializeField] private Light hazardLight;
        [SerializeField] private Renderer hazardLensRenderer;
        [SerializeField] private AudioSource cabTuneSource;
        [SerializeField] private AudioSource hazardClickSource;

        private float blinkTimer;
        private bool hazardOn;
        private bool audioStarted;
        private float tuneCooldown;

        public void Configure(Light lightComp, Renderer lensRenderer, AudioSource tuneSrc, AudioSource clickSrc)
        {
            hazardLight = lightComp;
            hazardLensRenderer = lensRenderer;
            cabTuneSource = tuneSrc;
            hazardClickSource = clickSrc;
        }

        private void Update()
        {
            if (RoadBackState.Instance != null && RoadBackState.Instance.IsPaused) return;

            if (!audioStarted && RoadBackAudio.Instance != null)
            {
                audioStarted = true;
                if (cabTuneSource != null)
                {
                    cabTuneSource.clip = RoadBackAudio.Instance.CabTuneClip;
                    cabTuneSource.loop = false;
                    cabTuneSource.Play();
                    tuneCooldown = 5.5f;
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
                if (hazardOn && hazardClickSource != null && hazardClickSource.isActiveAndEnabled && hazardClickSource.clip != null)
                {
                    hazardClickSource.PlayOneShot(hazardClickSource.clip, 0.55f);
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
