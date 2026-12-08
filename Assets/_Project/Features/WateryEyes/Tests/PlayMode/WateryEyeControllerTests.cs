using NUnit.Framework;
using UnityEngine;

namespace FWF.WateryEyes.Tests
{
    public class WateryEyeControllerTests
    {
        GameObject eye;
        WateryEyeController controller;

        [SetUp]
        public void Create()
        {
            eye = new GameObject("eye", typeof(Camera));
            eye.transform.position = new Vector3(0f, 500f, 0f); // open sky
            controller = eye.AddComponent<WateryEyeController>();
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(eye);

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) controller.Tick(0.05f);
        }

        [Test]
        public void RainBuildsSplashesAndWetness()
        {
            controller.ReflexBlinkChance = 0f;
            Run(7f); // the first drop lands at ~6.7 s when looking ahead
            Assert.Greater(controller.Wetness, 0f);
            Assert.Greater(controller.ActiveSplashes, 0);
            Assert.IsTrue(WateryEyeState.Visible);
        }

        [Test]
        public void DropsAreRare()
        {
            controller.ReflexBlinkChance = 0f;
            Run(3f);
            Assert.AreEqual(0, controller.ActiveSplashes);
        }

        [Test]
        public void SplashesDoNotSlide()
        {
            controller.ReflexBlinkChance = 0f;
            controller.SpawnSplash(new Vector2(0.5f, 0.6f), 0.05f, 1f);
            Run(0.5f);
            Assert.AreEqual(1, controller.ActiveSplashes);
            Assert.AreEqual(0.6f, WateryEyeState.Splashes[0].y);
        }

        [Test]
        public void AHitTriggersAReflexBlink()
        {
            controller.ReflexBlinkChance = 1f;
            controller.RainIntensity = 0f;
            controller.SpawnSplash(new Vector2(0.5f, 0.5f), 0.05f, 2f);
            bool blinked = false;
            for (int i = 0; i < 24; i++)
            {
                controller.Tick(0.05f);
                blinked |= controller.IsWiping;
            }
            Assert.IsTrue(blinked);
            Assert.AreEqual(0, controller.ActiveSplashes);
        }

        [Test]
        public void LookingUpCatchesMoreRain()
        {
            Assert.Greater(WateryEyeController.LookMultiplier(1f, 0.25f, 2.5f), 2f);
            Assert.AreEqual(1f, WateryEyeController.LookMultiplier(0f, 0.25f, 2.5f));
            Assert.Less(WateryEyeController.LookMultiplier(-1f, 0.25f, 2.5f), 0.5f);
        }

        [Test]
        public void ARoofDriesTheEyes()
        {
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.position = eye.transform.position + Vector3.up * 3f;
            Physics.SyncTransforms();
            Run(3f);
            Assert.IsTrue(controller.IsSheltered);
            Assert.AreEqual(0f, controller.Wetness);
            Assert.AreEqual(0, controller.ActiveSplashes);
            Object.DestroyImmediate(roof);
        }

        [Test]
        public void WipeClearsTheScreen()
        {
            controller.SpawnSplash(new Vector2(0.5f, 0.5f), 0.05f, 5f);
            controller.TriggerBlinkOrWipe();
            controller.RainIntensity = 0f;
            Run(0.6f);
            Assert.IsFalse(controller.IsWiping);
            Assert.AreEqual(0, controller.ActiveSplashes);
            Assert.Less(controller.Wetness, 0.1f);
        }

        [Test]
        public void MenusHideTheWater()
        {
            controller.SpawnSplash(new Vector2(0.5f, 0.5f), 0.05f, 5f);
            controller.Suppressed = true;
            controller.Tick(0.05f);
            Assert.IsFalse(WateryEyeState.Visible);
        }
    }
}
