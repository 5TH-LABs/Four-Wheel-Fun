using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class RoadBackVoiceAssetsTests
    {
        private static readonly string[] AllClipIds =
        {
            "vo_intro_01", "vo_intro_02", "vo_intro_03", "vo_intro_04",
            "vo_plr_01_wake", "vo_plr_02_wreck", "vo_plr_03_washout", "vo_plr_04_gate",
            "vo_plr_05_ownvoice", "vo_plr_06_crate_hit", "vo_plr_07_fuse", "vo_plr_08_spotted",
            "vo_plr_09_generator", "vo_plr_10_latch", "vo_plr_11_gutted", "vo_plr_12_jeep_up",
            "vo_plr_13_brake_fail", "vo_plr_14_journal", "vo_plr_15_loop2_wake", "vo_plr_16_relays",
            "vo_plr_mayday", "vo_plr_lab_01", "vo_plr_lab_02",
            "vo_call_01a", "vo_call_01b", "vo_call_01c",
            "vo_call_02a", "vo_call_02b",
            "vo_call_03a", "vo_call_03b",
            "vo_call_04a", "vo_call_04b",
            "vo_l2_tower_01", "vo_l2_tower_02",
            "vo_wk_truth_01", "vo_wk_truth_02", "vo_wk_truth_03",
            "vo_wk_int_01", "vo_wk_int_02", "vo_wk_int_03",
            "vo_wk_fig_01", "vo_wk_fig_02", "vo_wk_fig_03",
            "vo_wk_mimic_01", "vo_wk_mimic_02", "vo_wk_mimic_03",
            "vo_wk_lure_01", "vo_wk_lure_02", "vo_wk_lure_03",
            "vo_desk_mimic_01", "vo_desk_mimic_02", "vo_desk_mimic_trap",
            "vo_reply_l1_shore",
            "vo_desk_rescue_01", "vo_desk_rescue_02",
            "vo_reply_l2_beacon",
            "vo_cg_rescue_01", "vo_cg_rescue_02",
        };

        [Test]
        public void AllVoiceClips_ExistInResources_AndAreConciseMonoAudio()
        {
            foreach (string id in AllClipIds)
            {
                var clip = Resources.Load<AudioClip>(RoadBackVoicePlayer.ResourcePrefix + id);
                Assert.IsNotNull(clip, $"Missing voice AudioClip in Resources/{RoadBackVoicePlayer.ResourcePrefix}{id}");
                Assert.AreEqual(1, clip.channels, $"{id} should be mono for WebGL budget.");
                Assert.That(clip.length, Is.InRange(0.3f, 8.0f), $"{id} duration should stay concise.");
            }
        }

        [Test]
        public void RadioSignals_ResolvesRecordedClipsForAllSpokenStations()
        {
            foreach (var band in new[] { RadioStations.Walkie(), RadioStations.Desk() })
            {
                foreach (var station in band.Stations)
                {
                    if (station.Id == "wreck-song") continue;
                    for (int i = 0; i < station.Lines.Length; i++)
                    {
                        var clip = RadioSignals.ForLine(station, i, out bool recorded);
                        Assert.IsTrue(recorded, $"Station {station.Id} line {i} should load recorded voice clip.");
                        Assert.IsNotNull(clip);
                    }
                }
            }
        }
    }
}
