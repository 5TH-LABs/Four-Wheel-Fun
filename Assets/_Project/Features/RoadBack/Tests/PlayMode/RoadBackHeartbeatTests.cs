using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// The heartbeat in the live scene: it builds itself with the clip loaded and set up to loop,
    /// it stays silent while nothing is chasing the player, and what it listens to is the HUD's
    /// own Butcher chase state rather than a second opinion about where the stalker is.
    /// </summary>
    public class RoadBackHeartbeatTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene()
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackState.RescueLoopCompleted = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [TearDown]
        public void Restore() => RoadBackState.SkipStartFlowOnNextLoad = false;

        [UnityTest]
        public IEnumerator Heartbeat_BuildsItselfWithTheLubDubReadyToLoop()
        {
            yield return LoadGrayboxScene();
            var heart = Object.FindAnyObjectByType<RoadBackHeartbeat>();
            Assert.IsNotNull(heart, "The heartbeat should build itself into the scene, like the storm and the fog.");

            var source = heart.GetComponent<AudioSource>();
            Assert.IsNotNull(source, "It needs a source to play through.");
            Assert.IsNotNull(source.clip, "The heartbeat clip should have loaded from Resources.");
            Assert.IsTrue(source.loop, "The clip is a single lub-dub, so it has to loop to be a heartbeat.");
            Assert.AreEqual(0f, source.spatialBlend, 0.001f,
                "It is the player's own heart, so it should not be placed in the world.");
            Assert.IsFalse(source.playOnAwake, "It should wait for a chase rather than start with the scene.");
        }

        [UnityTest]
        public IEnumerator Heartbeat_StaysSilentWhileNothingIsChasing()
        {
            yield return LoadGrayboxScene();
            var heart = Object.FindAnyObjectByType<RoadBackHeartbeat>();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var source = heart.GetComponent<AudioSource>();

            Assume.That(hud.ButcherChasing, Is.False, "This test covers the walk before he has seen you.");

            for (int i = 0; i < 30; i++) yield return null;

            Assert.IsFalse(heart.Chasing, "Nothing should be chasing the player on a fresh run.");
            Assert.AreEqual(0f, heart.Level, 0.0001f, "The beat should still be all the way down.");
            Assert.IsFalse(source.isPlaying, "A silent heartbeat should not be left looping under the scene.");
            Assert.AreEqual(0f, source.volume, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Handset_RingsOnALoopUntilTheCallIsAnswered()
        {
            yield return LoadGrayboxScene();
            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            Assert.IsNotNull(kit, "The player should carry a field kit.");

            // The ring needs its own looping source: the handset's own source is busy playing
            // the call once it is answered.
            AudioSource ring = null;
            foreach (var source in kit.GetComponents<AudioSource>())
                if (source.loop && source.clip != null && source.clip.name == "Ringtone") ring = source;

            Assert.IsNotNull(ring, "The field kit should hold a looping source with the ringing tone.");
            Assert.IsTrue(ring.loop, "It should keep ringing until the call is answered.");
            Assert.IsFalse(ring.playOnAwake, "It should wait for a call rather than start with the scene.");
            Assert.AreEqual(0f, ring.spatialBlend, 0.001f, "The handset is in the player's hand, not out in the world.");
            Assert.Greater(kit.GetComponents<AudioSource>().Length, 1,
                "The ring and the call itself should not share one source.");

            // Nothing is waiting on a fresh run, so it should be silent.
            Assert.IsFalse(RoadBackFieldKit.ShouldRing(kit.Pending, false, RoadBackState.Instance) && !ring.isPlaying,
                "If a call were waiting the handset should be ringing.");
        }

        [UnityTest]
        public IEnumerator WhatItListensTo_IsTheHudsOwnChaseState()
        {
            yield return LoadGrayboxScene();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var state = RoadBackState.Instance;
            yield return null;

            // One source of truth: the same flag that swaps the score to the Butcher track.
            Assert.AreEqual(hud.ButcherChasing, RoadBackHeartbeat.ShouldBeat(state, hud),
                "The heartbeat should follow the HUD's chase state, not form its own view of it.");

            // And it keeps quiet wherever a chase cannot be happening.
            Assert.IsFalse(RoadBackHeartbeat.ShouldBeat(null, hud), "No state, no heartbeat.");
            Assert.IsFalse(RoadBackHeartbeat.ShouldBeat(state, null), "No HUD, no heartbeat.");
        }
    }
}
