#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>The score has to be heard, not just selected.</summary>
    public class RoadBackScorePlayTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        [TearDown]
        public void Restore() => RoadBackHUD.SkipFrontEnd = false;

        [UnityTest]
        public IEnumerator Score_PlaysTheGameTrack_OnceTheGameStarts()
        {
            RoadBackHUD.SkipFrontEnd = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
            RoadBackScore.NotifyPlayerInput();
            yield return new WaitForSecondsRealtime(4f);

            var score = Object.FindAnyObjectByType<RoadBackScore>();
            Assert.IsNotNull(score, "The score object exists.");
            Assert.AreEqual(RoadBackScore.Cue.Game, score.CurrentCue);
            var playing = score.GetComponents<AudioSource>().Where(s => s.isPlaying).ToArray();
            Assert.AreEqual(1, playing.Length, "Exactly the game track plays.");
            Assert.AreEqual("Game", playing[0].clip.name);

            // Loudness the player gets: the clip averages about -24 dB, so this is the real level.
            float decibels = -23.8f + 20f * Mathf.Log10(playing[0].volume);
            Assert.Greater(decibels, -33f, "The score must sit well above the quiet end of the mix (was " + decibels.ToString("0.0") + " dB).");
        }
    }
}
#endif
