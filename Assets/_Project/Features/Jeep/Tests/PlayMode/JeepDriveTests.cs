using System.Collections;
using FWF.RoadBack;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FWF.Jeep.Tests.PlayMode
{
    public class JeepDriveTests
    {
        [TearDown]
        public void TearDown()
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("Jeep") || root.name.StartsWith("Point")) Object.Destroy(root);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Drive_ReachesTheCrashPoint_AndResetsTheLoop()
        {
            RoadBackState.RescueLoopCompleted = false;
            var state = new GameObject("JeepState").AddComponent<RoadBackState>();

            var car = new GameObject("JeepCar").transform;
            var route = new Transform[3];
            for (int i = 0; i < route.Length; i++)
            {
                route[i] = new GameObject("Point" + i).transform;
                route[i].position = new Vector3(0f, 0f, i * 6f);
            }

            var go = new GameObject("JeepDrive");
            var drive = go.AddComponent<JeepRailDrive>();
            var wreck = new GameObject("JeepWreck");
            drive.Configure(car, route, 1, 1f, 0.1f, new[] { wreck });
            go.GetComponent<JeepCrashFx>().Configure(null, 0.1f, 0.1f);
            yield return null;

            state.BeginPlayFromTitle();
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            state.AcknowledgeSos();
            Assert.IsTrue(state.ActivateBeacon());
            Assert.IsTrue(state.RequestJeepDrive());
            Assert.IsTrue(state.JeepDriving);

            float deadline = Time.realtimeSinceStartup + 20f;
            while (!state.EndingPlayed && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.AreEqual(RoadBackEnding.LoopReset, state.Ending);
            Assert.IsTrue(state.JeepBrakesFailed);
            Assert.IsFalse(state.JeepDriving);
            Assert.IsFalse(wreck.activeSelf, "The parked wreck gives way to the driven Jeep.");
            Assert.Less(Vector3.Distance(car.parent.position, route[2].position), 0.1f);

            Object.Destroy(go.GetComponent<JeepChaseCamera>().Camera.gameObject);
        }
    }
}
