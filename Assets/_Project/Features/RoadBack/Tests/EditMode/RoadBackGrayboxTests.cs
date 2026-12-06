using System.IO;
using FWF.RoadBack.EditorTools;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.Tests.EditMode
{
    public class RoadBackGrayboxTests
    {
        [Test]
        public void RoadBackGrayboxScene_ExistsAndKeepsExistingScenesIntact()
        {
            Assert.IsTrue(File.Exists(RoadBackGrayboxBuilder.ScenePath), "RoadBack_Graybox.unity should exist.");
            Assert.IsTrue(File.Exists("Assets/_Project/Scenes/Main.unity"), "Main.unity must remain untouched.");
            Assert.IsTrue(File.Exists("Assets/_Project/Scenes/SampleScene.unity"), "SampleScene.unity must remain untouched.");
        }

        [Test]
        public void RoadBackGrayboxScene_ContainsAllSixAnchorsSystemsAndNavMesh()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.isLoaded);

            Assert.IsNotNull(Object.FindAnyObjectByType<RoadBackState>(), "Missing RoadBackState.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RoadBackAudio>(), "Missing RoadBackAudio.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RoadBackHUD>(), "Missing RoadBackHUD.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RainCycleController>(), "Missing RainCycleController.");

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.IsNotNull(player, "Missing RoadBackPlayerController.");
            Assert.AreEqual(new Vector3(18f, 2f, 25f), player.transform.position, "Player start should be at (18,2,25).");

            var cc = player.GetComponent<CharacterController>();
            Assert.AreEqual(1.8f, cc.height, 0.01f, "Standing height must be 1.8m.");
            Assert.AreEqual(0.35f, cc.radius, 0.01f, "Capsule radius must be 0.35m.");

            Assert.IsNotNull(Object.FindAnyObjectByType<StalkerController>(), "Missing StalkerController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RoadReturnTrigger>(), "Missing RoadReturnTrigger.");
            Assert.IsNotNull(Object.FindAnyObjectByType<WindGateController>(), "Missing WindGateController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<GeneratorPanelController>(), "Missing GeneratorPanelController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RadioRoomDoorLatch>(), "Missing RadioRoomDoorLatch.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RadioDeskInteractable>(), "Missing RadioDeskInteractable.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RescueTruckInteractable>(), "Missing RescueTruckInteractable.");
            Assert.IsNotNull(Object.FindAnyObjectByType<HangingTinTag>(), "Missing HangingTinTag.");
            Assert.IsNotNull(Object.FindAnyObjectByType<LookoutObservationZone>(), "Missing LookoutObservationZone.");

            var navSurface = Object.FindAnyObjectByType<NavMeshSurface>();
            Assert.IsNotNull(navSurface, "Missing NavMeshSurface.");
            Assert.IsNotNull(navSurface.navMeshData, "NavMeshData should be baked into RoadBack_Graybox.unity.");

            Assert.IsNotNull(Object.FindAnyObjectByType<Terrain>(), "Missing sculpted IslandTerrain.");
            Assert.IsNotNull(GameObject.Find("OC_Bridge_Hero"), "Missing mandatory official OC_Bridge.");
            Assert.IsNotNull(GameObject.Find("OC_Crate_Visual"), "Missing mandatory official OC_Crate.");
            Assert.IsNotNull(GameObject.Find("OC_PowerCable_Visual"), "Missing mandatory official OC_PowerCable.");
            Assert.IsNotNull(GameObject.Find("OC_Radio"), "Missing mandatory official OC_RadioKit.");
        }

        [Test]
        public void WoodlandArt_SitsOnTerrainAndKeepsTheHairpinAndLookoutClear()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);
            var terrain = Terrain.activeTerrain;
            var canopy = GameObject.Find("VisualDressing/Woodland Art/Canopy").transform;
            Assert.Greater(canopy.childCount, 0);
            foreach (Transform tree in canopy)
            {
                var p = tree.position;
                Assert.LessOrEqual(p.y, terrain.SampleHeight(p) + terrain.transform.position.y + 0.2f,
                    $"Floating trunk at {p}");
                Assert.IsFalse(p.x > 71f && p.x < 107f && p.z > 61f && p.z < 78f,
                    $"Tree interrupts lookout at {p}");
            }
            var slab = GameObject.Find("HairpinRoad_Seg_0");
            Assert.IsFalse(slab.GetComponent<MeshRenderer>().enabled);
            Assert.IsTrue(slab.GetComponent<Collider>().enabled);
            Assert.IsNotNull(GameObject.Find("HairpinRoad Surface").GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNull(GameObject.Find("GroundFog_0"), "Dense fog emitter active at the opening.");
            Assert.IsNotNull(GameObject.Find("Player/RainParticles"), "Rain must follow the player.");
        }

        [Test]
        public void NightRoad_HasGroundCoverRoadMarkingsAndBakedLight()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);
            var field = Object.FindAnyObjectByType<RoadBackGrassField>();
            Assert.IsNotNull(field);
            var patches = new SerializedObject(field).FindProperty("patches");
            Assert.Greater(patches.arraySize, 100, "Grass must extend beyond the starting area.");
            foreach (string name in new[] { "HairpinRoad Road Paint", "RescueSwitchbackDescent Road Paint", "Rescue Highway Paint" })
                Assert.Greater(GameObject.Find(name).GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);
            var maps = LightmapSettings.lightmaps;
            int roadIndex = GameObject.Find("HairpinRoad Surface").GetComponent<MeshRenderer>().lightmapIndex;
            Assert.That(roadIndex, Is.InRange(0, maps.Length - 1));
            Assert.IsNotNull(maps[roadIndex].lightmapColor);
            Assert.Greater(LightmapSettings.lightProbes.count, 0);
            Assert.IsFalse(GameObject.Find("PhotogrammetryBoulders").transform.Find("HeroRock_pine_roots_19").gameObject.activeSelf);
        }

        [Test]
        public void RoadBackMaterials_AllUseUrpShaders()
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project/Features/RoadBack/Materials" });
            Assert.IsNotEmpty(guids, "Expected generated RoadBack URP materials.");
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.IsNotNull(mat);
                bool ok = mat.shader.name.StartsWith("Universal Render Pipeline/") || mat.shader.name.StartsWith("Skybox/");
                Assert.IsTrue(ok, $"Non-URP material: {path} ({mat.shader.name})");
            }
        }
    }
}
