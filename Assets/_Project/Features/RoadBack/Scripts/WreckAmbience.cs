using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Drives the wreck's hazard lights and its spatial cab radio.
    /// </summary>
    public class WreckAmbience : MonoBehaviour
    {
        [SerializeField] private Light hazardLight;
        [SerializeField] private Renderer hazardLensRenderer;
        [SerializeField] private AudioSource cabTuneSource;
        [SerializeField] private AudioSource hazardClickSource;

        private const string CabRadioResource = "RoadBack/WreckRadio";
        private const float DuckRadius = 18f;
        private const float CloseEffectsGain = 0.16f;
        private const float CloseMusicGain = 0.05f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private float blinkTimer;
        private bool hazardOn;
        private bool cabStarted;
        private bool cabCaptionShown;
        private bool hazardCaptionShown;
        private float cabVolume;
        private float radioFade = 1f;
        private MaterialPropertyBlock lensBlock;
        private RoadBackPlayerController cachedPlayer;
        private RoadBackOpeningImpact openingImpact;

        private bool cabRadioSwitchOn = true;
        public bool CabRadioAvailable => !RoadBackState.IsLastSignalLoop ||
            RoadBackState.Instance?.JeepParts == JeepPartsStage.BatteryFitted;
        public bool CabRadioOn => CabRadioAvailable && (RoadBackState.IsLastSignalLoop || cabRadioSwitchOn);
        public AudioSource CabRadioSource => cabTuneSource;
        internal bool IsSettled => openingImpact == null || !openingImpact.isActiveAndEnabled;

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

        private void Start()
        {
            cachedPlayer = FindAnyObjectByType<RoadBackPlayerController>();
            openingImpact = FindAnyObjectByType<RoadBackOpeningImpact>();
            var hull = transform.Find("WreckCollider")?.GetComponent<BoxCollider>();
            if (hull != null)
            {
                WreckInteraction.Install(this, hull);
                if (cabTuneSource != null && cabTuneSource.transform == transform)
                    MoveRadioToCab(hull);
            }
            if (cabTuneSource == null) return;

            if (cabTuneSource.clip == null)
                cabTuneSource.clip = Resources.Load<AudioClip>(CabRadioResource);
            cabTuneSource.playOnAwake = false;
            cabTuneSource.loop = true;
            cabTuneSource.spatialBlend = 1f;
            cabTuneSource.rolloffMode = AudioRolloffMode.Linear;
            cabTuneSource.dopplerLevel = 0f;
            cabVolume = Mathf.Max(cabTuneSource.volume, 0.76f);
        }

        private void MoveRadioToCab(BoxCollider hull)
        {
            var emitter = new GameObject("Cab radio speaker");
            emitter.transform.SetParent(hull.transform, false);
            emitter.transform.localPosition = hull.center + Vector3.up * 0.22f;
            var speaker = emitter.AddComponent<AudioSource>();
            speaker.clip = cabTuneSource.clip;
            speaker.volume = cabTuneSource.volume;
            speaker.minDistance = cabTuneSource.minDistance;
            speaker.maxDistance = cabTuneSource.maxDistance;
            speaker.outputAudioMixerGroup = cabTuneSource.outputAudioMixerGroup;
            cabTuneSource.enabled = false;
            cabTuneSource = speaker;
        }

        internal void StartCabRadio() => cabRadioSwitchOn = true;

        internal const string PhoneHint = "Press M to raise your phone.";
        private const float PhoneHintRange = 5f;
        private bool phoneHintShown;
        public bool PhoneHintShown => phoneHintShown;

        // The first time you stand at the wreck: nothing else teaches the phone key.
        private void OfferPhoneHint()
        {
            if (phoneHintShown || RoadBackState.IsLastSignalLoop || !IsSettled || cachedPlayer == null) return;
            var hull = transform.Find("WreckCollider");
            Vector3 wreckAt = hull != null ? hull.position : transform.position;
            if (Vector3.Distance(cachedPlayer.transform.position, wreckAt) > PhoneHintRange) return;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud == null) return;
            phoneHintShown = true;
            hud.ShowToast(PhoneHint, 4.5f);
        }

        public void ToggleCabRadio()
        {
            if (RoadBackState.IsLastSignalLoop) return;
            cabRadioSwitchOn = !cabRadioSwitchOn;
            var audio = RoadBackAudio.Instance;
            if (audio != null) audio.PlayAtPoint(audio.RadioClickClip, cabTuneSource != null ? cabTuneSource.transform.position : transform.position, 0.52f, 8f);
        }

        private void Update()
        {
            var state = RoadBackState.Instance;
            bool gameplay = state != null && !state.IsInStartFlow && !state.IsPaused && !state.EndingPlayed;
            float effectsGain = UpdateCabRadio(state, gameplay, out float musicGain);
            var audio = RoadBackAudio.Instance;
            // Rain runs on its own sources in RainCycleController.
            if (audio != null)
            {
                audio.WreckEffectsGain = effectsGain;
                audio.WreckMusicGain = musicGain;
            }
            if (state != null && state.IsPaused) return;
            if (gameplay) OfferPhoneHint();

            if (hazardClickSource != null && hazardClickSource.clip == null && audio != null)
                hazardClickSource.clip = audio.HazardClickClip;

            blinkTimer += Time.deltaTime;
            if (blinkTimer >= 0.72f)
            {
                blinkTimer = 0f;
                hazardOn = !hazardOn;
                if (hazardLight != null) hazardLight.enabled = hazardOn;
                UpdateHazardLensGlow(hazardOn);
                if (hazardOn && hazardClickSource != null && hazardClickSource.isActiveAndEnabled && hazardClickSource.clip != null)
                {
                    hazardClickSource.PlayOneShot(hazardClickSource.clip, 0.55f * effectsGain * RoadBackGraphicsSettings.CurrentSfxVolume);
                    TryCaptionNearWreck(state, ref hazardCaptionShown, "[Hazard relay clicks steadily inside the wrecked Jeep. STATION THREE is stencilled on the door.]");
                }
            }
        }

        private float UpdateCabRadio(RoadBackState state, bool gameplay, out float musicGain)
        {
            musicGain = 1f;
            if (cabTuneSource == null || cabTuneSource.clip == null) return 1f;
            cabTuneSource.mute = !gameplay;
            if (!gameplay) return 1f;

            if (!CabRadioAvailable)
            {
                if (cabStarted) cabTuneSource.Stop();
                cabStarted = false;
                return 1f;
            }
            if (!cabStarted) RestartCabPhrase();
            radioFade = Mathf.MoveTowards(radioFade, CabRadioOn ? 1f : 0f, Time.deltaTime * 5f);
            cabTuneSource.volume = cabVolume * radioFade * RoadBackGraphicsSettings.CurrentMusicVolume;
            if (CabRadioOn)
                TryCaptionNearWreck(state, ref cabCaptionShown, "[Music is still playing from the Jeep's cab radio.]");
            if (cachedPlayer == null) return 1f;

            float distance = Vector3.Distance(cachedPlayer.transform.position, cabTuneSource.transform.position);
            float proximity = 1f - Mathf.InverseLerp(cabTuneSource.minDistance, DuckRadius, distance);
            float duckAmount = proximity * radioFade;
            musicGain = Mathf.SmoothStep(1f, CloseMusicGain, duckAmount);
            return Mathf.SmoothStep(1f, CloseEffectsGain, duckAmount);
        }

        private void OnDisable()
        {
            if (cabTuneSource != null) cabTuneSource.Stop();
            cabStarted = false;
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.WreckEffectsGain = 1f;
                RoadBackAudio.Instance.WreckMusicGain = 1f;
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
                state.MarkWreckReached();
            }
        }

        public void RestartCabPhrase()
        {
            if (CabRadioAvailable && cabTuneSource != null && cabTuneSource.clip != null)
            {
                cabTuneSource.Play();
                cabStarted = true;
            }
        }
    }
}
