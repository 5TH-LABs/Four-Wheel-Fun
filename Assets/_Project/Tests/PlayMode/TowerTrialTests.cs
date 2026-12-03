#if UNITY_EDITOR
using System;
using System.Collections;
using FWF.Cipher;
using FWF.Core;
using FWF.Finale;
using FWF.Radio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FWF.Tests.PlayMode
{
    public sealed class TowerTrialTests
    {
        private const string FinalePath = "Assets/_Project/Features/Finale/Finale_TestScene.unity";
        private const string RadioPath = "Assets/_Project/Features/Radio/Radio_TestScene.unity";

        [UnityTest]
        public IEnumerator CipherToRescueRespectsGatesAndPreservesProgress()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(FinalePath, new LoadSceneParameters(LoadSceneMode.Single));
            var cipher = Object.FindAnyObjectByType<TowerCipher>();
            var transmitter = Object.FindAnyObjectByType<RescueTransmitter>();
            var trace = Object.FindAnyObjectByType<RadioReceiver>();
            var player = GameObject.Find("Player Position").transform;
            var events = GameState.Instance.Events;
            int wins = 0;
            Vector3? investigation = null;
            events.GameWon += () => wins++;
            events.TraceTriggered += position => investigation = position;

            transmitter.SetPowerRestored(true);
            transmitter.SetRepaired(true);
            transmitter.Interact();
            Assert.That(transmitter.IsOn, Is.False);
            foreach (string part in new[] { "relay", "wreck", "jungle" }) events.RaisePartCollected(part);

            string[] glyphs = { "Circle", "Cross", "Diamond", "Square", "Triangle", "Star" };
            for (int i = 0; i < 3; i++)
            {
                cipher.SelectDial(i);
                int correct = (Array.IndexOf(glyphs, cipher.PlateLabel(i)) + cipher.Shift) % glyphs.Length;
                int turns = i == 2 ? (correct + glyphs.Length - 1) % glyphs.Length : correct;
                for (int j = 0; j < turns; j++) cipher.Interact();
            }
            cipher.Submit();
            Assert.That(cipher.IsSolved, Is.False);
            Assert.That(trace.Trace, Is.EqualTo(50f));
            Assert.That(trace.Alert, Is.EqualTo(1));
            cipher.Interact();
            cipher.Submit();
            Assert.That(cipher.IsSolved && transmitter.CanInteract, Is.True);

            transmitter.Interact();
            Assert.That(trace.Alert, Is.EqualTo(3));
            trace.Advance(10f);
            trace.Advance(2f);
            Assert.That(investigation, Is.EqualTo(transmitter.transform.position));
            transmitter.Advance(30f);
            player.position = transmitter.transform.position + Vector3.right * 11f;
            transmitter.Advance(60f);
            Assert.That(transmitter.SentSeconds, Is.EqualTo(30f));
            transmitter.Interact();
            Assert.That(trace.Powered, Is.False);
            transmitter.Advance(30f);
            Assert.That(transmitter.SentSeconds, Is.EqualTo(30f));
            events.RaisePlayerDowned();
            Assert.That(transmitter.SentSeconds, Is.EqualTo(15f));
            Assert.That(transmitter.IsInRange, Is.True);
            transmitter.Interact();
            transmitter.Advance(75f);
            transmitter.Advance(20f);
            Assert.That(transmitter.IsComplete && !trace.Powered, Is.True);
            Assert.That(wins, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RadioUsesPowerAndFollowsRelayThenNearestThenTower()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(RadioPath, new LoadSceneParameters(LoadSceneMode.Single));
            var receiver = Object.FindAnyObjectByType<RadioReceiver>();
            var power = receiver.GetComponent<RadioPower>();
            Assert.That(power.RemainingSeconds, Is.EqualTo(135f));
            Assert.That(power.TryCrank(), Is.False);
            Assert.That(power.TryAddBattery() && power.TryAddBattery(), Is.True);
            Assert.That(power.TryAddBattery(), Is.False);
            receiver.SetPowered(true);
            receiver.Advance(225f);
            Assert.That(receiver.Powered, Is.False);
            receiver.SetPowered(true);
            Assert.That(receiver.Powered, Is.False);
            Assert.That(power.TryCrank(), Is.True);
            Assert.That(power.RemainingSeconds, Is.EqualTo(45f));

            var relay = MakeSource("Relay", 30f);
            var near = MakeSource("Near", 4f);
            var far = MakeSource("Far", 10f);
            var tower = MakeSource("Tower", 2f);
            var parts = new MonoBehaviour[] { far, near };
            Assert.That(RadioReceiver.SelectSource(Vector3.zero, relay, parts, tower), Is.SameAs(relay));
            relay.gameObject.SetActive(false);
            Assert.That(RadioReceiver.SelectSource(Vector3.zero, relay, parts, tower), Is.SameAs(near));
            near.gameObject.SetActive(false);
            Assert.That(RadioReceiver.SelectSource(Vector3.zero, relay, parts, tower), Is.SameAs(far));
            far.gameObject.SetActive(false);
            Assert.That(RadioReceiver.SelectSource(Vector3.zero, relay, parts, tower), Is.SameAs(tower));
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FinalePath && scene.path != RadioPath) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("after-tower-" + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static SignalSource MakeSource(string name, float distance)
        {
            var source = new GameObject(name).AddComponent<SignalSource>();
            source.transform.position = Vector3.forward * distance;
            return source;
        }
    }
}
#endif
