using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using FWF.Core;

namespace FWF.Tests.PlayMode
{
    /// <summary>GameState and Condition need Awake and real components, so they are tested in Play Mode.</summary>
    public class CoreStateTests
    {
        class TestCondition : Condition
        {
            public void Set(bool value) => SetMet(value);
        }

        GameObject first;
        GameObject second;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (first != null) Object.Destroy(first);
            if (second != null) Object.Destroy(second);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameState_SecondInstance_IsDestroyed()
        {
            first = new GameObject("first");
            var original = first.AddComponent<GameState>();
            second = new GameObject("second");
            var duplicate = second.AddComponent<GameState>();
            yield return null;

            Assert.AreSame(original, GameState.Instance);
            Assert.IsTrue(duplicate == null, "the second GameState should be destroyed");
            Assert.IsTrue(second != null, "only the extra component goes, not its object");
            Assert.IsNotNull(GameState.Instance.Events);
        }

        [UnityTest]
        public IEnumerator GameState_AfterRestart_NewInstanceTakesOver()
        {
            first = new GameObject("first");
            var old = first.AddComponent<GameState>();
            var oldEvents = old.Events;
            Object.Destroy(first);
            yield return null;
            Assert.IsTrue(GameState.Instance == null, "a destroyed GameState must not stay registered");

            second = new GameObject("second");
            var fresh = second.AddComponent<GameState>();
            yield return null;

            Assert.AreSame(fresh, GameState.Instance);
            Assert.AreNotSame(oldEvents, fresh.Events, "a restart must not keep old subscribers");
        }

        [Test]
        public void Condition_RaisesChanged_OnlyWhenItsValueChanges()
        {
            first = new GameObject("condition");
            var condition = first.AddComponent<TestCondition>();
            int changes = 0;
            condition.Changed += () => changes++;

            Assert.IsFalse(condition.IsMet);
            condition.Set(false);
            condition.Set(true);
            condition.Set(true);
            Assert.IsTrue(condition.IsMet);
            condition.Set(false);

            Assert.IsFalse(condition.IsMet);
            Assert.AreEqual(2, changes);
        }
    }
}
