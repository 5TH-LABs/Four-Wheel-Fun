using System;
using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Centralized, strictly non-overlapping sequential voice playback and story-reaction director.
    /// Every spoken clip plays to completion (plus a short natural breath gap) before the next queued
    /// line begins, and tunable radio sources automatically yield while a voice line is speaking.
    /// Safe for both Windows64 and WebGL (loads from Resources/RoadBack/Voices, zero System.IO/threads).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackVoicePlayer : MonoBehaviour
    {
        public const string ResourcePrefix = "RoadBack/Voices/";
        public const float BreathGapSeconds = 0.35f;
        private const float VoiceVolumeGain = 0.96f;
        private const float MinFallbackDuration = 2.4f;
        private const float DuckedMusicGain = 0.58f;

        public sealed class VoiceRequest
        {
            public string ClipId;
            public string Caption;
            public string BannerSpeaker;
            public string BannerText;
            public bool PlayRadioClicks;
            public bool IsIntro;
            public float VolumeScale = 1f;
            public Action OnStarted;
            public Action OnCompleted;
        }

        public static RoadBackVoicePlayer Instance { get; private set; }
        public static bool IsAnyVoicePlaying => Instance != null && Instance.IsSpeaking;
        public static float MusicDuckGain => Instance != null ? Instance.musicDuck : 1f;

        private readonly Queue<VoiceRequest> queue = new Queue<VoiceRequest>(12);
        private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>(64);
        private readonly HashSet<string> playedOnce = new HashSet<string>();
        private readonly Dictionary<string, float> lastPlayedAt = new Dictionary<string, float>();

        private AudioSource voiceSource;
        private RoadBackState state;
        private RoadBackHUD hud;
        private StalkerController stalker;
        private bool stalkerLookedUp;

        private VoiceRequest active;
        private float activeElapsed;
        private float activeDuration;
        private float gapRemaining;
        private bool wasPaused;
        private float musicDuck = 1f;

        private bool wakeLinePending;
        private float wakeDelayTimer;
        private bool wreckLineTriggered;
        private bool wasButcherChasing;

        public bool IsSpeaking => active != null || gapRemaining > 0f;
        public bool HasPendingOrActive => active != null || queue.Count > 0 || gapRemaining > 0f;
        public int QueuedCount => queue.Count;
        public string ActiveClipId => active?.ClipId;

        /// <summary>Loads and caches an AudioClip from Resources/RoadBack/Voices.</summary>
        public AudioClip LoadClip(string clipId)
        {
            if (string.IsNullOrEmpty(clipId)) return null;
            if (clipCache.TryGetValue(clipId, out var cached)) return cached;
            var loaded = Resources.Load<AudioClip>(ResourcePrefix + clipId);
            clipCache[clipId] = loaded;
            return loaded;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.spatialBlend = 0f;
            voiceSource.playOnAwake = false;
            voiceSource.loop = false;
        }

        private void Start()
        {
            state = RoadBackState.Instance;
            hud = FindAnyObjectByType<RoadBackHUD>();
            if (state != null)
            {
                state.PlayStarted += OnPlayStarted;
                state.StateChanged += OnStateChanged;
                state.JeepDriveRequested += OnJeepDriveRequested;
                state.CheckpointRestored += OnCheckpointRestored;
                state.Died += OnDied;

                // Direct scene loads / restarts that skip the title still trigger the wake-up reaction once standing.
                if (!state.IsInStartFlow)
                {
                    wakeLinePending = true;
                    wakeDelayTimer = 1.6f;
                }
            }
        }

        private void OnDestroy()
        {
            if (state != null)
            {
                state.PlayStarted -= OnPlayStarted;
                state.StateChanged -= OnStateChanged;
                state.JeepDriveRequested -= OnJeepDriveRequested;
                state.CheckpointRestored -= OnCheckpointRestored;
                state.Died -= OnDied;
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Enqueues a voice clip strictly after any currently playing or queued clips.
        /// Never interrupts or overlaps an active voice line.
        /// </summary>
        public bool Enqueue(VoiceRequest request, bool oncePerRun = false, float cooldownSeconds = 0f, bool skipIfBusy = false)
        {
            if (request == null || string.IsNullOrEmpty(request.ClipId)) return false;
            if (oncePerRun && playedOnce.Contains(request.ClipId)) return false;
            if (skipIfBusy && HasPendingOrActive) return false;
            if (cooldownSeconds > 0f && lastPlayedAt.TryGetValue(request.ClipId, out float last) && Time.unscaledTime - last < cooldownSeconds)
                return false;

            // Deduplicate against currently active or already queued clips.
            if (active != null && active.ClipId == request.ClipId) return false;
            foreach (var queued in queue)
                if (queued.ClipId == request.ClipId) return false;

            if (oncePerRun) playedOnce.Add(request.ClipId);
            lastPlayedAt[request.ClipId] = Time.unscaledTime;
            queue.Enqueue(request);
            return true;
        }

        public bool EnqueueCaptionLine(string clipId, string caption, bool oncePerRun = false, float cooldownSeconds = 0f,
            bool skipIfBusy = false, bool playRadioClicks = false, float volumeScale = 1f,
            Action onStarted = null, Action onCompleted = null)
        {
            return Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                Caption = caption,
                PlayRadioClicks = playRadioClicks,
                VolumeScale = volumeScale,
                OnStarted = onStarted,
                OnCompleted = onCompleted
            }, oncePerRun, cooldownSeconds, skipIfBusy);
        }

        public bool EnqueueVoiceBanner(string clipId, string speaker, string text, bool playRadioClicks = true,
            Action onStarted = null, Action onCompleted = null)
        {
            return Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                BannerSpeaker = speaker,
                BannerText = text,
                PlayRadioClicks = playRadioClicks,
                OnStarted = onStarted,
                OnCompleted = onCompleted
            });
        }

        /// <summary>
        /// Used exclusively by opening comic cards when advancing or skipping pages.
        /// Clears any previous intro card narration so manual Next/Skip never overlaps.
        /// </summary>
        public float PlayIntroLine(string clipId)
        {
            ClearIntroOnly();
            var clip = LoadClip(clipId);
            Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                IsIntro = true,
                VolumeScale = 1f
            });
            // Start immediately on this frame so duration is ready right away.
            if (active == null && gapRemaining <= 0f && queue.Count > 0)
                BeginNext();
            return clip != null ? clip.length : 0f;
        }

        public void StopIntro() => ClearIntroOnly();

        public void StopAllAndClear()
        {
            if (voiceSource != null && voiceSource.isPlaying) voiceSource.Stop();
            active = null;
            activeElapsed = 0f;
            activeDuration = 0f;
            gapRemaining = 0f;
            queue.Clear();
        }

        private void ClearIntroOnly()
        {
            if (active != null && active.IsIntro)
            {
                if (voiceSource != null && voiceSource.isPlaying) voiceSource.Stop();
                active = null;
                activeElapsed = 0f;
                activeDuration = 0f;
                gapRemaining = 0f;
            }
            if (queue.Count > 0)
            {
                var kept = new Queue<VoiceRequest>(queue.Count);
                while (queue.Count > 0)
                {
                    var item = queue.Dequeue();
                    if (!item.IsIntro) kept.Enqueue(item);
                }
                while (kept.Count > 0) queue.Enqueue(kept.Dequeue());
            }
        }

        // ---- Direct gameplay hooks for moments not emitted as RoadBackState.StateChanged ----

        public void TriggerGateInspect() =>
            EnqueueCaptionLine("vo_plr_04_gate", "You  ·  \"Chained shut. Need another way over this wall.\"", oncePerRun: true);

        public void TriggerOwnVoiceRealization() =>
            EnqueueCaptionLine("vo_plr_05_ownvoice", "You  ·  \"Wait... why did that sound like me?\"", oncePerRun: true);

        public void TriggerWrongCrateHit() =>
            EnqueueCaptionLine("vo_plr_06_crate_hit", "You  ·  \"Ah! Rotten wood—damn it!\"", cooldownSeconds: 8f, skipIfBusy: true);

        public void TriggerGuttedRadio() =>
            EnqueueCaptionLine("vo_plr_11_gutted", "You  ·  \"Radio's ripped out. Wait... the Jeep still had one.\"", oncePerRun: true);

        public void TriggerJournalMatched() =>
            EnqueueCaptionLine("vo_plr_14_journal", "You  ·  \"The tear fits... that's my handwriting. I sent this to myself.\"", oncePerRun: true);

        public void TriggerRelaysSolved() =>
            EnqueueCaptionLine("vo_plr_16_relays", "You  ·  \"All five relays green. Reach the mainland... please!\"", oncePerRun: true);

        public void TriggerMayday() =>
            EnqueueCaptionLine("vo_plr_mayday", "You  ·  \"Mayday. Station Three. Small boat off the north reef. Don't let it steer for the cliff lights.\"", oncePerRun: true);

        public void TriggerLabradorBarkHeard() =>
            EnqueueCaptionLine("vo_plr_lab_01", null, oncePerRun: true);

        public void TriggerLabradorFleeCall() =>
            EnqueueCaptionLine("vo_plr_lab_02", null, oncePerRun: true);

        public void TriggerDeskMimicTrap() =>
            EnqueueCaptionLine("vo_desk_mimic_trap", "Voice (radio)  ·  \"Thank you. Now we know exactly where you are.\"", cooldownSeconds: 6f);

        public void TriggerSosReply(bool lastSignalLoop, string captionText)
        {
            string clipId = lastSignalLoop ? "vo_reply_l2_beacon" : "vo_reply_l1_shore";
            EnqueueCaptionLine(clipId, captionText, playRadioClicks: true);
        }

        // ---- State observers ----

        private void OnPlayStarted()
        {
            ClearIntroOnly();
            wakeLinePending = true;
            wakeDelayTimer = 1.6f;
        }

        private void OnStateChanged(string change)
        {
            if (state == null || state.IsInStartFlow) return;
            switch (change)
            {
                case nameof(RoadBackState.WashoutReached):
                    if (!RoadBackState.IsLastSignalLoop)
                        EnqueueCaptionLine("vo_plr_03_washout", "You  ·  \"Road's washed out. Have to go back.\"", oncePerRun: true);
                    break;
                case nameof(RoadBackState.FuseCollected):
                    EnqueueCaptionLine("vo_plr_07_fuse", "You  ·  \"Got it. Station fuse. Keep moving.\"", oncePerRun: true);
                    break;
                case nameof(RoadBackState.GeneratorRunning):
                    EnqueueCaptionLine("vo_plr_09_generator", "You  ·  \"Too loud! Get to the radio room, now!\"", oncePerRun: true);
                    break;
                case nameof(RoadBackState.RadioRoomLatched):
                    EnqueueCaptionLine("vo_plr_10_latch", "You  ·  \"Okay... it's bolted. He can't get in.\"", oncePerRun: true);
                    break;
                case nameof(RoadBackState.JeepBrakesFailed):
                    EnqueueCaptionLine("vo_plr_13_brake_fail", "You  ·  \"No, no, no! The pedal's dead! No brakes!\"", oncePerRun: true);
                    break;
            }
        }

        private void OnJeepDriveRequested(JeepLeg leg)
        {
            if (leg == JeepLeg.Up)
                EnqueueCaptionLine("vo_plr_12_jeep_up", "You  ·  \"Come on... it started. Hold together.\"", oncePerRun: true);
        }

        private void OnCheckpointRestored()
        {
            StopAllAndClear();
        }

        private void OnDied()
        {
            StopAllAndClear();
        }

        // ---- Frame update: strict single-clip sequential playback ----

        private void Update()
        {
            if (state == null) state = RoadBackState.Instance;
            if (hud == null) hud = FindAnyObjectByType<RoadBackHUD>();

            bool paused = state != null && state.IsPaused;
            if (paused)
            {
                if (!wasPaused && voiceSource != null && voiceSource.isPlaying)
                {
                    voiceSource.Pause();
                    wasPaused = true;
                }
                return;
            }
            if (wasPaused)
            {
                wasPaused = false;
                if (voiceSource != null && active != null) voiceSource.UnPause();
            }

            TickStoryObservers();
            TickPlayback();

            float targetDuck = IsSpeaking ? DuckedMusicGain : 1f;
            musicDuck = Mathf.MoveTowards(musicDuck, targetDuck, Time.unscaledDeltaTime * 2.2f);
        }

        private void TickStoryObservers()
        {
            if (state == null || state.IsInStartFlow || state.EndingPlayed) return;

            // Wake-up line after player finishes standing up (and cliff crash sound settles).
            if (wakeLinePending && !RoadBackWakeUp.IsWaking)
            {
                wakeDelayTimer -= Time.deltaTime;
                if (wakeDelayTimer <= 0f)
                {
                    wakeLinePending = false;
                    if (RoadBackState.IsLastSignalLoop)
                        EnqueueCaptionLine("vo_plr_15_loop2_wake", "You  ·  \"Back on the shore... that wasn't rescue. Spare battery under the tarp.\"", oncePerRun: true);
                    else
                        EnqueueCaptionLine("vo_plr_01_wake", "You  ·  \"Ugh... my head. What crashed up on the road?\"", oncePerRun: true);
                }
            }

            // First reaching the crashed Station Three Jeep in Loop 1.
            if (!wreckLineTriggered && !RoadBackState.IsLastSignalLoop && state.WreckReached)
            {
                wreckLineTriggered = true;
                EnqueueCaptionLine("vo_plr_02_wreck", "You  ·  \"A station Jeep... headlights still on. Who was driving this?\"", oncePerRun: true);
            }

            // Butcher spotting reaction (cooldown-gated, never stacks over an active line).
            if (!stalkerLookedUp)
            {
                stalker = StalkerController.FindMain();
                stalkerLookedUp = true;
            }
            bool chasing = !state.JeepDriving && stalker != null &&
                (stalker.CurrentState == StalkerState.Pursue || stalker.CurrentState == StalkerState.ChaseApproach);
            if (chasing && !wasButcherChasing)
            {
                EnqueueCaptionLine("vo_plr_08_spotted", "You  ·  \"Oh god, he saw me! Run!\"",
                    oncePerRun: false, cooldownSeconds: 35f, skipIfBusy: true);
            }
            wasButcherChasing = chasing;
        }

        private void TickPlayback()
        {
            if (active != null)
            {
                if (voiceSource != null)
                    voiceSource.volume = active.VolumeScale * VoiceVolumeGain * RoadBackGraphicsSettings.CurrentSfxVolume;

                float dt = active.IsIntro ? Time.unscaledDeltaTime : Time.deltaTime;
                activeElapsed += dt;

                bool audioStillGoing = voiceSource != null && voiceSource.clip != null && voiceSource.isPlaying;
                bool finished = (activeElapsed >= activeDuration && !audioStillGoing) || activeElapsed >= activeDuration + 0.45f;
                if (!finished) return;

                if (active.PlayRadioClicks && RoadBackAudio.Instance != null)
                    RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.42f, 0.9f);

                var completed = active.OnCompleted;
                active = null;
                activeElapsed = 0f;
                activeDuration = 0f;
                gapRemaining = BreathGapSeconds;
                completed?.Invoke();
                return;
            }

            if (gapRemaining > 0f)
            {
                gapRemaining -= Time.unscaledDeltaTime;
                if (gapRemaining > 0f) return;
                gapRemaining = 0f;
            }

            if (queue.Count > 0)
                BeginNext();
        }

        private void BeginNext()
        {
            if (queue.Count == 0) return;
            active = queue.Dequeue();
            activeElapsed = 0f;

            var clip = LoadClip(active.ClipId);
            if (active.PlayRadioClicks && RoadBackAudio.Instance != null)
                RoadBackAudio.Instance.PlayUi(RoadBackAudio.Instance.RadioClickClip, 0.52f);

            if (clip != null && voiceSource != null)
            {
                voiceSource.clip = clip;
                voiceSource.volume = active.VolumeScale * VoiceVolumeGain * RoadBackGraphicsSettings.CurrentSfxVolume;
                voiceSource.Play();
                activeDuration = clip.length;
            }
            else
            {
                string text = active.BannerText ?? active.Caption ?? "";
                activeDuration = Mathf.Max(MinFallbackDuration, 1.4f + text.Length * 0.045f);
            }

            float displayDuration = activeDuration + 0.55f;
            if (!string.IsNullOrEmpty(active.BannerText) && hud != null)
                hud.ShowVoice(active.BannerSpeaker ?? "VOICE", active.BannerText, displayDuration);
            else if (!string.IsNullOrEmpty(active.Caption) && state != null)
                state.AddCaption(active.Caption, displayDuration);

            active.OnStarted?.Invoke();
        }
    }
}
