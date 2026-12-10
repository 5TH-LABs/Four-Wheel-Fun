using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class RoadBackVoiceAssetsTests
    {
        [Test]
        public void ElevenLabsVoiceClips_AreRemovedFromResources()
        {
            var remaining = Resources.LoadAll<AudioClip>("RoadBack/Voices");
            Assert.IsEmpty(remaining,
                "All ElevenLabs TTS clips must be removed from Resources/RoadBack/Voices in favor of Genshin-style typewriter subtitles.");
        }

        [Test]
        public void RadioSignals_UsesProceduralAudioForAllSpokenStations()
        {
            foreach (var band in new[] { RadioStations.Walkie(), RadioStations.Desk() })
            {
                foreach (var station in band.Stations)
                {
                    if (station.Id == "wreck-song") continue;
                    for (int i = 0; i < station.Lines.Length; i++)
                    {
                        var clip = RadioSignals.ForLine(station, i, out bool recorded);
                        Assert.IsFalse(recorded, $"Station {station.Id} line {i} should use procedural audio, not external TTS.");
                        Assert.IsNotNull(clip, $"Station {station.Id} line {i} must still provide procedural radio audio.");
                    }
                }
            }
        }

        [Test]
        public void DialogueParser_ProducesCleanSpoilerFreeNameplates_AndTypewriterTimings()
        {
            RoadBackVoicePlayer.ParseSpeakerAndBody(
                "You  \u00b7  \"Got it. Station fuse. Keep moving.\"",
                out string speaker, out string body, out var tone);
            Assert.AreEqual("YOU", speaker);
            Assert.AreEqual("Got it. Station fuse. Keep moving.", body);
            Assert.AreEqual(DialogueAudioTone.PlayerThought, tone);

            RoadBackVoicePlayer.ParseSpeakerAndBody(
                "Voice (radio)  \u00b7  \"Thank you. Now we know exactly where you are.\"",
                out string radioSpeaker, out string radioBody, out var radioTone);
            Assert.AreEqual("RADIO", radioSpeaker);
            StringAssert.DoesNotContain("MIMIC", radioSpeaker.ToUpperInvariant(),
                "Subtitle nameplate must never reveal Mimic identity.");
            Assert.AreEqual("Thank you. Now we know exactly where you are.", radioBody);
            Assert.AreEqual(DialogueAudioTone.RealRadio, radioTone);

            float humanReveal = RoadBackVoicePlayer.ComputeRevealDuration("Hold on... wait, listen!", DialogueAudioTone.RealRadio);
            float mimicReveal = RoadBackVoicePlayer.ComputeRevealDuration("Hold on... wait, listen!", DialogueAudioTone.MimicRadio);
            Assert.Greater(humanReveal, mimicReveal,
                "Human/Real radio typing must pause naturally on punctuation while Mimic typing stays unnaturally uniform.");
        }

        [Test]
        public void GenshinSubtitleUi_HasDividerAndUnifiedReadableLayout()
        {
            var uxml = Resources.Load<VisualTreeAsset>("RoadBackUI");
            Assert.IsNotNull(uxml, "RoadBackUI.uxml must load from Resources.");
            var root = uxml.CloneTree();
            Assert.IsNotNull(root.Q("voice-speaker"), "Genshin subtitle speaker nameplate missing.");
            Assert.IsNotNull(root.Q("voice-divider"), "Genshin subtitle divider bar missing.");
            Assert.IsNotNull(root.Q("voice-text"), "Genshin subtitle dialogue label missing.");
        }
    }
}
