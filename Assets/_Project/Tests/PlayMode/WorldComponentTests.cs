using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FWF.Core;

namespace FWF.Tests.PlayMode
{
    /// <summary>The reusable pieces levels are built from (GDD 13.1).</summary>
    public class WorldComponentTests
    {
        readonly List<GameObject> spawned = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var item in spawned) if (item != null) Object.Destroy(item);
            spawned.Clear();
            yield return null;
        }

        GameObject Spawn(GameObject item)
        {
            spawned.Add(item);
            return item;
        }

        T Make<T>() where T : Component => Spawn(new GameObject(typeof(T).Name)).AddComponent<T>();

        [Test]
        public void Interactable_FiresOnlyWhileAvailableAndEnabled()
        {
            var lever = Make<Interactable>();
            int used = 0;
            lever.Interacted.AddListener(() => used++);

            lever.Interact();
            lever.SetAvailable(false);
            lever.Interact();
            lever.SetAvailable(true);
            lever.enabled = false;
            lever.Interact();

            Assert.AreEqual(1, used);
            Assert.IsFalse(lever.CanInteract);
        }

        [Test]
        public void Gate_OpensOnce_WhenAllConditionsMet()
        {
            var first = Make<ToggleCondition>();
            var second = Make<ToggleCondition>();
            var both = Make<AllConditions>();
            both.Watch(first, second);
            var gate = Make<ConditionGate>();
            int opened = 0;
            gate.Opened.AddListener(() => opened++);
            gate.Watch(both);

            first.Toggle();
            Assert.IsFalse(gate.IsOpen);
            second.Toggle();
            Assert.IsTrue(gate.IsOpen);

            second.Toggle();
            Assert.IsFalse(both.IsMet);
            second.Toggle();

            Assert.IsTrue(gate.IsOpen, "a gate stays open");
            Assert.AreEqual(1, opened);
        }

        [Test]
        public void AllConditions_WithNothingToWatch_IsNotMet()
        {
            var empty = Make<AllConditions>();
            empty.Watch();
            Assert.IsFalse(empty.IsMet);
        }

        [UnityTest]
        public IEnumerator TriggerZone_IgnoresNonPlayer()
        {
            var area = Spawn(new GameObject("zone"));
            var box = area.AddComponent<BoxCollider>();
            box.size = Vector3.one * 4f;
            box.isTrigger = true;
            var zone = area.AddComponent<TriggerZone>();
            int entered = 0, exited = 0;
            zone.Entered.AddListener(() => entered++);
            zone.Exited.AddListener(() => exited++);

            var crate = Body("Untagged");
            yield return Settle();
            Assert.AreEqual(0, entered, "a crate set off the zone");
            Object.Destroy(crate.gameObject);

            var player = Body("Player");
            yield return Settle();
            Assert.AreEqual(1, entered);

            player.position = new Vector3(20f, 0f, 0f);
            yield return Settle();
            Assert.AreEqual(1, exited);
        }

        Rigidbody Body(string tag)
        {
            var item = Spawn(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            item.tag = tag;
            var body = item.AddComponent<Rigidbody>();
            body.useGravity = false;
            return body;
        }

        static IEnumerator Settle()
        {
            for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
        }
    }
}
