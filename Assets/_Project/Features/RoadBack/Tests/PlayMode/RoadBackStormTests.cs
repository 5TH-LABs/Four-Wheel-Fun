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
    /// Verifies the storm in the real scene: the darkness grade is actually applied, a strike
    /// flickers and settles back, and the thunder is wired to three loadable clips.
    /// </summary>
    public class RoadBackStormTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator StormBootstrapsAndGradesTheSceneDarker()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            Assert.IsNotNull(storm, "RoadBackStorm should bootstrap itself into the scene.");
            Assert.Less(storm.Darkness, 1f, "The grade should actually darken the scene.");

            Assert.IsNotNull(storm.Sun, "The storm should find a directional light to grade.");
            Assert.Greater(storm.AuthoredSunIntensity, 0f, "It should have captured the authored sun.");
            Assert.AreEqual(storm.AuthoredSunIntensity * storm.Darkness, storm.Sun.intensity, 0.01f,
                "The sun should be running at the graded intensity between strikes.");
        }

        /// <summary>
        /// Ambient must be graded harder than the sun. Ambient is flat fill from every
        /// direction, so while it stays high the torch beam and the lightning flash are only
        /// slightly brighter than everything else and neither reads.
        /// </summary>
        [UnityTest]
        public IEnumerator AmbientIsGradedHarderThanTheSun()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            Assert.Less(storm.AmbientDarkness, storm.Darkness,
                "Ambient fill should be darker than the sun, or the torch cannot read against it.");

            // And it must actually be applied, not just configured.
            Assert.Less(RenderSettings.ambientSkyColor.grayscale, 0.1f,
                "Graded ambient sky should be dark enough for a torch to stand out.");
            Assert.Less(RenderSettings.fogColor.grayscale, 0.1f,
                "The fog must not be the brightest thing on screen once the scene is graded.");
        }

        [UnityTest]
        public IEnumerator ThunderIsWiredToAllThreeClips()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            Assert.IsNotNull(storm.ThunderClips, "Thunder clips should have been loaded.");
            Assert.AreEqual(3, storm.ThunderClips.Length,
                "All three claps should load, so the random pick has something to choose between.");

            // Near claps must be louder than distant ones in the live configuration too.
            Assert.Greater(storm.VolumeForDelay(1.6f), storm.VolumeForDelay(9f),
                "A close clap should be louder than a distant one.");
        }

        [UnityTest]
        public IEnumerator AStrikeFlashesAndSettlesBack()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();
            int before = storm.StrikeCount;
            float graded = storm.Sun.intensity;

            float brightest = 0f;
            var strike = storm.StartCoroutine(WatchStrike(storm, v => brightest = Mathf.Max(brightest, v)));
            yield return strike;
            // Let the final ApplyLighting(0) land.
            yield return null;

            Assert.AreEqual(before + 1, storm.StrikeCount, "The strike should have counted.");
            Assert.Greater(brightest, 1f, "The sky should actually light up during a strike.");
            Assert.AreEqual(0f, storm.FlashAmount, 1e-4f, "The flash should finish at zero.");
            Assert.AreEqual(graded, storm.Sun.intensity, 0.01f,
                "After the strike the sun should return to the graded intensity, not drift.");
        }

        [UnityTest]
        public IEnumerator RepeatedStrikesDoNotBleachTheFog()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();

            // Drive the strikes ourselves: the storm's own cycle could fire one mid-test and
            // make the reading race.
            storm.StopAllCoroutines();
            yield return null;
            Color before = RenderSettings.fogColor;

            // The first version of this brightened the fog on every flash and then re-sampled
            // the brightened colour as its new base, so the world went white a strike at a time.
            for (int i = 0; i < 5; i++)
            {
                var strike = storm.Strike();
                while (strike.MoveNext()) yield return strike.Current;
                yield return null;
            }

            Color after = RenderSettings.fogColor;
            Assert.AreEqual(before.r, after.r, 1e-3f, "Fog red drifted across strikes.");
            Assert.AreEqual(before.g, after.g, 1e-3f, "Fog green drifted across strikes.");
            Assert.AreEqual(before.b, after.b, 1e-3f, "Fog blue drifted across strikes.");
        }

        [UnityTest]
        public IEnumerator AFlashLightsTheFogButNeverWashesItOut()
        {
            yield return LoadGrayboxScene();

            var storm = Object.FindAnyObjectByType<RoadBackStorm>();

            // Drive the strikes ourselves: the storm's own cycle could fire one mid-test and
            // make the reading race.
            storm.StopAllCoroutines();
            yield return null;
            Color before = RenderSettings.fogColor;

            float brightest = 0f;
            var strike = storm.Strike();
            while (strike.MoveNext())
            {
                brightest = Mathf.Max(brightest, RenderSettings.fogColor.grayscale);
                yield return strike.Current;
            }

            // It must lift off the base, but stay well short of white.
            Assert.Greater(brightest, before.grayscale, "The flash should light the fog at all.");
            float ceiling = Color.Lerp(before, Color.white, RoadBackStorm.MaxFogLift).grayscale;
            Assert.LessOrEqual(brightest, ceiling + 1e-3f,
                "The flash must not push the fog past the lift ceiling.");
        }

        private static IEnumerator WatchStrike(RoadBackStorm storm, System.Action<float> sample)
        {
            var strike = storm.Strike();
            while (strike.MoveNext())
            {
                sample(storm.FlashAmount);
                yield return strike.Current;
            }
        }
    }
}
