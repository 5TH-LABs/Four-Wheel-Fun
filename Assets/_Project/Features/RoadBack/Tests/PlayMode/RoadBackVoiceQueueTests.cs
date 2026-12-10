using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FWF.RoadBack.Tests.PlayMode
{
    public sealed class RoadBackVoiceQueueTests
    {
        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.Destroy(host);
            host = null;
            RoadBackState.SkipStartFlowOnNextLoad = false;
            RoadBackHUD.SkipFrontEnd = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator VoicePlayer_PlaysQueuedLinesStrictlySequentiallyWithoutOverlap()
        {
            var empty = SceneManager.CreateScene("VoiceQueueTest" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i) != empty) yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));

            host = new GameObject("VoiceQueueHost");
            var player = host.AddComponent<RoadBackVoicePlayer>();
            yield return null;

            var events = new List<string>();
            float firstCompletedAt = -1f;
            float secondStartedAt = -1f;

            Assert.IsTrue(player.EnqueueCaptionLine(
                "vo_intro_04",
                "Test line 1",
                onStarted: () => events.Add("start1"),
                onCompleted: () => { events.Add("end1"); firstCompletedAt = Time.unscaledTime; }));

            // Duplicate of the active/queued clip must be rejected cleanly.
            Assert.IsFalse(player.EnqueueCaptionLine("vo_intro_04", "Duplicate"));

            Assert.IsTrue(player.EnqueueCaptionLine(
                "vo_wk_lure_03",
                "Test line 2",
                onStarted: () => { events.Add("start2"); secondStartedAt = Time.unscaledTime; },
                onCompleted: () => events.Add("end2")));

            float deadline = Time.realtimeSinceStartup + 10f;
            while (events.Count < 4 && Time.realtimeSinceStartup < deadline)
                yield return null;

            CollectionAssert.AreEqual(new[] { "start1", "end1", "start2", "end2" }, events,
                "Second voice clip must never start before the first clip completes.");
            Assert.GreaterOrEqual(secondStartedAt - firstCompletedAt, RoadBackVoicePlayer.BreathGapSeconds - 0.05f,
                "A clean breath gap must separate consecutive voice clips.");

            // Wait for the final trailing breath gap to clear.
            yield return new WaitForSecondsRealtime(RoadBackVoicePlayer.BreathGapSeconds + 0.1f);
            Assert.IsFalse(player.IsSpeaking);
            Assert.IsFalse(RoadBackVoicePlayer.IsAnyVoicePlaying);
        }

        [UnityTest]
        public IEnumerator HudTypewriter_RevealsDialogueProgressivelyWithoutSpoilingMimic()
        {
            var empty = SceneManager.CreateScene("TypewriterHudTest" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
                if (SceneManager.GetSceneAt(i) != empty) yield return SceneManager.UnloadSceneAsync(SceneManager.GetSceneAt(i));

            RoadBackState.SkipStartFlowOnNextLoad = true;
            RoadBackHUD.SkipFrontEnd = true;
            host = new GameObject("TypewriterHudHost");
            host.AddComponent<RoadBackState>();
            var hud = host.AddComponent<RoadBackHUD>();
            yield return null;
            yield return null;

            string line = "Nothing comes through clean \u2014 listen closely to the static.";
            var vp = RoadBackVoicePlayer.Instance;
            Assert.IsNotNull(vp, "RoadBackState must auto-attach RoadBackVoicePlayer.");
            vp.EnqueueDialogue("test_mimic_typewriter", "RADIO", line, DialogueAudioTone.MimicRadio);
            yield return null;
            Assert.AreEqual("RADIO", hud.ActiveVoiceSpeaker);
            StringAssert.DoesNotContain("MIMIC", hud.ActiveVoiceSpeaker);
            Assert.Less(hud.ActiveVoiceVisibleText.Length, line.Length,
                "Typewriter must start progressively rather than snapping the full sentence immediately.");

            yield return new WaitForSeconds(0.45f);
            int midLen = hud.ActiveVoiceVisibleText.Length;
            Assert.Greater(midLen, 4, "Typewriter should advance visibly over time.");
            Assert.Less(midLen, line.Length, "Typewriter should still be mid-reveal at 0.45s on a long line.");

            yield return new WaitForSeconds(0.85f);
            Assert.AreEqual(line, hud.ActiveVoiceVisibleText, "Typewriter must complete the full sentence cleanly.");
        }
    }
}
