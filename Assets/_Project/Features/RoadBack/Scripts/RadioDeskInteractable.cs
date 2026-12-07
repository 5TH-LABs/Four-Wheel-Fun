using System.Collections;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Mini-game 3: Radio desk at (149,8,79).
    /// Active after generator power is on and west door is latched.
    /// Channel A: 3-note wreck song (jittery needle).
    /// Channel B: Static (low needle).
    /// Channel C: 2-note rescue pulse (steady high needle, lamp flashes twice).
    /// Sending on C confirms SOS after 3s, unlocks East Exit & Road Checkpoint barrier.
    /// </summary>
    public class RadioDeskInteractable : RoadBackInteractable
    {
        [SerializeField] private RadioRoomDoorLatch doorLatch;
        [SerializeField] private AudioSource radioAudioSource;
        [SerializeField] private Light radioDeskLamp;

        private int selectedChannel;
        private bool transmitting;
        private bool panelOpen;
        private float channelAudioTimer;

        public int SelectedChannel => selectedChannel;
        public string StatusMessage { get; private set; } = "Select a channel with Left/Right or buttons, then press Send [E].";

        public void Configure(RadioRoomDoorLatch latch, AudioSource audioSrc, Light deskLamp)
        {
            doorLatch = latch;
            radioAudioSource = audioSrc;
            radioDeskLamp = deskLamp;
            SetPrompt("Operate Emergency Radio");
        }

        public override string Prompt
        {
            get
            {
                var state = RoadBackState.Instance;
                if (state == null) return "Operate Emergency Radio";
                if (!state.GeneratorRunning) return "Emergency Radio (no power — start generator)";
                if (!state.RadioRoomLatched) return "Emergency Radio (latch the west door first)";
                if (state.SosAcknowledged) return "Emergency Radio (SOS confirmed: climb the relay tower)";
                return "Tune Emergency Radio";
            }
        }

        public override bool CanInteract => base.CanInteract;

        public override void Interact(RoadBackPlayerController player)
        {
            var state = RoadBackState.Instance;
            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (state == null) return;

            if (!state.GeneratorRunning)
            {
                if (hud != null) hud.ShowToast("No power. Install the parts and start the yard generator first.");
                return;
            }

            if (!state.RadioRoomLatched)
            {
                if (hud != null) hud.ShowToast("Latch the west radio-room door before tuning the radio.");
                return;
            }

            if (state.SosAcknowledged)
            {
                if (hud != null) hud.ShowToast("Rescue is listening. Take the lit east exit and climb the relay tower.");
                return;
            }

            if (transmitting || panelOpen) return;

            panelOpen = true;
            selectedChannel = 0; // Always starts on Channel A on open
            StatusMessage = "Tuned to Channel A. Listen or read the signal caption, then press Send.";
            PlayChannelPreview();

            if (hud != null)
            {
                hud.OpenRadioPanel(this);
            }
        }

        public void SelectChannel(int index)
        {
            if (transmitting) return;
            selectedChannel = Mathf.Clamp(index, 0, 2);
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.55f);
            }
            StatusMessage = $"Tuned to Channel {(char)('A' + selectedChannel)}.";
            PlayChannelPreview();
        }

        public void StepChannel(int delta)
        {
            int next = (selectedChannel + delta + 3) % 3;
            SelectChannel(next);
        }

        public void TransmitCurrentChannel()
        {
            var state = RoadBackState.Instance;
            if (transmitting || state == null || state.SosAcknowledged) return;

            if (selectedChannel != 2)
            {
                if (RoadBackAudio.Instance != null)
                {
                    RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.7f, 0.75f);
                }
                RoadBackState.Instance?.TakeDamage(); // a wrong channel shocks you
                StatusMessage = "No response. Check the channel card for the two-note double pulse.";
                return;
            }

            StartCoroutine(TransmitSosSuccessRoutine());
        }

        private IEnumerator TransmitSosSuccessRoutine()
        {
            transmitting = true;
            StatusMessage = "Transmitting SOS on Channel C...";

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.SosTransmitClip, 0.75f);
            }

            yield return new WaitForSeconds(3.0f);

            var state = RoadBackState.Instance;
            if (state != null)
            {
                state.AcknowledgeSos();
                state.AddCaption("Rescue operator  ·  \"Station Three, we hear you. Climb the relay tower past Checkpoint 3 and light the beacon.\"", 6.5f);
            }

            if (doorLatch != null)
            {
                doorLatch.UnlockEastExitAndCheckpoint();
            }

            var stalker = StalkerController.FindMain();
            if (stalker != null)
            {
                stalker.SuppressForRescue();
            }

            StatusMessage = "REPLY: \"Station Three, we hear you. Climb the relay tower past Checkpoint 3 and light the beacon.\" East door unlocked!";
            transmitting = false;

            if (radioAudioSource != null) radioAudioSource.Stop();
            if (radioDeskLamp != null) radioDeskLamp.color = new Color(0.24f, 0.92f, 0.46f);

            yield return new WaitForSeconds(1.4f);

            var hud = FindAnyObjectByType<RoadBackHUD>();
            if (hud != null)
            {
                hud.CloseRadioPanel();
                hud.ShowToast("East door and Checkpoint 3 barrier unlocked! Climb the relay tower and light the beacon.", 5.0f);
            }
        }

        public void OnPanelClosed()
        {
            panelOpen = false;
            channelAudioTimer = 0f;
            if (radioAudioSource != null && !transmitting)
            {
                radioAudioSource.Stop();
            }
        }

        public string GetChannelCaption()
        {
            switch (selectedChannel)
            {
                case 0:
                    return "[Channel A] Weak signal — three-note melody from the wreck.";
                case 1:
                    return "[Channel B] Static.";
                default:
                    return "[Channel C] Steady two-note rescue pulse (double flash).";
            }
        }

        public float GetNeedleLevel()
        {
            float t = Time.unscaledTime;
            switch (selectedChannel)
            {
                case 0:
                    return 0.46f + 0.16f * Mathf.Sin(t * 17f) + 0.08f * Mathf.Cos(t * 31f);
                case 1:
                    return 0.14f + 0.05f * Mathf.Sin(t * 24f);
                default:
                    return 0.86f + 0.02f * Mathf.Sin(t * 4f);
            }
        }

        public bool IsSignalLampLit()
        {
            if (selectedChannel != 2) return false;
            float phase = Time.unscaledTime % 1.4f;
            return (phase >= 0.08f && phase <= 0.24f) || (phase >= 0.36f && phase <= 0.52f);
        }

        private void Update()
        {
            if (!panelOpen || transmitting) return;
            if (radioAudioSource == null || !radioAudioSource.isPlaying)
            {
                if (channelAudioTimer > 0f)
                {
                    channelAudioTimer -= Time.unscaledDeltaTime;
                    if (channelAudioTimer <= 0f)
                    {
                        PlayChannelPreview();
                    }
                }
            }
        }

        private void PlayChannelPreview()
        {
            if (radioAudioSource == null || RoadBackAudio.Instance == null) return;
            radioAudioSource.Stop();
            switch (selectedChannel)
            {
                case 0:
                    radioAudioSource.clip = RoadBackAudio.Instance.CabTuneClip;
                    radioAudioSource.loop = false;
                    radioAudioSource.volume = 0.52f;
                    radioAudioSource.Play();
                    channelAudioTimer = 3.2f;
                    break;
                case 1:
                    radioAudioSource.clip = RoadBackAudio.Instance.RadioStaticLoop;
                    radioAudioSource.loop = true;
                    radioAudioSource.volume = 0.35f;
                    radioAudioSource.Play();
                    channelAudioTimer = 0f;
                    break;
                case 2:
                    radioAudioSource.clip = RoadBackAudio.Instance.RescueTwoNoteClip;
                    radioAudioSource.loop = false;
                    radioAudioSource.volume = 0.65f;
                    radioAudioSource.Play();
                    channelAudioTimer = 1.45f;
                    break;
            }
        }
    }
}
