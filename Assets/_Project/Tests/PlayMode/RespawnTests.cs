using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FWF.Core;
using FWF.Player;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FWF.Tests.PlayMode
{
    /// <summary>Two hits, fires and waking up again (GDD 7.3).</summary>
    public class RespawnTests
    {
        const string PrefabPath = "Assets/_Project/Features/Player/Player.prefab";

        readonly List<GameObject> spawned = new List<GameObject>();
        PlayerHealth health;
        FirstPersonController controller;
        int hit, downed;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            hit = downed = 0;
            var state = Spawn(new GameObject("state")).AddComponent<GameState>();
            state.Events.PlayerHit += () => hit++;
            state.Events.PlayerDowned += () => downed++;

            var floor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(200f, 1f, 200f);

            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, "missing " + PrefabPath);
            var player = Spawn(Object.Instantiate(prefab, new Vector3(0f, 1.05f, 0f), Quaternion.identity));
            health = player.GetComponent<PlayerHealth>();
            Assert.IsNotNull(health, "the player prefab cannot be hurt");
            controller = player.GetComponent<FirstPersonController>();
            yield return new WaitForSeconds(0.3f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            foreach (var item in spawned) if (item != null) Object.Destroy(item);
            spawned.Clear();
            yield return null;
        }

        GameObject Spawn(GameObject item)
        {
            spawned.Add(item);
            return item;
        }

        Checkpoint Fire(float x)
        {
            var fire = Spawn(new GameObject("fire"));
            fire.transform.position = new Vector3(x, 0f, 0f);
            return fire.AddComponent<Checkpoint>();
        }

        void MoveTo(float x)
        {
            var at = new Vector3(x, 1.05f, 0f);
            health.GetComponent<Rigidbody>().position = at;
            health.transform.position = at;
        }

        // Runs the clock faster so five-second waits stay short.
        static IEnumerator Pass(float seconds)
        {
            Time.timeScale = 4f;
            yield return new WaitForSeconds(seconds);
            Time.timeScale = 1f;
        }

        [Test]
        public void FirstHit_Wounds_RaisesPlayerHit()
        {
            health.Hit();
            Assert.IsTrue(health.IsWounded);
            Assert.IsFalse(health.IsDown);
            Assert.AreEqual(1, hit);
            Assert.AreEqual(0, downed);
        }

        [Test]
        public void SecondHit_RaisesPlayerDowned()
        {
            health.Hit();
            health.Hit();
            Assert.IsTrue(health.IsDown);
            Assert.AreEqual(1, hit);
            Assert.AreEqual(1, downed);
            Assert.IsFalse(controller.playerCanMove);
        }

        [UnityTest]
        public IEnumerator Downed_RespawnsAtLastCheckpoint_Within5Seconds()
        {
            var fire = Fire(40f);
            MoveTo(40f);
            yield return null;
            yield return null;
            MoveTo(0f);
            yield return null;

            health.Hit();
            health.Hit();
            yield return Pass(5f);

            Assert.IsFalse(health.IsDown);
            Assert.IsFalse(health.IsWounded);
            Assert.IsTrue(controller.playerCanMove);
            Assert.Less(Vector3.Distance(health.transform.position, fire.WakePosition), 0.5f);
        }

        [UnityTest]
        public IEnumerator Downed_WithNoFireVisited_WakesAtTheStart()
        {
            MoveTo(30f);
            yield return null;
            health.Hit();
            health.Hit();
            yield return Pass(5f);
            Assert.Less(Mathf.Abs(health.transform.position.x), 0.5f);
        }

        [UnityTest]
        public IEnumerator Rest5SecondsAtLitFire_Heals()
        {
            Fire(3f);
            health.Hit();
            yield return Pass(3f);
            Assert.IsTrue(health.IsWounded, "healed too soon");
            yield return Pass(3f);
            Assert.IsFalse(health.IsWounded);
        }

        [UnityTest]
        public IEnumerator HitWhileDowned_Ignored()
        {
            health.Hit();
            health.Hit();
            health.Hit();
            yield return Pass(5f);
            health.Hit();
            Assert.AreEqual(1, downed);
            Assert.AreEqual(2, hit, "the first hit after waking only wounds");
        }

        [UnityTest]
        public IEnumerator FocusRegainedWhileDown_DoesNotLetThePlayerWalk()
        {
            health.Hit();
            health.Hit();
            health.gameObject.SendMessage("OnApplicationFocus", true);
            Assert.IsFalse(controller.playerCanMove);
            yield return null;
        }

        [Test]
        public void IsSafe_FalseWhenFireUnlit()
        {
            var fire = Fire(50f);
            Assert.IsTrue(Checkpoint.IsSafe(new Vector3(61f, 0f, 0f)));
            Assert.IsFalse(Checkpoint.IsSafe(new Vector3(63f, 0f, 0f)), "beyond 12 m");
            fire.SetLit(false);
            Assert.IsFalse(Checkpoint.IsSafe(new Vector3(50f, 0f, 0f)));
        }
    }
}
