using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using FWF.Core;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.Tests.PlayMode
{
    /// <summary>The main scene must stay playable while the island is hand-edited (GDD 8).</summary>
    public class MainSceneTests
    {
        const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        static readonly string[] Zones = { "Zone_CrashBeach", "Zone_RelayRuins", "Zone_WreckCove", "Zone_DrownedJungle" };

        [UnitySetUp]
        public IEnumerator Load()
        {
#if UNITY_EDITOR
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "missing " + ScenePath);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            var empty = SceneManager.CreateScene("after-main-" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            var main = SceneManager.GetSceneByPath(ScenePath);
            if (main.isLoaded) yield return SceneManager.UnloadSceneAsync(main);
        }

        static GameObject Find(string name)
        {
            var found = GameObject.Find(name);
            Assert.IsNotNull(found, "missing object " + name);
            return found;
        }

        static FirstPersonController Player => Object.FindAnyObjectByType<FirstPersonController>();

        static Vector3 OnNavMesh(Vector3 point)
        {
            Assert.IsTrue(NavMesh.SamplePosition(point, out var hit, 4f, NavMesh.AllAreas), "no NavMesh near " + point);
            return hit.position;
        }

        [Test]
        public void MainScene_HasOnePlayerAndOneGameState()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<FirstPersonController>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<GameState>().Length);
        }

        [Test]
        public void MainScene_HasFiveFires()
        {
            var fires = Object.FindObjectsByType<Transform>().Count(t => t.name.StartsWith("Campfire_"));
            Assert.AreEqual(5, fires);
        }

        [Test]
        public void EveryFire_IsACheckpoint_WithRoomToWakeUp()
        {
            Physics.SyncTransforms();
            var fires = Object.FindObjectsByType<Checkpoint>();
            Assert.AreEqual(5, fires.Length);
            foreach (var fire in fires)
            {
                var wake = fire.WakePosition;
                Assert.IsTrue(Physics.Raycast(wake, Vector3.down, out var ground, 2f), "nothing under the wake spot of " + fire.name);
                Assert.AreEqual(1f, wake.y - ground.point.y, 0.3f, "wake height at " + fire.name);
                Assert.IsTrue(IsClear(wake), "blocked wake spot at " + fire.name);
            }
        }

        static bool IsClear(Vector3 wake) =>
            Physics.OverlapCapsule(wake + Vector3.down * 0.3f, wake + Vector3.up * 0.5f, 0.4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).All(c => c.CompareTag("Player"));

        [Test]
        public void Player_StartsOnTheGround()
        {
            var position = Player.transform.position;
            Assert.AreEqual(1f, position.y, 0.2f);
            Assert.Less(Vector3.Distance(position, Find("Zone_CrashBeach").transform.position), 20f, "starts on the beach");
        }

        [Test]
        public void EveryZoneAndTheTowerHill_AreReachable_InAbout30Seconds()
        {
            var hub = OnNavMesh(Find("Zone_TowerHill").transform.position);
            foreach (var zone in Zones)
            {
                var path = new NavMeshPath();
                NavMesh.CalculatePath(hub, OnNavMesh(Find(zone).transform.position), NavMesh.AllAreas, path);
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "cannot reach " + zone);

                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                Assert.That(length / 4f, Is.InRange(20f, 40f), zone + " walk time in seconds");
            }
        }

        [Test]
        public void TowerIsVisible_FromEveryZone()
        {
            Physics.SyncTransforms();
            var tower = Find("Tower").transform;
            var top = tower.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            foreach (var zone in Zones)
            {
                var eye = Find(zone).transform.position + Vector3.up * 1.6f;
                bool seen = new[] { 0.5f, 3f, 6f }.Any(below =>
                {
                    var target = new Vector3(tower.position.x, top - below, tower.position.z);
                    return !Physics.Linecast(eye, target, out var hit) || hit.transform.IsChildOf(tower);
                });
                Assert.IsTrue(seen, "tower hidden from " + zone);
            }
        }

        [Test]
        public void NoWayOffTheMap()
        {
            Physics.SyncTransforms();
            // Walk the whole edge: a ray leaving the island at knee and head height must be stopped.
            for (float along = -120f; along <= 120f; along += 5f)
            foreach (var height in new[] { 0.5f, 2.5f })
            {
                AssertBlocked(new Vector3(along, height, 115f), Vector3.forward);
                AssertBlocked(new Vector3(along, height, -115f), Vector3.back);
                AssertBlocked(new Vector3(115f, height, along), Vector3.right);
                AssertBlocked(new Vector3(-115f, height, along), Vector3.left);
            }
        }

        static void AssertBlocked(Vector3 from, Vector3 direction) =>
            Assert.IsTrue(Physics.Raycast(from, direction, 15f), $"gap at {from} towards {direction}");

        [UnityTest]
        public IEnumerator Player_CanWalkUpTheHill_AndStandsStillOnTheSlope()
        {
            var player = Player;
            var body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(0f, 1.1f, -60f);
            body.rotation = Quaternion.identity;
            player.transform.SetPositionAndRotation(body.position, body.rotation);

            player.externalMove = Vector2.up;
            for (int i = 0; i < 500 && body.position.z < -33f; i++) yield return new WaitForFixedUpdate();
            player.externalMove = Vector2.zero;
            Assert.Greater(body.position.y, 3f, "did not climb the slope");

            yield return new WaitForSeconds(0.5f);
            var rest = body.position;
            yield return new WaitForSeconds(2f);
            Assert.Less(Vector3.Distance(rest, body.position), 0.2f, "slides while standing");
        }
    }
}
