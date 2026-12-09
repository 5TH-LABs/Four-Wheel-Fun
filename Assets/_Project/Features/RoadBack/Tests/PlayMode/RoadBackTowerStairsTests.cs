using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public class RoadBackTowerStairsTests
    {
        private static IEnumerator Load()
        {
            RoadBackHUD.SkipFrontEnd = true;
            // The tower only opens in the last-signal loop.
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/RoadBack_Graybox.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            RoadBackHUD.SkipFrontEnd = false;
            RoadBackState.LoopCount = 0;
            RoadBackState.RescueLoopCompleted = false;
            Time.timeScale = 1f;
        }

        private static void PowerTheTower()
        {
            var state = RoadBackState.Instance;
            RoadBackLastSignalTests.BringTheJeepRadioToTheDesk(state);
            Assert.IsTrue(state.AcknowledgeSos());
        }

        private static Transform Named(string name) =>
            Object.FindObjectsByType<Transform>().First(t => t.name == name);

        // Foot of the stairs, the five landings, then along the walkway onto the deck.
        private static List<Vector3> Route()
        {
            var gate = Object.FindAnyObjectByType<TowerAccessGate>().transform.position;
            var landings = Object.FindObjectsByType<Transform>().Where(t => t.name == "Landing")
                .OrderBy(t => t.position.y).Select(t => t.position + Vector3.up * 0.1f).ToList();
            var walkway = Named("Walkway").position + Vector3.up * 0.1f;
            var deck = Named("TowerDeck").position;

            var route = new List<Vector3> { gate + new Vector3(-1.9f, 0f, 0f), gate };
            route.AddRange(landings);
            route.Add(new Vector3(landings[landings.Count - 1].x, walkway.y, walkway.z));
            route.Add(new Vector3(deck.x, walkway.y, walkway.z));
            route.Add(new Vector3(deck.x, walkway.y, deck.z - 1.1f));
            return route;
        }

        // Drive the real capsule the way a player walks: flat input plus gravity.
        private static IEnumerator Walk(RoadBackPlayerController player, IEnumerable<Vector3> points)
        {
            var controller = player.GetComponent<CharacterController>();
            foreach (var target in points)
            {
                float time = 0f;
                while (true)
                {
                    var flat = new Vector3(target.x - player.transform.position.x, 0f, target.z - player.transform.position.z);
                    if (flat.magnitude < 0.2f) break;
                    Assert.Less(time, 8f, $"Stuck at {player.transform.position} on the way to {target}.");
                    controller.Move(flat.normalized * Mathf.Min(0.08f, flat.magnitude) + Vector3.down * 0.08f);
                    time += 0.02f;
                }
                yield return null;
                Assert.AreEqual(target.y, player.transform.position.y, 0.6f, $"Fell or floated near {target}.");
            }
        }

        [UnityTest]
        public IEnumerator Gate_StaysShutUntilTheRadioIsAnswered()
        {
            yield return Load();
            var gate = Object.FindAnyObjectByType<TowerAccessGate>();
            Assert.IsFalse(gate.IsOpen);
            Assert.IsTrue(gate.CanInteract);

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var route = Route();
            player.TeleportTo(route[0], 90f, true);
            yield return null;
            var controller = player.GetComponent<CharacterController>();
            for (int i = 0; i < 60; i++) controller.Move(new Vector3(0.08f, -0.08f, 0f));
            Assert.Less(player.transform.position.x, gate.transform.position.x, "Walked through the locked gate.");

            PowerTheTower();
            yield return null;
            Assert.IsTrue(gate.IsOpen);
        }

        [UnityTest]
        public IEnumerator Stairs_CanBeWalkedUpToTheBeaconAndBackDown()
        {
            yield return Load();
            PowerTheTower();
            yield return null;

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var route = Route();
            player.TeleportTo(route[0], 90f, true);
            yield return null;

            yield return Walk(player, route.Skip(1));
            var beacon = Object.FindAnyObjectByType<BeaconInteractable>();
            Assert.Less(Vector3.Distance(player.transform.position + Vector3.up, beacon.transform.position), 2.4f,
                "The beacon is within reach from the top.");

            route.Reverse();
            yield return Walk(player, route.Skip(1));
            Assert.Less(player.transform.position.y, 8.5f);
        }
    }
}
