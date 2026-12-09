using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>The one-Jeep story: battery, drive up, radio into the desk, then the loop-specific ending.</summary>
    public class JeepStoryTests
    {
        private RoadBackState state;
        private JeepLeg? lastLeg;

        [SetUp]
        public void SetUp()
        {
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            state = new GameObject("State").AddComponent<RoadBackState>();
            lastLeg = null;
            state.JeepDriveRequested += leg =>
            {
                lastLeg = leg;
                state.SetJeepDriving(true);
            };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(state.gameObject);
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
        }

        private void LatchTheRadioRoom()
        {
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            Assert.IsTrue(state.LatchRadioRoom(), "Test setup: the door latches.");
        }

        private void BringTheRadioToTheDesk()
        {
            Assert.IsTrue(state.TryTakeJeepBattery());
            Assert.IsTrue(state.TryFitJeepBattery());
            Assert.IsTrue(state.RequestJeepDrive());
            state.NotifyJeepParked();
            Assert.IsTrue(state.TryRemoveJeepRadio(null));
            Assert.IsTrue(state.TryInstallJeepRadio());
        }

        [Test]
        public void LoopOne_DeskRadioIsGutted_UntilTheJeepRadioIsFitted()
        {
            LatchTheRadioRoom();

            Assert.IsTrue(state.NeedsJeepRadio);
            Assert.IsFalse(state.AcknowledgeSos(), "Nothing can be sent without the car radio.");
        }

        [Test]
        public void LoopOne_StationBattery_OnlyAfterTheDoorIsLatched()
        {
            Assert.IsFalse(state.CanTakeJeepBattery);
            Assert.IsFalse(state.TryTakeJeepBattery());

            LatchTheRadioRoom();
            Assert.IsTrue(state.CanTakeJeepBattery);
        }

        [Test]
        public void LoopOne_FullErrand_EndsInTheCrashWhereTheWreckStood()
        {
            LatchTheRadioRoom();

            Assert.IsFalse(state.TryFitJeepBattery(), "No battery in hand yet.");
            Assert.IsFalse(state.RequestJeepDrive(), "The Jeep is dead.");
            Assert.IsTrue(state.TryTakeJeepBattery());
            Assert.IsFalse(state.TryTakeJeepBattery(), "One battery.");
            Assert.IsTrue(state.TryFitJeepBattery());

            Assert.IsTrue(state.RequestJeepDrive());
            Assert.AreEqual(JeepLeg.Up, lastLeg);
            Assert.IsFalse(state.RequestJeepDrive(), "Already driving.");
            Assert.IsFalse(state.TryRemoveJeepRadio(null), "Not parked yet.");

            state.NotifyJeepParked();
            Assert.IsFalse(state.JeepDriving);
            Assert.IsFalse(state.RequestJeepDrive(), "The way down opens only after the call.");

            Assert.IsTrue(state.TryRemoveJeepRadio(null));
            Assert.IsFalse(state.AcknowledgeSos(), "The radio is not in the desk yet.");
            Assert.IsTrue(state.TryInstallJeepRadio());
            Assert.IsFalse(state.NeedsJeepRadio);

            Assert.IsTrue(state.AcknowledgeSos(), "The mimic answers.");
            Assert.IsFalse(state.EndingPlayed, "Nothing dies yet.");
            Assert.IsFalse(state.CanLightBeacon, "Loop one never points at the tower.");

            Assert.IsTrue(state.RequestJeepDrive());
            Assert.AreEqual(JeepLeg.Down, lastLeg);
            state.SetJeepSpeed(92f);
            state.MarkBrakesFailed();
            Assert.IsTrue(state.NotifyJeepCrashed());
            Assert.IsFalse(state.JeepDriving);
            Assert.AreEqual(RoadBackEnding.LoopReset, state.Ending);
            Assert.IsFalse(state.NotifyJeepCrashed(), "The ending plays once.");
        }

        [Test]
        public void LoopTwo_NoErrand_BatteryAtOnce_AndTheRadioPowersTheDesk()
        {
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;

            Assert.IsTrue(state.CanTakeJeepBattery, "The spare battery is waiting; no generator errand.");
            BringTheRadioToTheDesk();

            Assert.IsTrue(state.AcknowledgeSos(), "The real rescue answers.");
            Assert.IsFalse(state.CanLightBeacon, "The relays come first.");
            Assert.IsFalse(state.RequestJeepDrive(), "There is no way down in loop two.");
        }

        [Test]
        public void Drive_IsRefused_WhenNothingCanDrive()
        {
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            var bare = new GameObject("Bare").AddComponent<RoadBackState>();
            bare.TryTakeJeepBattery();
            bare.TryFitJeepBattery();

            Assert.IsFalse(bare.RequestJeepDrive(), "With no driver in the scene nothing starts.");
            Object.DestroyImmediate(bare.gameObject);
        }

        [Test]
        public void Driving_CannotHurtThePlayer()
        {
            state.SetJeepDriving(true);

            state.NotifyCaptured("test");
            Assert.IsTrue(state.TakeDamage());
            Assert.AreEqual(RoadBackState.MaxHealth, state.Health);
        }
    }
}
