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
        public IEnumerator TowerAndTheButcher_ArePlayable()
        {
            yield return Load();
            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();

            Assert.IsFalse(state.ActivateBeacon(), "Beacon needs the station first.");
            var climbs = Object.FindObjectsByType<ClimbInteractable>();
            var up = climbs.First(c => c.name == "TowerClimbUp");
            Assert.IsFalse(up.CanInteract, "Tower is dead until the radio is tuned.");

            var stalkers = Object.FindObjectsByType<StalkerController>();
            Assert.AreEqual(1, stalkers.Length, "There is exactly one Butcher.");
            Assert.IsFalse(stalkers[0].PatrolOnly);
            foreach (var stalker in stalkers)
                Assert.IsTrue(stalker.GetComponent<NavMeshAgent>().isOnNavMesh, stalker.name + " is off the NavMesh.");

            // The player must land on something solid at both ends of every climb.
            foreach (var climb in climbs)
                Assert.IsTrue(Physics.Raycast(climb.Destination + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore),
                    climb.name + " drops the player into the air.");
        }

        [UnityTest]
        public IEnumerator ShoreStart_WalksUpToTheJeepWreck()
        {
            yield return Load();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var controller = player.GetComponent<CharacterController>();
            var car = GameObject.Find("Vintage coupe").transform;
            Assert.IsNotNull(car.Find("Wreck Jeep"), "The wreck on the road is the rescue Jeep.");
            Assert.IsTrue(car.GetComponentsInChildren<Renderer>().Where(r => r.enabled).All(r => r.transform.IsChildOf(car.Find("Wreck Jeep"))),
                "Only the Jeep is visible at the wreck, not the old coupe.");

            // Walk the real capsule from the sand, up the ramp, along the road to the wreck (as a player would).
            var route = new[] { new Vector3(-5f, 0f, 36f), new Vector3(-3f, 0f, 27f), new Vector3(10f, 0f, 25.5f), new Vector3(17f, 0f, 27f) };
            foreach (var target in route)
            {
                float time = 0f;
                while (true)
                {
                    var pos = player.transform.position;
                    var flat = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
                    if (flat.magnitude < 1.2f) break;
                    Assert.Less(time, 15f, $"Stuck at {pos} on the way to {target}.");
                    controller.Move(flat.normalized * 4f * 0.02f + Vector3.down * 4f * 0.02f);
                    time += 0.02f;
                }
                yield return null;
            }
            Assert.Less(Vector3.Distance(player.transform.position, car.position), 10f, "The walk should end beside the wreck.");
        }

        [UnityTest]
        public IEnumerator ThreeHits_EndTheLoopAndWakeOnTheShore()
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
