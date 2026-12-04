using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FWF.Island.EditorTools;

namespace FWF.Tests.EditMode
{
    /// <summary>The generated relief must keep the island walkable and readable (GDD 8).</summary>
    public class IslandTerrainTests
    {
        IslandTerrainSettings settings;

        [SetUp]
        public void Load()
        {
            settings = AssetDatabase.LoadAssetAtPath<IslandTerrainSettings>(IslandTerrainBuilder.SettingsPath);
            Assert.IsNotNull(settings, "missing " + IslandTerrainBuilder.SettingsPath);
        }

        float At(float x, float z) => IslandHeight.At(x, z, settings);

        [Test]
        public void SameSettings_GiveTheSameHeights()
        {
            Assert.AreEqual(At(63f, 58f), At(63f, 58f));
            var other = Object.Instantiate(settings);
            other.seed++;
            bool differs = false;
            for (float x = 40f; x < 100f; x += 7f) differs |= Mathf.Abs(IslandHeight.At(x, x, other) - At(x, x)) > 0.5f;
            Object.DestroyImmediate(other);
            Assert.IsTrue(differs, "the seed changes nothing");
        }

        [Test]
        public void ZonesAndFires_AreLevel_AndTheHillTopIsFlat()
        {
            foreach (var pad in settings.pads)
            foreach (var offset in new[] { Vector2.zero, Vector2.up, Vector2.left })
            {
                var point = pad.centre + offset * 6f;
                Assert.AreEqual(0f, At(point.x, point.y), 0.05f, $"not level at {point}");
            }
            Assert.AreEqual(settings.hillHeight, At(0f, 0f), 0.01f);
            Assert.AreEqual(settings.hillHeight, At(12f, -12f), 0.01f);
        }

        [Test]
        public void TheLand_HasHighsAndLows_AboveTheSea()
        {
            float lowest = float.MaxValue, highest = float.MinValue;
            for (float x = -115f; x <= 115f; x += 3f)
            for (float z = -115f; z <= 115f; z += 3f)
            {
                if (new Vector2(x, z).magnitude < 60f) continue; // the tower hill does not count
                float h = At(x, z);
                lowest = Mathf.Min(lowest, h);
                highest = Mathf.Max(highest, h);
            }
            Assert.Greater(highest, 5f, "no hills");
            Assert.Less(lowest, -1f, "no hollows");
            Assert.Greater(lowest, settings.seaLevel + 0.3f, "an inland hollow is under the sea");
        }

        [Test]
        public void Paths_FromTheHill_AreGentle()
        {
            foreach (var end in settings.pathEnds)
            foreach (float side in new[] { -3f, 0f, 3f })
            {
                var across = new Vector2(-end.y, end.x).normalized * side;
                float length = end.magnitude;
                for (float d = 0f; d + 1f <= length; d += 1f)
                {
                    Vector2 a = end.normalized * d + across, b = end.normalized * (d + 1f) + across;
                    float slope = Mathf.Atan(Mathf.Abs(At(b.x, b.y) - At(a.x, a.y))) * Mathf.Rad2Deg;
                    Assert.Less(slope, 20f, $"steep path at {a}");
                }
            }
        }

        [Test]
        public void TheEdgeOfTheMap_IsUnderTheSea()
        {
            float edge = IslandTerrainBuilder.Size / 2f - 1f;
            for (float along = -edge; along <= edge; along += 10f)
                foreach (var point in new[] { new Vector2(along, edge), new Vector2(along, -edge), new Vector2(edge, along), new Vector2(-edge, along) })
                    Assert.Less(At(point.x, point.y), settings.seaLevel, $"land at the edge {point}");
        }

        [Test]
        public void IslandPrefab_StandsOnTheTerrain()
        {
            var island = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Features/Island/Prefabs/Island.prefab");
            var terrain = island.GetComponentInChildren<Terrain>();
            Assert.IsNotNull(terrain, "no terrain: run Tools/FWF/Island/Apply Terrain");
            Assert.IsNotNull(terrain.terrainData);
            Assert.IsNotNull(island.GetComponentInChildren<TerrainCollider>());
            Assert.IsNull(island.transform.Find("Ground"), "the flat draft ground is still there");
        }
    }
}
