using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Procedural in-memory scratch audio synthesizer.
    /// Avoids System.IO / external asset bloat and works in both Windows64 and WebGL.
    /// </summary>
    public class RoadBackAudio : MonoBehaviour
    {
        /// <summary>The player's effects-volume setting, for sounds owned by other features.</summary>
        public static float SfxVolume => RoadBackGraphicsSettings.CurrentSfxVolume;

        public static RoadBackAudio Instance { get; private set; }

        private const int SampleRate = 22050;
        private const int OneShotPoolSize = 14;

        public AudioClip CabTuneClip { get; private set; }
        public AudioClip HazardClickClip { get; private set; }
        public AudioClip RainDrizzleLoop { get; private set; }
        public AudioClip RainHeavyLoop { get; private set; }
        public AudioClip RainLeavesLoop => RainDrizzleLoop;
        public AudioClip RainTinRoofLoop => RainHeavyLoop;
        public AudioClip WaterRumbleLoop { get; private set; }
        public AudioClip FootstepSoftClip { get; private set; }
        public AudioClip FootstepRockClip { get; private set; }
        public AudioClip FootstepPlankClip { get; private set; }
        public AudioClip BootScrapeClip { get; private set; }
        public AudioClip BranchSnapClip { get; private set; }
        public AudioClip TinTagRattleClip { get; private set; }
        public AudioClip GateRattleClip { get; private set; }
        public AudioClip GateSlamClip { get; private set; }
        public AudioClip GeneratorLoop { get; private set; }
        public AudioClip DoorLatchClip { get; private set; }
        public AudioClip DoorThudClip { get; private set; }
        public AudioClip RadioStaticLoop { get; private set; }
        public AudioClip WalkieShriekClip { get; private set; }
        public AudioClip DialogueTickClip { get; private set; }
        public AudioClip RadioTypeTickClip { get; private set; }
        public AudioClip MimicTypeTickClip { get; private set; }
        public AudioClip MimicCleanHumLoop { get; private set; }
        public AudioClip RescueTwoNoteClip { get; private set; }
        public AudioClip RadioClickClip { get; private set; }
        public AudioClip SosTransmitClip { get; private set; }
        public AudioClip TruckIdleLoop { get; private set; }
        public AudioClip TruckAccelerateClip { get; private set; }
        public AudioClip HelicopterClip { get; private set; }
        public AudioClip MetalDoorClip { get; private set; }
        public AudioClip ButcherGrowlClip { get; private set; }
        public AudioClip ButcherAlertGrowlClip { get; private set; }
        public AudioClip DogBarkClip { get; private set; }
        public AudioClip DogDoubleBarkClip { get; private set; }
        public AudioClip DogWarningBarkClip { get; private set; }
        private AudioClip equipClip;
        private AudioClip placeEquipmentClip;
        public float WreckEffectsGain { get; internal set; } = 1f;
        public float WreckMusicGain { get; internal set; } = 1f;

        private AudioSource uiSource;
        private AudioSource[] oneShotPool;
        private int nextPoolIndex;
        private readonly System.Collections.Generic.List<AudioClip> ownedProceduralClips = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.spatialBlend = 0f;
            uiSource.playOnAwake = false;

            InitOneShotPool();
            GenerateAllClips();
            HelicopterClip = Resources.Load<AudioClip>("RoadBack/Mix/Helicopter");
            MetalDoorClip = Resources.Load<AudioClip>("RoadBack/Mix/MetalDoor");
            equipClip = Resources.Load<AudioClip>("RoadBack/Mix/Equip");
            placeEquipmentClip = Resources.Load<AudioClip>("RoadBack/Mix/PlaceEquipment");
        }

        public void PlayEquipmentPlacement(Vector3 position) => PlayAtPoint(placeEquipmentClip, position, 0.45f, 9f);

        public void PlayEquip() => PlayUi(equipClip, 0.40f);

        private void InitOneShotPool()
        {
            oneShotPool = new AudioSource[OneShotPoolSize];
            for (int i = 0; i < OneShotPoolSize; i++)
            {
                var child = new GameObject($"PooledAudio3D_{i}");
                child.transform.SetParent(transform, false);
                var src = child.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                oneShotPool[i] = src;
            }
        }

        private void OnDestroy()
        {
            // NEW-1 / RB-20: Free ONLY procedurally synthesized AudioClip buffers on scene reload / Loop 2 transition
            // so native audio memory never leaks across loops (never touches Resources.Load assets).
            for (int i = 0; i < ownedProceduralClips.Count; i++)
            {
                if (ownedProceduralClips[i] != null) Destroy(ownedProceduralClips[i]);
            }
            ownedProceduralClips.Clear();

            if (Instance == this) Instance = null;
        }

        private AudioClip Own(AudioClip proceduralClip)
        {
            if (proceduralClip != null) ownedProceduralClips.Add(proceduralClip);
            return proceduralClip;
        }

        public void PlayUi(AudioClip clip, float volume = 0.7f, float pitch = 1f)
        {
            if (clip == null || uiSource == null) return;
            uiSource.pitch = pitch;
            uiSource.PlayOneShot(clip, volume * WreckEffectsGain * RoadBackGraphicsSettings.CurrentSfxVolume);
        }

        public void PlayAtPoint(
            AudioClip clip,
            Vector3 position,
            float volume = 0.8f,
            float maxDistance = 28f,
            float pitch = 1f,
            float minDistance = 2f,
            bool bypassWreckDucking = false)
        {
            if (clip == null || oneShotPool == null || oneShotPool.Length == 0) return;

            AudioSource chosen = null;
            for (int i = 0; i < oneShotPool.Length; i++)
            {
                int idx = (nextPoolIndex + i) % oneShotPool.Length;
                var candidate = oneShotPool[idx];
                if (candidate != null && !candidate.isPlaying)
                {
                    chosen = candidate;
                    nextPoolIndex = (idx + 1) % oneShotPool.Length;
                    break;
                }
            }

            if (chosen == null)
            {
                chosen = oneShotPool[nextPoolIndex];
                nextPoolIndex = (nextPoolIndex + 1) % oneShotPool.Length;
            }
            if (chosen == null) return;

            float duck = bypassWreckDucking ? 1f : WreckEffectsGain;
            chosen.transform.position = position;
            chosen.clip = clip;
            chosen.volume = Mathf.Clamp01(volume * duck * RoadBackGraphicsSettings.CurrentSfxVolume);
            chosen.pitch = pitch;
            chosen.minDistance = Mathf.Max(0.5f, minDistance);
            chosen.maxDistance = Mathf.Max(chosen.minDistance + 1f, maxDistance);
            chosen.Play();
        }

        private void GenerateAllClips()
        {
            // Three descending notes from the car cab (E4 -> D4 -> B3)
            CabTuneClip = Own(MakeNotes("CabTune", new[] { 329.63f, 293.66f, 246.94f }, 0.45f, 0.12f, 0.35f, true));
            HazardClickClip = Own(MakeClick("HazardClick", 0.08f, 920f, 0.35f));
            // Distinct soft rain-on-leaves foliage patter vs resonant metallic rain-on-tin-roof downpour!
            RainDrizzleLoop = Own(MakeLeavesRain("RainLeaves", 3.0f, 0.22f));
            RainHeavyLoop = Own(MakeTinRoofRain("RainTinRoof", 3.0f, 0.44f));
            WaterRumbleLoop = Own(MakeFilteredNoise("WaterRumble", 2.5f, 0.35f, 0.08f));
            FootstepSoftClip = Own(MakeThud("FootstepSoft", 0.11f, 110f, 0.25f));
            FootstepRockClip = Own(MakeThud("FootstepRock", 0.10f, 220f, 0.32f));
            FootstepPlankClip = Own(MakeThud("FootstepPlank", 0.17f, 165f, 0.65f));
            BootScrapeClip = Own(MakeScrape("BootScrape", 0.32f, 520f, 0.55f));
            BranchSnapClip = Own(MakeSnap("BranchSnap", 0.18f, 0.7f));
            TinTagRattleClip = Own(MakeMetallic("TinTagRattle", 0.45f, 1480f, 0.55f));
            GateRattleClip = Own(MakeMetallic("GateRattle", 0.75f, 410f, 0.52f));
            GateSlamClip = Own(MakeThud("GateSlam", 0.35f, 95f, 0.85f));
            GeneratorLoop = Resources.Load<AudioClip>("RoadBack/Mix/Generator") ??
                Own(MakeEngine("GeneratorLoop", 2.0f, 56f, 0.45f));
            DoorLatchClip = Own(MakeMetallic("DoorLatch", 0.22f, 880f, 0.65f));
            DoorThudClip = Own(MakeThud("DoorThud", 0.45f, 68f, 0.95f));
            RadioStaticLoop = Own(MakeFilteredNoise("RadioStatic", 2.0f, 0.24f, 0.85f));
            WalkieShriekClip = Own(MakeShriek("WalkieShriek", 0.8f, 0.72f));
            DialogueTickClip = Own(MakeDialogueTick("DialogueTick", 0.028f, 255f, 0.26f, staticNoise: 0f, glassy: false));
            RadioTypeTickClip = Own(MakeDialogueTick("RadioTypeTick", 0.032f, 840f, 0.30f, staticNoise: 0.42f, glassy: false));
            MimicTypeTickClip = Own(MakeDialogueTick("MimicTypeTick", 0.034f, 1180f, 0.24f, staticNoise: 0f, glassy: true));
            MimicCleanHumLoop = Own(MakeMimicCleanHum("MimicCleanHum", 2.0f, 164f, 0.14f));
            // Two-note rescue beacon pulse (A4 -> C#5)
            RescueTwoNoteClip = Own(MakeNotes("RescueTwoNote", new[] { 440f, 554.37f }, 0.22f, 0.14f, 0.4f, false));
            RadioClickClip = Own(MakeClick("RadioClick", 0.06f, 640f, 0.45f));
            SosTransmitClip = Own(MakeNotes("SosTransmit", new[] { 587.33f, 587.33f, 880f }, 0.35f, 0.18f, 0.42f, false));
            TruckIdleLoop = Own(MakeEngine("TruckIdle", 2.2f, 42f, 0.42f));
            TruckAccelerateClip = Own(MakeAccelerate("TruckAccel", 3.0f, 44f, 115f, 0.55f));
            ButcherGrowlClip = Own(MakeGrowl("ButcherGrowl", 1.45f, 76f, 58f, 0.58f));
            ButcherAlertGrowlClip = Own(MakeGrowl("ButcherAlertGrowl", 1.15f, 94f, 64f, 0.72f));
            DogBarkClip = Resources.Load<AudioClip>("RoadBack/Mix/DogBark") ??
                Own(MakeDogBark("DogBark", new[] { 0.0f }, new[] { 0.24f }, new[] { 235f }, 0.96f, false));
            DogDoubleBarkClip = Resources.Load<AudioClip>("RoadBack/Mix/DogDoubleBark") ??
                Own(MakeDogBark("DogDoubleBark", new[] { 0.0f, 0.34f }, new[] { 0.23f, 0.26f }, new[] { 230f, 255f }, 0.98f, false));
            DogWarningBarkClip = Resources.Load<AudioClip>("RoadBack/Mix/DogWarningBark") ??
                Own(MakeDogBark("DogWarningBark", new[] { 0.0f, 0.26f }, new[] { 0.22f, 0.28f }, new[] { 195f, 215f }, 1.0f, true));
        }

        private static AudioClip MakeNotes(string name, float[] freqs, float noteLen, float gapLen, float amp, bool warm)
        {
            int stepSamples = Mathf.RoundToInt((noteLen + gapLen) * SampleRate);
            int total = stepSamples * freqs.Length + Mathf.RoundToInt(0.3f * SampleRate);
            float[] data = new float[total];
            for (int n = 0; n < freqs.Length; n++)
            {
                int start = n * stepSamples;
                int len = Mathf.RoundToInt(noteLen * SampleRate);
                float f = freqs[n];
                for (int i = 0; i < len && start + i < total; i++)
                {
                    float t = i / (float)SampleRate;
                    float env = Mathf.Sin(Mathf.PI * (i / (float)len));
                    float s = Mathf.Sin(2f * Mathf.PI * f * t);
                    if (warm) s = 0.72f * s + 0.28f * Mathf.Sin(4f * Mathf.PI * f * t);
                    data[start + i] = s * env * amp;
                }
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeClick(string name, float duration, float freq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 45f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeDialogueTick(string name, float duration, float freq, float amp, float staticNoise, bool glassy)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x71D3A219u;
            float lp = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)total;
                float attack = u < 0.08f ? u / 0.08f : 1f;
                float env = attack * Mathf.Exp(-u * (glassy ? 5.2f : 7.5f));
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t);
                if (glassy)
                    tone = 0.65f * tone + 0.35f * Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t);
                else
                    tone = 0.78f * tone + 0.22f * Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t);

                float grit = 0f;
                if (staticNoise > 0f)
                {
                    seed = seed * 1664525u + 1013904223u;
                    float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                    lp += 0.35f * (rnd - lp);
                    grit = lp * staticNoise;
                }
                data[i] = (tone + grit) * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeMimicCleanHum(string name, float duration, float baseFreq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            // Exact integer cycles across the loop so it repeats with zero seam and zero static.
            float f1 = Mathf.Round(baseFreq * duration) / duration;
            float f2 = f1 * 2f;
            float f3 = f1 * 3f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0.62f * Mathf.Sin(2f * Mathf.PI * f1 * t)
                        + 0.26f * Mathf.Sin(2f * Mathf.PI * f2 * t)
                        + 0.12f * Mathf.Sin(2f * Mathf.PI * f3 * t);
                data[i] = s * amp;
            }
            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeLeavesRain(string name, float duration, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x3A9C5517u;
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < total; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                // Soft warm bandpass-like woodland foliage rustle + occasional soft leaf-drip pops
                lp1 += 0.28f * (rnd - lp1);
                lp2 += 0.05f * (lp1 - lp2);
                float rustle = (lp1 - lp2 * 0.65f);
                seed = seed * 1664525u + 1013904223u;
                float dropTrigger = ((seed >> 16) & 0xFFFF) / 65535f;
                float drip = dropTrigger > 0.9975f ? rnd * 0.55f : 0f;
                data[i] = (rustle * 0.85f + drip) * amp;
            }
            CrossfadeLoop(data);
            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeTinRoofRain(string name, float duration, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x71E4B22Du;
            float bp = 0f, prev = 0f;
            float ring1 = 0f, ring2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                // Crisp high-frequency corrugated sheet metal impacts + metallic 1.1kHz & 2.3kHz tin resonances
                bp += 0.58f * (rnd - bp);
                float high = bp - prev * 0.45f;
                prev = bp;

                seed = seed * 1664525u + 1013904223u;
                float pingRoll = ((seed >> 16) & 0xFFFF) / 65535f;
                if (pingRoll > 0.986f)
                {
                    ring1 = Mathf.Min(1f, ring1 + 0.55f);
                    ring2 = Mathf.Min(1f, ring2 + 0.40f);
                }
                ring1 *= 0.992f;
                ring2 *= 0.988f;
                float tinPing = ring1 * Mathf.Sin(2f * Mathf.PI * 1140f * t) + ring2 * Mathf.Sin(2f * Mathf.PI * 2380f * t);
                data[i] = (high * 0.55f + tinPing * 0.34f) * amp;
            }
            CrossfadeLoop(data);
            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void CrossfadeLoop(float[] data)
        {
            int fade = Mathf.Min(1024, data.Length / 8);
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = Mathf.Lerp(data[data.Length - fade + i], data[i], w);
            }
        }

        private static AudioClip MakeFilteredNoise(string name, float duration, float amp, float lpAlpha)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = (uint)(name.GetHashCode() ^ 0x51A7F3B1);
            float prev = 0f;
            for (int i = 0; i < total; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                prev += lpAlpha * (rnd - prev);
                data[i] = prev * amp;
            }
            // Crossfade loop ends smoothly
            int fade = Mathf.Min(1024, total / 8);
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = Mathf.Lerp(data[total - fade + i], data[i], w);
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeThud(string name, float duration, float startFreq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x1337BEEFu;
            float phase = 0f;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(startFreq, startFreq * 0.45f, i / (float)total);
                phase += 2f * Mathf.PI * f / SampleRate;
                float env = Mathf.Exp(-t * (8f / Mathf.Max(0.08f, duration)));
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                data[i] = (0.75f * Mathf.Sin(phase) + 0.25f * rnd) * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeScrape(string name, float duration, float freq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x9E3779B9u;
            float prev = 0f;
            for (int i = 0; i < total; i++)
            {
                float u = i / (float)total;
                float env = Mathf.Sin(Mathf.PI * u);
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                prev += 0.35f * (rnd - prev);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)SampleRate));
                data[i] = (0.65f * prev + 0.35f * tone * prev) * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeSnap(string name, float duration, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x77AA3311u;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 36f) + 0.4f * Mathf.Exp(-Mathf.Abs(t - 0.045f) * 60f);
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                data[i] = rnd * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Walkie feedback squeal: an instant onset, then an unstable high carrier that slides
        /// and hunts, saturated the way a small speaker driven too hard saturates. The caption
        /// in WalkieTuner has always said the walkie shrieks — this is that sound, generated
        /// rather than imported so it costs the WebGL build nothing.
        /// </summary>
        private static AudioClip MakeShriek(string name, float duration, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = 0x5BD1E995u;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)total;

                // All transient: an instant attack and a fast fall, never a swell.
                float env = u < 0.012f ? u / 0.012f : Mathf.Exp(-(u - 0.012f) * 4.2f);

                // The carrier climbs and wobbles — the hunting is what makes feedback hurt.
                float freq = 1400f + 700f * u + 90f * Mathf.Sin(2f * Mathf.PI * 11f * t);
                float s = Mathf.Sin(2f * Mathf.PI * freq * t)
                        + 0.45f * Mathf.Sin(2f * Mathf.PI * freq * 3f * t);

                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;

                // A driven speaker clips; it does not stay a clean sine.
                s = Mathf.Clamp(s * 1.9f, -1f, 1f) + 0.12f * rnd;
                data[i] = s * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeMetallic(string name, float duration, float baseFreq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 6.5f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 18f * t));
                float s = 0.5f * Mathf.Sin(2f * Mathf.PI * baseFreq * t)
                        + 0.3f * Mathf.Sin(2f * Mathf.PI * (baseFreq * 1.47f) * t)
                        + 0.2f * Mathf.Sin(2f * Mathf.PI * (baseFreq * 2.13f) * t);
                data[i] = s * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeEngine(string name, float duration, float baseFreq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)SampleRate;
                float chug = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 7f * t);
                float s = 0.6f * Mathf.Sin(2f * Mathf.PI * baseFreq * t)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * baseFreq * 2f * t)
                        + 0.15f * Mathf.Sin(2f * Mathf.PI * baseFreq * 3f * t);
                data[i] = s * chug * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeAccelerate(string name, float duration, float f0, float f1, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            float phase = 0f;
            for (int i = 0; i < total; i++)
            {
                float u = i / (float)total;
                float f = Mathf.Lerp(f0, f1, u * u);
                phase += 2f * Mathf.PI * f / SampleRate;
                float fadeOut = 1f - Mathf.SmoothStep(0.65f, 1f, u);
                data[i] = (0.65f * Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f)) * fadeOut * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeGrowl(string name, float duration, float startFreq, float endFreq, float amp)
        {
            int total = Mathf.RoundToInt(duration * SampleRate);
            float[] data = new float[total];
            uint seed = (uint)(name.GetHashCode() ^ 0x6B4D219Du);
            float phase = 0f;
            float lp = 0f, prev = 0f;
            for (int i = 0; i < total; i++)
            {
                float u = i / (float)total;
                float t = i / (float)SampleRate;
                float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f));
                float release = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.62f) / 0.38f));
                // Guttural vocal-cord pulse modulation (19-23 Hz rasp)
                float rasp = 0.68f + 0.32f * Mathf.Sin(2f * Mathf.PI * (20f + 4f * Mathf.Sin(t * 3.1f)) * t);
                float env = attack * release * rasp;

                float f = Mathf.Lerp(startFreq, endFreq, Mathf.SmoothStep(0f, 1f, u));
                phase += 2f * Mathf.PI * f / SampleRate;
                float voice = 0.52f * Mathf.Sin(phase)
                            + 0.28f * Mathf.Sin(phase * 2.01f)
                            + 0.14f * Mathf.Sin(phase * 3.04f)
                            + 0.08f * Mathf.Sin(phase * 4.5f);
                // Soft wave-shaping grit
                voice = Mathf.Clamp(voice * 1.35f, -0.95f, 0.95f);

                // Bandpass breathy throat air
                seed = seed * 1664525u + 1013904223u;
                float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                lp += 0.24f * (rnd - lp);
                float breath = lp - prev * 0.72f;
                prev = lp;

                data[i] = (voice * 0.76f + breath * 0.38f) * env * amp;
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeDogBark(string name, float[] offsets, float[] durations, float[] baseFreqs, float amp, bool harsh)
        {
            float endTime = 0f;
            for (int b = 0; b < offsets.Length; b++)
                endTime = Mathf.Max(endTime, offsets[b] + durations[b] + 0.08f);

            int total = Mathf.Max(1, Mathf.RoundToInt(endTime * SampleRate));
            float[] data = new float[total];
            uint seed = (uint)(name.GetHashCode() ^ 0x4D2A9C13u);

            for (int b = 0; b < offsets.Length; b++)
            {
                int startSample = Mathf.RoundToInt(offsets[b] * SampleRate);
                int len = Mathf.RoundToInt(durations[b] * SampleRate);
                float fBase = baseFreqs[b];
                float phase = 0f;

                // Two-pole vocal-tract resonators (F1 chest formant ~580 Hz, F2 muzzle formant ~1280 Hz)
                float f1 = harsh ? 510f : 600f;
                float f2 = harsh ? 1180f : 1340f;
                float r1 = 0.92f, r2 = 0.88f;
                float a11 = -2f * r1 * Mathf.Cos(2f * Mathf.PI * f1 / SampleRate);
                float a12 = r1 * r1;
                float a21 = -2f * r2 * Mathf.Cos(2f * Mathf.PI * f2 / SampleRate);
                float a22 = r2 * r2;
                float y1_1 = 0f, y1_2 = 0f;
                float y2_1 = 0f, y2_2 = 0f;
                float noiseLp = 0f;

                for (int i = 0; i < len && startSample + i < total; i++)
                {
                    float u = i / (float)len;
                    float t = i / (float)SampleRate;

                    // Percussive canine bark envelope: crisp chest burst, brief sustain, quick taper
                    float attack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.11f));
                    float decay = Mathf.Exp(-Mathf.Max(0f, u - 0.14f) * (harsh ? 4.4f : 5.2f));
                    float tailCut = 1f - Mathf.SmoothStep(0.84f, 1f, u);
                    float env = attack * decay * tailCut;

                    // Arch pitch contour (quick rise to bark peak, then steep fall: "WOO-of")
                    float pitchArc = u < 0.24f
                        ? Mathf.Lerp(0.95f, 1.42f, Mathf.SmoothStep(0f, 1f, u / 0.24f))
                        : Mathf.Lerp(1.42f, 0.66f, Mathf.SmoothStep(0f, 1f, (u - 0.24f) / 0.76f));
                    float freq = fBase * pitchArc;
                    phase += freq / SampleRate;
                    if (phase >= 1f) phase -= 1f;

                    // Rich glottal saw/pulse excitation with vocal roughness
                    float glottal = (2f * phase - 1f) * 0.55f + Mathf.Sin(2f * Mathf.PI * phase) * 0.45f;
                    if (harsh)
                    {
                        float rasp = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 34f * t);
                        glottal = Mathf.Clamp(glottal * 1.65f, -1f, 1f) * rasp;
                    }

                    // Breathy muzzle puff noise (strongest at bark onset)
                    seed = seed * 1664525u + 1013904223u;
                    float rnd = ((seed >> 8) & 0xFFFFFF) / (float)0x7FFFFF - 1f;
                    noiseLp += 0.34f * (rnd - noiseLp);
                    float puff = noiseLp * (0.45f + 0.9f * Mathf.Exp(-u * 9f));

                    float exc = glottal * 0.74f + puff * (harsh ? 0.52f : 0.38f);

                    float out1 = exc * 0.22f - a11 * y1_1 - a12 * y1_2;
                    y1_2 = y1_1;
                    y1_1 = out1;

                    float out2 = exc * 0.16f - a21 * y2_1 - a22 * y2_2;
                    y2_2 = y2_1;
                    y2_1 = out2;

                    float sample = (out1 * 0.78f + out2 * 0.48f + exc * 0.28f) * env * amp;
                    // Soft saturation so barks punch cleanly without clipping
                    sample = sample / (1f + Mathf.Abs(sample) * 0.38f);
                    data[startSample + i] = Mathf.Clamp(data[startSample + i] + sample, -0.98f, 0.98f);
                }
            }

            // Normalize waveform cleanly to strong peak loudness so dog barks carry clearly over storm ambience
            float peak = 0f;
            for (int i = 0; i < total; i++)
            {
                float a = Mathf.Abs(data[i]);
                if (a > peak) peak = a;
            }
            if (peak > 0.001f)
            {
                float norm = Mathf.Clamp(amp, 0.5f, 0.98f) / peak;
                for (int i = 0; i < total; i++)
                    data[i] = Mathf.Clamp(data[i] * norm, -0.98f, 0.98f);
            }

            var clip = AudioClip.Create(name, total, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
