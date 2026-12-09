using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    /// <summary>
    /// Guards the storm's two fragile parts: the thunder clips actually being somewhere
    /// Resources.Load can reach them in a build, and the distance-to-loudness curve.
    /// </summary>
    public class RoadBackStormTests
    {
        [Test]
        public void AllThreeThunderClipsLoadFromResources()
        {
            Assert.AreEqual(3, RoadBackStorm.ThunderResources.Length, "There should be three claps.");

            foreach (string path in RoadBackStorm.ThunderResources)
            {
                var clip = Resources.Load<AudioClip>(path);
                Assert.IsNotNull(clip,
                    $"No AudioClip at Resources/{path}. The thunder files must live under a " +
                    "Resources folder or they will not load in the WebGL build.");
                Assert.Greater(clip.length, 0.1f, $"{path} should be a real clip, not silence.");
            }
        }

        [Test]
        public void ThunderClipsSitUnderAResourcesFolderOnDisk()
        {
            // Resources.Load succeeding in the editor is not proof the files are laid out so a
            // player build can find them, so check the path too.
            const string dir = "Assets/_Project/Audio/Resources/RoadBack";
            Assert.IsTrue(Directory.Exists(dir), $"{dir} should exist.");

            var clips = Directory.GetFiles(dir)
                .Select(Path.GetFileName)
                .Where(f => f.ToLowerInvariant().Contains("thunder") && !f.EndsWith(".meta"))
                .ToArray();
            Assert.AreEqual(3, clips.Length, "Expected three thunder files, found: " + string.Join(", ", clips));
        }

        [Test]
        public void ThunderGetsQuieterTheLongerItTakesToArrive()
        {
            const float near = 0.95f, far = 0.32f, min = 1.6f, max = 9f;

            float close = RoadBackStorm.VolumeForDelay(min, min, max, near, far);
            float middle = RoadBackStorm.VolumeForDelay((min + max) * 0.5f, min, max, near, far);
            float distant = RoadBackStorm.VolumeForDelay(max, min, max, near, far);

            Assert.AreEqual(near, close, 1e-4f, "A clap right behind its flash should be loudest.");
            Assert.AreEqual(far, distant, 1e-4f, "A clap long after its flash should be faintest.");
            Assert.Greater(close, middle, "Volume should fall as the gap grows.");
            Assert.Greater(middle, distant, "Volume should keep falling as the gap grows.");
        }

        [Test]
        public void VolumeIsClampedOutsideTheDelayRange()
        {
            const float near = 0.95f, far = 0.32f, min = 1.6f, max = 9f;

            Assert.AreEqual(near, RoadBackStorm.VolumeForDelay(0f, min, max, near, far), 1e-4f,
                "A delay below the range should not go louder than the near volume.");
            Assert.AreEqual(far, RoadBackStorm.VolumeForDelay(60f, min, max, near, far), 1e-4f,
                "A delay beyond the range should not go quieter than the far volume.");
        }

        /// <summary>SetGrade takes whatever a slider hands it, including out-of-range values.</summary>
        [Test]
        public void SetGradeClampsToSaneValues()
        {
            var go = new GameObject("StormGradeProbe");
            try
            {
                var storm = go.AddComponent<RoadBackStorm>();

                storm.SetGrade(-4f, -1f);
                Assert.AreEqual(0f, storm.Darkness, 1e-4f, "A negative sun grade should clamp to 0.");
                Assert.AreEqual(0f, storm.AmbientDarkness, 1e-4f, "A negative ambient grade should clamp to 0.");

                storm.SetGrade(9f, 9f);
                Assert.AreEqual(1f, storm.Darkness, 1e-4f, "The sun grade should not exceed the authored light.");
                Assert.AreEqual(1f, storm.AmbientDarkness, 1e-4f, "Nor should the ambient grade.");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}