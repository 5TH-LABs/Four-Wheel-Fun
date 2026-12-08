using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    // Trees on the Low/Medium presets and the vegetation culling grid.
    public class RoadBackVegetationTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private static GameObject Tree(Transform parent, Vector3 position)
        {
            var tree = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(tree.GetComponent<Collider>());
            tree.transform.SetParent(parent);
            tree.transform.position = position;
            tree.AddComponent<LODGroup>();
            return tree;
        }

        [UnityTest]
        public IEnumerator Grid_HidesCellsOutsideTheViewAndRestoresThemWhenDisabled()
        {
            var root = new GameObject("TestTrees").transform;
            var ahead = Tree(root, new Vector3(0f, 0f, 30f)).GetComponent<Renderer>();
            var behind = Tree(root, new Vector3(0f, 0f, -30f)).GetComponent<Renderer>();
            var notATree = GameObject.CreatePrimitive(PrimitiveType.Cube); // no LODGroup: never touched
            notATree.transform.SetParent(root);
            notATree.transform.position = new Vector3(0f, 0f, -30f);
            var plain = notATree.GetComponent<Renderer>();

            var cam = new GameObject("TestViewer").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            cam.fieldOfView = 60f;
            cam.farClipPlane = 100f;

            var gridObject = new GameObject("TestGrid");
            gridObject.SetActive(false);
            var grid = gridObject.AddComponent<RoadBackVegetationGrid>();
            grid.SetRoots(new[] { root });
            gridObject.SetActive(true);
            try
            {
                Assert.AreEqual(2, grid.RendererCount);
                grid.Refresh(cam);
                Assert.IsTrue(ahead.enabled);
                Assert.IsFalse(behind.enabled);
                Assert.IsTrue(plain.enabled);

                // Too far: the far clip limits the grid too.
                cam.farClipPlane = 10f;
                grid.Refresh(cam);
                Assert.IsFalse(ahead.enabled);

                grid.enabled = false;
                Assert.IsTrue(ahead.enabled);
                Assert.IsTrue(behind.enabled);
            }
            finally
            {
                Object.Destroy(gridObject);
                Object.Destroy(cam.gameObject);
                Object.Destroy(root.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LowPreset_KeepsTheForestAndGrassToggleKeepsTheTier()
        {
#if UNITY_EDITOR
            string[] keys = { RoadBackGraphicsSettings.PreferenceKey, RoadBackGraphicsSettings.PresetPreferenceKey };
            var saved = keys.Select(k => (has: PlayerPrefs.HasKey(k), value: PlayerPrefs.GetInt(k))).ToArray();
            try
            {
                foreach (var k in keys) PlayerPrefs.DeleteKey(k);
                RoadBackState.SkipStartFlowOnNextLoad = true;
                RoadBackState.RescueLoopCompleted = false;
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                for (int i = 0; i < 6; i++) yield return null;

                var options = Object.FindAnyObjectByType<RoadBackHUD>().GraphicsOptions;
                var terrain = Terrain.activeTerrain;
                var cam = Camera.main;
                var grid = Object.FindAnyObjectByType<RoadBackVegetationGrid>(FindObjectsInactive.Include);
                var all = SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                var canopy = all.First(t => t.name == "ForestCanopy").gameObject;
                var bushes = all.First(t => t.name == "UndergrowthBushes").gameObject;
                int originalMaxLod = QualitySettings.maximumLODLevel;
                Assert.IsNotNull(grid);
                Assert.IsFalse(grid.enabled, "High keeps sun shadows, so the grid stays off.");

                options.ApplyPreset(RoadBackGraphicsSettings.Preset.Low);
                Assert.IsTrue(canopy.activeInHierarchy, "Low must keep the forest trees.");
                Assert.IsFalse(bushes.activeInHierarchy, "Low still drops the undergrowth.");
                Assert.AreEqual(originalMaxLod, QualitySettings.maximumLODLevel);
                Assert.GreaterOrEqual(terrain.treeDistance, 36f, "Trees should appear behind ~90% fog.");
                Assert.IsTrue(grid.enabled);
                Assert.Greater(grid.CellCount, 0);

                float trees = terrain.treeDistance, lodBias = QualitySettings.lodBias, far = cam.farClipPlane;
                options.SetEnabled(RoadBackGraphicsSettings.Option.Grass, false);
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.Low, options.CurrentPreset);
                Assert.AreEqual(trees, terrain.treeDistance);
                Assert.AreEqual(lodBias, QualitySettings.lodBias);
                Assert.AreEqual(far, cam.farClipPlane);
                Assert.IsTrue(canopy.activeInHierarchy);
                Assert.IsFalse(bushes.activeInHierarchy);

                options.ApplyPreset(RoadBackGraphicsSettings.Preset.Medium);
                options.SetEnabled(RoadBackGraphicsSettings.Option.Grass, false);
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.Medium, options.CurrentPreset);
                Assert.IsTrue(bushes.activeInHierarchy);

                options.ApplyPreset(RoadBackGraphicsSettings.Preset.High);
                Assert.IsFalse(grid.enabled);
                Assert.AreEqual(grid.CellCount, grid.VisibleCellCount);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (saved[i].has) PlayerPrefs.SetInt(keys[i], saved[i].value);
                    else PlayerPrefs.DeleteKey(keys[i]);
                }
                PlayerPrefs.Save();
            }
#else
            yield break;
#endif
        }
    }
}
