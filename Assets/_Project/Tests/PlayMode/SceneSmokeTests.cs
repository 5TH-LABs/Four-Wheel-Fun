using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace FWF.Tests.PlayMode
{
    /// <summary>Loads every enabled build scene and runs it for a moment. Any logged error/exception fails the test.</summary>
    public class SceneSmokeTests
    {
        static IEnumerable<string> BuildScenes()
        {
#if UNITY_EDITOR
            return EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path);
#else
            return new string[0];
#endif
        }

        [UnityTest]
        public IEnumerator Scene_LoadsAndRuns_WithoutErrors([ValueSource(nameof(BuildScenes))] string scenePath)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 30; i++) yield return null;   // let Awake/Start/Update run
            Assert.IsTrue(SceneManager.GetActiveScene().isLoaded, $"{scenePath} did not load");
            Assert.IsNotNull(Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>(), $"{scenePath} has no camera");
            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }
    }
}
