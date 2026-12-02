#if UNITY_EDITOR
using System.Collections;
using FWF.Core;
using FWF.Radio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.Tests.PlayMode
{
    public sealed class RadioSceneTests
    {
        private const string ScenePath = "Assets/_Project/Features/Radio/Radio_TestScene.unity";

        [UnityTest]
        public IEnumerator TurningRadioOffDoesNotCancelACommittedTrace()
        {
            yield return LoadTrial();
            var receiver = Object.FindAnyObjectByType<RadioReceiver>();
            var source = Object.FindAnyObjectByType<SignalSource>();
            Assert.That(receiver, Is.Not.Null);
            Assert.That(source, Is.Not.Null);
            var events = GameState.Instance.Events;
            int hits = 0;
            Vector3 investigation = default;
            int alert = -1;
            events.TraceTriggered += position => { hits++; investigation = position; };
            events.AlertChanged += level => alert = level;

            receiver.SetPowered(true);
            receiver.Advance(0.1f);
            Assert.That(receiver.Strength, Is.GreaterThan(0f));
            source.gameObject.SetActive(false);
            receiver.Advance(0.1f);
            Assert.That(receiver.Strength, Is.Zero);
            source.gameObject.SetActive(true);
            receiver.Advance(40f);
            Assert.That(receiver.IsTracePending, Is.True);
            Assert.That(receiver.Trace, Is.InRange(70f, 95f));
            receiver.SetPowered(false);
            receiver.Advance(1.5f);
            Assert.That(hits, Is.Zero);
            receiver.transform.root.position += Vector3.right * 5f;
            receiver.Advance(0.5f);
            Assert.That(hits, Is.EqualTo(1));
            Assert.That(Vector3.Distance(investigation, receiver.transform.position), Is.LessThanOrEqualTo(10.001f));
            Assert.That(receiver.Trace, Is.EqualTo(40f));
            Assert.That(alert, Is.EqualTo(1));
            Assert.That(GameObject.Find("Investigation Point"), Is.Not.Null);
            receiver.Advance(0.5f);
            Assert.That(hits, Is.EqualTo(1));

            yield return LoadTrial();
            var fresh = Object.FindAnyObjectByType<RadioReceiver>();
            Assert.That(fresh.Powered, Is.False);
            Assert.That(fresh.Trace, Is.Zero);
            Assert.That(fresh.Alert, Is.Zero);
            Assert.That(GameObject.Find("Investigation Point"), Is.Null);
            Assert.That(GameState.Instance.Events, Is.Not.SameAs(events));
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("after-radio-" + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static AsyncOperation LoadTrial() =>
            EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
    }
}
#endif
