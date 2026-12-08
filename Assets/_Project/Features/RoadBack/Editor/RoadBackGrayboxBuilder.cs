using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Generates the photorealistic survival-horror dressed scene Assets/_Project/Scenes/RoadBack_Graybox.unity
    /// strictly preserving all Last Signal: The Road Back coordinates, colliders, triggers, NavMesh, and gameplay mechanisms.
    /// Integrates all 4 Official Organizer Assets, Poly Haven CC0 3D models/PBR textures/HDRI, Realistic Trees,
    /// Terrain Sample foliage/layers, Simple Water Shader, Particle Pack FX, and Free Scavenger Stalker.
    /// Leaves Main.unity and SampleScene.unity completely untouched.
    /// </summary>
    public static class RoadBackGrayboxBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private const string OfficialBridge = "Assets/_Project/Art/Official/Bridge/Prefabs/OC_Bridge.prefab";
        private const string OfficialCrate = "Assets/_Project/Art/Official/Crate/Prefabs/OC_Crate.prefab";
        private const string OfficialCable = "Assets/_Project/Art/Official/PowerCable/Prefabs/OC_PowerCable.prefab";
        private const string OfficialRadioDir = "Assets/_Project/Art/Official/RadioKit/Prefabs/";
        private const string ScavengerPrefab = "Assets/Homeless_people/Free_Scavenger/Prefab/Scavenger Variant.prefab";

        private static Dictionary<string, Material> mats;

        [MenuItem("Tools/FWF/RoadBack/Build Graybox Scene")]
        public static void BuildScene()
        {
            RoadBackAssetPipeline.PreparePolyHavenImporters();
            mats = RoadBackAssetPipeline.CreatePbrMaterials();
            var skyboxMat = RoadBackAssetPipeline.CreateStormSkyboxMaterial();
            var volumeProfile = RoadBackAssetPipeline.CreateHorrorVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            // Resident Evil / survival horror stormy overcast atmosphere
            if (skyboxMat != null) RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.24f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.16f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.08f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.10f, 0.14f, 0.15f);
            RenderSettings.fogDensity = 0.0145f;

            // Cold stormy moonlight / overcast directional key light
            var sunGo = new GameObject("StormDirectionalLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.68f, 0.78f, 0.86f);
            sun.intensity = 0.62f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sunGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

            // Global URP Post-Processing Volume (ACES Filmic, Vignette, Bloom, Cold Grade)
            var volGo = new GameObject("HorrorPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = volumeProfile;

            // Root containers
            var systemsRoot = new GameObject("_Systems").transform;
            var envRoot = new GameObject("Environment").transform;
            var navWalkableRoot = new GameObject("NavWalkable").transform;
            navWalkableRoot.SetParent(envRoot);
            var visualDressingRoot = new GameObject("VisualDressing").transform;
            var propsRoot = new GameObject("InteractablesAndProps").transform;
            var cuesRoot = new GameObject("TriggersAndCues").transform;

            // Core runtime systems
            var state = new GameObject("RoadBackState").AddComponent<RoadBackState>();
            state.transform.SetParent(systemsRoot);

            var audioSys = new GameObject("RoadBackAudio").AddComponent<RoadBackAudio>();
            audioSys.transform.SetParent(systemsRoot);

            var hud = new GameObject("RoadBackHUD").AddComponent<RoadBackHUD>();
            hud.transform.SetParent(systemsRoot);

            var rainController = BuildRainSystem(systemsRoot);

            // Sculpted multi-layer PBR Unity Terrain replacing the flat graybox world skirt!
            var terrain = RoadBackEnvironmentDresser.BuildSculptedTerrain(visualDressingRoot);

            // Build all 6 sections of the map with real assets + exact working colliders & gameplay triggers
            BuildAreaA_WreckAndHairpin(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildForestSpurAndFallenTree(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildAreaB_Camp(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildRunoffAndDrainageTube(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildAreaC_LookoutAndRavine(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildAreaD_CableShed(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildServiceTrailAndWindGate(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            var stationRefs = BuildAreaE_StationYard(navWalkableRoot, envRoot, propsRoot, cuesRoot);
            BuildAreaF_RescueRoadAndTruck(navWalkableRoot, envRoot, propsRoot, cuesRoot, stationRefs);

            // Populate high-density realistic trees, bushes, ferns, grass, mossy cliffs, utility poles & fog FX!
            RoadBackEnvironmentDresser.PopulateDenseVegetationAndAtmosphere(terrain, visualDressingRoot, cuesRoot);

            // Build Player & Realistic Stalker (Free Scavenger)
            BuildPlayer(new Vector3(18f, 2f, 25f), 90f, rainController);
            BuildStalker(new Vector3(104f, 4f, 76f));

            RoadBackWoodlandPass.Apply(scene);

            // Bake NavMesh cleanly over Environment (exact walkable paths + blockers)
            var navSurface = envRoot.gameObject.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.overrideVoxelSize = true;
            navSurface.voxelSize = 0.18f;
            navSurface.BuildNavMesh();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new System.InvalidOperationException("Failed to save " + ScenePath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RoadBackGrayboxBuilder] Successfully built realistic dressed scene: " + ScenePath);
        }

        private static RainCycleController BuildRainSystem(Transform parent)
        {
            var go = new GameObject("RainCycleController");
            go.transform.SetParent(parent);
            var ctrl = go.AddComponent<RainCycleController>();

            var drizzleSrc = go.AddComponent<AudioSource>();
            drizzleSrc.spatialBlend = 0f;
            drizzleSrc.playOnAwake = false;

            var roofAudioGo = new GameObject("LookoutTinRoofAudio");
            roofAudioGo.transform.SetParent(go.transform);
            roofAudioGo.transform.position = new Vector3(73f, 6.2f, 68f);
            var roofSrc = roofAudioGo.AddComponent<AudioSource>();
            roofSrc.spatialBlend = 1f;
            roofSrc.rolloffMode = AudioRolloffMode.Linear;
            roofSrc.minDistance = 4f;
            roofSrc.maxDistance = 38f;
            roofSrc.playOnAwake = false;

            // Use Unity Particle Pack's RainEffect if available, with clean fallback
            ParticleSystem ps = null;
            var rainPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Legacy Particles/Prefabs/RainEffect.prefab");
            if (rainPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(rainPrefab, go.transform);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                inst.name = "RainParticles";
                inst.transform.position = new Vector3(18f, 16f, 25f);
                ps = inst.GetComponentInChildren<ParticleSystem>();
            }
            if (ps == null)
            {
                var psGo = new GameObject("RainParticles");
                psGo.transform.SetParent(go.transform);
                psGo.transform.position = new Vector3(18f, 16f, 25f);
                ps = psGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.startLifetime = 1.4f;
                main.startSpeed = 18f;
                main.startSize = 0.045f;
                main.maxParticles = 1000;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = new Color(0.75f, 0.85f, 0.92f, 0.42f);
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(28f, 0.5f, 28f);
                psGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                psGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mats["RainDrop"];
            }

            ctrl.Configure(drizzleSrc, roofSrc, ps);
            return ctrl;
        }

        private static WreckAmbience BuildAreaA_WreckAndHairpin(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("AreaA_Wreck").transform;
            area.SetParent(envRoot);

            // Wet cracked asphalt hairpin road (Y=2, 5.2m wide)
            Vector3[] roadPts =
            {
                new Vector3(4f,  2f, 25f),
                new Vector3(29f, 2f, 25f),
                new Vector3(35f, 2f, 30f),
                new Vector3(37f, 2f, 39f),
                new Vector3(32f, 2f, 46f),
                new Vector3(18f, 2f, 46f)
            };
            BuildPolylinePath("HairpinRoad", roadPts, 5.2f, 2.0f, mats["Road"], walkRoot);

            // Invisible physics boundary blockers along road edges + dead ends, visually dressed with sculpted terrain, mossy boulders & trees!
            InvisibleBlocker("BendBankCenter", new Vector3(18.5f, 2f, 39f), new Vector3(10f, 5.2f, 4.5f), area);
            InvisibleBlocker("BendBankInnerEast", new Vector3(26.5f, 2f, 35.5f), new Vector3(7f, 5.0f, 7.5f), area);
            InvisibleBlocker("BendBankSouthWest", new Vector3(13f, 2f, 20.5f), new Vector3(22f, 4.2f, 3.2f), area);
            InvisibleBlocker("BendBankWestEnd", new Vector3(3f, 2f, 25f), new Vector3(2f, 4.5f, 8f), area);
            InvisibleBlocker("BendBankDeadEnd", new Vector3(16.5f, 2f, 46f), new Vector3(2.2f, 4.8f, 7.5f), area);
            InvisibleBlocker("BendBankNorth", new Vector3(26f, 2f, 50.5f), new Vector3(20f, 4.5f, 3f), area);
            InvisibleBlocker("BendBankOuterEast", new Vector3(41.2f, 2f, 36.5f), new Vector3(3f, 4.8f, 18f), area);

            // Concrete road barrier visually blocking the dead end beyond return trigger
            RoadBackAssetPipeline.SpawnPolyHavenModel("concrete_road_barrier", "DeadEndBarrier1",
                new Vector3(17.5f, 2.0f, 44.8f), 85f, 1.1f, area, false);
            RoadBackAssetPipeline.SpawnPolyHavenModel("concrete_road_barrier", "DeadEndBarrier2",
                new Vector3(17.5f, 2.0f, 47.2f), 96f, 1.1f, area, false);

            // Street lamp around the first turn at (33,2,28)
            RoadBackAssetPipeline.SpawnPolyHavenModel("street_lamp_01", "FirstTurnStreetLamp",
                new Vector3(33f, 2f, 27.6f), 145f, 5.4f, area, true, false, 0.5f, 0.6f);
            CreateGuideLamp("FirstTurnLamp", new Vector3(32.5f, 4.4f, 28.0f), new Color(1f, 0.78f, 0.45f), 8.5f, 18f, area);

            // Wreck vehicle at (20,2,29) using Poly Haven photogrammetry car + collision box
            var wreckRoot = new GameObject("WreckCar").transform;
            wreckRoot.SetParent(propsRoot);
            wreckRoot.position = new Vector3(20f, 2f, 29f);
            var wreckCol = InvisibleBlocker("WreckCollider", new Vector3(20f, 2f, 29f), new Vector3(4.5f, 1.7f, 2.0f), wreckRoot);
            var carModel = RoadBackAssetPipeline.SpawnPolyHavenModel("covered_car", "WreckVehicleModel",
                new Vector3(20f, 2f, 29f), 82f, 4.6f, wreckRoot, true, false, 0.52f, 0.35f, false);
            if (carModel == null)
            {
                BoxAtGround("CarBodyFallback", new Vector3(20f, 2f, 29f), new Vector3(4.5f, 1.15f, 2.0f), mats["Metal"], wreckRoot);
            }

            // Blinking amber hazard lamp & 3D audio sources
            var hazardBulb = BoxAtGround("HazardBulb", new Vector3(22.2f, 2.68f, 28.15f), new Vector3(0.20f, 0.16f, 0.18f), mats["Amber"], wreckRoot);
            var hazardLightGo = new GameObject("HazardLight");
            hazardLightGo.transform.SetParent(wreckRoot);
            hazardLightGo.transform.position = new Vector3(22.7f, 2.95f, 27.7f);
            var hazardLight = hazardLightGo.AddComponent<Light>();
            hazardLight.type = LightType.Point;
            hazardLight.color = new Color(1f, 0.56f, 0.10f);
            hazardLight.intensity = 10f;
            hazardLight.range = 16f;

            var tuneSrc = wreckRoot.gameObject.AddComponent<AudioSource>();
            tuneSrc.spatialBlend = 1f;
            tuneSrc.rolloffMode = AudioRolloffMode.Linear;
            tuneSrc.minDistance = 2.5f;
            tuneSrc.maxDistance = 26f;
            tuneSrc.volume = 0.55f;

            var clickSrc = hazardBulb.AddComponent<AudioSource>();
            clickSrc.spatialBlend = 1f;
            clickSrc.rolloffMode = AudioRolloffMode.Linear;
            clickSrc.minDistance = 2f;
            clickSrc.maxDistance = 18f;

            var ambience = wreckRoot.gameObject.AddComponent<WreckAmbience>();
            ambience.Configure(hazardLight, hazardBulb.GetComponent<Renderer>(), tuneSrc, clickSrc);

            // Distinctive crooked roadside reflector at (23,2,27)
            var reflector = BoxAtGround("CrookedReflector_Wreck", new Vector3(23f, 2f, 27f), new Vector3(0.11f, 1.15f, 0.11f), mats["Metal"], wreckRoot);
            reflector.transform.rotation = Quaternion.Euler(0f, 0f, -18f);
            BoxAtGround("ReflectorStripRed", new Vector3(23.12f, 2.86f, 27f), new Vector3(0.16f, 0.24f, 0.16f), mats["AccentRed"], reflector.transform);
            BoxAtGround("ReflectorStripWhite", new Vector3(23.16f, 2.64f, 27f), new Vector3(0.15f, 0.18f, 0.15f), mats["Paper"], reflector.transform);

            // Road clue: delivery slip & 10:00 clock decal at (21,2.8,29)
            var roadClue = BoxAtGround("RoadClue_DeliverySlip", new Vector3(21f, 2.75f, 27.85f), new Vector3(0.45f, 0.35f, 0.08f), mats["Paper"], wreckRoot);
            roadClue.AddComponent<RoadBackNoteInteractable>().Configure(
                "wreck_delivery_slip",
                "Inspect Dashboard Slip & Clock",
                "DELIVERY SLIP & DASHBOARD CLOCK",
                "Dashboard clock reads: 10:00 (frozen).\n" +
                "Beside a green pencil sits a signed delivery slip marked with a hooked arrow (two pencil strokes at the tip).\n\n" +
                "The radio plays three descending notes before cutting out.");

            // Forest spur marker at (26,2,25) — wooden stake with bright orange tape & lantern spill, revealed after return
            var spurMarker = new GameObject("ForestSpurMarker");
            spurMarker.transform.SetParent(propsRoot);
            spurMarker.transform.position = new Vector3(26f, 2f, 25f);
            BoxAtGround("SpurMarkerPost", new Vector3(26f, 2f, 22.1f), new Vector3(0.14f, 1.85f, 0.14f), mats["Wood"], spurMarker.transform);
            BoxAtGround("SpurSurveyorTape", new Vector3(26f, 3.45f, 22.1f), new Vector3(0.22f, 0.45f, 0.22f), mats["TarpOrange"], spurMarker.transform);
            CreateGuideLamp("SpurBeaconLight", new Vector3(26f, 3.4f, 22.1f), new Color(1f, 0.52f, 0.14f), 8.5f, 14f, spurMarker.transform);
            spurMarker.SetActive(false);

            // Temporary hidden blocker on forest spur until looping road triggers once
            var spurBlocker = InvisibleBlocker("SpurInitialBlocker", new Vector3(28f, 2f, 21.8f), new Vector3(4.5f, 3.0f, 0.6f), area);

            // One-time Road Reset trigger at (21,2,46)
            var returnTriggerGo = CreateTrigger("RoadReturnTrigger", new Vector3(21f, 3.5f, 46f), new Vector3(1.5f, 3f, 5.5f), cuesRoot);
            returnTriggerGo.AddComponent<RoadReturnTrigger>().Configure(new Vector3(10f, 2f, 25f), 90f, spurMarker, spurBlocker, ambience);

            return ambience;
        }

        private static void BuildForestSpurAndFallenTree(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("ForestSpur").transform;
            area.SetParent(envRoot);

            // Muddy forest leaves trail (Y=2 -> 3)
            Vector3[] spurPts =
            {
                new Vector3(26f, 2.0f, 25f),
                new Vector3(31f, 2.1f, 18f),
                new Vector3(42f, 2.3f, 21f),
                new Vector3(46f, 2.5f, 32f),
                new Vector3(45.5f, 2.6f, 41f),
                new Vector3(45.5f, 2.6f, 46f),
                new Vector3(41f, 2.8f, 53f),
                new Vector3(45f, 3.0f, 57f)
            };
            BuildPolylinePath("ForestSpurTrail", spurPts, 3.2f, 2.4f, mats["Earth"], walkRoot);
            Pad("FallenTreePad", 42.5f, 49.2f, 39.2f, 47.0f, 2.6f, 2.6f, mats["Earth"], walkRoot);

            // Fallen Tree at (45, 2.6, 43) using Poly Haven photogrammetry dead_tree_trunk & tree_stump_02!
            var treeRoot = new GameObject("FallenTreeObstacle").transform;
            treeRoot.SetParent(propsRoot);

            // Funnel blockers + photogrammetry mossy boulders/stumps directing player into either root gap or low hop
            InvisibleBlocker("TreeFunnelWest", new Vector3(42.5f, 2.6f, 43.0f), new Vector3(3.3f, 3.2f, 2.0f), treeRoot);
            InvisibleBlocker("TreeFunnelEast", new Vector3(49.2f, 2.6f, 43.2f), new Vector3(2.8f, 3.2f, 2.0f), treeRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_02", "TreeBankRockW", new Vector3(42.3f, 2.5f, 43.0f), 20f, 2.6f, treeRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "TreeBankRockE", new Vector3(49.4f, 2.5f, 43.2f), 140f, 2.5f, treeRoot);

            // Center stump divider between root gap & low trunk hop
            InvisibleBlocker("TreeCenterDividerCol", new Vector3(45.95f, 2.6f, 43.1f), new Vector3(0.35f, 1.8f, 1.1f), treeRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("tree_stump_02", "FallenTreeStump", new Vector3(45.95f, 2.55f, 43.1f), 40f, 1.6f, treeRoot);

            // Exact 1.25m clearance collider spanning the root gap (bottom at Y=3.85) + real dead_tree_trunk visual
            var upperCol = InvisibleBlocker("FallenTreeUpperTrunkCol", new Vector3(44.2f, 3.85f, 43.0f), new Vector3(4.2f, 0.9f, 0.85f), treeRoot);
            var deadTrunk = RoadBackAssetPipeline.SpawnPolyHavenModel("dead_tree_trunk", "FallenTreeVisual",
                new Vector3(44.6f, 3.78f, 43.0f), 90f, 6.2f, treeRoot, true, false, 0.38f, 0f, false);
            if (deadTrunk == null)
            {
                BoxAtGround("UpperTrunkFallback", new Vector3(44.2f, 3.85f, 43.0f), new Vector3(4.2f, 0.8f, 0.8f), mats["Wood"], treeRoot);
            }

            // Low trunk hop section at (46.8, 2.6, 43.4), exact 0.45m high x 0.6m deep collider + mossy bark log visual
            BoxAtGround("LowTrunkHopSection", new Vector3(46.9f, 2.6f, 43.4f), new Vector3(1.65f, 0.45f, 0.6f), mats["Wood"], treeRoot);

            // Clearance zone inside the root gap
            var rootGapTrigger = CreateTrigger("RootGapClearanceZone", new Vector3(45.0f, 3.2f, 43.0f), new Vector3(1.5f, 1.2f, 1.5f), cuesRoot);
            rootGapTrigger.AddComponent<FallenTreeClearanceZone>().Configure(false);

            // Hint & Branch snap cue triggers
            var hintTrig = CreateTrigger("FallenTreeHintTrigger", new Vector3(45.6f, 3.6f, 39.8f), new Vector3(4.5f, 2.5f, 1.8f), cuesRoot);
            hintTrig.AddComponent<AmbientCueTrigger>().Configure(AmbientCueKind.FallenTreeHint);

            var branchOrigin = new GameObject("BranchSnapAudioPoint").transform;
            branchOrigin.SetParent(cuesRoot);
            branchOrigin.position = new Vector3(43f, 3f, 49f);
            var branchTrig = CreateTrigger("ForestBranchSnapTrigger", new Vector3(43.2f, 3.8f, 48.2f), new Vector3(4.5f, 2.5f, 2.0f), cuesRoot);
            branchTrig.AddComponent<AmbientCueTrigger>().Configure(AmbientCueKind.ForestBranchSnap, branchOrigin);
        }

        private static void BuildAreaB_Camp(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("AreaB_Camp").transform;
            area.SetParent(envRoot);

            // Camp muddy gravel pad (14m x 12m: X=41..55, Z=55..67, Y=3.0)
            Pad("CampPad", 41f, 55f, 55f, 67f, 3.0f, 3.0f, mats["Earth"], walkRoot);

            // Perimeter mossy rock walls & concrete checkpoint cover wall
            BoxAtGround("CampWallWest", new Vector3(40.6f, 3f, 61f), new Vector3(0.8f, 3.0f, 12.5f), mats["Wall"], area);
            BoxAtGround("CampWallNorth", new Vector3(48f, 3f, 67.4f), new Vector3(14.8f, 3.0f, 0.8f), mats["Wall"], area);
            BoxAtGround("CampWallSouthEast", new Vector3(51.5f, 3f, 54.6f), new Vector3(7.8f, 2.6f, 0.8f), mats["Wall"], area);
            BoxAtGround("CampSafeCoverWall", new Vector3(52.2f, 3f, 59.5f), new Vector3(0.55f, 2.2f, 4.2f), mats["Structure"], area);

            // East chainlink fence framing the distant stalker glimpse (physical collider + Poly Haven chainlink fence visuals)
            InvisibleBlocker("CampFenceCollider", new Vector3(55.2f, 3f, 59.0f), new Vector3(0.35f, 2.6f, 8.2f), area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_chainlink_fence", "CampChainlink1", new Vector3(55.2f, 3f, 57.0f), 90f, 2.5f, area, true, false, 0.45f, 0.65f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_chainlink_fence", "CampChainlink2", new Vector3(55.2f, 3f, 61.0f), 90f, 2.5f, area, true, false, 0.45f, 0.65f);

            // Camp shelter at (47,3,63) with weathered orange tarp roof, timber posts & industrial cage lamp
            var shelter = new GameObject("CampShelter").transform;
            shelter.SetParent(propsRoot);
            BoxAtGround("ShelterRoof", new Vector3(47f, 5.5f, 63f), new Vector3(5.6f, 0.18f, 4.4f), mats["TarpOrange"], shelter);
            BoxAtGround("ShelterPostNW", new Vector3(44.5f, 3f, 64.9f), new Vector3(0.18f, 2.5f, 0.18f), mats["Wood"], shelter);
            BoxAtGround("ShelterPostNE", new Vector3(49.5f, 3f, 64.9f), new Vector3(0.18f, 2.5f, 0.18f), mats["Wood"], shelter);
            BoxAtGround("ShelterPostSW", new Vector3(44.5f, 3f, 61.1f), new Vector3(0.18f, 2.5f, 0.18f), mats["Wood"], shelter);
            BoxAtGround("ShelterPostSE", new Vector3(49.5f, 3f, 61.1f), new Vector3(0.18f, 2.5f, 0.18f), mats["Wood"], shelter);

            RoadBackAssetPipeline.SpawnPolyHavenModel("hanging_industrial_lamp", "CampHangingLamp", new Vector3(47f, 4.8f, 62.6f), 0f, 0.65f, shelter, true, false, 0.45f, 0.6f);
            CreateGuideLamp("CampLight", new Vector3(47f, 3.0f, 62.5f), new Color(1f, 0.66f, 0.28f), 9.5f, 18f, shelter);

            // Camp realistic barrel, oil lamp, jerrycan, ladder & stump dressing
            RoadBackAssetPipeline.SpawnPolyHavenModel("Barrel_01", "CampBarrel1", new Vector3(43.2f, 3f, 64.5f), 25f, 0.95f, shelter, true, false, 0.45f, 0.5f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("Barrel_02", "CampBarrel2", new Vector3(50.8f, 3f, 64.4f), 85f, 0.95f, shelter, true, false, 0.55f, 0.05f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("tree_stump_02", "CampStumpSeat", new Vector3(48.8f, 3f, 58.6f), 15f, 0.55f, shelter, true, false, 0.35f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("vintage_oil_lamp", "CampOilLamp", new Vector3(43.2f, 3.95f, 64.5f), 10f, 0.38f, shelter, true, false, 0.5f, 0.6f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("metal_jerrycan", "CampJerrycan", new Vector3(50.6f, 3f, 62.6f), 45f, 0.52f, shelter, true, false, 0.48f, 0.55f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("wooden_ladder", "CampLadder", new Vector3(49.7f, 3f, 65.1f), 180f, 2.6f, shelter, true, false, 0.35f);

            // Clue board / maintenance tag by shelter entry
            BoxAtGround("CampClueBoard", new Vector3(43.7f, 3f, 61.6f), new Vector3(0.8f, 1.55f, 0.16f), mats["Wood"], shelter);
            var tagCard = BoxAtGround("MaintenanceTagCard", new Vector3(43.7f, 4.0f, 61.46f), new Vector3(0.52f, 0.42f, 0.06f), mats["Paper"], shelter);
            WorldLabel("TAG: BROKEN CIRCLE", new Vector3(43.7f, 4.65f, 61.44f), 180f, new Color(0.95f, 0.92f, 0.80f), shelter, 0.09f);
            tagCard.AddComponent<RoadBackNoteInteractable>().Configure(
                "camp_maintenance_tag",
                "Read Maintenance Tag",
                "CAMP MAINTENANCE TAG",
                "Symbol: BROKEN-CIRCLE OUTLINE ( O with a notch ).\n\n" +
                "\"Spare station fuse packed in the crate marked with the broken-circle symbol.\"");

            // 3 OFFICIAL TOURNAMENT CRATES (OC_Crate) at X = 45, 47, 49 (middle crate X=47 holds Fuse & Warning!)
            BuildCampCrate("Crate_45_Square", new Vector3(45f, 3f, 63.8f), false, "Solid Square", "[ SQUARE ]", shelter);
            BuildCampCrate("Crate_47_BrokenCircle", new Vector3(47f, 3f, 63.8f), true, "Broken Circle", "[ BROKEN CIRCLE ]", shelter);
            BuildCampCrate("Crate_49_Triangle", new Vector3(49f, 3f, 63.8f), false, "Triangle", "[ TRIANGLE ]", shelter);

            // Camp checkpoint & 20s stuck-hint trigger
            var campTrig = CreateTrigger("CampEntryTrigger", new Vector3(46f, 4.2f, 57.5f), new Vector3(6f, 2.5f, 3f), cuesRoot);
            campTrig.AddComponent<AmbientCueTrigger>().Configure(AmbientCueKind.CampCheckpointAndHint);

            // Distant Scavenger silhouette glimpse across ravine + Camp Exit trigger at (55,3,65)
            var glimpse = RoadBackAssetPipeline.SpawnPrefabAtGround(ScavengerPrefab, "DistantStalkerGlimpse",
                new Vector3(69f, 4.0f, 58f), 0f, 1.0f, cuesRoot, true);
            if (glimpse == null)
            {
                glimpse = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                glimpse.name = "DistantStalkerGlimpse";
                glimpse.transform.SetParent(cuesRoot);
                glimpse.transform.position = new Vector3(69f, 4.2f, 58f);
                glimpse.GetComponent<Renderer>().sharedMaterial = mats["StalkerBody"];
                Object.DestroyImmediate(glimpse.GetComponent<Collider>());
            }

            var campExitSound = new GameObject("CampExitAudioOrigin").transform;
            campExitSound.SetParent(cuesRoot);
            campExitSound.position = new Vector3(55f, 3f, 65f);
            var campExitTrig = CreateTrigger("CampExitTrigger", new Vector3(55f, 4.2f, 64.5f), new Vector3(1.8f, 2.5f, 4.5f), cuesRoot);
            campExitTrig.AddComponent<AmbientCueTrigger>().Configure(AmbientCueKind.CampExitGlimpse, campExitSound, glimpse);
        }

        private static void BuildCampCrate(
            string name, Vector3 groundPos, bool isCorrect, string symbolName, string labelText, Transform parent)
        {
            var crateRoot = new GameObject(name).transform;
            crateRoot.SetParent(parent);
            crateRoot.position = groundPos;

            // Mandatory Official Tournament Asset: OC_Crate!
            var officialCrate = RoadBackAssetPipeline.SpawnPrefabAtGround(OfficialCrate, "OC_Crate_Visual",
                groundPos, 0f, 1.15f, crateRoot, true);
            if (officialCrate == null)
            {
                BoxAtGround("CrateFallback", groundPos, new Vector3(0.95f, 0.85f, 0.95f), mats["Wood"], crateRoot);
            }

            // Hinged top lid interactable with clean box collider & symbol stencil
            var lidPivot = new GameObject("LidPivot").transform;
            lidPivot.SetParent(crateRoot);
            lidPivot.position = groundPos + new Vector3(0f, 0.90f, 0.48f);

            var lidMesh = BoxAtGround("Lid", groundPos + new Vector3(0f, 0.88f, 0f), new Vector3(0.98f, 0.08f, 0.98f), mats["Wood"], lidPivot);
            var crateInteract = lidMesh.AddComponent<CampCrateInteractable>();

            WorldLabel(labelText, groundPos + new Vector3(0f, 1.25f, -0.35f), 180f,
                isCorrect ? new Color(1f, 0.88f, 0.55f) : new Color(0.86f, 0.88f, 0.84f), crateRoot, 0.085f);

            var revealList = new List<GameObject>();
            if (isCorrect)
            {
                var fuseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fuseObj.name = "Pickup_Fuse";
                fuseObj.transform.SetParent(crateRoot);
                fuseObj.transform.position = groundPos + new Vector3(-0.18f, 1.05f, 0f);
                fuseObj.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                fuseObj.transform.localScale = new Vector3(0.18f, 0.24f, 0.18f);
                fuseObj.GetComponent<Renderer>().sharedMaterial = mats["Amber"];
                fuseObj.AddComponent<PickupItemInteractable>().Configure(RepairPartType.Fuse, "Take Station Fuse");
                revealList.Add(fuseObj);

                var warnObj = BoxAtGround("CampWarningNote", groundPos + new Vector3(0.22f, 0.98f, -0.05f), new Vector3(0.32f, 0.05f, 0.38f), mats["Paper"], crateRoot);
                warnObj.AddComponent<RoadBackNoteInteractable>().Configure(
                    "camp_warning",
                    "Read Torn Warning",
                    "TORN CAMP WARNING (HOOKED ARROW)",
                    "Jagged torn upper edge. Same hooked arrow with two pencil strokes at the tip.\n\n" +
                    "\"Don't hide under the bridge. He checks there.\"",
                    "",
                    true);
                revealList.Add(warnObj);
            }
            else
            {
                var junk = BoxAtGround("OrdinarySupplies", groundPos + new Vector3(0f, 0.94f, 0f), new Vector3(0.5f, 0.22f, 0.5f), mats["Structure"], crateRoot);
                revealList.Add(junk);
            }

            crateInteract.Configure(isCorrect, symbolName, lidPivot, revealList.ToArray());
        }

        private static void BuildRunoffAndDrainageTube(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("RunoffArea").transform;
            area.SetParent(envRoot);

            Pad("RunoffWestApproach", 54f, 60f, 63.2f, 71.2f, 3.0f, 3.0f, mats["Earth"], walkRoot);
            Pad("RunoffEastBank", 65f, 69.2f, 64.5f, 71.2f, 3.0f, 3.0f, mats["Earth"], walkRoot);

            // Animated Simple Water Shader surface at Y=2.6
            Pad("RunoffWaterSurface", 60f, 65f, 64f, 70f, 2.6f, 0.25f, mats["Water"], area);

            var waterAudioGo = new GameObject("RunoffWaterAudio");
            waterAudioGo.transform.SetParent(cuesRoot);
            waterAudioGo.transform.position = new Vector3(63f, 2.6f, 67f);
            var waterSrc = waterAudioGo.AddComponent<AudioSource>();
            waterSrc.spatialBlend = 1f;
            waterSrc.rolloffMode = AudioRolloffMode.Linear;
            waterSrc.minDistance = 2.5f;
            waterSrc.maxDistance = 18f;
            waterSrc.loop = true;
            waterAudioGo.AddComponent<AmbientLoopPlayer>();

            var waterTrig = CreateTrigger("RunoffWaterHazard", new Vector3(62.5f, 2.45f, 66.5f), new Vector3(4.8f, 0.6f, 4.6f), cuesRoot);
            waterTrig.AddComponent<RunoffHazardTrigger>().Configure(new Vector3(58f, 3f, 66f), 90f, "Slipped into the runoff — returning to dry bank.");

            // 3 flat mossy stepping stones (exact Y=3.0 walk tops, photogrammetry rock skirts underneath!)
            Pad("RunoffRock1", 60.8f - 0.825f, 60.8f + 0.825f, 67.0f - 0.65f, 67.0f + 0.65f, 3.0f, 0.7f, mats["Wall"], walkRoot);
            Pad("RunoffRock2", 62.6f - 0.825f, 62.6f + 0.825f, 66.5f - 0.65f, 66.5f + 0.65f, 3.0f, 0.7f, mats["Wall"], walkRoot);
            Pad("RunoffRock3", 64.4f - 0.825f, 64.4f + 0.825f, 67.0f - 0.65f, 67.0f + 0.65f, 3.0f, 0.7f, mats["Wall"], walkRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "RunoffRockDress1", new Vector3(60.8f, 2.3f, 67.0f), 15f, 0.72f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "RunoffRockDress2", new Vector3(62.6f, 2.3f, 66.5f), 105f, 0.72f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "RunoffRockDress3", new Vector3(64.4f, 2.3f, 67.0f), 215f, 0.72f, area);

            // 6m Cracked Concrete Dry Drainage Tube at (62.5, 3.0, 69.3)
            var tubeRoot = new GameObject("DryDrainageTube").transform;
            tubeRoot.SetParent(propsRoot);
            Pad("TubeFloor", 59.3f, 65.7f, 68.55f, 70.05f, 3.0f, 0.6f, mats["Pad"], walkRoot);
            BoxAtGround("TubeWallSouth", new Vector3(62.5f, 3.0f, 68.50f), new Vector3(6.0f, 1.25f, 0.18f), mats["Structure"], tubeRoot);
            BoxAtGround("TubeWallNorth", new Vector3(62.5f, 3.0f, 70.10f), new Vector3(6.0f, 1.25f, 0.18f), mats["Structure"], tubeRoot);
            BoxAtGround("TubeRoofTop", new Vector3(62.5f, 4.26f, 69.30f), new Vector3(6.0f, 0.16f, 1.05f), mats["Structure"], tubeRoot);
            var roofS = BoxAtGround("TubeRoofSlopeS", new Vector3(62.5f, 4.10f, 68.70f), new Vector3(6.0f, 0.14f, 0.52f), mats["Structure"], tubeRoot);
            roofS.transform.rotation = Quaternion.Euler(32f, 0f, 0f);
            var roofN = BoxAtGround("TubeRoofSlopeN", new Vector3(62.5f, 4.10f, 69.90f), new Vector3(6.0f, 0.14f, 0.52f), mats["Structure"], tubeRoot);
            roofN.transform.rotation = Quaternion.Euler(-32f, 0f, 0f);

            var tubeExitLight = CreateGuideLamp("TubeExitLight", new Vector3(66.1f, 3.0f, 69.3f), new Color(0.65f, 0.84f, 0.92f), 4.5f, 9f, tubeRoot);
            var tubeZone = CreateTrigger("TubeCrawlZone", new Vector3(62.5f, 3.65f, 69.3f), new Vector3(5.8f, 1.15f, 1.25f), cuesRoot);
            tubeZone.AddComponent<FallenTreeClearanceZone>().Configure(true, tubeExitLight);

            var scratchDecal = BoxAtGround("TubeExitScratchedArrow", new Vector3(65.9f, 3.02f, 69.3f), new Vector3(0.45f, 0.05f, 0.45f), mats["Paper"], tubeRoot);
            scratchDecal.AddComponent<RoadBackNoteInteractable>().Configure(
                "tube_scratched_arrow",
                "Inspect Scratched Arrow",
                "SCRATCHED CONCRETE MARK",
                "A tiny hooked arrow scratched into the concrete mouth of the drainage tube, pointing east toward the radio tower.\n\n" +
                "Beneath it is a second, older faded attempt — someone crawled through here before.");
        }

        private static void BuildAreaC_LookoutAndRavine(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("AreaC_LookoutAndRavine").transform;
            area.SetParent(envRoot);

            BuildSegmentRamp("RunoffToLookoutRamp", new Vector3(67.2f, 3.0f, 67.8f), new Vector3(70.5f, 4.0f, 68.0f), 4.4f, 2.5f, mats["Earth"], walkRoot);
            Pad("LookoutPad", 70f, 76f, 65.5f, 70.5f, 4.0f, 4.0f, mats["Wood"], walkRoot);

            // Rusted corrugated-iron lookout roof + weathered timber posts & low sightline rail
            BoxAtGround("LookoutTinRoof", new Vector3(73f, 6.2f, 68f), new Vector3(6.2f, 0.14f, 5.2f), mats["CorrugatedRust"], area);
            BoxAtGround("LookoutPostNW", new Vector3(70.2f, 4f, 70.3f), new Vector3(0.18f, 2.2f, 0.18f), mats["Wood"], area);
            BoxAtGround("LookoutPostSW", new Vector3(70.2f, 4f, 65.7f), new Vector3(0.18f, 2.2f, 0.18f), mats["Wood"], area);
            BoxAtGround("LookoutPostNE", new Vector3(75.8f, 4f, 70.3f), new Vector3(0.18f, 2.2f, 0.18f), mats["Wood"], area);
            BoxAtGround("LookoutPostSE", new Vector3(75.8f, 4f, 65.7f), new Vector3(0.18f, 2.2f, 0.18f), mats["Wood"], area);
            BoxAtGround("LookoutRailNorth", new Vector3(75.7f, 4.75f, 69.85f), new Vector3(0.14f, 0.14f, 1.25f), mats["Wood"], area);
            BoxAtGround("LookoutRailSouth", new Vector3(75.7f, 4.75f, 66.15f), new Vector3(0.14f, 0.14f, 1.25f), mats["Wood"], area);

            // Lookout Field Card pinned on the rail post + vintage oil lamp
            BoxAtGround("LookoutCardPost", new Vector3(74.8f, 4.0f, 69.65f), new Vector3(0.14f, 0.9f, 0.14f), mats["Wood"], propsRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("vintage_oil_lamp", "LookoutOilLamp", new Vector3(75.55f, 4.86f, 66.25f), 30f, 0.36f, propsRoot, true, false, 0.5f, 0.6f);
            var lookoutCard = BoxAtGround("LookoutFieldCard", new Vector3(74.8f, 4.92f, 69.65f), new Vector3(0.42f, 0.06f, 0.34f), mats["Paper"], propsRoot);
            lookoutCard.AddComponent<RoadBackNoteInteractable>().Configure(
                "lookout_field_card",
                "Read Lookout Field Card",
                "LOOKOUT FIELD CARD",
                "Three landmarks visible across the ravine:\n" +
                "  A — Bridge Beam (95, 3, 63)\n" +
                "  B — Shed Corner (96, 4, 74)\n" +
                "  C — Fence Post (104, 4, 76)\n\n" +
                "Hold Q at the rail while watching the stalker to sketch its movement.\n" +
                "Heavy rain masks footsteps on the bridge. The uphill north ledge stays sheltered in any weather.");

            var obsZone = CreateTrigger("LookoutObservationZone", new Vector3(73.8f, 5.2f, 68f), new Vector3(4.2f, 2.4f, 4.6f), cuesRoot);
            obsZone.AddComponent<LookoutObservationZone>();

            var lookoutArrival = CreateTrigger("LookoutFirstArrivalTrigger", new Vector3(71.2f, 5.2f, 68f), new Vector3(1.8f, 2.4f, 4.6f), cuesRoot);
            lookoutArrival.AddComponent<AmbientCueTrigger>().Configure(AmbientCueKind.LookoutFirstArrival);

            // Ravine river with Simple Water Shader URP
            Pad("RavineWater", 81f, 94f, 39f, 82f, 1.1f, 0.3f, mats["Water"], area);
            var ravineHazard = CreateTrigger("RavineRiverHazard", new Vector3(87.5f, 1.5f, 61f), new Vector3(12.5f, 1.2f, 42f), cuesRoot);
            ravineHazard.AddComponent<RunoffHazardTrigger>().Configure(new Vector3(72f, 4f, 68f), 90f, "Fell into the ravine — returning to the lookout.");

            Pad("RavineUpperStoneShelf", 80f, 95f, 82f, 93f, 4.5f, 4.5f, mats["Wall"], walkRoot);
            Pad("RavineUpperShallowWater", 83f, 92f, 82f, 87.2f, 4.44f, 0.12f, mats["Water"], area);

            // Bridge walkable deck (exact Y=4.0) + MANDATORY OFFICIAL TOURNAMENT ASSET: OC_Bridge!
            Pad("BridgeWestApron", 76f, 80f, 66.5f, 69.5f, 4.0f, 4.0f, mats["Earth"], walkRoot);
            Pad("BridgeDeckWest", 80f, 85f, 66.5f, 69.5f, 4.0f, 0.30f, mats["Wood"], walkRoot);
            Pad("BridgeDeckCreakyCenter", 85f, 91f, 66.5f, 69.5f, 4.0f, 0.30f, mats["CreakyWood"], walkRoot);
            Pad("BridgeDeckEast", 91f, 96f, 66.5f, 69.5f, 4.0f, 0.30f, mats["Wood"], walkRoot);

            // Instantiate Official OC_Bridge spanning the ravine & upgrade its flat placeholder materials to photorealistic wet planks!
            var officialBridge = RoadBackAssetPipeline.SpawnPrefabAtGround(OfficialBridge, "OC_Bridge_Hero",
                new Vector3(88f, 1.1f, 68f), 90f, 1.45f, area, true);
            if (officialBridge != null)
            {
                Bounds woodBounds = default;
                bool hasWood = false;
                foreach (var r in officialBridge.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("water") || n.Contains("earth") || n.Contains("ground") || n.Contains("mound"))
                    {
                        r.enabled = false; // Keep sculpted ravine cliffs & Simple Water Shader river clean
                    }
                    else if (n.Contains("bucket"))
                    {
                        r.sharedMaterial = mats["Metal"];
                    }
                    else
                    {
                        r.sharedMaterial = mats["Wood"];
                        if (!hasWood) { woodBounds = r.bounds; hasWood = true; }
                        else woodBounds.Encapsulate(r.bounds);
                    }
                }
                if (hasWood)
                {
                    // Align the official bridge wood structure cleanly to sit right around our Y=4.0 walkable deck
                    float targetCenterY = 4.05f;
                    officialBridge.transform.position += new Vector3(88f - woodBounds.center.x, targetCenterY - woodBounds.center.y, 68f - woodBounds.center.z);
                }
            }

            // Bridge side rail colliders & timber supports down to river
            BoxAtGround("BridgeRailNorth", new Vector3(88f, 4.0f, 69.45f), new Vector3(16f, 1.0f, 0.14f), mats["Wood"], area);
            BoxAtGround("BridgeRailSouth", new Vector3(88f, 4.0f, 66.55f), new Vector3(16f, 1.0f, 0.14f), mats["Wood"], area);
            BoxAtGround("BridgePillarW1", new Vector3(82f, 1.1f, 66.8f), new Vector3(0.45f, 2.9f, 0.45f), mats["Wood"], area);
            BoxAtGround("BridgePillarW2", new Vector3(82f, 1.1f, 69.2f), new Vector3(0.45f, 2.9f, 0.45f), mats["Wood"], area);
            BoxAtGround("BridgePillarE1", new Vector3(93.5f, 1.1f, 66.8f), new Vector3(0.45f, 2.9f, 0.45f), mats["Wood"], area);
            BoxAtGround("BridgePillarE2", new Vector3(93.5f, 1.1f, 69.2f), new Vector3(0.45f, 2.9f, 0.45f), mats["Wood"], area);

            var creakyTrig = CreateTrigger("BridgeCreakyTrigger", new Vector3(88f, 5.0f, 68f), new Vector3(6.0f, 2.2f, 2.8f), cuesRoot);
            creakyTrig.AddComponent<BridgeCreakyZone>();

            // Far bank low crouch cover dressed with photogrammetry mossy rocks
            InvisibleBlocker("BridgeFarBankLowCover", new Vector3(97.3f, 4.0f, 68.9f), new Vector3(1.1f, 1.32f, 2.2f), area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("rock_moss_set_01", "FarBankCoverRock", new Vector3(97.3f, 3.9f, 68.9f), 90f, 1.35f, area);

            // Route 2: Sheltered Quiet Ledge (~55m, 2.6m wide rocky trail)
            Vector3[] ledgePts =
            {
                new Vector3(73f, 4.0f, 70.0f),
                new Vector3(76f, 4.2f, 82.0f),
                new Vector3(81f, 4.5f, 89.0f),
                new Vector3(94f, 4.5f, 89.0f),
                new Vector3(98f, 4.2f, 77.0f),
                new Vector3(100.5f, 4.0f, 72.5f)
            };
            BuildPolylinePath("ShelteredQuietLedge", ledgePts, 2.6f, 4.5f, mats["Earth"], walkRoot);

            // Invisible sightline blockers matching the photogrammetry boulders placed by RoadBackEnvironmentDresser
            InvisibleBlocker("LedgeRockCorner1Col", new Vector3(80.8f, 4.5f, 86.2f), new Vector3(3.4f, 2.5f, 2.2f), area);
            InvisibleBlocker("LedgeRockCorner2Col", new Vector3(94.2f, 4.5f, 85.8f), new Vector3(3.2f, 2.5f, 2.4f), area);

            // Far-bank stalker patrol terrain
            Pad("FarBankUpperNorth", 95f, 107f, 72.5f, 79f, 4.0f, 4.0f, mats["Earth"], walkRoot);
            Pad("FarBankEastReturn", 102f, 107f, 58f, 76f, 4.0f, 4.0f, mats["Earth"], walkRoot);
            Pad("FarBankUnderBridgePad", 94f, 99f, 57.5f, 65.5f, 3.0f, 3.0f, mats["Earth"], walkRoot);
            BuildSegmentRamp("PatrolRampNorthToBridge", new Vector3(96.0f, 4.0f, 72.5f), new Vector3(95.2f, 3.0f, 64.2f), 3.4f, 2.5f, mats["Earth"], walkRoot);
            BuildSegmentRamp("PatrolRampSouthToEast", new Vector3(97.0f, 3.0f, 59.5f), new Vector3(103.5f, 4.0f, 61.0f), 3.6f, 2.5f, mats["Earth"], walkRoot);

            // Subtle weathered patrol landmark posts visible from Lookout (A=Beam, B=Shed Corner, C=Fence Post)
            BoxAtGround("LandmarkA_Beam", new Vector3(95f, 3.0f, 63f), new Vector3(0.32f, 2.2f, 0.32f), mats["Wood"], area);
            WorldLabel("A", new Vector3(95f, 5.45f, 63f), -90f, new Color(1f, 0.88f, 0.52f), area, 0.14f);
            BoxAtGround("LandmarkB_ShedCorner", new Vector3(96.2f, 4.0f, 74f), new Vector3(0.32f, 2.3f, 0.32f), mats["Metal"], area);
            WorldLabel("B", new Vector3(96.2f, 6.55f, 74f), -90f, new Color(1f, 0.88f, 0.52f), area, 0.14f);
            BoxAtGround("LandmarkC_FencePost", new Vector3(104f, 4.0f, 76f), new Vector3(0.32f, 2.5f, 0.32f), mats["Metal"], area);
            WorldLabel("C", new Vector3(104f, 6.75f, 76f), -90f, new Color(1f, 0.88f, 0.52f), area, 0.14f);
        }

        private static void BuildAreaD_CableShed(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("AreaD_CableShed").transform;
            area.SetParent(envRoot);

            Pad("CableShedPad", 96f, 106f, 66f, 74f, 4.0f, 4.0f, mats["Pad"], walkRoot);

            // Corrugated rusted metal Cable Shed (X=99..105, Z=68..73)
            BoxAtGround("ShedWallNorth", new Vector3(102f, 4f, 73f), new Vector3(6.2f, 3.2f, 0.25f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedWallEast", new Vector3(105f, 4f, 70.5f), new Vector3(0.25f, 3.2f, 5.2f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedWallWestN", new Vector3(99f, 4f, 72.2f), new Vector3(0.25f, 3.2f, 1.6f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedWallWestS", new Vector3(99f, 4f, 68.3f), new Vector3(0.25f, 3.2f, 0.6f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedWallSouthW", new Vector3(100.1f, 4f, 68f), new Vector3(2.2f, 3.2f, 0.25f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedWallSouthE", new Vector3(104.3f, 4f, 68f), new Vector3(1.4f, 3.2f, 0.25f), mats["CorrugatedWorn"], area);
            BoxAtGround("ShedRoof", new Vector3(102f, 7.2f, 70.5f), new Vector3(6.6f, 0.2f, 5.6f), mats["CorrugatedRust"], area);

            // Poly Haven Industrial Wall Lamp beacon clearly visible from the Lookout
            RoadBackAssetPipeline.SpawnPolyHavenModel("industrial_wall_lamp", "ShedWallLampModel",
                new Vector3(98.75f, 6.45f, 70.0f), -90f, 0.45f, area, true, false, 0.5f, 0.6f);
            CreateGuideLamp("ShedBeaconLamp", new Vector3(98.4f, 4.6f, 70.0f), new Color(1f, 0.72f, 0.32f), 11f, 26f, area);

            // Shed industrial prop dressing (barrels, rack, tool chest, electrical box, cables)
            RoadBackAssetPipeline.SpawnPolyHavenModel("Barrel_01", "ShedBarrel", new Vector3(104.1f, 4f, 72.1f), 40f, 0.95f, propsRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_electric_cables", "ShedWallCables", new Vector3(104.7f, 4.2f, 69.5f), 180f, 1.8f, propsRoot);
            RoadBackAssetPipeline.SpawnPolyHavenModel("worn_metal_rack", "ShedMetalRack", new Vector3(100.8f, 4f, 72.3f), 0f, 2.1f, propsRoot, true, false, 0.45f, 0.65f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("metal_tool_chest", "ShedToolChest", new Vector3(104.0f, 4f, 69.1f), -90f, 0.95f, propsRoot, true, false, 0.5f, 0.6f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("utility_box_01", "ShedExteriorUtilityBox", new Vector3(98.8f, 5.1f, 72.1f), -90f, 0.85f, propsRoot, true, false, 0.48f, 0.6f);

            // Hanging Tin Tag at (99.5, 5, 68.6)
            var tagRoot = new GameObject("HangingTinTag").transform;
            tagRoot.SetParent(propsRoot);
            tagRoot.position = new Vector3(99.5f, 6.2f, 68.85f);
            var tagCord = BoxAtGround("TagCord", new Vector3(99.5f, 5.2f, 68.85f), new Vector3(0.03f, 1.0f, 0.03f), mats["Metal"], tagRoot);
            Object.DestroyImmediate(tagCord.GetComponent<Collider>());
            var tagPanel = BoxAtGround("TagPanel", new Vector3(99.5f, 4.9f, 68.85f), new Vector3(0.14f, 0.36f, 0.40f), mats["CorrugatedRust"], tagRoot);
            var tagCol = tagPanel.GetComponent<BoxCollider>();
            tagCol.isTrigger = true;
            tagCol.size = new Vector3(2.8f, 2.2f, 1.8f);
            tagPanel.AddComponent<HangingTinTag>().Configure(tagRoot);

            // MANDATORY OFFICIAL TOURNAMENT ASSET: OC_PowerCable on weathered timber reel at (103, 4, 71)
            var reel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reel.name = "CableReelStand";
            reel.transform.SetParent(propsRoot);
            reel.transform.position = new Vector3(103f, 4.45f, 71f);
            reel.transform.localScale = new Vector3(0.95f, 0.45f, 0.95f);
            reel.GetComponent<Renderer>().sharedMaterial = mats["Wood"];

            var cablePickupGo = new GameObject("Pickup_PowerCable");
            cablePickupGo.transform.SetParent(propsRoot);
            cablePickupGo.transform.position = new Vector3(103f, 4.92f, 71f);
            var cableCol = cablePickupGo.AddComponent<BoxCollider>();
            cableCol.size = new Vector3(0.95f, 0.45f, 0.95f);
            cableCol.center = new Vector3(0f, 0.22f, 0f);
            cablePickupGo.AddComponent<PickupItemInteractable>().Configure(RepairPartType.Cable, "Take Power Cable");

            var officialCable = RoadBackAssetPipeline.SpawnPrefabAtGround(OfficialCable, "OC_PowerCable_Visual",
                new Vector3(103f, 4.90f, 71f), 25f, 1.25f, cablePickupGo.transform, true);
            if (officialCable == null)
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fallback.transform.SetParent(cablePickupGo.transform);
                fallback.transform.localPosition = new Vector3(0f, 0.16f, 0f);
                fallback.transform.localScale = new Vector3(0.75f, 0.18f, 0.75f);
                fallback.GetComponent<Renderer>().sharedMaterial = mats["AccentGreen"];
                Object.DestroyImmediate(fallback.GetComponent<Collider>());
            }

            // Maintenance Card Easter Egg near cable
            var maintCard = BoxAtGround("ShedMaintenanceCard", new Vector3(102.6f, 5.1f, 72.75f), new Vector3(0.55f, 0.42f, 0.06f), mats["Paper"], propsRoot);
            maintCard.AddComponent<RoadBackNoteInteractable>().Configure(
                "shed_maintenance_card",
                "Read Shed Maintenance Card",
                "MAINTENANCE CARD (GREEN PENCIL)",
                "Written in the same green pencil with a tiny hooked arrow:\n\n" +
                "\"Fourth try. Cross when the roof gets loud.\"");
        }

        private static void BuildServiceTrailAndWindGate(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("ServiceTrailAndGate").transform;
            area.SetParent(envRoot);

            BuildSegmentRamp("TrailShedToMid", new Vector3(102.5f, 4.0f, 68.0f), new Vector3(108.0f, 4.5f, 65.0f), 3.4f, 3.0f, mats["Earth"], walkRoot);
            BuildSegmentRamp("TrailMidToGate", new Vector3(108.0f, 4.5f, 65.0f), new Vector3(111.5f, 5.0f, 61.0f), 3.4f, 3.0f, mats["Earth"], walkRoot);
            Pad("WindGateLanding", 110f, 117f, 58.6f, 63.2f, 5.0f, 5.0f, mats["Pad"], walkRoot);
            BuildSegmentRamp("TrailGateToBend", new Vector3(116.5f, 5.0f, 60.5f), new Vector3(122.0f, 6.0f, 57.2f), 3.4f, 3.0f, mats["Earth"], walkRoot);
            BuildSegmentRamp("TrailBendToYard", new Vector3(122.0f, 6.0f, 57.2f), new Vector3(128.5f, 8.0f, 59.0f), 3.4f, 3.0f, mats["Earth"], walkRoot);

            BoxAtGround("GateWallSouth", new Vector3(114f, 5f, 58.6f), new Vector3(7f, 2.8f, 0.5f), mats["Structure"], area);
            BoxAtGround("GateWallNorth", new Vector3(114f, 5f, 63.0f), new Vector3(7f, 2.8f, 0.5f), mats["Structure"], area);

            // Swinging Wind Gate at (114, 5, 59.5) dressed with Poly Haven modular_chainlink_fence!
            var gateRoot = new GameObject("WindGateController").transform;
            gateRoot.SetParent(propsRoot);
            gateRoot.position = new Vector3(114f, 5f, 59.5f);

            BoxAtGround("GateHingePost", new Vector3(114f, 5f, 59.35f), new Vector3(0.24f, 2.5f, 0.24f), mats["Metal"], gateRoot);
            var hingePivot = new GameObject("HingePivot").transform;
            hingePivot.SetParent(gateRoot);
            hingePivot.position = new Vector3(114f, 5f, 59.5f);

            var gateCol = InvisibleBlocker("GateLeafCol", new Vector3(114f, 5f, 61.1f), new Vector3(0.18f, 2.2f, 3.0f), hingePivot);
            var fenceLeaf = RoadBackAssetPipeline.SpawnPolyHavenModel("large_iron_gate", "GateIronLeaf",
                new Vector3(114f, 5f, 61.0f), 90f, 2.25f, hingePivot, true, false, 0.5f, 0.72f);
            if (fenceLeaf == null)
            {
                fenceLeaf = RoadBackAssetPipeline.SpawnPolyHavenModel("modular_chainlink_fence", "GateChainlinkLeaf",
                    new Vector3(114f, 5f, 61.0f), 90f, 2.25f, hingePivot, true, false, 0.5f, 0.7f);
            }
            if (fenceLeaf == null)
            {
                BoxAtGround("GateLeafFallback", new Vector3(114f, 5f, 61.1f), new Vector3(0.16f, 2.2f, 3.0f), mats["Metal"], hingePivot);
            }

            var strikeTrigObj = CreateTrigger("GateStrikeTrigger", new Vector3(114f, 6.1f, 61.1f), new Vector3(0.95f, 2.1f, 2.95f), hingePivot);
            var gateCtrl = gateRoot.gameObject.AddComponent<WindGateController>();
            strikeTrigObj.AddComponent<WindGateStrikeTrigger>().Configure(gateCtrl);
            gateCtrl.Configure(hingePivot, strikeTrigObj.GetComponent<Collider>(), new Vector3(111f, 5f, 61f), 115f);

            var placedWedge = BoxAtGround("PlacedGateWedge", new Vector3(113.3f, 5f, 59.5f), new Vector3(0.45f, 0.28f, 0.35f), mats["Wood"], gateRoot);
            var wedgeObj = BoxAtGround("GateWedge_Interactable", new Vector3(111f, 5f, 62.2f), new Vector3(0.55f, 0.35f, 0.4f), mats["Amber"], propsRoot);
            wedgeObj.AddComponent<WindGateWedgeInteractable>().Configure(gateCtrl, placedWedge);
            CreateGuideLamp("WindGateLight", new Vector3(112.5f, 5.2f, 62.4f), new Color(1f, 0.76f, 0.36f), 5.0f, 11f, gateRoot);

            // Off-route Stalker approach ramp
            Vector3[] stalkerPts =
            {
                new Vector3(104f, 4.0f, 76f),
                new Vector3(116f, 5.5f, 77f),
                new Vector3(125f, 7.0f, 69f),
                new Vector3(128.5f, 8.0f, 66f)
            };
            BuildPolylinePath("StalkerOffRouteRamp", stalkerPts, 2.8f, 3.0f, mats["Earth"], walkRoot);
        }

        private struct StationBuildRefs
        {
            public RadioRoomDoorLatch DoorLatch;
            public Light EastExitLamp;
            public Transform EastDoorLeaf;
            public Collider EastDoorBlocker;
            public Transform WestDoorLeaf;
            public Collider WestDoorBlocker;
        }

        private static StationBuildRefs BuildAreaE_StationYard(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot)
        {
            var area = new GameObject("AreaE_StationYard").transform;
            area.SetParent(envRoot);

            Pad("StationYardPad", 128f, 155f, 55f, 84f, 8.0f, 8.0f, mats["Pad"], walkRoot);

            // Cracked concrete & chainlink station perimeter walls
            BoxAtGround("YardWallNorth", new Vector3(141.5f, 8f, 84.2f), new Vector3(27.6f, 3.4f, 0.5f), mats["Structure"], area);
            BoxAtGround("YardWallSouth", new Vector3(141.5f, 8f, 54.8f), new Vector3(27.6f, 3.4f, 0.5f), mats["Structure"], area);
            BoxAtGround("YardWallWest1", new Vector3(127.8f, 8f, 56.0f), new Vector3(0.5f, 3.4f, 2.4f), mats["Structure"], area);
            BoxAtGround("YardWallWest2", new Vector3(127.8f, 8f, 62.75f), new Vector3(0.5f, 3.4f, 3.9f), mats["Structure"], area);
            BoxAtGround("YardWallWest3", new Vector3(127.8f, 8f, 75.85f), new Vector3(0.5f, 3.4f, 17.1f), mats["Structure"], area);
            BoxAtGround("YardWallEastS", new Vector3(155.2f, 8f, 63.6f), new Vector3(0.5f, 3.4f, 17.8f), mats["Structure"], area);
            BoxAtGround("YardWallEastN", new Vector3(155.2f, 8f, 80.8f), new Vector3(0.5f, 3.4f, 7.2f), mats["Structure"], area);

            // Tank solid blocker (X=138..142, Z=62.5..66) dressed with rusty steel + Poly Haven propane_tank, pipes & barrels!
            BoxAtGround("YardTank", new Vector3(140f, 8f, 64.25f), new Vector3(3.8f, 2.6f, 3.3f), mats["Metal"], area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("propane_tank", "YardPropaneTank1", new Vector3(138.6f, 8f, 64.2f), 90f, 1.9f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_industrial_pipes_01", "YardTankPipes", new Vector3(140.0f, 8f, 66.2f), 0f, 2.4f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("Barrel_01", "YardBarrel1", new Vector3(142.3f, 8f, 63.1f), 12f, 0.95f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("Barrel_02", "YardBarrel2", new Vector3(142.3f, 8f, 64.4f), 85f, 0.95f, area);

            // Pump Room (X=130..137, Z=68..74) with cracked concrete walls & corrugated roof
            BoxAtGround("PumpWallWest", new Vector3(130f, 8f, 71f), new Vector3(0.3f, 3.2f, 6.2f), mats["Structure"], area);
            BoxAtGround("PumpWallNorth", new Vector3(133.5f, 8f, 74f), new Vector3(7.2f, 3.2f, 0.3f), mats["Structure"], area);
            BoxAtGround("PumpWallSouthW", new Vector3(131.0f, 8f, 68f), new Vector3(2.0f, 3.2f, 0.3f), mats["Structure"], area);
            BoxAtGround("PumpWallSouthE", new Vector3(135.6f, 8f, 68f), new Vector3(2.8f, 3.2f, 0.3f), mats["Structure"], area);
            BoxAtGround("PumpWallEastS", new Vector3(137f, 8f, 69.25f), new Vector3(0.3f, 3.2f, 2.5f), mats["Structure"], area);
            BoxAtGround("PumpWallEastN", new Vector3(137f, 8f, 73.35f), new Vector3(0.3f, 3.2f, 1.3f), mats["Structure"], area);
            BoxAtGround("PumpRoof", new Vector3(133.5f, 11.2f, 71f), new Vector3(7.4f, 0.22f, 6.4f), mats["CorrugatedRust"], area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_industrial_pipes_01", "PumpInteriorPipes", new Vector3(131.2f, 8f, 72.8f), 90f, 2.4f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("industrial_wall_lamp", "PumpExitLampModel", new Vector3(136.7f, 10.2f, 71.6f), 90f, 0.42f, area);
            var pumpExitLamp = CreateGuideLamp("PumpRoomExitLamp", new Vector3(136.4f, 8.6f, 71.6f), new Color(0.82f, 0.92f, 1f), 6.0f, 12f, area);
            BoxAtGround("YardNorthCoverWall", new Vector3(139.2f, 8f, 75.8f), new Vector3(2.4f, 2.6f, 0.55f), mats["Structure"], area);

            // Radio Room (8m x 8m: X=145..153, Z=73..81) — concrete & rusted corrugated metal
            BoxAtGround("RadioWallNorth", new Vector3(149f, 8f, 81f), new Vector3(8.2f, 3.4f, 0.3f), mats["Structure"], area);
            BoxAtGround("RadioWallSouth", new Vector3(149f, 8f, 73f), new Vector3(8.2f, 3.4f, 0.3f), mats["Structure"], area);
            BoxAtGround("RadioWallWestS", new Vector3(145f, 8f, 74.1f), new Vector3(0.3f, 3.4f, 2.2f), mats["Structure"], area);
            BoxAtGround("RadioWallWestN", new Vector3(145f, 8f, 78.9f), new Vector3(0.3f, 3.4f, 4.2f), mats["Structure"], area);
            BoxAtGround("RadioWallWestHeader", new Vector3(145f, 10.4f, 76.0f), new Vector3(0.3f, 1.0f, 1.8f), mats["Structure"], area);
            BoxAtGround("RadioWallEastS", new Vector3(153f, 8f, 73.6f), new Vector3(0.3f, 3.4f, 1.2f), mats["Structure"], area);
            BoxAtGround("RadioWallEastN", new Vector3(153f, 8f, 78.4f), new Vector3(0.3f, 3.4f, 5.2f), mats["Structure"], area);
            BoxAtGround("RadioWallEastHeader", new Vector3(153f, 10.4f, 75.0f), new Vector3(0.3f, 1.0f, 1.8f), mats["Structure"], area);
            BoxAtGround("RadioRoof", new Vector3(149f, 11.4f, 77f), new Vector3(8.6f, 0.22f, 8.6f), mats["CorrugatedRust"], area);

            // Tall rusted steel Radio Tower mast + aviation red beacon visible from Wreck & Lookout!
            BuildRadioTowerSilhouette(new Vector3(149f, 11.6f, 79.5f), area);

            RoadBackAssetPipeline.SpawnPolyHavenModel("security_light", "RadioDoorBeaconModel", new Vector3(144.7f, 10.6f, 76.0f), -90f, 0.55f, area);
            var radioDoorBeacon = CreateGuideLamp("RadioDoorBeacon", new Vector3(144.1f, 8.6f, 76f), new Color(1f, 0.80f, 0.30f), 14f, 28f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("flood_lights", "YardFloodlightStand", new Vector3(135.2f, 8f, 56.2f), 25f, 2.3f, area, true, false, 0.5f, 0.65f);
            CreateGuideLamp("YardFloodlightFill", new Vector3(135.5f, 8.8f, 57.5f), new Color(0.85f, 0.92f, 0.96f), 11f, 24f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("hanging_industrial_lamp", "RadioRoomPendant", new Vector3(149f, 10.6f, 77.5f), 0f, 0.7f, area);
            CreateGuideLamp("RadioRoomInteriorLamp", new Vector3(149f, 8.8f, 77.5f), new Color(0.92f, 0.94f, 0.85f), 7.5f, 15f, area);
            var eastExitLamp = CreateGuideLamp("RadioEastExitLamp", new Vector3(153.6f, 8.6f, 75f), new Color(0.25f, 0.95f, 0.45f), 9f, 16f, area);

            // West & East Doors + Latch
            var westPivot = new GameObject("RadioWestDoorPivot").transform;
            westPivot.SetParent(propsRoot);
            westPivot.position = new Vector3(145f, 8f, 75.2f);
            westPivot.localRotation = Quaternion.Euler(0f, -95f, 0f);
            BoxAtGround("WestDoorLeaf", new Vector3(145f, 8f, 76.0f), new Vector3(0.14f, 2.35f, 1.55f), mats["Metal"], westPivot);
            var westBlocker = InvisibleBlocker("WestDoorBlocker", new Vector3(145f, 8f, 76.0f), new Vector3(0.3f, 2.35f, 1.6f), propsRoot);

            var eastPivot = new GameObject("RadioEastDoorPivot").transform;
            eastPivot.SetParent(propsRoot);
            eastPivot.position = new Vector3(153f, 8f, 74.2f);
            BoxAtGround("EastDoorLeaf", new Vector3(153f, 8f, 75.0f), new Vector3(0.14f, 2.35f, 1.55f), mats["Metal"], eastPivot);
            var eastBlocker = InvisibleBlocker("EastDoorBlocker", new Vector3(153f, 8f, 75.0f), new Vector3(0.3f, 2.35f, 1.6f), propsRoot);

            var latchObj = BoxAtGround("RadioWestDoorLatch", new Vector3(145.45f, 9.15f, 75.15f), new Vector3(0.34f, 0.42f, 0.34f), mats["Amber"], propsRoot);
            latchObj.GetComponent<Renderer>().enabled = false;
            RoadBackAssetPipeline.SpawnPolyHavenModel("gate_latch_01", "RadioDoorLatchVisual", new Vector3(145.32f, 9.15f, 75.15f), 90f, 0.36f, latchObj.transform, true, false, 0.55f, 0.75f);
            var doorLatch = latchObj.AddComponent<RadioRoomDoorLatch>();

            var graceTrig = CreateTrigger("RadioDoorGraceTrigger", new Vector3(146.2f, 9.2f, 76.0f), new Vector3(2.2f, 2.4f, 2.4f), cuesRoot);
            graceTrig.AddComponent<RadioDoorGraceTrigger>().Configure(doorLatch);

            // Repair Panel (Poly Haven power_box_01) & Portable Generator + jerrycan at (131,8,59) / (133,8,61)!
            var genRoot = new GameObject("StationGenerator").transform;
            genRoot.SetParent(propsRoot);
            genRoot.position = new Vector3(132f, 8f, 60f);

            InvisibleBlocker("RepairPanelCol", new Vector3(131f, 8f, 59f), new Vector3(1.5f, 1.5f, 0.45f), genRoot);
            var powerBox = RoadBackAssetPipeline.SpawnPolyHavenModel("power_box_01", "RepairPowerBoxModel",
                new Vector3(131f, 8f, 59f), 0f, 1.55f, genRoot, true, false, 0.45f, 0.65f);
            if (powerBox == null)
            {
                BoxAtGround("RepairPanelFallback", new Vector3(131f, 8f, 59f), new Vector3(1.5f, 1.5f, 0.45f), mats["Metal"], genRoot);
            }
            RoadBackAssetPipeline.SpawnPolyHavenModel("metal_jerrycan", "GeneratorJerrycan", new Vector3(134.5f, 8f, 59.8f), 25f, 0.52f, genRoot, true, false, 0.48f, 0.55f);
            var fuseSlot = BoxAtGround("FuseSlot", new Vector3(130.65f, 8.95f, 59.26f), new Vector3(0.38f, 0.36f, 0.16f), mats["Structure"], genRoot);
            var installedFuseVis = BoxAtGround("InstalledFuseVisual", new Vector3(130.65f, 9.02f, 59.35f), new Vector3(0.22f, 0.18f, 0.14f), mats["Amber"], genRoot);

            var cableSlot = BoxAtGround("CableSocket", new Vector3(131.35f, 8.95f, 59.26f), new Vector3(0.38f, 0.36f, 0.16f), mats["Structure"], genRoot);
            var installedCableVis = BoxAtGround("InstalledCableVisual", new Vector3(131.35f, 9.02f, 59.35f), new Vector3(0.24f, 0.18f, 0.18f), mats["AccentGreen"], genRoot);

            InvisibleBlocker("GeneratorCol", new Vector3(133f, 8f, 60.4f), new Vector3(2.0f, 1.35f, 1.15f), genRoot);
            var genModel = RoadBackAssetPipeline.SpawnPolyHavenModel("portable_generator", "PortableGeneratorModel",
                new Vector3(133f, 8f, 60.4f), 0f, 1.35f, genRoot, true, false, 0.52f, 0.55f);
            if (genModel == null)
            {
                BoxAtGround("GeneratorFallback", new Vector3(133f, 8f, 60.4f), new Vector3(2.0f, 1.35f, 1.15f), mats["Metal"], genRoot);
            }

            var leverPivot = new GameObject("LeverPivot").transform;
            leverPivot.SetParent(genRoot);
            leverPivot.position = new Vector3(133f, 9.05f, 61.0f);
            var leverHandle = BoxAtGround("GeneratorLever", new Vector3(133f, 9.05f, 61.05f), new Vector3(0.26f, 0.62f, 0.20f), mats["AccentRed"], leverPivot);

            var genLight = CreateGuideLamp("GeneratorStatusLight", new Vector3(132.2f, 8.4f, 60.6f), new Color(0.95f, 0.25f, 0.18f), 6.0f, 11f, genRoot);
            var genAudio = genRoot.gameObject.AddComponent<AudioSource>();
            genAudio.spatialBlend = 1f;
            genAudio.rolloffMode = AudioRolloffMode.Linear;
            genAudio.minDistance = 3f;
            genAudio.maxDistance = 36f;

            var genCtrl = genRoot.gameObject.AddComponent<GeneratorPanelController>();
            genCtrl.Configure(installedFuseVis, installedCableVis, leverPivot, genLight, radioDoorBeacon, pumpExitLamp, genAudio);

            fuseSlot.AddComponent<GeneratorSlotInteractable>().Configure(genCtrl, GeneratorInteractKind.FuseSlot);
            cableSlot.AddComponent<GeneratorSlotInteractable>().Configure(genCtrl, GeneratorInteractKind.CableSocket);
            leverHandle.AddComponent<GeneratorSlotInteractable>().Configure(genCtrl, GeneratorInteractKind.StartLever);

            BuildStationCircuitPlate(genRoot, mats["Paper"]);

            // Radio Room Desk (Poly Haven metal_office_desk) + MANDATORY OFFICIAL TOURNAMENT ASSET: OC_RadioKit!
            InvisibleBlocker("RadioDeskCol", new Vector3(149f, 8f, 79f), new Vector3(3.4f, 0.85f, 1.15f), propsRoot);
            var deskModel = RoadBackAssetPipeline.SpawnPolyHavenModel("metal_office_desk", "MetalOfficeDeskModel",
                new Vector3(148.5f, 8f, 79f), 180f, 0.86f, propsRoot, true, false, 0.42f, 0.55f);
            var deskModel2 = RoadBackAssetPipeline.SpawnPolyHavenModel("metal_office_desk", "MetalOfficeDeskModel2",
                new Vector3(150.1f, 8f, 79f), 180f, 0.86f, propsRoot, true, false, 0.42f, 0.55f);
            if (deskModel == null)
            {
                BoxAtGround("RadioDeskFallback", new Vector3(149f, 8f, 79f), new Vector3(3.4f, 0.85f, 1.15f), mats["Metal"], propsRoot);
            }

            var logCard = BoxAtGround("StationLogAndNote", new Vector3(148f, 8.86f, 78.65f), new Vector3(0.68f, 0.05f, 0.48f), mats["Paper"], propsRoot);
            logCard.AddComponent<RoadBackNoteInteractable>().Configure(
                "station_handwriting_reveal",
                "Inspect Station Log & Torn Note",
                "HANDWRITING REVEAL — MATCHING TEAR & HOOKED ARROW",
                "CAMP WARNING (Torn Sheet):\n\n" +
                "\"Don't hide under the bridge. He checks there.\"\n\n" +
                "Notice the jagged top edge and the hooked arrow drawn with two pencil strokes at the tip — identical to your own delivery slip in the car.",
                "STATION THREE LOG (Last Entry):\n\n" +
                "\"Took the warning back to camp. If I wake up in the car again, start there.\"\n\n" +
                "The jagged tear fits the camp warning line for line. You left the warning for yourself during an earlier attempt.");

            var copySlip = BoxAtGround("FreshWarningSlip", new Vector3(147.1f, 8.86f, 78.65f), new Vector3(0.45f, 0.05f, 0.35f), mats["Paper"], propsRoot);
            copySlip.AddComponent<RoadBackNoteInteractable>().Configure(
                "copy_warning_slip",
                "Copy Warning for the Next Loop (Optional)",
                "WARNING COPIED",
                "You sketch the hooked arrow onto a fresh slip and leave it on the desk beside the green pencil.\n\n" +
                "Now head out the unlocked east exit toward Checkpoint 3.",
                "",
                false,
                true);

            // Official OC_RadioKit console on desk at (149.6, 8.86, 79.0)
            var radioConsoleRoot = new GameObject("EmergencyRadioConsole");
            radioConsoleRoot.transform.SetParent(propsRoot);
            radioConsoleRoot.transform.position = new Vector3(149.6f, 8.86f, 79.0f);
            var radioCol = radioConsoleRoot.AddComponent<BoxCollider>();
            radioCol.size = new Vector3(1.4f, 0.7f, 0.85f);
            radioCol.center = new Vector3(0f, 0.35f, 0f);

            SpawnOfficialRadioPiece("OC_Radio.prefab", new Vector3(149.6f, 8.86f, 79.0f), 180f, 1.35f, radioConsoleRoot.transform);
            SpawnOfficialRadioPiece("OC_Ampfilter.prefab", new Vector3(150.35f, 8.86f, 79.0f), 180f, 1.3f, radioConsoleRoot.transform);
            SpawnOfficialRadioPiece("OC_Headphones.prefab", new Vector3(148.95f, 8.86f, 78.85f), 35f, 1.2f, radioConsoleRoot.transform);
            SpawnOfficialRadioPiece("OC_HandRadio.prefab", new Vector3(149.25f, 8.86f, 78.65f), 25f, 1.2f, radioConsoleRoot.transform);
            SpawnOfficialRadioPiece("OC_Telephone.prefab", new Vector3(150.7f, 8.86f, 78.8f), 160f, 1.2f, radioConsoleRoot.transform);
            SpawnOfficialRadioPiece("OC_WalkieTalkie_LongAntenna.prefab", new Vector3(148.6f, 8.86f, 79.2f), 140f, 1.25f, radioConsoleRoot.transform);

            // Radio Room lived-in industrial clutter (desk lamp arm, stool, metal rack, utility box)
            RoadBackAssetPipeline.SpawnPolyHavenModel("desk_lamp_arm_01", "RadioDeskLampArm", new Vector3(150.7f, 8.86f, 79.25f), -135f, 0.62f, propsRoot, true, false, 0.5f, 0.65f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("metal_stool_01", "RadioOperatorStool", new Vector3(149.2f, 8f, 77.7f), 25f, 0.65f, propsRoot, true, false, 0.45f, 0.65f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("worn_metal_rack", "RadioRoomRack", new Vector3(146.1f, 8f, 79.8f), 90f, 2.15f, propsRoot, true, false, 0.45f, 0.65f);
            RoadBackAssetPipeline.SpawnPolyHavenModel("utility_box_01", "RadioRoomUtilityBox", new Vector3(152.6f, 9.2f, 79.0f), -90f, 0.85f, propsRoot, true, false, 0.48f, 0.6f);

            var radioAudio = radioConsoleRoot.AddComponent<AudioSource>();
            radioAudio.spatialBlend = 0f;
            var radioLamp = CreateGuideLamp("RadioDeskLamp", new Vector3(149.6f, 7.6f, 78.8f), new Color(1f, 0.68f, 0.22f), 5.5f, 8f, radioConsoleRoot.transform);
            radioConsoleRoot.AddComponent<RadioDeskInteractable>().Configure(doorLatch, radioAudio, radioLamp);

            return new StationBuildRefs
            {
                DoorLatch = doorLatch,
                EastExitLamp = eastExitLamp,
                EastDoorLeaf = eastPivot,
                EastDoorBlocker = eastBlocker.GetComponent<Collider>(),
                WestDoorLeaf = westPivot,
                WestDoorBlocker = westBlocker.GetComponent<Collider>()
            };
        }

        private static void SpawnOfficialRadioPiece(string prefabName, Vector3 groundPos, float yaw, float scale, Transform parent)
        {
            var inst = RoadBackAssetPipeline.SpawnPrefabAtGround(OfficialRadioDir + prefabName, prefabName.Replace(".prefab", ""),
                groundPos, yaw, scale, parent, true);
            if (inst == null) return;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++)
                {
                    string mName = r.sharedMaterials[i] != null ? r.sharedMaterials[i].name.ToLowerInvariant() : "";
                    arr[i] = mName.Contains("dark") ? mats["OfficialRadioDark"] : mats["OfficialRadioMetal"];
                }
                r.sharedMaterials = arr;
            }
        }

        private static void BuildRadioTowerSilhouette(Vector3 basePos, Transform parent)
        {
            var tower = new GameObject("RadioTowerMast").transform;
            tower.SetParent(parent);
            tower.position = basePos;

            // Four tapered steel corner legs + crossbars rising 22m into the storm clouds
            float h = 22f;
            BoxAtGround("TowerLeg1", basePos + new Vector3(-0.7f, 0f, -0.7f), new Vector3(0.18f, h, 0.18f), mats["Metal"], tower);
            BoxAtGround("TowerLeg2", basePos + new Vector3(0.7f, 0f, -0.7f), new Vector3(0.18f, h, 0.18f), mats["Metal"], tower);
            BoxAtGround("TowerLeg3", basePos + new Vector3(-0.7f, 0f, 0.7f), new Vector3(0.18f, h, 0.18f), mats["Metal"], tower);
            BoxAtGround("TowerLeg4", basePos + new Vector3(0.7f, 0f, 0.7f), new Vector3(0.18f, h, 0.18f), mats["Metal"], tower);
            for (float y = 2f; y <= h; y += 3.2f)
            {
                BoxAtGround($"TowerBraceX_{y}", basePos + new Vector3(0f, y, 0f), new Vector3(1.55f, 0.12f, 1.55f), mats["Metal"], tower);
            }
            BoxAtGround("TowerBeaconBulb", basePos + new Vector3(0f, h, 0f), new Vector3(0.45f, 0.45f, 0.45f), mats["AccentRed"], tower);
            CreateGuideLamp("TowerTopRedBeacon", basePos + new Vector3(0f, h - 1.5f, 0f), new Color(1f, 0.14f, 0.10f), 28f, 75f, tower);
        }

        private static void BuildAreaF_RescueRoadAndTruck(
            Transform walkRoot, Transform envRoot, Transform propsRoot, Transform cuesRoot, StationBuildRefs stationRefs)
        {
            var area = new GameObject("AreaF_RescueRoad").transform;
            area.SetParent(envRoot);

            Vector3[] descentPts =
            {
                new Vector3(153.2f, 8.0f, 75.0f),
                new Vector3(155.2f, 7.6f, 72.5f),
                new Vector3(155.0f, 6.0f, 64.0f),
                new Vector3(150.5f, 4.0f, 53.0f),
                new Vector3(155.0f, 2.0f, 43.0f),
                new Vector3(158.0f, 2.0f, 38.0f)
            };
            BuildPolylinePath("RescueSwitchbackDescent", descentPts, 4.2f, 3.0f, mats["Road"], walkRoot);

            // Poly Haven Street Lamps lighting the switchback descent
            Vector3[] lampPos =
            {
                new Vector3(157.2f, 6.0f, 64.0f),
                new Vector3(148.2f, 4.0f, 53.0f),
                new Vector3(157.2f, 2.0f, 43.0f)
            };
            for (int i = 0; i < lampPos.Length; i++)
            {
                RoadBackAssetPipeline.SpawnPolyHavenModel("street_lamp_01", $"DescentStreetLamp_{i}",
                    lampPos[i], -90f, 5.2f, area, true, false, 0.45f, 0.65f);
                CreateGuideLamp($"DescentLampLight_{i}", lampPos[i] + new Vector3(0f, 2.4f, 0f), new Color(1f, 0.80f, 0.48f), 10f, 18f, area);
            }

            // Wet cracked asphalt Rescue Road (X=155..182, Z=35.5..40.5, Y=2.0)
            Pad("RescueRoad", 155f, 182f, 35.5f, 40.5f, 2.0f, 2.0f, mats["Road"], walkRoot);

            // Road Checkpoint 3 at (161, 2, 38) with Poly Haven concrete road barriers
            RoadBackAssetPipeline.SpawnPolyHavenModel("concrete_road_barrier", "CheckpointBarrierS", new Vector3(161f, 2f, 34.4f), 0f, 1.05f, area);
            RoadBackAssetPipeline.SpawnPolyHavenModel("concrete_road_barrier", "CheckpointBarrierN", new Vector3(161f, 2f, 41.6f), 0f, 1.05f, area);
            BoxAtGround("CheckpointPostSouth", new Vector3(161f, 2f, 35.6f), new Vector3(0.30f, 2.2f, 0.30f), mats["Metal"], propsRoot);
            BoxAtGround("CheckpointPostNorth", new Vector3(161f, 2f, 40.4f), new Vector3(0.30f, 2.2f, 0.30f), mats["Metal"], propsRoot);

            var barrierPivot = new GameObject("CheckpointBarrierPivot").transform;
            barrierPivot.SetParent(propsRoot);
            barrierPivot.position = new Vector3(161f, 3.1f, 35.6f);
            BoxAtGround("CheckpointBarrierArm", new Vector3(161f, 3.0f, 38.0f), new Vector3(0.14f, 0.18f, 4.8f), mats["AccentRed"], barrierPivot);
            var barrierBlocker = InvisibleBlocker("CheckpointBlocker", new Vector3(161f, 2f, 38f), new Vector3(0.5f, 2.2f, 5.0f), propsRoot);
            WorldLabel("CHECKPOINT 3", new Vector3(161f, 4.6f, 38f), -90f, new Color(0.95f, 0.94f, 0.88f), propsRoot, 0.11f);

            stationRefs.DoorLatch.Configure(
                stationRefs.WestDoorLeaf,
                stationRefs.WestDoorBlocker,
                stationRefs.EastDoorLeaf,
                stationRefs.EastDoorBlocker,
                barrierPivot,
                barrierBlocker.GetComponent<Collider>(),
                stationRefs.EastExitLamp);

            // Town sign at (166, 2, 35) + repeating crooked reflector near turnoff
            BoxAtGround("TownSignPost", new Vector3(166f, 2f, 35f), new Vector3(0.16f, 2.5f, 0.16f), mats["Metal"], area);
            BoxAtGround("TownSignBoard", new Vector3(166f, 3.6f, 35f), new Vector3(2.4f, 0.9f, 0.12f), mats["Metal"], area);
            WorldLabel("TOWN CAUSEWAY ->\nCHECKPOINT 3", new Vector3(166f, 4.05f, 35.12f), 0f, Color.white, area, 0.10f);

            var repeatReflector = BoxAtGround("CrookedReflector_RoadOut", new Vector3(163f, 2f, 35.8f), new Vector3(0.11f, 1.15f, 0.11f), mats["Metal"], area);
            repeatReflector.transform.rotation = Quaternion.Euler(0f, 0f, -18f);
            BoxAtGround("RepeatReflectorRed", new Vector3(163.12f, 2.86f, 35.8f), new Vector3(0.16f, 0.24f, 0.16f), mats["AccentRed"], repeatReflector.transform);

            // Rescue Truck at (171, 2, 40) — auto-uses Free Pickup Truck if imported from Asset Store, with bright headlights & exhaust smoke
            var truckRoot = new GameObject("RescueTruck").transform;
            truckRoot.SetParent(propsRoot);
            truckRoot.position = new Vector3(171f, 2f, 39.2f);
            GameObject importedTruck = null;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.Contains("SyntyStudios") || p.Contains("Polytope") || p.Contains("RoadBack")) continue;
                if (p.IndexOf("Pickup", System.StringComparison.OrdinalIgnoreCase) >= 0 && p.EndsWith(".prefab"))
                {
                    importedTruck = RoadBackAssetPipeline.SpawnPrefabAtGround(p, "ImportedRescuePickup",
                        new Vector3(171f, 2f, 39.2f), -90f, 1.0f, truckRoot, true);
                    if (importedTruck != null) break;
                }
            }
            if (importedTruck == null)
            {
                BoxAtGround("TruckBed", new Vector3(171.6f, 2f, 39.2f), new Vector3(3.4f, 1.55f, 2.0f), mats["CorrugatedWorn"], truckRoot);
                BoxAtGround("TruckCab", new Vector3(169.3f, 2f, 39.2f), new Vector3(1.55f, 1.92f, 1.95f), mats["Metal"], truckRoot);
            }
            BoxAtGround("TruckHeadlightLensL", new Vector3(168.5f, 2.85f, 38.6f), new Vector3(0.08f, 0.22f, 0.28f), mats["Amber"], truckRoot);
            BoxAtGround("TruckHeadlightLensR", new Vector3(168.5f, 2.85f, 39.8f), new Vector3(0.08f, 0.22f, 0.28f), mats["Amber"], truckRoot);

            CreateSpotLight("TruckHeadlightL", new Vector3(168.4f, 2.9f, 38.6f), Quaternion.Euler(4f, -90f, 0f), new Color(1f, 0.96f, 0.86f), 45f, 44f, 54f, truckRoot);
            CreateSpotLight("TruckHeadlightR", new Vector3(168.4f, 2.9f, 39.8f), Quaternion.Euler(4f, -90f, 0f), new Color(1f, 0.96f, 0.86f), 45f, 44f, 54f, truckRoot);
            RoadBackAssetPipeline.SpawnPrefabAtGround(
                "Assets/UnityTechnologies/ParticlePack/EffectExamples/Smoke & Steam Effects/Prefabs/SmokeEffect.prefab",
                "TruckExhaustSmoke", new Vector3(173.4f, 2.3f, 38.4f), 0f, 0.4f, truckRoot, true);

            var idleSrc = truckRoot.gameObject.AddComponent<AudioSource>();
            idleSrc.spatialBlend = 1f;
            idleSrc.rolloffMode = AudioRolloffMode.Linear;
            idleSrc.minDistance = 4f;
            idleSrc.maxDistance = 38f;

            var truckInteract = InvisibleBlocker("RescueTruckInteractBox", new Vector3(173.6f, 2f, 38.0f), new Vector3(1.8f, 1.8f, 1.6f), truckRoot);
            truckInteract.AddComponent<RescueTruckInteractable>().Configure(idleSrc);
        }

        private static void BuildPlayer(Vector3 feetPosition, float yaw, RainCycleController rain)
        {
            var playerGo = new GameObject("Player");
            playerGo.tag = "Player";
            playerGo.transform.position = feetPosition;
            playerGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(playerGo.transform);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camGo.transform.localRotation = Quaternion.identity;

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // Subtle survival-horror chest flashlight so dark foliage & corners stay readable without washing out tension
            var flashGo = new GameObject("PlayerFlashlight");
            flashGo.transform.SetParent(camGo.transform);
            flashGo.transform.localPosition = new Vector3(0.14f, -0.16f, 0.1f);
            flashGo.transform.localRotation = Quaternion.identity;
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.color = new Color(0.92f, 0.95f, 0.90f);
            flash.intensity = 10.5f;
            flash.range = 22f;
            flash.spotAngle = 56f;
            flash.innerSpotAngle = 24f;

            var ctrl = playerGo.AddComponent<RoadBackPlayerController>();
            ctrl.Configure(camGo.transform);

            if (rain != null)
            {
                var rainRoot = rain.transform.Find("RainParticles");
                if (rainRoot != null)
                {
                    rainRoot.SetParent(playerGo.transform);
                    rainRoot.localPosition = new Vector3(0f, 14f, 0f);
                }
            }
        }

        private static void BuildStalker(Vector3 startPos)
        {
            var stalkerGo = new GameObject("Stalker");
            stalkerGo.transform.position = startPos;

            var agent = stalkerGo.AddComponent<NavMeshAgent>();
            agent.radius = 0.38f;
            agent.height = 1.9f;
            agent.speed = 2.4f;
            agent.angularSpeed = 320f;
            agent.acceleration = 14f;

            // Realistic weathered human Stalker using Free Scavenger prefab!
            var scav = RoadBackAssetPipeline.SpawnPrefabAtGround(ScavengerPrefab, "StalkerCharacterModel",
                startPos, 0f, 1.05f, stalkerGo.transform, true);
            if (scav == null)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "StalkerBodyFallback";
                body.transform.SetParent(stalkerGo.transform);
                body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                body.transform.localScale = new Vector3(0.72f, 0.95f, 0.72f);
                body.GetComponent<Renderer>().sharedMaterial = mats["StalkerBody"];
            }
            else
            {
                // Add capsule collider on stalker root so Lookout observation raycasts hit reliably
                var col = stalkerGo.AddComponent<CapsuleCollider>();
                col.height = 1.85f;
                col.radius = 0.35f;
                col.center = new Vector3(0f, 0.92f, 0f);
            }

            // Signature readable pale shoulder cloth stripe (blueprint p.7/8)
            var stripe = BoxAtGround("PaleShoulderStripe", startPos + new Vector3(0.16f, 1.38f, 0f), new Vector3(0.32f, 0.14f, 0.36f), mats["StalkerStripe"], stalkerGo.transform);
            Object.DestroyImmediate(stripe.GetComponent<Collider>());

            // Directional flashlight beam showing stalker's facing & state color
            var spot = CreateSpotLight("StalkerFacingLight", startPos + new Vector3(0.18f, 1.48f, 0.32f), Quaternion.identity,
                new Color(0.95f, 0.92f, 0.80f), 20f, 19f, 58f, stalkerGo.transform);

            var stepAudio = stalkerGo.AddComponent<AudioSource>();
            stepAudio.spatialBlend = 1f;
            stepAudio.rolloffMode = AudioRolloffMode.Linear;
            stepAudio.minDistance = 2.5f;
            stepAudio.maxDistance = 30f;

            stalkerGo.AddComponent<StalkerController>().Configure(spot, stepAudio);
        }

        // --- Station Three circuit plate ---

        public const string CircuitPlateName = "StationCircuitPlate";

        private const string WeatheredPaperMaterialPath =
            "Assets/_Project/Features/RoadBack/Materials/PBR/M_RB_WeatheredPaper.mat";

        /// <summary>
        /// The weathered distribution plate on the repair panel housing, just under the fuse and
        /// cable slots. It carries the two facts the yard puzzle needs: the yard ring main is
        /// faulted, and Dispatch is the line that feeds the radio room. Safe to re-run — it
        /// clears any plate it already placed first.
        /// </summary>
        internal static GameObject BuildStationCircuitPlate(Transform genRoot, Material paper)
        {
            foreach (var stale in genRoot.GetComponentsInChildren<Transform>(true))
            {
                if (stale == genRoot) continue;
                if (stale.name == CircuitPlateName || stale.name == "Label_CIRCUIT PLATE")
                    Object.DestroyImmediate(stale.gameObject);
            }

            var plate = BoxAtGround(CircuitPlateName, new Vector3(131f, 8.29f, 59.30f),
                new Vector3(0.56f, 0.42f, 0.05f), paper, genRoot);
            plate.AddComponent<RoadBackNoteInteractable>().Configure(
                "station_circuit_plate",
                "Read Circuit Plate",
                "STATION THREE — DISTRIBUTION PLATE",
                "YARD RING MAIN — *** FAULTED ***\n" +
                "Breaker must be OPEN before any load is applied.\n\n" +
                "FEED SELECTOR\n" +
                "  YARD .......... pump yard lighting\n" +
                "  DISPATCH ...... radio room (Dispatch)\n\n" +
                "Select DISPATCH, open the yard breaker, then start the set.");
            WorldLabel("CIRCUIT PLATE", new Vector3(131f, 8.20f, 59.28f), 0f,
                new Color(0.92f, 0.90f, 0.78f), genRoot, 0.05f);
            return plate;
        }

        /// <summary>
        /// Adds the circuit plate to the scene that is already committed, without rebuilding it.
        /// Headless: -executeMethod FWF.RoadBack.EditorTools.RoadBackGrayboxBuilder.InstallCircuitPlate
        /// </summary>
        [MenuItem("Tools/FWF/RoadBack/Install Station Three circuit plate")]
        public static void InstallCircuitPlate()
        {
            if (Application.isPlaying) throw new System.InvalidOperationException("Leave Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var genRoot = GameObject.Find("StationGenerator");
            if (genRoot == null) throw new System.InvalidOperationException("StationGenerator not found in " + ScenePath);

            // Load the paper material straight from disk. Going through CreatePbrMaterials would
            // rewrite every PBR material asset and give the rest of the team a pointless diff.
            var paper = AssetDatabase.LoadAssetAtPath<Material>(WeatheredPaperMaterialPath);
            if (paper == null)
                throw new System.InvalidOperationException("Material not found: " + WeatheredPaperMaterialPath);
            BuildStationCircuitPlate(genRoot.transform, paper);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Scene save failed.");
            AssetDatabase.SaveAssets();
            Debug.Log("[RoadBack] Station Three circuit plate installed.");
        }

        // --- Geometry Helpers ---

        private static GameObject Pad(string name, float minX, float maxX, float minZ, float maxZ, float topY, float thickness, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = new Vector3((minX + maxX) * 0.5f, topY - thickness * 0.5f, (minZ + maxZ) * 0.5f);
            go.transform.localScale = new Vector3(maxX - minX, thickness, maxZ - minZ);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static GameObject BoxAtGround(string name, Vector3 groundPos, Vector3 size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(groundPos.x, groundPos.y + size.y * 0.5f, groundPos.z);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject InvisibleBlocker(string name, Vector3 groundPos, Vector3 size, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(groundPos.x, groundPos.y + size.y * 0.5f, groundPos.z);
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            go.isStatic = true;
            return go;
        }

        private static void BuildPolylinePath(string baseName, Vector3[] pts, float width, float thickness, Material mat, Transform parent)
        {
            for (int i = 0; i < pts.Length; i++)
            {
                float r = width * 0.5f;
                Pad($"{baseName}_Node_{i}", pts[i].x - r, pts[i].x + r, pts[i].z - r, pts[i].z + r, pts[i].y, thickness, mat, parent);
            }

            for (int i = 0; i < pts.Length - 1; i++)
            {
                BuildSegmentRamp($"{baseName}_Seg_{i}", pts[i], pts[i + 1], width, thickness, mat, parent);
            }
        }

        private static GameObject BuildSegmentRamp(string name, Vector3 startTop, Vector3 endTop, float width, float thickness, Material mat, Transform parent)
        {
            Vector3 delta = endTop - startTop;
            float len = delta.magnitude;
            if (len < 0.05f) return null;

            Vector3 dir = delta / len;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            Vector3 up = Vector3.Cross(dir, right).normalized;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            Vector3 mid = (startTop + endTop) * 0.5f;
            go.transform.position = mid - up * (thickness * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(dir, up);
            go.transform.localScale = new Vector3(width, thickness, len + 0.45f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static GameObject CreateTrigger(string name, Vector3 center, Vector3 size, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return go;
        }

        private static Light CreateGuideLamp(string name, Vector3 groundPos, Color color, float intensity, float range, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = groundPos + Vector3.up * 2.1f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            return l;
        }

        private static Light CreateSpotLight(string name, Vector3 pos, Quaternion rot, Color color, float intensity, float range, float angle, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            return l;
        }

        private static void WorldLabel(string text, Vector3 pos, float yaw, Color color, Transform parent, float charSize = 0.12f)
        {
            var go = new GameObject("Label_" + text.Replace('\n', '_'));
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = charSize;
            tm.fontSize = 36;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }
    }
}
