using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackRadioTests
    {
        private static IEnumerator Load()
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Torch_GripLeavesTheFrameAndBeamStaysAtLensAcrossFovSettings()
        {
            yield return Load();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var player = kit.GetComponent<RoadBackPlayerController>();
            var eye = player.PlayerCamera;
            var torch = eye.transform.Find("Held inspection torch");
            var lens = torch.GetComponentsInChildren<Renderer>().First(r => r.name == "Torch_Lens");
            var beam = eye.transform.Find("PlayerFlashlight");
            Vector3 initialBeam = beam.localPosition;
            float initialAspect = eye.aspect;

            player.enabled = false; // exercise supported FOVs without writing player preferences
            try
            {
                eye.aspect = 16f / 9f;
                foreach (float angle in new[] { 60f, 70f, 90f })
                {
                    eye.fieldOfView = angle;
                    yield return null;
                    yield return null;
                    Vector3 lensViewport = eye.WorldToViewportPoint(lens.bounds.center);
                    Vector3 gripViewport = eye.WorldToViewportPoint(torch.TransformPoint(Vector3.back * .093f));
                    Assert.That(lensViewport.x, Is.InRange(.6f, .94f), $"Lens at {angle}°");
                    Assert.That(lensViewport.y, Is.InRange(.03f, .35f), $"Lens at {angle}°");
                    Assert.Less(gripViewport.y, 0f, $"Rear of the grip at {angle}°");
                    Assert.Less(Vector3.Distance(beam.position, lens.bounds.center), .04f, $"Beam at {angle}°");
                }
                kit.TakeAxe();
                Assert.That(beam.localPosition.y, Is.GreaterThan(initialBeam.y + .03f), "The axe uses the collar light.");
            }
            finally
            {
                eye.aspect = initialAspect;
                player.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator Walkie_ReplacesTheTorchAndGivesWayToThePhone()
        {
            yield return Load();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var map = kit.GetComponent<RoadBackPhoneMap>();
            var tuner = kit.GetComponent<WalkieTuner>();
            var beam = GameObject.Find("PlayerFlashlight").GetComponent<Light>();

            kit.ToggleWalkie();
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool, "No walkie before it is found.");

            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            Assert.IsTrue(RoadBackState.Instance.TryTakeJeepBattery());
            Assert.IsTrue(RoadBackState.Instance.TryFitJeepBattery());
            RoadBackState.Instance.SetJeepDriving(true);
            RoadBackState.Instance.NotifyJeepParked();
            Assert.IsTrue(RoadBackState.Instance.TryRemoveJeepRadio(kit));
            kit.ToggleWalkie();
            yield return null;
            Assert.AreEqual(HeldTool.Handset, kit.ActiveTool);
            Assert.IsFalse(beam.enabled, "Listening costs you the light.");
            Assert.IsTrue(tuner.Listening);
            var held = Camera.main.transform.Find("Held forestry handset");
            Assert.IsTrue(held.gameObject.activeSelf);
            Assert.Less(held.localPosition.x, 0f, "Held on the left.");

            kit.TogglePhone();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsTrue(map.Shown);
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool, "Raising the phone lowers the walkie.");
            Assert.IsTrue(beam.enabled);

            kit.ToggleWalkie();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsFalse(map.Shown, "Raising the walkie puts the phone away.");
            Assert.IsTrue(held.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Walkie_TrapsScreamAndRealVoicesDoNot()
        {
            yield return Load();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            var tuner = kit.GetComponent<WalkieTuner>();
            tuner.enabled = false; // drive it by hand
            int noises = 0;
            RoadBackState.Instance.NoiseEmitted += pulse => { if (pulse.SourceLabel == "Walkie-talkie") noises++; };

            tuner.SetFrequency(147.3f);
            for (int i = 0; i < 20; i++) tuner.Tick(true, 0.5f, 0f);
            Assert.AreEqual(0, noises, "A real, static-ridden clue is safe to sit on.");
            StringAssert.Contains("static", tuner.Readout);
            Assert.IsNotEmpty(tuner.Heard);

            tuner.SetFrequency(148.85f);
            for (int i = 0; i < 5; i++) tuner.Tick(true, 0.5f, 0f);
            Assert.AreEqual(0, noises, "A moment to hear it is free.");
            StringAssert.Contains("no static", tuner.Readout);
            for (int i = 0; i < 3; i++) tuner.Tick(true, 0.5f, 0f);
            Assert.AreEqual(1, noises, "Staying on a mimic gives you away.");
        }

        [UnityTest]
        public IEnumerator Desk_DialAndGainOnlyStopOnStepsOfFive()
        {
            yield return Load();
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            desk.SetFrequency(151.299f);
            Assert.AreEqual(151.3f, desk.Frequency, 0.0001f, "A typed-in value snaps to the nearest step.");

            desk.SetFrequency(151f);
            for (int i = 0; i < 100; i++)
            {
                desk.Nudge(0.0008f); // one frame of a slow drag or held key
                Assert.AreEqual(RadioBand.Snap(desk.Frequency), desk.Frequency, 0.00001f);
            }
            Assert.AreEqual(151.08f, desk.Frequency, 0.0051f, "Slow movement still adds up.");

            desk.SetFrequency(151f);
            for (int i = 0; i < 200; i++) desk.Nudge(RadioDeskInteractable.FineStep);
            Assert.AreEqual(152f, desk.Frequency, 0.0001f, "Every tap is exactly one step.");

            desk.SetGain(0.22f);
            Assert.AreEqual(0.2f, desk.Gain, 0.0001f);
            for (int i = 0; i < 40; i++) desk.NudgeGain(0.0025f);
            Assert.AreEqual(0.3f, desk.Gain, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Desk_ACleanVoiceAlwaysLocks()
        {
            yield return Load();
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            int clean = 0;
            for (float f = 151.2f; f <= 151.33f; f += RadioBand.DialStep)
            {
                desk.SetFrequency(f);
                desk.Tick(0f, 0f);
                if (!desk.Caption.Contains("Station Three, we hear you perfectly.")) continue;
                clean++;
                desk.Tick(RadioDeskInteractable.LockSeconds, 0f);
                Assert.IsTrue(desk.Locked, $"Sounds perfect at {desk.Frequency:0.000} but will not lock.");
                desk.SetFrequency(150f);
                desk.Tick(RadioDeskInteractable.LockSeconds * 2f, 0f);
            }
            Assert.Greater(clean, 0, "The mimic can still be found.");
        }

        [UnityTest]
        public IEnumerator Walkie_DialOnlyStopsOnStepsOfFive()
        {
            yield return Load();
            var tuner = Object.FindAnyObjectByType<RoadBackFieldKit>().GetComponent<WalkieTuner>();
            tuner.enabled = false;
            tuner.SetFrequency(148.7f); // close enough to the mimic for it to tug the dial
            for (int i = 0; i < 60; i++)
            {
                tuner.Tick(true, 0.05f, 0f);
                Assert.AreEqual(RadioBand.Snap(tuner.Frequency), tuner.Frequency, 0.00001f);
            }
        }

        [UnityTest]
        public IEnumerator Desk_NeedsAHeldCarrierBeforeItSends()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var desk = Object.FindAnyObjectByType<RadioDeskInteractable>();
            // Loop two: the Jeep's power is all the desk needs, and the mimic band still bites.
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            RoadBackLastSignalTests.BringTheJeepRadioToTheDesk(state);
            int health = state.Health;

            desk.SetFrequency(152.5f);
            desk.Tick(0.1f, 0f);
            desk.Transmit();
            StringAssert.Contains("No carrier", desk.StatusMessage);

            desk.SetFrequency(RadioStations.RescueFrequency);
            desk.Tick(0.1f, 0f);
            desk.Transmit();
            StringAssert.Contains("unstable", desk.StatusMessage);
            Assert.AreEqual(health, state.Health, "Only the mimic hurts.");

            desk.Tick(RadioDeskInteractable.LockSeconds, 0f);
            Assert.IsTrue(desk.Locked);
            desk.Transmit();
            yield return new WaitForSeconds(3.3f);
            Assert.IsTrue(state.SosAcknowledged);
        }
    }
}
