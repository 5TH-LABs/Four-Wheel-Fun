using System.Collections;
using FWF.RoadBack;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.Jeep.Tests.PlayMode
{
    /// <summary>The scripted drive in an empty scene: way up parks, way down crashes where the wreck stood.</summary>
    public class JeepDriveTests
    {
        private RoadBackState state;
        private Transform car;
        private Transform[] route;
        private GameObject driveObject;
        private GameObject parkedBody;
        private GameObject awayHidden;

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("Jeep") || root.name.StartsWith("Point")) Object.Destroy(root);
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        private IEnumerator Build()
        {
            // Start empty: a scene left loaded by an earlier test would own RoadBackState.Instance.
            var empty = SceneManager.CreateScene("JeepDriveTest" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i) != empty) yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));

            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            state = new GameObject("JeepState").AddComponent<RoadBackState>();

            car = new GameObject("JeepCar").transform;
            car.position = new Vector3(0f, 0f, 0f);
            route = new Transform[3];
            for (int i = 0; i < route.Length; i++)
            {
                route[i] = new GameObject("Point" + i).transform;
                route[i].position = new Vector3(0f, 0f, i * 6f);
            }

            driveObject = new GameObject("JeepDrive");
            var drive = driveObject.AddComponent<JeepRailDrive>();
            drive.Configure(car, route, 1, 1.5f, 0.1f, null, 1.5f);
            parkedBody = new GameObject("JeepParkedBody");
            parkedBody.SetActive(false);
            awayHidden = new GameObject("JeepWreckHull");
            drive.ConfigureStops(null, parkedBody, new[] { awayHidden });
            driveObject.GetComponent<JeepCrashFx>().Configure(null, 0.1f, 0.1f);
            yield return null;

            state.BeginPlayFromTitle();
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            Assert.IsTrue(state.TryTakeJeepBattery());
            Assert.IsTrue(state.TryFitJeepBattery());
        }

        [UnityTest]
        public IEnumerator WayUp_ParksAtTheLastWaypoint_AndHandsBackControl()
        {
            yield return Build();
            Assert.IsTrue(state.RequestJeepDrive());
            Assert.IsTrue(state.JeepDriving);

            float deadline = Time.realtimeSinceStartup + 20f;
            while (state.JeepDriving && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.IsFalse(state.JeepDriving);
            Assert.AreEqual(JeepPartsStage.Parked, state.JeepParts);
            Assert.IsFalse(state.EndingPlayed, "The way up never ends the loop.");
            Assert.IsFalse(awayHidden.activeSelf, "The wreck's hull and parts stay at the shore.");
            Assert.IsTrue(parkedBody.activeSelf, "A solid, interactive Jeep stands at the parking spot.");
            Assert.Less(Vector3.Distance(car.position, route[2].position), 0.1f);
            Assert.IsNull(Object.FindAnyObjectByType<JeepChaseCamera>().Camera, "The chase camera is gone.");
        }

        [UnityTest]
        public IEnumerator WayDown_BrakesFail_AndTheCrashEndsWhereTheWreckStood()
        {
            yield return Build();
            var home = car.position;
            Assert.IsTrue(state.RequestJeepDrive());
            while (state.JeepDriving) yield return null;
            state.NotifyJeepParked(); // already parked; no-op
            Assert.IsTrue(state.TryRemoveJeepRadio(null));
            Assert.IsTrue(state.TryInstallJeepRadio());
            Assert.IsTrue(state.AcknowledgeSos());

            Assert.IsTrue(state.RequestJeepDrive());
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!state.EndingPlayed && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.AreEqual(RoadBackEnding.LoopReset, state.Ending);
            Assert.IsTrue(state.JeepBrakesFailed);
            Assert.IsFalse(state.JeepDriving);
            Assert.Less(Vector3.Distance(car.position, home), 0.1f, "The Jeep stops exactly where the wreck was found.");
        }
    }
}
