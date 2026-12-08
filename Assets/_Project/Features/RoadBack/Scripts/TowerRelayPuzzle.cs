using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Last-signal loop, top of the tower: three relay switches and three lamps. Each switch flips some lamps.
    /// Light all three to route the transmitter to the mainland, then key the mayday on the transmitter box.
    /// Built at runtime by RoadBackLastSignalLoop, so it never touches the scene file.
    /// </summary>
    public class TowerRelayPuzzle : MonoBehaviour
    {
        // Which lamps each switch flips. Switch 3 flips only the last lamp, so every pattern is reachable.
        public static readonly int[][] SwitchFlips = { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 2 } };
        // Middle lamp starts lit. One answer: the first two switches, in any order.
        public static readonly bool[] StartLamps = { false, true, false };

        private readonly bool[] lamps = new bool[3];
        private Renderer[] lampRenderers;
        private static readonly Color LampOn = new Color(1f, 0.78f, 0.28f);
        private static readonly Color LampOff = new Color(0.08f, 0.07f, 0.06f);

        public bool Solved => lamps[0] && lamps[1] && lamps[2];
        public bool IsLampOn(int index) => lamps[index];

        public void Setup(Renderer[] lampRenderers)
        {
            this.lampRenderers = lampRenderers;
            StartLamps.CopyTo(lamps, 0);
            RefreshLamps();
        }

        public void Flip(int switchIndex)
        {
            if (Solved || switchIndex < 0 || switchIndex >= SwitchFlips.Length) return;
            foreach (int lamp in SwitchFlips[switchIndex]) lamps[lamp] = !lamps[lamp];
            RefreshLamps();

            var state = RoadBackState.Instance;
            if (RoadBackAudio.Instance != null)
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.DoorLatchClip, transform.position, 0.5f, 12f, Solved ? 1.2f : 0.9f);
            if (Solved && state != null)
                state.AddCaption("[All three relays hum. The transmitter's mainland light comes on.]", 3.6f);
        }

        private void RefreshLamps()
        {
            if (lampRenderers == null) return;
            for (int i = 0; i < lampRenderers.Length && i < lamps.Length; i++)
                if (lampRenderers[i] != null) lampRenderers[i].material.color = lamps[i] ? LampOn : LampOff;
        }
    }
}
