using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The calibrator has to actually move the scene's lighting while you watch it, and it has
    /// to be able to get back to the values the code ships with — otherwise a tuning session
    /// leaves the scene in a state nobody can reproduce.
    /// </summary>
    public class RoadBackLightingCalibratorTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator CalibratorBootstrapsAndFindsWhatItTunes()
        {
            yield return LoadGrayboxScene();

            var cal = Object.FindAnyObjectByType<RoadBackLightingCalibrator>();
            Assert.IsNotNull(cal, "The calibrator should bootstrap itself into the scene.");
            Assert.IsFalse(cal.IsOpen, "It should start closed, out of the way.");

            cal.Toggle();
            Assert.IsTrue(cal.IsOpen, $"{RoadBackLightingCalibrator.ToggleHint} should open it.");
            cal.Toggle();
            Assert.IsFalse(cal.IsOpen, "And close it again.");
        }

        [UnityTest]
        public IEnumerator MovingTheSlidersGradesTheSceneOnTheSpot()
        {
            yield return LoadGrayboxScene();

            var cal = Object.FindAnyObjectByType<RoadBackLightingCalibrator>();
            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            var fog = Object.FindAnyObjectByType<RoadBackStartFog>();

            // Nothing should have to wait for the next lightning strike to show up.
            storm.StopAllCoroutines();
            Color authored = fog.ConcealedColor;

            cal.SetValues(0.12f, 0.03f, 0.5f);

            Assert.AreEqual(0.12f, storm.Darkness, 1e-4f, "The sun grade should be applied.");
            Assert.AreEqual(0.03f, storm.AmbientDarkness, 1e-4f, "The ambient grade should be applied.");
            Assert.AreEqual(storm.AuthoredSunIntensity * 0.12f, storm.Sun.intensity, 0.01f,
                "The sun should already be running at the new grade, not waiting for a strike.");
            Assert.AreEqual(authored.g * 0.5f, RenderSettings.fogColor.g, 1e-3f,
                "The fog colour should follow the slider.");
        }

        [UnityTest]
        public IEnumerator ResetPutsTheShippedValuesBack()
        {
            yield return LoadGrayboxScene();

            var cal = Object.FindAnyObjectByType<RoadBackLightingCalibrator>();
            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            storm.StopAllCoroutines();

            float shippedSun = storm.Darkness;
            float shippedAmbient = storm.AmbientDarkness;

            cal.SetValues(0.9f, 0.8f, 1.9f);
            Assert.AreNotEqual(shippedSun, storm.Darkness, "Precondition: the grade moved.");

            cal.ResetToShipped();

            Assert.AreEqual(shippedSun, storm.Darkness, 1e-4f, "Reset should restore the sun grade.");
            Assert.AreEqual(shippedAmbient, storm.AmbientDarkness, 1e-4f,
                "Reset should restore the ambient grade.");
            Assert.AreEqual(1f, cal.FogBrightness, 1e-4f, "Reset should restore the fog colour.");
        }

        /// <summary>
        /// The calibrator writes the grade directly; a strike writes it every frame. If the
        /// calibrator won the race mid-flash the lightning would visibly stutter.
        /// </summary>
        [UnityTest]
        public IEnumerator TheCalibratorDoesNotFightALightningFlash()
        {
            yield return LoadGrayboxScene();

            var cal = Object.FindAnyObjectByType<RoadBackLightingCalibrator>();
            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            storm.StopAllCoroutines();

            var strike = storm.Strike();
            strike.MoveNext();
            yield return strike.Current;

            Assert.IsTrue(storm.StrikeInProgress, "Precondition: a strike is running.");
            float litSun = storm.Sun.intensity;

            cal.SetValues(0.05f, 0.01f, 1f);

            Assert.AreEqual(litSun, storm.Sun.intensity, 0.01f,
                "A strike in progress should keep control of the lighting.");

            while (strike.MoveNext()) yield return strike.Current;
        }
    }
}
