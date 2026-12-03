using FWF.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.Radio.EditorTools
{
    public static class RadioPrototypeBuilder
    {
        private const string Root = "Assets/_Project/Features/Radio";
        private const string TuningPath = Root + "/RadioTuning.asset";
        private const string PrefabPath = Root + "/HandheldRadio.prefab";
        private const string ScenePath = Root + "/Radio_TestScene.unity";
        private const string Kit = "Assets/_Project/Art/Official/RadioKit/Prefabs/";

        [MenuItem("Tools/FWF/Radio/Create Missing Prototype Assets")]
        public static void Create()
        {
            var before = SceneManager.GetActiveScene();
            bool headless = Application.isBatchMode;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                headless ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var tuning = AssetDatabase.LoadAssetAtPath<RadioTuning>(TuningPath);
                if (tuning == null)
                {
                    tuning = ScriptableObject.CreateInstance<RadioTuning>();
                    AssetDatabase.CreateAsset(tuning, TuningPath);
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) prefab = CreatePrefab(tuning);
                if (prefab.GetComponent<RadioPower>() == null)
                {
                    var root = PrefabUtility.LoadPrefabContents(PrefabPath);
                    try
                    {
                        AddPower(root, root.GetComponent<RadioReceiver>());
                        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                {
                    Populate(prefab);
                    if (!EditorSceneManager.SaveScene(scene, ScenePath))
                        throw new System.InvalidOperationException("Failed to save " + ScenePath);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (!headless)
                {
                    SceneManager.SetActiveScene(before);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static GameObject CreatePrefab(RadioTuning tuning)
        {
            var root = new GameObject("HandheldRadio");
            var radio = root.AddComponent<RadioReceiver>();
            Reference(radio, "tuning", tuning);
            AddPower(root, radio);
            var model = Spawn(Kit + "OC_HandRadio.prefab", root.transform);
            model.transform.localPosition = new Vector3(0.37f, -0.23f, 0.55f);
            model.transform.localScale = Vector3.one * 0.57f;
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddPower(GameObject root, RadioReceiver radio) =>
            Reference(radio, "power", root.AddComponent<RadioPower>());

        private static void Populate(GameObject prefab)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            new GameObject("GameState").AddComponent<GameState>();

            var ground = Material("Ground", new Color(0.26f, 0.31f, 0.33f));
            var cover = Material("Cover", new Color(0.31f, 0.39f, 0.40f));
            var markerMaterial = Material("Trace Marker", new Color(1f, 0.32f, 0.06f));
            Box("Test Field", new Vector3(0, -0.5f, 18), new Vector3(130, 1, 150), ground);
            Box("Relay Wall", new Vector3(8, 1.5f, 22), new Vector3(21, 3, 1), cover);
            Box("Relay Post", new Vector3(-2, 2.5f, 22), new Vector3(0.8f, 5, 1.1f), cover);
            Box("Starting Landmark", new Vector3(-4, 1.2f, -2), new Vector3(1.3f, 2.4f, 1.3f), cover);
            Box("Part Stand", new Vector3(8, 0.45f, 30), new Vector3(1.2f, 0.9f, 1.2f), cover);

            var part = Spawn(Kit + "OC_RadioBattery.prefab");
            part.name = "Missing Radio Part";
            part.transform.position = new Vector3(8, 0.96f, 30);
            part.transform.localScale = Vector3.one * 2f;
            var source = part.AddComponent<SignalSource>();

            var marker = Box("Investigation Point", Vector3.zero, new Vector3(2f, 0.3f, 2f), markerMaterial);
            marker.GetComponent<Collider>().enabled = false;
            marker.SetActive(false);
            var player = Spawn("Assets/_Project/Features/Player/Player.prefab");
            player.transform.position = new Vector3(0f, 1.05f, 0f);
            var camera = player.GetComponentInChildren<Camera>().transform;
            var radio = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, camera)).GetComponent<RadioReceiver>();
            Reference(radio, "listener", camera);
            Reference(radio, "source", source);

            var trial = new GameObject("Radio Trial").AddComponent<RadioTrial>();
            Reference(trial, "receiver", radio);
            Reference(trial, "target", source);
            Reference(trial, "player", player.GetComponent<Rigidbody>());
            Reference(trial, "investigationMarker", marker);
        }

        private static GameObject Spawn(string path, Transform parent = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new System.InvalidOperationException("Missing prefab " + path);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        }

        private static Material Material(string name, Color color)
        {
            string path = Root + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        private static void Reference(Object owner, string property, Object value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
