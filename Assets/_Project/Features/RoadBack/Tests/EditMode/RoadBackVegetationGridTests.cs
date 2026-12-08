using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using FWF.RoadBack.EditorTools;
using Option = FWF.RoadBack.RoadBackGraphicsSettings.Option;
using Preset = FWF.RoadBack.RoadBackGraphicsSettings.Preset;

namespace FWF.RoadBack.Tests.EditMode
{
    public class RoadBackVegetationGridTests
    {
        private const Option Medium = Option.DirectionalShadows | Option.FullRenderScale | Option.FullVegetationDistance;
        private const Option Low = Medium | Option.LocalShadows;

        private static readonly Bounds SmallCell = new Bounds(Vector3.zero, Vector3.one * 4f); // radius ~3.46

        private static bool Visible(Vector3 cellCenter, float halfCone, float maxDistance = 100f)
        {
            var cell = SmallCell;
            cell.center = cellCenter;
            return RoadBackVegetationGrid.IsCellVisible(Vector3.zero, Vector3.forward, halfCone, maxDistance, cell);
        }

        // A point 30 m away at this many degrees right of the view direction.
        private static Vector3 At(float degrees) =>
            new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad)) * 30f;

        [Test]
        public void HalfConeAngle_ReachesTheFrustumCorner()
        {
            // 60° vertical, square screen: corner direction (tan30, tan30, 1).
            float expected = Mathf.Atan(Mathf.Sqrt(2f) * Mathf.Tan(30f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            Assert.AreEqual(expected, RoadBackVegetationGrid.HalfConeAngle(60f, 1f), 0.01f);
            Assert.Greater(RoadBackVegetationGrid.HalfConeAngle(60f, 16f / 9f), RoadBackVegetationGrid.HalfConeAngle(60f, 1f));
        }

        [Test]
        public void IsCellVisible_KeepsTheViewPlusMarginAndDropsTheRest()
        {
            Assert.IsTrue(Visible(At(0f), 40f), "straight ahead");
            Assert.IsFalse(Visible(At(180f), 40f), "behind");

            // 60° to the side: outside a 40° frustum cone, inside it once the 20° margin is added.
            Assert.IsFalse(Visible(At(60f), 40f));
            Assert.IsTrue(Visible(At(60f), 40f + 20f));
            Assert.IsFalse(Visible(At(90f), 40f + 20f), "beyond the margin");

            Assert.IsFalse(Visible(At(0f), 60f, maxDistance: 20f), "past the far distance");
        }

        [Test]
        public void IsCellVisible_KeepsTheCellTheCameraStandsIn()
        {
            var cell = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(20f, 4f, 20f));
            // Above the cell and looking away from it.
            Assert.IsTrue(RoadBackVegetationGrid.IsCellVisible(new Vector3(3f, 8f, 3f), Vector3.back, 10f, 50f, cell));
        }

        [Test]
        public void GrassAndRainToggles_DoNotChangePresetOrTier()
        {
            Assert.AreEqual(Preset.Low, RoadBackGraphicsSettings.InferPreset(Low | Option.Grass));
            Assert.AreEqual(Preset.Low, RoadBackGraphicsSettings.InferPreset(Low | Option.Grass | Option.Rain));
            Assert.AreEqual(Preset.Medium, RoadBackGraphicsSettings.InferPreset(Medium | Option.Grass));
            Assert.AreEqual(Preset.High, RoadBackGraphicsSettings.InferPreset(Option.Rain));
            Assert.AreEqual(Preset.Custom, RoadBackGraphicsSettings.InferPreset(Option.LocalShadows));

            Assert.AreEqual(Preset.Low, RoadBackGraphicsSettings.TierFor(Low | Option.Grass));
            Assert.AreEqual(Preset.Medium, RoadBackGraphicsSettings.TierFor(Medium | Option.Grass));
            Assert.AreEqual(Preset.High, RoadBackGraphicsSettings.TierFor(Option.Grass));
            // A custom mix keeps the budget of the flags it has.
            Assert.AreEqual(Preset.Medium, RoadBackGraphicsSettings.TierFor(Medium | Option.Rain));
        }

        [Test]
        public void Scene_HasVegetationGridOverTheTreeGroups()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            var grid = Object.FindAnyObjectByType<RoadBackVegetationGrid>(FindObjectsInactive.Include);
            Assert.IsNotNull(grid, "Run Tools > FWF > RoadBack > Install Vegetation Grid.");
            Assert.AreEqual(1, grid.Roots.Count(root => root != null));
            Assert.AreEqual(20f, grid.FovMargin, 0.001f);
            Assert.IsTrue(grid.Roots.All(root => root.GetComponentInChildren<LODGroup>(true) != null),
                "Every grid root should hold trees.");
            // Trees stay on in the saved scene; only the running grid hides them.
            Assert.IsTrue(grid.Roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true))
                .Any(renderer => renderer.enabled));
        }
    }
}
