using UnityEngine;

namespace FWF.RoadBack
{
    public enum BreakerToggleResult
    {
        Ok,
        Ready,
        ShortedTrip,
        OverloadTrip
    }

    /// <summary>
    /// Station generator amperage load-balancing breaker board.
    /// Must isolate the yard fault, select Dispatch, avoid the shorted breaker,
    /// and combine clean breakers to hit the exact TargetAmps (12A).
    /// </summary>
    public sealed class GeneratorBreakerLogic
    {
        public const int TargetAmps = 12;

        public readonly struct BreakerSpec
        {
            public readonly string Label;
            public readonly int Amps;
            public readonly bool IsShorted;

            public BreakerSpec(string label, int amps, bool isShorted)
            {
                Label = label;
                Amps = amps;
                IsShorted = isShorted;
            }
        }

        // Clean combinations summing to 12A without the shorted 5A Relay Aux: 7A + 3A + 2A = 12A!
        // (7A + 5A = 12A and 5A + 4A + 3A = 12A both trap the player if they ignore the shorted-relay notice!)
        public static readonly BreakerSpec[] DefaultSpecs =
        {
            new BreakerSpec("Floodlight", 2, false),
            new BreakerSpec("Pump Bus", 3, false),
            new BreakerSpec("Cabin Heater", 4, false),
            new BreakerSpec("Yard Aux (SHORTED)", 5, true),
            new BreakerSpec("Tower Feed", 7, false)
        };

        private readonly BreakerSpec[] specs;
        private readonly bool[] active;

        public int Count => specs.Length;
        public bool IsOn(int index) => index >= 0 && index < active.Length && active[index];
        public BreakerSpec Spec(int index) => specs[index];
        public int TripCount { get; private set; }

        public int CurrentAmps
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < specs.Length; i++)
                    if (active[i]) sum += specs[i].Amps;
                return sum;
            }
        }

        public bool IsBalanced => CurrentAmps == TargetAmps && !HasActiveShort();

        public GeneratorBreakerLogic(BreakerSpec[] customSpecs = null)
        {
            specs = customSpecs ?? DefaultSpecs;
            active = new bool[specs.Length];
        }

        public BreakerToggleResult Toggle(int index)
        {
            if (index < 0 || index >= active.Length) return BreakerToggleResult.Ok;
            active[index] = !active[index];
            if (!active[index]) return IsBalanced ? BreakerToggleResult.Ready : BreakerToggleResult.Ok;

            if (specs[index].IsShorted)
            {
                TripAll();
                return BreakerToggleResult.ShortedTrip;
            }

            if (CurrentAmps > TargetAmps)
            {
                TripAll();
                return BreakerToggleResult.OverloadTrip;
            }

            return IsBalanced ? BreakerToggleResult.Ready : BreakerToggleResult.Ok;
        }

        public void SolveBalancedForTest()
        {
            for (int i = 0; i < active.Length; i++) active[i] = false;
            // 2A + 3A + 7A = 12A (all non-shorted)
            if (specs.Length >= 5)
            {
                active[0] = true;
                active[1] = true;
                active[4] = true;
            }
        }

        private void TripAll()
        {
            TripCount++;
            for (int i = 0; i < active.Length; i++) active[i] = false;
        }

        private bool HasActiveShort()
        {
            for (int i = 0; i < specs.Length; i++)
                if (active[i] && specs[i].IsShorted) return true;
            return false;
        }
    }
}
