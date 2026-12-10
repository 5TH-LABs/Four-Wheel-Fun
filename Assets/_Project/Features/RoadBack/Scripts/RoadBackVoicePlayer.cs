using System;
using System.Collections.Generic;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Audio &amp; typing cadence signature for each spoken subtitle line.
    /// Visual subtitle color and styling stay 100% identical across all tones so
    /// Mimic transmissions are never spoiled by color — only the audio and cadence betray them.
    /// </summary>
    public enum DialogueAudioTone
    {
        PlayerThought,
        RealRadio,
        MimicRadio,
        IntroCard
    }

    /// <summary>
    /// Centralized, strictly non-overlapping sequential subtitle and dialogue-audio director.
    /// Every spoken line types out cleanly inside the Genshin-style HUD banner (or intro card)
    /// and completes its reading window plus a brief breath gap before the next queued line begins.
    /// Uses procedural radio static / clean mimic hum / subtle tick cues (zero external TTS clips).
    /// Safe for both Windows64 and WebGL (zero System.IO or threads).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoadBackVoicePlayer : MonoBehaviour
    {
        public const string ResourcePrefix = "RoadBack/Voices/";
        public const float BreathGapSeconds = 0.35f;
        private const float MinFallbackDuration = 1.95f;
        private const float DuckedMusicGain = 0.68f;
        private const float RealRadioStaticGain = 0.14f;
        private const float MimicCleanHumGain = 0.18f;

        public sealed class VoiceRequest
        {
            public string ClipId;
            public string Caption;
            public string BannerSpeaker;
            public string BannerText;
            public bool PlayRadioClicks;
            public bool IsIntro;
            public bool HasExplicitTone;
            public DialogueAudioTone Tone;
            public float VolumeScale = 1f;
            public Action OnStarted;
            public Action OnCompleted;
        }

        public static RoadBackVoicePlayer Instance { get; private set; }
        public static bool IsAnyVoicePlaying => Instance != null && Instance.IsSpeaking;
        public static float MusicDuckGain => Instance != null ? Instance.musicDuck : 1f;

        private readonly Queue<VoiceRequest> queue = new Queue<VoiceRequest>(12);
        private readonly HashSet<string> playedOnce = new HashSet<string>();
        private readonly Dictionary<string, float> lastPlayedAt = new Dictionary<string, float>();
        private readonly List<string> spokenHistory = new List<string>(24);

        private AudioSource bedSource;
        private RoadBackState state;
        private RoadBackHUD hud;
        private StalkerController stalker;
        private bool stalkerLookedUp;

        private VoiceRequest active;
        private DialogueAudioTone activeTone;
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
        public string LastSpokenSpeaker { get; private set; } = "";
        public string LastSpokenText { get; private set; } = "";
        public IReadOnlyList<string> SpokenHistory => spokenHistory;

        public bool HasSpokenContaining(string fragment)
        {
            if (string.IsNullOrEmpty(fragment)) return false;
            for (int i = 0; i < spokenHistory.Count; i++)
                if (spokenHistory[i].IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        public bool HasSpokenOrQueuedContaining(string fragment)
        {
            if (HasSpokenContaining(fragment)) return true;
            if (string.IsNullOrEmpty(fragment)) return false;
            if (RequestMatches(active, fragment)) return true;
            foreach (var queued in queue)
                if (RequestMatches(queued, fragment)) return true;
            return false;
        }

        private static bool RequestMatches(VoiceRequest req, string fragment)
        {
            if (req == null) return false;
            if (!string.IsNullOrEmpty(req.BannerText) &&
                req.BannerText.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (!string.IsNullOrEmpty(req.Caption) &&
                req.Caption.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        /// <summary>
        /// All ElevenLabs TTS clips have been removed in favor of Genshin-style typewriter subtitles
        /// and diegetic audio cues, so external voice clips are intentionally absent.
        /// </summary>
        public AudioClip LoadClip(string clipId) => null;

        /// <summary>Computes exact character-by-character reveal duration for a line and tone.</summary>
        public static float ComputeRevealDuration(string text, DialogueAudioTone tone)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float total = 0f;
            for (int i = 0; i < text.Length; i++)
                total += GetCharacterDelay(text, i, tone);
            return total;
        }

        /// <summary>Delay after revealing character at <paramref name="index"/> before the next character appears.</summary>
        public static float GetCharacterDelay(string text, int index, DialogueAudioTone tone)
        {
            if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length) return 0.022f;
            if (tone == DialogueAudioTone.MimicRadio)
                return 0.0185f; // unnaturally smooth, metronomic cadence with zero hesitation

            char c = text[index];
            float step = tone == DialogueAudioTone.IntroCard ? 0.024f : 0.0225f;
            if (c == ',') return step + 0.07f;
            if (c == ';' || c == ':') return step + 0.09f;
            if (c == '\u2014' || c == '\u2013') return step + 0.12f;
            if (c == '?' || c == '!') return step + 0.16f;
            if (c == '.')
            {
                // Keep ellipses paced smoothly without stalling on every dot.
                bool nextIsDot = index + 1 < text.Length && text[index + 1] == '.';
                return nextIsDot ? step + 0.055f : step + 0.16f;
            }
            return step;
        }

        /// <summary>Total on-screen duration = typewriter reveal + comfortable reading hold.</summary>
        public static float ComputeDisplayDuration(string text, DialogueAudioTone tone)
        {
            if (string.IsNullOrEmpty(text)) return MinFallbackDuration;
            float reveal = ComputeRevealDuration(text, tone);
            float hold = Mathf.Clamp(1.35f + text.Length * 0.020f, 1.75f, 3.0f);
            return Mathf.Max(MinFallbackDuration, reveal + hold);
        }

        /// <summary>
        /// Splits legacy "Speaker  ·  \"Line\"" dialogue strings into a clean nameplate and quote-free
        /// dialogue body while inferring the audio tone without ever exposing "Mimic" in the nameplate.
        /// </summary>
        public static void ParseSpeakerAndBody(string raw, out string speaker, out string body, out DialogueAudioTone inferredTone)
        {
            speaker = "YOU";
            body = raw ?? "";
            inferredTone = DialogueAudioTone.PlayerThought;
            if (string.IsNullOrWhiteSpace(raw))
            {
                body = "";
                return;
            }

            string trimmed = raw.Trim();
            int sep = trimmed.IndexOf("  \u00b7  ", StringComparison.Ordinal);
            int sepLen = 5;
            if (sep < 0)
            {
                sep = trimmed.IndexOf(" \u00b7 ", StringComparison.Ordinal);
                sepLen = 3;
            }
            if (sep >= 0)
            {
                string rawSpeaker = trimmed.Substring(0, sep).Trim();
                body = trimmed.Substring(sep + sepLen).Trim();
                NormalizeSpeaker(rawSpeaker, out speaker, out inferredTone);
            }
            else
            {
                body = trimmed;
            }

            if (body.Length >= 2 && body[0] == '"' && body[body.Length - 1] == '"')
                body = body.Substring(1, body.Length - 2).Trim();
        }

        private static void NormalizeSpeaker(string rawSpeaker, out string speaker, out DialogueAudioTone tone)
        {
            string lower = (rawSpeaker ?? "").Trim().ToLowerInvariant();
            if (lower == "you" || lower == "player")
            {
                speaker = "YOU";
                tone = DialogueAudioTone.PlayerThought;
            }
            else if (lower.Contains("handset") || lower.Contains("own voice") || lower.Contains("your voice"))
            {
                speaker = "YOUR VOICE  \u00b7  HANDSET";
                tone = DialogueAudioTone.RealRadio;
            }
            else if (lower.Contains("coast guard"))
            {
                speaker = "COAST GUARD  \u00b7  RADIO";
                tone = DialogueAudioTone.RealRadio;
            }
            else if (lower.Contains("rescue"))
            {
                speaker = "RADIO";
                tone = DialogueAudioTone.RealRadio;
            }
            else if (lower.Contains("radio") || lower.Contains("voice"))
            {
                speaker = "RADIO";
                tone = DialogueAudioTone.RealRadio;
            }
            else
            {
                speaker = rawSpeaker.ToUpperInvariant();
                tone = DialogueAudioTone.PlayerThought;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            bedSource = gameObject.AddComponent<AudioSource>();
            bedSource.spatialBlend = 0f;
            bedSource.playOnAwake = false;
            bedSource.loop = true;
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
        /// Enqueues a dialogue line strictly after any currently active or queued lines.
        /// Never interrupts or overlaps an active dialogue line.
        /// </summary>
        public bool Enqueue(VoiceRequest request, bool oncePerRun = false, float cooldownSeconds = 0f, bool skipIfBusy = false)
        {
            if (request == null || string.IsNullOrEmpty(request.ClipId)) return false;
            if (oncePerRun && playedOnce.Contains(request.ClipId)) return false;
            if (skipIfBusy && HasPendingOrActive) return false;
            if (cooldownSeconds > 0f && lastPlayedAt.TryGetValue(request.ClipId, out float last) && Time.unscaledTime - last < cooldownSeconds)
                return false;

            // Deduplicate against currently active or already queued lines.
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

        public bool EnqueueDialogue(string clipId, string speaker, string text, DialogueAudioTone tone,
            bool oncePerRun = false, float cooldownSeconds = 0f, bool skipIfBusy = false,
            bool playRadioClicks = false, Action onStarted = null, Action onCompleted = null)
        {
            return Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                BannerSpeaker = speaker,
                BannerText = text,
                HasExplicitTone = true,
                Tone = tone,
                PlayRadioClicks = playRadioClicks,
                OnStarted = onStarted,
                OnCompleted = onCompleted
            }, oncePerRun, cooldownSeconds, skipIfBusy);
        }

        public bool EnqueueVoiceBanner(string clipId, string speaker, string text, bool playRadioClicks = true,
            Action onStarted = null, Action onCompleted = null)
        {
            NormalizeSpeaker(speaker, out string cleanSpeaker, out var tone);
            if (playRadioClicks && tone == DialogueAudioTone.PlayerThought) tone = DialogueAudioTone.RealRadio;
            return Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                BannerSpeaker = cleanSpeaker,
                BannerText = text,
                HasExplicitTone = true,
                Tone = tone,
                PlayRadioClicks = playRadioClicks,
                OnStarted = onStarted,
                OnCompleted = onCompleted
            });
        }

        /// <summary>
        /// Used by opening comic cards when advancing or skipping pages.
        /// Returns the computed typewriter + reading duration (zero external TTS clips).
        /// </summary>
        public float PlayIntroLine(string clipId, string captionText = null)
        {
            ClearIntroOnly();
            float duration = ComputeDisplayDuration(captionText, DialogueAudioTone.IntroCard);
            Enqueue(new VoiceRequest
            {
                ClipId = clipId,
                Caption = captionText,
                IsIntro = true,
                HasExplicitTone = true,
                Tone = DialogueAudioTone.IntroCard,
                VolumeScale = 1f
            });
            if (active == null && gapRemaining <= 0f && queue.Count > 0)
                BeginNext();
            return duration;
        }

        public void StopIntro() => ClearIntroOnly();

        public void StopAllAndClear()
        {
            if (bedSource != null && bedSource.isPlaying) bedSource.Stop();
            active = null;
            activeElapsed = 0f;
            activeDuration = 0f;
            gapRemaining = 0f;
            queue.Clear();
            hud?.ClearVoice();
        }

        private void ClearIntroOnly()
        {
            if (active != null && active.IsIntro)
            {
                if (bedSource != null && bedSource.isPlaying) bedSource.Stop();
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
            EnqueueDialogue("vo_plr_04_gate", "YOU", "Chained shut. Need another way over this wall.", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerOwnVoiceRealization() =>
            EnqueueDialogue("vo_plr_05_ownvoice", "YOU", "Wait... why did that sound like me?", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerWrongCrateHit() =>
            EnqueueDialogue("vo_plr_06_crate_hit", "YOU", "Ah! Rotten wood. Damn it!", DialogueAudioTone.PlayerThought, cooldownSeconds: 8f, skipIfBusy: true);

        public void TriggerGuttedRadio() =>
            EnqueueDialogue("vo_plr_11_gutted", "YOU", "Radio's ripped out. Wait... the Jeep still had one.", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerJournalMatched() =>
            EnqueueDialogue("vo_plr_14_journal", "YOU", "The tear fits... that's my handwriting. I sent this to myself.", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerRelaysSolved() =>
            EnqueueDialogue("vo_plr_16_relays", "YOU", "All five relays green. Reach the mainland... please!", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerMayday() =>
            EnqueueDialogue("vo_plr_mayday", "YOU", "Mayday. Station Three. Small boat off the north reef. Don't let it steer for the cliff lights.", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerLabradorBarkHeard() =>
            EnqueueDialogue("vo_plr_lab_01", "YOU", "What is that barking sound? Maybe I should go and check.", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerLabradorFleeCall() =>
            EnqueueDialogue("vo_plr_lab_02", "YOU", "Wait, where are you going?!", DialogueAudioTone.PlayerThought, oncePerRun: true);

        public void TriggerDeskMimicTrap() =>
            EnqueueDialogue("vo_desk_mimic_trap", "RADIO", "Thank you. Now we know exactly where you are.", DialogueAudioTone.MimicRadio, cooldownSeconds: 6f, playRadioClicks: false);

        public void TriggerSosReply(bool lastSignalLoop, string captionText)
        {
            string clipId = lastSignalLoop ? "vo_reply_l2_beacon" : "vo_reply_l1_shore";
            ParseSpeakerAndBody(captionText, out _, out string body, out _);
            if (lastSignalLoop)
                EnqueueDialogue(clipId, "COAST GUARD  \u00b7  RADIO", body, DialogueAudioTone.RealRadio, playRadioClicks: true);
            else
                // Loop 1 shore call is the Mimic: neutral RADIO nameplate (zero color spoiler), eerie clean audio!
                EnqueueDialogue(clipId, "RADIO", body, DialogueAudioTone.MimicRadio, playRadioClicks: false);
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
                        EnqueueDialogue("vo_plr_03_washout", "YOU", "Road's washed out. Have to go back.", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    break;
                case nameof(RoadBackState.FuseCollected):
                    EnqueueDialogue("vo_plr_07_fuse", "YOU", "Got it. Station fuse. Keep moving.", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    break;
                case nameof(RoadBackState.GeneratorRunning):
                    EnqueueDialogue("vo_plr_09_generator", "YOU", "Too loud! Get to the radio room, now!", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    break;
                case nameof(RoadBackState.RadioRoomLatched):
                    EnqueueDialogue("vo_plr_10_latch", "YOU", "Okay... it's bolted. He can't get in.", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    break;
                case nameof(RoadBackState.JeepBrakesFailed):
                    EnqueueDialogue("vo_plr_13_brake_fail", "YOU", "No, no, no! The pedal's dead! No brakes!", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    break;
            }
        }

        private void OnJeepDriveRequested(JeepLeg leg)
        {
            if (leg == JeepLeg.Up)
                EnqueueDialogue("vo_plr_12_jeep_up", "YOU", "Come on... it started. Hold together.", DialogueAudioTone.PlayerThought, oncePerRun: true);
        }

        private void OnCheckpointRestored()
        {
            StopAllAndClear();
        }

        private void OnDied()
        {
            StopAllAndClear();
        }

        // ---- Frame update: strict single-line sequential playback ----

        private void Update()
        {
            if (state == null) state = RoadBackState.Instance;
            if (hud == null) hud = FindAnyObjectByType<RoadBackHUD>();

            bool paused = state != null && state.IsPaused;
            if (paused)
            {
                if (!wasPaused && bedSource != null && bedSource.isPlaying)
                {
                    bedSource.Pause();
                    wasPaused = true;
                }
                return;
            }
            if (wasPaused)
            {
                wasPaused = false;
                if (bedSource != null && active != null && bedSource.clip != null) bedSource.UnPause();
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
                        EnqueueDialogue("vo_plr_15_loop2_wake", "YOU", "Back on the shore. That wasn't rescue, I crashed that Jeep myself. Check under the tarp by the wreck.", DialogueAudioTone.PlayerThought, oncePerRun: true);
                    else
                        EnqueueDialogue("vo_plr_01_wake", "YOU", "Ugh... my head. What crashed up on the road?", DialogueAudioTone.PlayerThought, oncePerRun: true);
                }
            }

            // First reaching the crashed Station Three Jeep in Loop 1.
            if (!wreckLineTriggered && !RoadBackState.IsLastSignalLoop && state.WreckReached)
            {
                wreckLineTriggered = true;
                EnqueueDialogue("vo_plr_02_wreck", "YOU", "A station Jeep... headlights still on. Who was driving this?", DialogueAudioTone.PlayerThought, oncePerRun: true);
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
                EnqueueDialogue("vo_plr_08_spotted", "YOU", "Oh god, he saw me! Run!", DialogueAudioTone.PlayerThought,
                    oncePerRun: false, cooldownSeconds: 35f, skipIfBusy: true);
            }
            wasButcherChasing = chasing;
        }

        private void TickPlayback()
        {
            if (active != null)
            {
                UpdateBedVolume();

                float dt = active.IsIntro ? Time.unscaledDeltaTime : Time.deltaTime;
                activeElapsed += dt;

                if (activeElapsed < activeDuration) return;

                if (bedSource != null && bedSource.isPlaying) bedSource.Stop();
                if (active.PlayRadioClicks && activeTone == DialogueAudioTone.RealRadio && RoadBackAudio.Instance != null)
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

        private void UpdateBedVolume()
        {
            if (bedSource == null || !bedSource.isPlaying) return;
            float baseGain = activeTone == DialogueAudioTone.RealRadio ? RealRadioStaticGain
                : activeTone == DialogueAudioTone.MimicRadio ? MimicCleanHumGain : 0f;
            // Fade bed softly over the last 0.25s of the line.
            float remaining = Mathf.Max(0f, activeDuration - activeElapsed);
            float fade = remaining < 0.25f ? remaining / 0.25f : 1f;
            bedSource.volume = baseGain * fade * active.VolumeScale * RoadBackGraphicsSettings.CurrentSfxVolume;
        }

        private void BeginNext()
        {
            if (queue.Count == 0) return;
            active = queue.Dequeue();
            activeElapsed = 0f;

            string speaker;
            string body;
            DialogueAudioTone tone;
            if (!string.IsNullOrEmpty(active.BannerText))
            {
                speaker = active.BannerSpeaker ?? "RADIO";
                body = active.BannerText;
                if (active.HasExplicitTone)
                {
                    tone = active.Tone;
                }
                else
                {
                    NormalizeSpeaker(speaker, out speaker, out tone);
                    if (active.PlayRadioClicks && tone == DialogueAudioTone.PlayerThought)
                        tone = DialogueAudioTone.RealRadio;
                }
            }
            else
            {
                ParseSpeakerAndBody(active.Caption, out speaker, out body, out tone);
                if (active.HasExplicitTone) tone = active.Tone;
                else if (active.PlayRadioClicks && tone == DialogueAudioTone.PlayerThought)
                    tone = DialogueAudioTone.RealRadio;
            }

            activeTone = tone;
            activeDuration = ComputeDisplayDuration(body, tone);

            // Audio bed: crackling storm static for RealRadio, eerie dead-clean hum for MimicRadio, silent bed for Player/Intro.
            if (bedSource != null)
            {
                bedSource.Stop();
                var audio = RoadBackAudio.Instance;
                if (audio != null && tone == DialogueAudioTone.RealRadio)
                {
                    if (active.PlayRadioClicks)
                        audio.PlayUi(audio.RadioClickClip, 0.52f);
                    bedSource.clip = audio.RadioStaticLoop;
                    bedSource.loop = true;
                    bedSource.volume = RealRadioStaticGain * active.VolumeScale * RoadBackGraphicsSettings.CurrentSfxVolume;
                    bedSource.Play();
                }
                else if (audio != null && tone == DialogueAudioTone.MimicRadio)
                {
                    bedSource.clip = audio.MimicCleanHumLoop;
                    bedSource.loop = true;
                    bedSource.volume = MimicCleanHumGain * active.VolumeScale * RoadBackGraphicsSettings.CurrentSfxVolume;
                    bedSource.Play();
                }
            }

            if (!active.IsIntro && !string.IsNullOrEmpty(body))
            {
                LastSpokenSpeaker = speaker;
                LastSpokenText = body;
                spokenHistory.Add(body);
                if (spokenHistory.Count > 32) spokenHistory.RemoveAt(0);

                if (hud != null)
                    hud.ShowVoice(speaker, body, activeDuration, tone);
                else if (state != null)
                    state.AddCaption($"{speaker}  \u00b7  {body}", activeDuration);
            }

            active.OnStarted?.Invoke();
        }
    }
}
