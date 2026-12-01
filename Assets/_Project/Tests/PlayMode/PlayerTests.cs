using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FWF.Core;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FWF.Tests.PlayMode
{
    /// <summary>Drives the real Player prefab on a flat floor (GDD 5 values).</summary>
    public class PlayerTests
    {
        const string PrefabPath = "Assets/_Project/Features/Player/Player.prefab";

        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<NoiseEvent> noises = new List<NoiseEvent>();
        FirstPersonController controller;
        Rigidbody body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            noises.Clear();
            var state = Spawn(new GameObject("state")).AddComponent<GameState>();
            state.Events.NoiseEmitted += noises.Add;

            var floor = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(200f, 1f, 200f);

            GameObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, "missing " + PrefabPath);
            var player = Spawn(Object.Instantiate(prefab, new Vector3(0f, 1.05f, 0f), Quaternion.identity));
            controller = player.GetComponent<FirstPersonController>();
            body = player.GetComponent<Rigidbody>();
            yield return new WaitForSeconds(0.5f);
            noises.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            foreach (var item in spawned)
                if (item != null) Object.Destroy(item);
            spawned.Clear();
            yield return null;
        }

        GameObject Spawn(GameObject item)
        {
            spawned.Add(item);
            return item;
        }

        float Speed => new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;

        static IEnumerator Physics_(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }

        [Test]
        public void Prefab_IsTaggedPlayer()
        {
            Assert.IsTrue(controller.CompareTag("Player"));
        }

        [UnityTest]
        public IEnumerator Walk_Reaches4MetresPerSecond()
        {
            controller.externalMove = Vector2.up;
            yield return Physics_(0.2f);
            Assert.Greater(Speed, 3.5f, "full speed in about 0.15 s");
            yield return Physics_(0.8f);
            Assert.AreEqual(4f, Speed, 0.25f);
        }

        [UnityTest]
        public IEnumerator Diagonal_IsNotFasterThanForward()
        {
            controller.externalMove = new Vector2(1f, 1f);
            yield return Physics_(1f);
            Assert.AreEqual(4f, Speed, 0.25f);
        }

        [UnityTest]
        public IEnumerator Sprint_StopsAfter5Seconds()
        {
            controller.externalMove = Vector2.up;
            controller.externalSprint = true;
            yield return Physics_(1f);
            Assert.AreEqual(6.5f, Speed, 0.3f);
            yield return Physics_(3.5f);
            Assert.IsTrue(controller.IsSprinting, "still sprinting at 4.5 s");
            yield return Physics_(0.9f);
            Assert.IsFalse(controller.IsSprinting, "out of stamina after 5 s");
            Assert.AreEqual(4f, Speed, 0.25f);
        }

        [UnityTest]
        public IEnumerator Stamina_RefillsIn8Seconds()
        {
            controller.externalMove = Vector2.up;
            controller.externalSprint = true;
            yield return Physics_(5.2f);
            controller.externalSprint = false;
            float start = controller.Stamina01;
            yield return new WaitForSeconds(4f);
            Assert.AreEqual(0.5f, controller.Stamina01 - start, 0.05f);
        }

        [UnityTest]
        public IEnumerator HoldingSprint_WhileStill_KeepsStamina()
        {
            controller.externalSprint = true;
            yield return Physics_(1f);
            Assert.AreEqual(1f, controller.Stamina01, 0.001f);
        }

        [UnityTest]
        public IEnumerator Crouch_EmitsRadius3_At2MetresPerSecond()
        {
            controller.Crouch();
            controller.externalMove = Vector2.up;
            yield return Physics_(0.5f);
            noises.Clear();
            yield return new WaitForSeconds(1.1f);

            Assert.AreEqual(2f, Speed, 0.2f);
            Assert.That(noises.Count, Is.InRange(2, 3), "twice a second");
            foreach (var noise in noises) Assert.AreEqual(3f, noise.Radius);
        }

        [UnityTest]
        public IEnumerator WalkAndSprint_EmitRadius8And18()
        {
            controller.externalMove = Vector2.up;
            yield return Physics_(0.3f);
            noises.Clear();
            yield return new WaitForSeconds(0.6f);
            Assert.IsNotEmpty(noises);
            Assert.AreEqual(8f, noises[noises.Count - 1].Radius);

            controller.externalSprint = true;
            yield return Physics_(0.3f);
            noises.Clear();
            yield return new WaitForSeconds(0.6f);
            Assert.IsNotEmpty(noises);
            Assert.AreEqual(18f, noises[noises.Count - 1].Radius);
        }

        [UnityTest]
        public IEnumerator StandingStill_EmitsNoNoise()
        {
            yield return new WaitForSeconds(1.2f);
            Assert.IsEmpty(noises);
        }

        [UnityTest]
        public IEnumerator LongFrame_DoesNotPassThroughWall()
        {
            var wall = Spawn(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 1.5f, 2f);
            wall.transform.localScale = new Vector3(10f, 3f, 0.2f);
            controller.externalMove = Vector2.up;
            controller.externalSprint = true;
            yield return Physics_(0.2f);

            System.Threading.Thread.Sleep(1500); // the test only: stands in for a resumed browser tab
            yield return null;
            yield return Physics_(1f);

            Assert.Less(body.position.z, 1.9f);
        }

        [UnityTest]
        public IEnumerator FocusLost_StopsMovement_AndFocusRestoresIt()
        {
            controller.externalMove = Vector2.up;
            yield return Physics_(0.5f);

            controller.SendMessage("OnApplicationFocus", false);
            yield return Physics_(0.2f);
            Assert.Less(Speed, 0.1f);

            controller.SendMessage("OnApplicationFocus", true);
            yield return Physics_(0.5f);
            Assert.AreEqual(4f, Speed, 0.25f);
        }

        [UnityTest]
        public IEnumerator AddLook_TurnsAndClampsPitch()
        {
            var view = controller.playerCamera.transform;
            controller.AddLook(90f, 500f);
            for (int i = 0; i < 5; i++) yield return null;
            yield return Physics_(0.1f);

            Assert.AreEqual(90f, controller.transform.eulerAngles.y, 1f);
            Assert.AreEqual(controller.maxLookAngle, Mathf.DeltaAngle(0f, view.localEulerAngles.x), 1f);
        }

        [UnityTest]
        public IEnumerator Paused_LookIsIgnored()
        {
            Time.timeScale = 0f;
            yield return null;
            controller.AddLook(90f, 0f);
            yield return null;
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, controller.transform.eulerAngles.y), 1f);
        }
    }
}
