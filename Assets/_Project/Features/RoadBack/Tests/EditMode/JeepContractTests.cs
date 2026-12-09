using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>The contract the Jeep drive, driving HUD and loop-2 parts all build on.</summary>
    public class JeepContractTests
    {
        private RoadBackState state;

        [SetUp]
        public void SetUp()
        {
            RoadBackState.RescueLoopCompleted = false;
            state = new GameObject("State").AddComponent<RoadBackState>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(state.gameObject);
            RoadBackState.RescueLoopCompleted = false;
        }

        /// <summary>Walks the gates in order until the beacon is lit.</summary>
        private void LightBeacon()
        {
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            state.AcknowledgeSos();
            Assert.IsTrue(state.ActivateBeacon(), "Test setup: the beacon should light.");
        }

        [Test]
        public void Drive_IsNotRequested_BeforeTheBeacon()
        {
            int requests = 0;
            state.JeepDriveRequested += () => requests++;

            Assert.IsFalse(state.RequestJeepDrive());
            Assert.AreEqual(0, requests);
        }

        [Test]
        public void Drive_IsRefused_WhenNothingCanDrive()
        {
            LightBeacon();

            Assert.IsFalse(state.RequestJeepDrive(), "With no listener the truck must keep its old ending.");
        }

        [Test]
        public void Drive_IsRequestedOnce_ThenCrashEndsTheLoop()
        {
            LightBeacon();
            int requests = 0;
            state.JeepDriveRequested += () =>
            {
                requests++;
                state.SetJeepDriving(true);
            };

            Assert.IsTrue(state.RequestJeepDrive());
            Assert.IsFalse(state.RequestJeepDrive(), "Already driving.");
            Assert.AreEqual(1, requests);
            Assert.IsFalse(state.EndingPlayed, "The drive plays before the ending.");

            state.SetJeepSpeed(92f);
            state.MarkBrakesFailed();
            Assert.AreEqual(92f, state.JeepSpeedKmh);
            Assert.IsTrue(state.JeepBrakesFailed);

            Assert.IsTrue(state.NotifyJeepCrashed());
            Assert.IsFalse(state.JeepDriving);
            Assert.AreEqual(0f, state.JeepSpeedKmh);
            Assert.AreEqual(RoadBackEnding.LoopReset, state.Ending);
            Assert.IsFalse(state.NotifyJeepCrashed(), "Ending must not play twice.");
        }

        [Test]
        public void Driving_CannotHurtThePlayer()
        {
            state.SetJeepDriving(true);

            state.NotifyCaptured("test");
            Assert.IsTrue(state.TakeDamage());
            Assert.AreEqual(RoadBackState.MaxHealth, state.Health);
        }

        [Test]
        public void LoopTwoParts_AreClosedInLoopOne()
        {
            Assert.IsFalse(state.MarkSpareBatteryFound());
            Assert.IsFalse(state.SpareBatteryFound);
        }

        [Test]
        public void LoopTwoParts_UnlockInOrder()
        {
            RoadBackState.RescueLoopCompleted = true;

            Assert.IsFalse(state.MarkJeepBatteryFitted(), "No battery in hand yet.");
            Assert.IsFalse(state.MarkJeepRadioTaken(), "The radio is dead without a battery.");

            Assert.IsTrue(state.MarkSpareBatteryFound());
            Assert.IsTrue(state.MarkJeepBatteryFitted());
            Assert.IsTrue(state.MarkJeepRadioTaken());
            Assert.IsFalse(state.MarkJeepRadioTaken(), "One-shot gate.");
            Assert.IsTrue(state.SpareBatteryFound && state.JeepBatteryFitted && state.JeepRadioTaken);
        }
    }
}
