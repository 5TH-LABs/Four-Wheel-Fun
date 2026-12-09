using System.IO;
using System.Linq;
using FWF.RoadBack.EditorTools;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.Tests.EditMode
{
    public class RoadBackGrayboxTests
    {
        [Test]
        public void RoadBackGrayboxScene_Exists()
        {
            Assert.IsTrue(File.Exists(RoadBackGrayboxBuilder.ScenePath), "RoadBack_Graybox.unity should exist.");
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
            // The story opens on the shore cove (Tools > FWF > RoadBack > Build shore cove and start): you wake on dry
            // sand with the sea a few steps west, and an early death sends you back to the same spot.
            var state = Object.FindAnyObjectByType<RoadBackState>();
            state.GetCheckpointSpawn(out Vector3 wake, out _);
            Vector3 start = player.transform.position;
            Assert.Less(Vector3.Distance(wake, start), 0.5f, "The first spawn and the early-death spawn should both be the shore wake point.");
            float sea = GameObject.Find("Sea").transform.position.y;
            Assert.Greater(start.y, sea + 0.2f, "The wake point must be on dry sand, above the sea.");
            var terrain = Terrain.activeTerrain;
            Assert.Less(terrain.SampleHeight(start + Vector3.left * 6f) + terrain.transform.position.y, sea,
                "The sea should be a few steps west of the wake point.");

            var cc = player.GetComponent<CharacterController>();
            Assert.AreEqual(1.8f, cc.height, 0.01f, "Standing height must be 1.8m.");
            Assert.AreEqual(0.35f, cc.radius, 0.01f, "Capsule radius must be 0.35m.");

            Assert.IsNotNull(Object.FindAnyObjectByType<StalkerController>(), "Missing StalkerController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RoadReturnTrigger>(), "Missing RoadReturnTrigger.");
            Assert.IsNotNull(Object.FindAnyObjectByType<WindGateController>(), "Missing WindGateController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<GeneratorPanelController>(), "Missing GeneratorPanelController.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RadioRoomDoorLatch>(), "Missing RadioRoomDoorLatch.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RadioDeskInteractable>(), "Missing RadioDeskInteractable.");
            Assert.IsNotNull(Object.FindAnyObjectByType<RescueTruckInteractable>(FindObjectsInactive.Include), "Missing RescueTruckInteractable.");
            Assert.IsNotNull(Object.FindAnyObjectByType<HangingTinTag>(), "Missing HangingTinTag.");
            Assert.AreEqual(1, Object.FindObjectsByType<StalkerController>().Length, "There is exactly one Butcher.");

            var navSurface = Object.FindAnyObjectByType<NavMeshSurface>();
            Assert.IsNotNull(navSurface, "Missing NavMeshSurface.");
            Assert.IsNotNull(navSurface.navMeshData, "NavMeshData should be baked into RoadBack_Graybox.unity.");
            Assert.IsFalse(string.IsNullOrEmpty(AssetDatabase.GetAssetPath(navSurface.navMeshData)),
                "NavMeshData must be persisted as an asset on disk so standalone builds load a valid NavMesh.");

            Assert.IsNotNull(Object.FindAnyObjectByType<Terrain>(), "Missing sculpted IslandTerrain.");
            Assert.IsNotNull(GameObject.Find("OC_Bridge_Hero"), "Missing mandatory official OC_Bridge.");
            Assert.IsNotNull(GameObject.Find("OC_Crate_Visual"), "Missing mandatory official OC_Crate.");
            Assert.IsNotNull(GameObject.Find("OC_PowerCable_Visual"), "Missing mandatory official OC_PowerCable.");
            Assert.IsNotNull(GameObject.Find("OC_Radio"), "Missing mandatory official OC_RadioKit.");
        }

        [Test]
        public void IntroCards_HaveBoatArtWithinTheTextureBudget()
        {
            // Cards 1-4 carry the boat story (engine dies, storm, cliff light, reef); card 5 is a cut to black.
            for (int i = 1; i <= 4; i++)
            {
                var art = Resources.Load<Texture2D>("Comic/Boat/panel" + i);
                Assert.IsNotNull(art, $"Missing intro art Comic/Boat/panel{i}.");
                Assert.LessOrEqual(Mathf.Max(art.width, art.height), 2048, $"panel{i} is over the 2048 texture cap.");
            }
            Assert.IsNull(Resources.Load<Texture2D>("Comic/Boat/panel5"), "The last intro card is meant to stay black.");
        }

        [Test]
        public void StarterShore_WestRoadAndMarkingsEndOnDryLand()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);
            var road = GameObject.Find("West approach");
            var paint = GameObject.Find("West approach paint").GetComponent<MeshFilter>().sharedMesh;
            var pavement = road.GetComponent<MeshFilter>().sharedMesh;
            var collider = road.GetComponent<MeshCollider>();
            var terrain = Terrain.activeTerrain;
            float sea = GameObject.Find("Sea").transform.position.y;

            Assert.IsNotNull(GameObject.Find("FWF_Story/ShoreStart/Storm washout"));
            Assert.AreSame(pavement, collider.sharedMesh, "The visible road and its collider must have the same cutoff.");
            Assert.That(pavement.bounds.min.x, Is.InRange(-15f, -13f));
            Assert.Greater(paint.bounds.min.x, pavement.bounds.min.x + 2f);
            Assert.Greater(terrain.SampleHeight(new Vector3(-14f, 0f, 25f)) + terrain.GetPosition().y, sea);
            Assert.IsFalse(collider.Raycast(new Ray(new Vector3(-19f, 6f, 25f), Vector3.down), out _, 12f));
        }

        [Test]
        public void StarterRoad_HasNoOrphanedReflectorsOrRedundantWreckPost()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);
            var highway = GameObject.Find("Scenic highway").transform;
            var props = highway.Cast<Transform>().ToArray();
            var visiblePosts = props.Where(prop => prop.name == "Highway delineator" &&
                prop.gameObject.activeInHierarchy && prop.GetComponent<Renderer>().enabled).ToArray();

            Assert.IsNull(GameObject.Find("CrookedReflector_Wreck"));
            Assert.IsNotNull(GameObject.Find("FWF_Story/ShoreStart/Storm washout/Washout reflector"));
            foreach (var cap in props.Where(prop => prop.name == "Reflective cap" && prop.gameObject.activeInHierarchy))
            {
                Assert.IsTrue(visiblePosts.Any(post => Mathf.Abs(post.position.x - cap.position.x) < .05f &&
                    Mathf.Abs(post.position.z - cap.position.z) < .05f), $"Unsupported reflector at {cap.position}");
            }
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
                if (!tree.gameObject.activeSelf) continue; // hidden trees (e.g. cleared for the shore cove) are not drawn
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

        [Test]
        public void PackDMaterialsAndSceneRealism_PassAllChecks()
        {
            Assert.IsTrue(
                EditorBuildSettings.scenes.Any(s => s.enabled && s.path == RoadBackGrayboxBuilder.ScenePath),
                "RoadBack_Graybox.unity must be enabled in EditorBuildSettings.");

            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);

            // 1. Repaired Pack D materials
            var ivy24 = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/24/M_Apoc_IvyLeaf.mat");
            var ivy25 = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/25/M_Apoc_IvyLeaf.mat");
            Assert.IsNotNull(ivy24.GetTexture("_BaseMap"), "Pack 24 ivy must have dark woodland leaf texture.");
            Assert.IsNotNull(ivy25.GetTexture("_BaseMap"), "Pack 25 ivy must have dark woodland leaf texture.");

            var led = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/22/M_Walkie_ReceiveLED.mat");
            Assert.AreEqual(MaterialGlobalIlluminationFlags.None, led.globalIlluminationFlags, "Receive LED must not have EmissiveIsBlack.");

            var lens = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/21/M_Torch_GlassLens.mat");
            Assert.IsNotNull(lens.GetTexture("_BaseMap"), "Torch lens must have weathered optical glass texture.");

            // 2. Stale overlapping props & stepping stones disabled
            string[] disabledNames = { "Camp_Burn_Barrel", "CampSafeCoverWall", "West camp workbench", "RunoffRock1", "RunoffRock2", "RunoffRock3" };
            var allTransforms = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            foreach (var name in disabledNames)
            {
                var found = allTransforms.FirstOrDefault(t => t.name == name);
                if (found != null)
                    Assert.IsFalse(found.gameObject.activeInHierarchy, $"Stale object {name} should be inactive.");
            }

            // 3. Walkie placed on right shelf above empty battery tray, clear of steel bin & duct tape
            var walkie = GameObject.Find("22_Handheld_Walkie_Talkie");
            var bench = GameObject.Find("23_Battery_Bay_And_Maintenance_Bench");
            Assert.IsNotNull(walkie);
            Assert.IsNotNull(bench);
            var wb = walkie.GetComponentsInChildren<Renderer>(true)[0].bounds;
            foreach (var r in walkie.GetComponentsInChildren<Renderer>(true)) wb.Encapsulate(r.bounds);
            var bin = bench.GetComponentsInChildren<Renderer>(true).First(r => r.name == "BenchProp_SteelBin").bounds;
            var tape = bench.GetComponentsInChildren<Renderer>(true).First(r => r.name == "BenchProp_TapeRoll").bounds;
            Assert.IsFalse(wb.Intersects(bin), "Walkie must not clip into BenchProp_SteelBin.");
            Assert.IsFalse(wb.Intersects(tape), "Walkie must not clip into BenchProp_TapeRoll.");

            // 4. Flashlight ahead of torch lens + viewmodels cast no shadows
            var fl = GameObject.Find("PlayerFlashlight")?.GetComponent<Light>();
            var heldTorch = GameObject.Find("Held inspection torch");
            Assert.IsNotNull(fl);
            Assert.IsNotNull(heldTorch);
            Assert.GreaterOrEqual(fl.transform.localPosition.z, 0.48f, "PlayerFlashlight must sit ahead of Torch_Lens.");
            Assert.AreEqual(0, heldTorch.GetComponentsInChildren<Renderer>(true).Count(r => r.shadowCastingMode != ShadowCastingMode.Off),
                "Held inspection torch must not cast shadows into PlayerFlashlight.");

            // 5. DistantStalkerGlimpse unobstructed sightline & safe RunoffWaterHazard respawn
            var exitTrig = GameObject.Find("CampExitTrigger");
            var glimpse = allTransforms.FirstOrDefault(t => t.name == "DistantStalkerGlimpse");
            Assert.IsNotNull(exitTrig);
            Assert.IsNotNull(glimpse);
            Vector3 eye = new Vector3(exitTrig.transform.position.x, 4.65f, exitTrig.transform.position.z);
            Vector3 target = glimpse.position + Vector3.up * 1.25f;
            Assert.IsFalse(Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore),
                "CampExitTrigger -> DistantStalkerGlimpse sightline must be unobstructed.");

            var runoff = GameObject.Find("RunoffWaterHazard")?.GetComponent<RunoffHazardTrigger>();
            Assert.IsNotNull(runoff);
            var rp = new SerializedObject(runoff).FindProperty("dryReturnPosition").vector3Value;
            var overlaps = Physics.OverlapCapsule(rp + Vector3.up * 0.4f, rp + Vector3.up * 1.5f, 0.34f, ~0, QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, overlaps.Length, "RunoffWaterHazard respawn must not overlap solid geometry.");

            // 6. Ravine Lookout oil-lamp light present
            Assert.IsNotNull(GameObject.Find("LookoutOilLampLight"), "Ravine Lookout must have its warm oil-lamp Light.");
        }

        [Test]
        public void StationThree_CircuitPlateIsReadableBesideTheGenerator()
        {
            EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath, OpenSceneMode.Single);

            var plate = GameObject.Find(RoadBackGrayboxBuilder.CircuitPlateName);
            Assert.IsNotNull(plate, "Run Tools > FWF > RoadBack > Install Station Three circuit plate.");
            Assert.IsNotNull(plate.GetComponent<RoadBackNoteInteractable>(),
                "The circuit plate must be an inspectable note.");
            var collider = plate.GetComponent<Collider>();
            Assert.IsNotNull(collider, "The plate needs a collider for the interaction ray.");
            Assert.IsFalse(collider.isTrigger, "A readable card should block the ray like the other notes.");

            var panel = Object.FindAnyObjectByType<GeneratorPanelController>();
            Assert.IsNotNull(panel, "Missing GeneratorPanelController.");
            Assert.Less(Vector3.Distance(plate.transform.position, panel.transform.position), 3f,
                "The plate must sit beside the generator panel, where the routing is decided.");

            // Reachable: the player must be able to stand on the yard side and see the card.
            Vector3 eye = plate.transform.position + new Vector3(0f, 0.55f, 1.1f);
            Assert.IsFalse(Physics.Linecast(eye, plate.transform.position + Vector3.forward * 0.1f,
                    ~0, QueryTriggerInteraction.Ignore),
                "Sightline from the yard to the circuit plate must be unobstructed.");
        }
    }
}
