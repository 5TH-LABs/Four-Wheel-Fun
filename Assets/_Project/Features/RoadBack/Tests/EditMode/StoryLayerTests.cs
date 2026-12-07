using System.Linq;
using FWF.RoadBack.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    public class StoryLayerTests
    {
        [Test]
        public void Scene_HasSeaAndOfficialAssets()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            var root = GameObject.Find(RoadBackStoryPass.RootName);
            Assert.IsNotNull(root, "Run Tools > FWF > RoadBack > Apply story layer.");
            Assert.IsNotNull(root.transform.Find("Sea"), "The contest requires an island.");

            var used = root.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Select(t => PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject))
                .Where(p => p != null).Select(p => p.transform.root.name).Distinct().ToArray();
            foreach (var name in new[] { "OC_HandRadio", "OC_Crate", "OC_PowerCable", "OC_Radio", "OC_Bridge" })
                CollectionAssert.Contains(used, name, "Official asset missing from the game: " + name);
        }
    }
}
