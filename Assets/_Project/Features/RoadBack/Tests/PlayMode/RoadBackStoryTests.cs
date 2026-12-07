using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackStoryTests
    {
        private static IEnumerator Load()
        {
            RoadBackHUD.SkipFrontEnd = true;
            RoadBackState.LoopCount = 0;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Walkie_TowerAndExtraStalkers_ArePlayable()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            Object.FindAnyObjectByType<WalkiePickupInteractable>().Interact(player);
            Assert.IsTrue(state.HasWalkie);

            Assert.IsFalse(state.ActivateBeacon(), "Beacon needs the station first.");
            var climbs = Object.FindObjectsByType<ClimbInteractable>();
            var up = climbs.First(c => c.name == "TowerClimbUp");
            Assert.IsFalse(up.CanInteract, "Tower is dead until the radio is tuned.");

            var stalkers = Object.FindObjectsByType<StalkerController>();
            Assert.AreEqual(3, stalkers.Length);
            Assert.AreEqual(2, stalkers.Count(s => s.PatrolOnly));
            foreach (var stalker in stalkers)
                Assert.IsTrue(stalker.GetComponent<NavMeshAgent>().isOnNavMesh, stalker.name + " is off the NavMesh.");

            // The player must land on something solid at both ends of every climb.
            foreach (var climb in climbs)
                Assert.IsTrue(Physics.Raycast(climb.Destination + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore),
                    climb.name + " drops the player into the air.");
        }

        [UnityTest]
        public IEnumerator ThreeHits_EndTheLoopAndWakeAtTheCar()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            Assert.IsTrue(state.TakeDamage());
            Assert.IsTrue(state.TakeDamage());
            Assert.IsFalse(state.TakeDamage());
            yield return new WaitForSecondsRealtime(4f);
            for (int i = 0; i < 6; i++) yield return null;
            Assert.AreEqual(1, RoadBackState.LoopCount);
            Assert.AreEqual(RoadBackState.MaxHealth, RoadBackState.Instance.Health, "A new loop starts healthy.");
        }
    }
}
