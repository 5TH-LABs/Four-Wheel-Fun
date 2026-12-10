using System;
using UnityEngine;

namespace FWF.RoadBack
{
    public enum PadlockFeedback
    {
        Tick,
        Catch,
        Click,
        TumblerSet,
        Unlocked,
        OvershootSnap,
        WrongEngageSnap
    }

    public enum PryResult
    {
        Working,
        Cracked,
        Opened
    }

    /// <summary>
    /// Deterministic state machine for the 3-tumbler rotary padlock (Stage 2)
    /// and rotten-lid pry tension bar (Stage 3) on each camp crate.
    /// </summary>
    public sealed class CampCrateLockLogic
    {
        public const int DialSize = 40;
        public const int TumblerCount = 3;

        private readonly int[] code;
        private bool hadCatch;

        public int Dial { get; private set; }
        public int TumblerIndex { get; private set; }
        public int LastDirection { get; private set; }
        public bool Unlocked => TumblerIndex >= TumblerCount;
        public int ExpectedDirection => TumblerIndex % 2 == 0 ? 1 : -1;
        public float PryProgress { get; private set; }
        public float WoodStrain { get; private set; }
        public int CrackCount { get; private set; }

        public int CodeAt(int index) => code[Mathf.Clamp(index, 0, code.Length - 1)];

        public CampCrateLockLogic(int c0, int c1, int c2)
        {
            code = new[] { Wrap(c0), Wrap(c1), Wrap(c2) };
            Dial = 0;
        }

        public static int[] GenerateCombination(System.Random rng)
        {
            int c0 = rng.Next(4, 36);
            int c1 = Wrap(c0 + rng.Next(10, 26));
            int c2 = Wrap(c1 + rng.Next(10, 26));
            return new[] { c0, c1, c2 };
        }

        public int CurrentDistance
        {
            get
            {
                if (Unlocked) return 0;
                int target = code[TumblerIndex];
                int diff = Mathf.Abs(Dial - target);
                return Mathf.Min(diff, DialSize - diff);
            }
        }

        public bool OnSweetSpot => !Unlocked && CurrentDistance == 0 && LastDirection == ExpectedDirection;

        public float CatchProximity01
        {
            get
            {
                if (Unlocked || LastDirection != ExpectedDirection) return 0f;
                int d = CurrentDistance;
                if (d == 0) return 1f;
                if (d <= 2) return 1f - d / 3f;
                return 0f;
            }
        }

        public PadlockFeedback Turn(int steps)
        {
            if (Unlocked || steps == 0) return PadlockFeedback.Tick;
            int dir = Math.Sign(steps);
            Dial = Wrap(Dial + steps);
            LastDirection = dir;

            int dist = CurrentDistance;
            if (dir == ExpectedDirection)
            {
                if (dist == 0)
                {
                    hadCatch = true;
                    return PadlockFeedback.Click;
                }
                if (dist <= 2)
                {
                    hadCatch = true;
                    return PadlockFeedback.Catch;
                }
            }

            if (hadCatch && (dist >= 3 || dir != ExpectedDirection))
            {
                hadCatch = false;
                return PadlockFeedback.OvershootSnap;
            }

            return PadlockFeedback.Tick;
        }

        public PadlockFeedback TryEngage()
        {
            if (Unlocked) return PadlockFeedback.Unlocked;
            bool withinDetent = !Unlocked && CurrentDistance <= 1 && LastDirection == ExpectedDirection;
            if (OnSweetSpot || withinDetent)
            {
                Dial = code[TumblerIndex];
                hadCatch = false;
                TumblerIndex++;
                return Unlocked ? PadlockFeedback.Unlocked : PadlockFeedback.TumblerSet;
            }

            hadCatch = false;
            TumblerIndex = Mathf.Max(0, TumblerIndex - 1);
            return PadlockFeedback.WrongEngageSnap;
        }

        public PryResult TickPry(bool holding, float deltaTime)
        {
            if (!Unlocked || deltaTime <= 0f) return PryResult.Working;

            if (holding)
            {
                PryProgress = Mathf.Clamp01(PryProgress + 0.40f * deltaTime);
                WoodStrain = Mathf.Clamp01(WoodStrain + 0.52f * deltaTime);
                if (WoodStrain >= 1f)
                {
                    CrackCount++;
                    PryProgress = Mathf.Max(0f, PryProgress - 0.24f);
                    WoodStrain = 0.30f;
                    return PryResult.Cracked;
                }
                if (PryProgress >= 1f) return PryResult.Opened;
            }
            else
            {
                WoodStrain = Mathf.Max(0f, WoodStrain - 0.80f * deltaTime);
                PryProgress = Mathf.Max(0f, PryProgress - 0.04f * deltaTime);
            }

            return PryResult.Working;
        }

        public void ForceUnlockForTest()
        {
            TumblerIndex = TumblerCount;
            hadCatch = false;
        }

        public void ResetPry()
        {
            PryProgress = 0f;
            WoodStrain = 0f;
        }

        private static int Wrap(int value) => ((value % DialSize) + DialSize) % DialSize;
    }
}
