using FWF.RoadBack;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.Jeep.Editor
{
    /// <summary>Rebuilds the isolated fixture and the three Jeep prefabs.</summary>
    public static class JeepTestAssets
    {
        private const string Folder = "Assets/_Project/Features/Jeep";
        private const string TestScene = Folder + "/Scenes/JeepTest.unity";

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var road = Material("Road", new Color(0.14f, 0.18f, 0.18f));
            var paint = Material("Jeep paint", new Color(0.24f, 0.31f, 0.23f));
            var tarp = Material("Tarp", new Color(0.11f, 0.26f, 0.31f));
            var caseMat = Material("Battery case", new Color(0.09f, 0.11f, 0.11f));
            var power = Material("Radio power", new Color(0.48f, 0.95f, 0.28f));

            var batteryRoot = new GameObject("Jeep Spare Battery");
            Box("Tarp", batteryRoot.transform, new Vector3(0f, 0.26f, 0.07f), new Vector3(1.16f, 0.08f, 0.77f), tarp);
            var fold = Box("Tarp fold", batteryRoot.transform, new Vector3(0.45f, 0.12f, 0.07f),
                new Vector3(0.33f, 0.06f, 0.77f), tarp);
            fold.transform.localRotation = Quaternion.Euler(0f, 0f, -55f);
            var spare = Box("Spare battery", batteryRoot.transform, new Vector3(0f, 0.11f, -0.30f),
                new Vector3(0.31f, 0.20f, 0.24f), caseMat);
            Part(batteryRoot, JeepPartInteraction.PartAction.TakeBattery, new Vector3(0f, 0.19f, -0.27f),
                new Vector3(0.9f, 0.55f, 0.50f), spare);
            spare.SetActive(false);
            var batteryPrefab = SavePrefab(batteryRoot, "JeepSpareBattery");

            var wreck = new GameObject("Jeep Wreck Parts");
            var bay = new GameObject("Battery bay");
            bay.transform.SetParent(wreck.transform, false);
            bay.transform.localPosition = new Vector3(-0.59f, 0.82f, 0.78f);
            var fitted = Box("Fitted battery", bay.transform, Vector3.zero, new Vector3(0.31f, 0.20f, 0.24f), caseMat);
            Part(bay, JeepPartInteraction.PartAction.FitBattery, Vector3.zero, new Vector3(0.58f, 0.50f, 0.44f), fitted);
            fitted.SetActive(false);

            var radio = new GameObject("Cab radio");
            radio.transform.SetParent(wreck.transform, false);
            radio.transform.localPosition = new Vector3(-0.71f, 1.10f, -0.28f);
            var face = Box("Radio chassis", radio.transform, Vector3.zero, new Vector3(0.18f, 0.12f, 0.33f), caseMat);
            var indicator = Box("Power indicator", face.transform, new Vector3(-0.52f, 0.1f, 0.19f),
                new Vector3(0.10f, 0.28f, 0.12f), power);
            var cabLight = new GameObject("Cab light").AddComponent<Light>();
            cabLight.transform.SetParent(radio.transform, false);
            cabLight.transform.localPosition = new Vector3(0.33f, 0.40f, 0.12f);
            cabLight.type = LightType.Point;
            cabLight.color = new Color(1f, 0.81f, 0.54f);
            cabLight.range = 3f;
            cabLight.intensity = 1.3f;
            cabLight.enabled = false;
            Part(radio, JeepPartInteraction.PartAction.RemoveRadio, Vector3.zero, new Vector3(0.45f, 0.48f, 0.48f),
                face, cabLight, indicator);
            indicator.SetActive(false);
            face.SetActive(false);
            var wreckPrefab = SavePrefab(wreck, "JeepWreckParts");

            var hudPrefab = SavePrefab(new GameObject("Jeep Driving HUD", typeof(JeepDrivingHud)), "JeepDrivingHud");
            var hud = new GameObject("Road Back HUD").AddComponent<RoadBackHUD>();
            var driveHud = ((GameObject)PrefabUtility.InstantiatePrefab(hudPrefab)).GetComponent<JeepDrivingHud>();
            SetReference(driveHud, "roadBackHud", hud);
            SetReference(new GameObject("Jeep Test Controls").AddComponent<JeepPreview>(), "drivingHud", driveHud);

            var state = new GameObject("Road Back State").AddComponent<RoadBackState>();
            var stateData = new SerializedObject(state);
            stateData.FindProperty("wreckSpawn").vector3Value = new Vector3(0f, 0.04f, -4.6f);
            stateData.FindProperty("wreckYaw").floatValue = 11f;
            stateData.ApplyModifiedPropertiesWithoutUndo();

            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.04f, -4.6f), Quaternion.Euler(0f, 11f, 0f));
            var camera = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener));
            camera.tag = "MainCamera";
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = Vector3.up * 1.62f;
            player.AddComponent<RoadBackPlayerController>().Configure(camera.transform);
            player.AddComponent<RoadBackFieldKit>();

            var ground = Box("Test road", null, new Vector3(0f, -0.15f, 6f), new Vector3(24f, 0.30f, 42f), road);
            ground.AddComponent<BoxCollider>();

            var sun = new GameObject("Overcast light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, 120f, 0f);
            sun.intensity = 1.2f;

            var stash = (GameObject)PrefabUtility.InstantiatePrefab(batteryPrefab);
            stash.transform.position = new Vector3(-2.3f, 0.65f, -0.9f);
            Box("Boat ramp rack", null, new Vector3(-2.3f, 0.32f, -0.9f), new Vector3(1.35f, 0.62f, 1f), paint);

            var testWreck = (GameObject)PrefabUtility.InstantiatePrefab(wreckPrefab);
            testWreck.transform.position = new Vector3(2f, 0f, 0.55f);
            Box("Test Jeep tub", null, new Vector3(2f, 0.40f, 0.55f), new Vector3(1.35f, 0.70f, 2.7f), paint);
            Box("Test Jeep dashboard", null, new Vector3(2f, 0.91f, 0.98f), new Vector3(0.98f, 0.28f, 0.27f), paint);
            var cabSpeaker = testWreck.AddComponent<AudioSource>();
            cabSpeaker.playOnAwake = false;
            testWreck.AddComponent<WreckAmbience>().Configure(null, null, cabSpeaker, null);

            var generator = new GameObject("Generator panel").AddComponent<GeneratorPanelController>();
            generator.transform.position = new Vector3(-2f, 0f, 8f);
            var fuse = Box("Station fuse", null, new Vector3(-2.1f, 1.05f, 5.7f), new Vector3(0.24f, 0.13f, 0.25f), power);
            fuse.AddComponent<BoxCollider>();
            fuse.AddComponent<PickupItemInteractable>().Configure(RepairPartType.Fuse, "Take station fuse");
            var fuseSlot = StationControl(generator, "Fuse slot", new Vector3(-0.5f, 1f, 0f), power, GeneratorInteractKind.FuseSlot);
            var cableSlot = StationControl(generator, "Cable slot", new Vector3(0.5f, 1f, 0f), tarp, GeneratorInteractKind.CableSocket);
            var lever = StationControl(generator, "Lever", new Vector3(0f, 1.1f, 0f), paint, GeneratorInteractKind.StartLever);
            generator.Configure(
                Box("Fitted fuse", fuseSlot.transform, Vector3.forward * 0.68f, Vector3.one * 0.65f, power),
                Box("Fitted cable", cableSlot.transform, Vector3.forward * 0.68f, Vector3.one * 0.65f, tarp),
                lever.transform, null, null, null, null);
            var latch = new GameObject("Radio room latch").AddComponent<RadioRoomDoorLatch>();
            var desk = Box("Station desk radio", null, new Vector3(1.8f, 1.2f, 8f), new Vector3(0.62f, 0.30f, 0.38f), caseMat);
            desk.AddComponent<BoxCollider>();
            desk.AddComponent<RadioDeskInteractable>().Configure(latch, null, null);
            var beacon = new GameObject("Tower fixture").AddComponent<BeaconInteractable>();
            beacon.transform.position = new Vector3(0.65f, 0.78f, 12f);
            beacon.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            EditorSceneManager.SaveScene(scene, TestScene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/FWF/Jeep/Start test drive")]
        private static void StartPreview()
        {
            if (Application.isPlaying && Object.FindAnyObjectByType<JeepPreview>() is { } preview)
                preview.StartDrive();
        }

        private static Material Material(string name, Color color)
        {
            string path = Folder + "/Scenes/" + name.Replace(" ", "") + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        private static GameObject StationControl(GeneratorPanelController panel, string name, Vector3 offset,
            Material material, GeneratorInteractKind kind)
        {
            var box = Box(name, panel.transform, offset, new Vector3(0.31f, 0.21f, 0.22f), material);
            box.AddComponent<BoxCollider>();
            box.AddComponent<GeneratorSlotInteractable>().Configure(panel, kind);
            return box;
        }

        private static void Part(GameObject root, JeepPartInteraction.PartAction action, Vector3 center, Vector3 size,
            GameObject partVisual, Light light = null, GameObject indicator = null)
        {
            var collider = root.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
            collider.isTrigger = true;
            var part = root.AddComponent<JeepPartInteraction>();
            var data = new SerializedObject(part);
            data.FindProperty("action").enumValueIndex = (int)action;
            data.FindProperty("partVisual").objectReferenceValue = partVisual;
            data.FindProperty("cabLight").objectReferenceValue = light;
            data.FindProperty("powerIndicator").objectReferenceValue = indicator;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
