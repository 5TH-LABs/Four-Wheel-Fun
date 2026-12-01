using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FWF.Core;

namespace FWF.Player.EditorTools
{
    /// <summary>
    /// Creates PlayerTuning, Player.prefab (a variant of the vendor controller) and the player test scene.
    /// Only creates what is missing, so hand edits are never overwritten.
    /// </summary>
    public static class PlayerPrefabBuilder
    {
        const string Root = "Assets/_Project/Features/Player";
        const string VendorPrefab = "Assets/ModularFirstPersonController/FirstPersonController/FirstPersonController.prefab";
        const string TuningPath = Root + "/PlayerTuning.asset";
        const string PrefabPath = Root + "/Player.prefab";
        const string ScenePath = Root + "/Player_TestScene.unity";

        [MenuItem("Tools/FWF/Player/Create Missing Player Assets")]
        public static void Create()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<PlayerTuning>();
                AssetDatabase.CreateAsset(tuning, TuningPath);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = CreatePrefab(tuning);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) CreateTestScene(prefab);
            AssetDatabase.SaveAssets();
        }

        static GameObject CreatePrefab(PlayerTuning tuning)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VendorPrefab));
            instance.name = "Player";

            var controller = instance.GetComponent<FirstPersonController>();
            controller.crouchKey = KeyCode.C;   // never Ctrl: browsers use it (GDD 6)
            controller.enableZoom = false;      // right mouse is the radio
            controller.enableJump = false;      // no jump in the GDD
            controller.useSprintBar = false;    // the HUD owns this
            controller.bobAmount = new Vector3(0.03f, 0.03f, 0f);

            instance.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.Continuous;

            foreach (var type in new[] { typeof(PlayerSetup), typeof(PlayerNoise), typeof(PlayerControls) })
            {
                var component = new SerializedObject(instance.AddComponent(type));
                component.FindProperty("tuning").objectReferenceValue = tuning;
                component.ApplyModifiedPropertiesWithoutUndo();
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        static void CreateTestScene(GameObject playerPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            new GameObject("GameState").AddComponent<GameState>();

            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));
            Block("Wall", new Vector3(0f, 1.5f, 10f), new Vector3(8f, 3f, 0.5f));
            Block("CrouchCover", new Vector3(5f, 0.6f, 4f), new Vector3(3f, 1.2f, 0.5f));
            Block("Ramp", new Vector3(-7f, 0.8f, 5f), new Vector3(4f, 0.4f, 8f)).transform.rotation = Quaternion.Euler(-15f, 0f, 0f);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 1.05f, 0f);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static GameObject Block(string name, Vector3 position, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.position = position;
            block.transform.localScale = size;
            return block;
        }
    }
}
