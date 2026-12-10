using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Last-signal loop, top of the tower: 5-switch, 5-lamp full-rank coupled relay matrix with storm surges.
    /// Every switch flips 3 coupled lamps; the matrix is invertible over GF(2), so every state (even after
    /// a storm surge) is guaranteed uniquely solvable. From StartLamps, the unique minimum solution is 3 switches (0, 3, 4).
    /// </summary>
    public class TowerRelayPuzzle : MonoBehaviour
    {
        public const int RelayCount = 5;
        public const float StormSurgeInterval = 18f;

        // Full-rank 5x5 cyclic coupling matrix over GF(2)
        public static readonly int[][] SwitchFlips =
        {
            new[] { 0, 1, 2 },
            new[] { 1, 2, 3 },
            new[] { 2, 3, 4 },
            new[] { 0, 3, 4 },
            new[] { 0, 1, 4 }
        };

        // Start state: 2 lit, 3 dark. Unique solution: throw relays 1, 4, 5 (indices 0, 3, 4) in any order.
        public static readonly bool[] StartLamps = { false, true, false, false, true };

        private readonly bool[] lamps = new bool[RelayCount];
        private Renderer[] lampRenderers;
        private Renderer[] surgeBeaconRenderers;
        private bool engaged;
        private float surgeTimer = StormSurgeInterval;
        private bool surgeWarned;
        private int surgeStep;

        private static readonly Color LampOn = new Color(1f, 0.78f, 0.28f);
        private static readonly Color LampOff = new Color(0.08f, 0.07f, 0.06f);
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public int LampCount => lamps.Length;
        public int SwitchCount => SwitchFlips.Length;
        public bool Solved => lamps[0] && lamps[1] && lamps[2] && lamps[3] && lamps[4];
        public float SurgeCountdown => engaged && !Solved ? surgeTimer : StormSurgeInterval;
        public int SurgeCount { get; private set; }
        public bool IsLampOn(int index) => index >= 0 && index < lamps.Length && lamps[index];

        public void Setup(Renderer[] renderers, Renderer[] surgeBeacons = null)
        {
            lampRenderers = renderers;
            surgeBeaconRenderers = surgeBeacons;
            StartLamps.CopyTo(lamps, 0);
            engaged = false;
            surgeTimer = StormSurgeInterval;
            surgeWarned = false;
            RefreshLamps();
            RefreshSurgeBeacons(0f);
        }

        public void Flip(int switchIndex)
        {
            if (Solved || switchIndex < 0 || switchIndex >= SwitchFlips.Length) return;
            engaged = true;
            foreach (int lamp in SwitchFlips[switchIndex]) lamps[lamp] = !lamps[lamp];
            RefreshLamps();

            var state = RoadBackState.Instance;
            if (RoadBackAudio.Instance != null)
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.55f, 14f, Solved ? 1.25f : 0.9f);
            if (Solved && state != null)
            {
                state.AddCaption("[All five relays lock in phase! The mainland transmitter light comes on.]", 4.0f);
                RoadBackVoicePlayer.Instance?.TriggerRelaysSolved();
            }
        }

        public void TriggerStormSurgeForTest(int lampIndex)
        {
            if (Solved) return;
            int idx = ((lampIndex % RelayCount) + RelayCount) % RelayCount;
            lamps[idx] = !lamps[idx];
            SurgeCount++;
            surgeTimer = StormSurgeInterval;
            surgeWarned = false;
            RefreshLamps();
        }

        private void Update()
        {
            if (!engaged || Solved) return;
            var state = RoadBackState.Instance;
            if (state != null && (state.IsPaused || state.IsInStartFlow || state.EndingPlayed)) return;

            surgeTimer -= Time.deltaTime;
            if (!surgeWarned && surgeTimer <= 3f)
            {
                surgeWarned = true;
                if (RoadBackAudio.Instance != null)
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.5f, 16f, 1.5f);
                state?.AddCaption("[Static crackles along the tower bus — storm surge incoming!]", 2.8f);
            }

            if (surgeTimer <= 3f)
            {
                float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
                RefreshSurgeBeacons(flash);
            }
            else
            {
                RefreshSurgeBeacons(0f);
            }

            if (surgeTimer <= 0f)
            {
                int flipIndex = (surgeStep++ * 2 + 1) % RelayCount;
                TriggerStormSurgeForTest(flipIndex);
                if (lampRenderers != null && flipIndex < lampRenderers.Length && lampRenderers[flipIndex] != null)
                {
                    RoadBackPropVisuals.SpawnSparks(lampRenderers[flipIndex].transform.position, new Color(0.42f, 0.80f, 1.0f), 24, 2.8f, 0.016f);
                }
                if (RoadBackAudio.Instance != null)
                    RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.GateSlamClip, transform.position, 0.85f, 22f, 1.4f);
                state?.AddCaption($"[STORM SURGE! Relay lamp {flipIndex + 1} tripped out of phase!]", 3.2f);
            }
        }

        private void RefreshSurgeBeacons(float intensity01)
        {
            if (surgeBeaconRenderers == null) return;
            Color onCol = new Color(1f, 0.16f, 0.10f);
            Color offCol = new Color(0.18f, 0.06f, 0.05f);
            for (int i = 0; i < surgeBeaconRenderers.Length; i++)
            {
                var r = surgeBeaconRenderers[i];
                if (r == null) continue;
                RoadBackPropVisuals.SetRendererGlow(r,
                    intensity01 > 0.05f ? onCol : offCol,
                    intensity01 > 0.05f ? onCol * (2.8f * intensity01) : Color.black);
            }
        }

        private void RefreshLamps()
        {
            if (lampRenderers == null) return;
            for (int i = 0; i < lampRenderers.Length && i < lamps.Length; i++)
            {
                var r = lampRenderers[i];
                if (r == null) continue;
                RoadBackPropVisuals.SetRendererGlow(r,
                    lamps[i] ? LampOn : LampOff,
                    lamps[i] ? LampOn * 2.2f : Color.black);
            }
            if (Solved) RefreshSurgeBeacons(0f);
        }
    }
}
