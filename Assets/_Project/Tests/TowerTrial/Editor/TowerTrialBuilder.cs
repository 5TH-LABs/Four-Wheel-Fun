using FWF.Cipher;
using FWF.Core;
using FWF.Finale;
using FWF.Radio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.TowerTrial.EditorTools
{
    public static class TowerTrialBuilder
    {
        private const string Features = "Assets/_Project/Features/";

        [MenuItem("Tools/FWF/Tower/Create Missing Trial Assets")]
        public static void Create()
        {
            CreateScene("Cipher", false);
            CreateScene("Finale", true);
            AssetDatabase.SaveAssets();
        }

        private static void CreateScene(string folder, bool finale)
        {
            string root = Features + folder + "/";
            string scenePath = root + folder + "_TestScene.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null) return;

            bool headless = Application.isBatchMode;
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                headless ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var camera = new GameObject("Trial Camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.13f, 0.16f);
                new GameObject("GameState").AddComponent<GameState>();

                var tower = new GameObject("Tower Signal");
                var receiver = tower.AddComponent<RadioReceiver>();
                var source = tower.AddComponent<SignalSource>();
                Reference(receiver, "tuning", TowerTuning());
                Reference(receiver, "source", source);
                var receiverProperties = new SerializedObject(receiver);
                receiverProperties.FindProperty("handleRadioInput").boolValue = false;
                receiverProperties.ApplyModifiedPropertiesWithoutUndo();

                var cipher = Spawn<TowerCipher>(Features + "Cipher/TowerCipher.prefab", "Tower Cipher");
                var trial = new GameObject("Tower Trial").AddComponent<TowerTrialView>();
                Reference(trial, "cipher", cipher);
                Reference(trial, "trace", receiver);

                if (finale)
                {
                    var transmitter = Spawn<RescueTransmitter>(root + "RescueTransmitter.prefab", "Rescue Transmitter");
                    var player = new GameObject("Player Position").transform;
                    player.position = Vector3.forward * 2f;
                    Reference(transmitter, "player", player);
                    Reference(trial, "transmitter", transmitter);
                    Reference(trial, "player", player);
                }

                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new System.InvalidOperationException("Failed to save " + scenePath);
            }
            finally
            {
                if (!headless)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static RadioTuning TowerTuning()
        {
            string path = Features + "Finale/TowerTraceTuning.asset";
            var tuning = AssetDatabase.LoadAssetAtPath<RadioTuning>(path);
            if (tuning != null) return tuning;

            tuning = ScriptableObject.CreateInstance<RadioTuning>();
            var fields = new SerializedObject(tuning);
            fields.FindProperty("investigationRadius").floatValue = 0f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(tuning, path);
            return tuning;
        }

        private static T Spawn<T>(string path, string name) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                var source = new GameObject(name);
                source.AddComponent<T>();
                prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
                Object.DestroyImmediate(source);
            }
            return ((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<T>();
        }

        private static void Reference(Object owner, string property, Object value)
        {
            var fields = new SerializedObject(owner);
            fields.FindProperty(property).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
