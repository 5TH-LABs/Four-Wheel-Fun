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
