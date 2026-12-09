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
    /// The torch has to read as something held in a hand. These tests guard the two things
    /// that make it so: the beam must not point where the camera points, and it must not be
    /// welded to the camera's rotation.
    /// </summary>
    public class RoadBackTorchTests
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
        public IEnumerator TheBeamPointsBelowWhereTheCameraLooks()
        {
            yield return LoadGrayboxScene();

            var driver = Object.FindAnyObjectByType<RoadBackTorch>();
            Assert.IsNotNull(driver, "The torch driver should bootstrap itself into the scene.");
            Assert.IsNotNull(driver.Torch, $"It should find {RoadBackTorch.TorchName}.");

            yield return null;

            Vector3 eye = driver.Torch.transform.parent.forward;
            Vector3 beam = driver.Torch.transform.forward;

            // A light aimed exactly where the viewer looks hides every shadow it casts behind
            // the caster, which is what made the beam read as a screen effect.
            Assert.Less(beam.y, eye.y - 0.05f,
                "The beam should be aimed below the camera's forward, not along it.");

            float degrees = Vector3.Angle(eye, beam);
            Assert.Greater(degrees, 5f, "The beam should be meaningfully off the camera axis.");
        }

        [UnityTest]
        public IEnumerator TheBeamStaysOnTheTorch()
        {
            yield return LoadGrayboxScene();

            var driver = Object.FindAnyObjectByType<RoadBackTorch>();
            yield return null;

            // The graybox tests pin the light ahead of Torch_Lens; aiming must not move it.
            Assert.GreaterOrEqual(driver.Torch.transform.localPosition.z, 0.48f,
                "Aiming the beam must not move the light off the torch it comes from.");
        }

        /// <summary>
        /// Turning should make the pool swing wide and settle, not track the view rigidly.
        /// </summary>
        [UnityTest]
        public IEnumerator TheBeamLagsBehindAFastTurn()
        {
            yield return LoadGrayboxScene();

            var driver = Object.FindAnyObjectByType<RoadBackTorch>();
            var cam = driver.Torch.transform.parent;
            yield return null;
            yield return null;

            Quaternion settled = driver.Torch.transform.rotation;

            // Whip the camera round in a single frame.
            cam.rotation = cam.rotation * Quaternion.Euler(0f, 80f, 0f);
            yield return null;

            float moved = Quaternion.Angle(settled, driver.Torch.transform.rotation);
            Assert.Greater(moved, 1f, "The beam should follow the camera at all.");
            Assert.Less(moved, 75f, "But it should lag, not snap straight to the new heading.");

            // And it should catch up once the turn stops.
            for (int i = 0; i < 90; i++) yield return null;
            float remaining = Quaternion.Angle(cam.rotation * Quaternion.Euler(driver.BeamPitch, driver.BeamYaw, 0f),
                                               driver.Torch.transform.rotation);
            Assert.Less(remaining, 6f, "The beam should settle onto its aim after the turn.");
        }

        [UnityTest]
        public IEnumerator SetAimClampsAndAppliesImmediately()
        {
            yield return LoadGrayboxScene();

            var driver = Object.FindAnyObjectByType<RoadBackTorch>();
            yield return null;

            driver.SetAim(99f, -99f);
            Assert.AreEqual(35f, driver.BeamPitch, 1e-3f, "Pitch should clamp to the usable range.");
            Assert.AreEqual(-20f, driver.BeamYaw, 1e-3f, "Yaw should clamp to the usable range.");

            driver.SetAim(-5f, 50f);
            Assert.AreEqual(0f, driver.BeamPitch, 1e-3f, "A negative pitch would aim it upward.");
            Assert.AreEqual(20f, driver.BeamYaw, 1e-3f, "Yaw should clamp the other way too.");
        }
    }
}
