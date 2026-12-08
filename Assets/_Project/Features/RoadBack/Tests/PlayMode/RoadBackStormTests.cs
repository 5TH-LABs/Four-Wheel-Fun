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
