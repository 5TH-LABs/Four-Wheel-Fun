using System.Collections.Generic;
using NUnit.Framework;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class RoadBackMiniGameTests
    {
        [Test]
        public void CampCrateLock_RequiresCorrectDirectionsAndPryTensionControl()
        {
            var lockLogic = new CampCrateLockLogic(5, 35, 12);
            Assert.AreEqual(1, lockLogic.ExpectedDirection);

            // Turn clockwise to 5
            PadlockFeedback last = PadlockFeedback.Tick;
            for (int i = 0; i < 5; i++) last = lockLogic.Turn(1);
            Assert.AreEqual(PadlockFeedback.Click, last);
            Assert.IsTrue(lockLogic.OnSweetSpot);
            Assert.AreEqual(PadlockFeedback.TumblerSet, lockLogic.TryEngage());
            Assert.AreEqual(1, lockLogic.TumblerIndex);
            Assert.AreEqual(-1, lockLogic.ExpectedDirection);

            // Wrong engage drops back a tumbler
            Assert.AreEqual(PadlockFeedback.WrongEngageSnap, lockLogic.TryEngage());
            Assert.AreEqual(0, lockLogic.TumblerIndex);

            // Re-engage tumbler 0 cleanly (currently at 5, step away and come back CW)
            lockLogic.Turn(-2);
            lockLogic.Turn(1);
            Assert.AreEqual(PadlockFeedback.Click, lockLogic.Turn(1));
            Assert.AreEqual(PadlockFeedback.TumblerSet, lockLogic.TryEngage());

            // Tumbler 1: turn counter-clockwise from 5 down to 35 (10 steps CCW)
            for (int i = 0; i < 10; i++) last = lockLogic.Turn(-1);
            Assert.AreEqual(35, lockLogic.Dial);
            Assert.AreEqual(PadlockFeedback.Click, last);
            Assert.AreEqual(PadlockFeedback.TumblerSet, lockLogic.TryEngage());

            // Tumbler 2: turn clockwise from 35 to 12 (17 steps CW)
            for (int i = 0; i < 17; i++) last = lockLogic.Turn(1);
            Assert.AreEqual(12, lockLogic.Dial);
            Assert.AreEqual(PadlockFeedback.Click, last);
            Assert.AreEqual(PadlockFeedback.Unlocked, lockLogic.TryEngage());
            Assert.IsTrue(lockLogic.Unlocked);

            // Stage 3: holding continuously cracks the wood
            PryResult pry = PryResult.Working;
            for (int i = 0; i < 20 && pry != PryResult.Cracked; i++)
                pry = lockLogic.TickPry(true, 0.1f);
            Assert.AreEqual(PryResult.Cracked, pry);
            Assert.AreEqual(1, lockLogic.CrackCount);

            // Pulsing pull & release opens cleanly without further cracks
            int cracksBefore = lockLogic.CrackCount;
            for (int cycle = 0; cycle < 15 && pry != PryResult.Opened; cycle++)
            {
                pry = lockLogic.TickPry(true, 0.6f);
                if (pry == PryResult.Opened) break;
                pry = lockLogic.TickPry(false, 0.6f);
            }
            Assert.AreEqual(PryResult.Opened, pry);
            Assert.AreEqual(cracksBefore, lockLogic.CrackCount);
        }

        [Test]
        public void GeneratorBreakers_TripsOnShortOrOverloadAndBalancesAt12A()
        {
            var b = new GeneratorBreakerLogic();
            Assert.IsFalse(b.IsBalanced);

            // Shorted 5A breaker trips immediately
            Assert.AreEqual(BreakerToggleResult.ShortedTrip, b.Toggle(3));
            Assert.AreEqual(0, b.CurrentAmps);
            Assert.AreEqual(1, b.TripCount);

            // Overload (7A + 4A + 3A = 14A > 12A) trips everything
            Assert.AreEqual(BreakerToggleResult.Ok, b.Toggle(4)); // 7A
            Assert.AreEqual(BreakerToggleResult.Ok, b.Toggle(2)); // +4A = 11A
            Assert.AreEqual(BreakerToggleResult.OverloadTrip, b.Toggle(1)); // +3A = 14A -> trip
            Assert.AreEqual(0, b.CurrentAmps);

            // Clean exact 12A (7A + 3A + 2A)
            Assert.AreEqual(BreakerToggleResult.Ok, b.Toggle(4));
            Assert.AreEqual(BreakerToggleResult.Ok, b.Toggle(1));
            Assert.AreEqual(BreakerToggleResult.Ready, b.Toggle(0));
            Assert.IsTrue(b.IsBalanced);
            Assert.AreEqual(GeneratorBreakerLogic.TargetAmps, b.CurrentAmps);
        }

        [Test]
        public void JeepBatteryWiring_RequiresStrictPolarityOrder()
        {
            var w = new JeepBatteryWiringLogic();
            // Wrong order (Black before Red) shorts
            Assert.AreEqual(BatteryStepResult.ShortCircuit, w.ConnectBlackToNegative());
            Assert.AreEqual(1, w.ShortCount);

            // Crossed polarity shorts
            Assert.AreEqual(BatteryStepResult.Progress, w.ConnectRedToPositive());
            Assert.AreEqual(BatteryStepResult.ShortCircuit, w.ConnectBlackToPositive());
            Assert.IsFalse(w.RedPositiveConnected);

            // Clean sequence succeeds
            Assert.AreEqual(BatteryStepResult.Progress, w.ConnectRedToPositive());
            Assert.AreEqual(BatteryStepResult.Progress, w.ConnectBlackToNegative());
            Assert.AreEqual(BatteryStepResult.Completed, w.ThrowIsolator());
            Assert.IsTrue(w.Completed);
        }

        [Test]
        public void JeepRadioBolts_SlipsOnOverTorqueAndFreesAllThreeWithPulsing()
        {
            var bolts = new JeepRadioBoltsLogic();
            BoltTickResult res = BoltTickResult.Working;
            for (int i = 0; i < 20 && res != BoltTickResult.WrenchSlipped; i++)
                res = bolts.Tick(true, 0.1f);
            Assert.AreEqual(BoltTickResult.WrenchSlipped, res);
            Assert.AreEqual(1, bolts.SlipCount);

            for (int cycle = 0; cycle < 40 && !bolts.AllFreed; cycle++)
            {
                res = bolts.Tick(true, 0.55f);
                if (bolts.AllFreed) break;
                bolts.Tick(false, 0.55f);
            }
            Assert.IsTrue(bolts.AllFreed);
            Assert.AreEqual(BoltTickResult.AllBoltsFreed, res);
        }

        [Test]
        public void TowerRelayMatrix_IsFullRankAndHasNoOneOrTwoClickShortcut()
        {
            // Verify all 32 subsets produce 32 distinct 5-bit lamp patterns (invertible over GF(2))
            int[] masks = new int[TowerRelayPuzzle.RelayCount];
            for (int s = 0; s < masks.Length; s++)
            {
                int m = 0;
                foreach (int bit in TowerRelayPuzzle.SwitchFlips[s]) m |= 1 << bit;
                masks[s] = m;
            }

            var reached = new HashSet<int>();
            int startMask = 0;
            for (int i = 0; i < TowerRelayPuzzle.RelayCount; i++)
                if (TowerRelayPuzzle.StartLamps[i]) startMask |= 1 << i;
            int allOn = (1 << TowerRelayPuzzle.RelayCount) - 1;

            int minFlips = int.MaxValue;
            for (int subset = 0; subset < (1 << TowerRelayPuzzle.RelayCount); subset++)
            {
                int xor = 0;
                int count = 0;
                for (int s = 0; s < TowerRelayPuzzle.RelayCount; s++)
                {
                    if ((subset & (1 << s)) != 0) { xor ^= masks[s]; count++; }
                }
                reached.Add(xor);
                if ((startMask ^ xor) == allOn && count < minFlips) minFlips = count;
            }

            Assert.AreEqual(32, reached.Count, "5x5 relay coupling matrix must be full rank so storm surges never soft-lock.");
            Assert.AreEqual(3, minFlips, "Minimum solution from StartLamps must require 3 switch throws (no 1- or 2-click shortcut).");
        }
    }
}
