using UnityEditor;
using UnityEditor.Events;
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
            else AddMissingComponents(tuning);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) CreateTestScene(prefab);
            AddMissingDemos();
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

            AddComponents(instance, tuning);

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        // Our own components, added one by one so a prefab made earlier picks up the newer ones.
        static bool AddComponents(GameObject player, PlayerTuning tuning)
        {
            bool added = false;
            foreach (var type in new[] { typeof(PlayerSetup), typeof(PlayerNoise), typeof(PlayerControls), typeof(PlayerHealth), typeof(PlayerInteractor) })
            {
                if (player.GetComponent(type) != null) continue;
                var component = new SerializedObject(player.AddComponent(type));
                component.FindProperty("tuning").objectReferenceValue = tuning;
                component.ApplyModifiedPropertiesWithoutUndo();
                added = true;
            }
            return added;
        }

        static void AddMissingComponents(PlayerTuning tuning)
        {
            var player = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (AddComponents(player, tuning)) PrefabUtility.SaveAsPrefabAsset(player, PrefabPath);
            PrefabUtility.UnloadPrefabContents(player);
        }

        // Demo objects in the test scene, one per reusable piece (GDD 13.1).
        static void AddMissingDemos()
        {
            // Opening a scene would throw away unsaved work.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            bool added = AddLeverDemo();
            added |= AddFireDemo();
            if (added) EditorSceneManager.SaveScene(scene);
        }

        // A fire to rest at and a patch that hurts: the demo for checkpoints and respawn.
        static bool AddFireDemo()
        {
            if (GameObject.Find("Demo_Fire") != null) return false;
            var health = Object.FindAnyObjectByType<PlayerHealth>();

            var fire = Block("Demo_Fire", new Vector3(6f, 0.15f, -6f), new Vector3(0.6f, 0.3f, 0.6f));
            Object.DestroyImmediate(fire.GetComponent<Collider>());
            fire.transform.localScale = Vector3.one;
            fire.AddComponent<Checkpoint>();

            var hazard = Block("Demo_Hazard", new Vector3(-6f, 0.05f, -6f), new Vector3(2f, 0.1f, 2f));
            var box = hazard.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 8f, 0f); // reaches up to the player despite the flat shape
            box.size = new Vector3(1f, 20f, 1f);
            UnityEventTools.AddVoidPersistentListener(hazard.AddComponent<TriggerZone>().Entered, health.Hit);
            return true;
        }

        // A lever that opens a gate: the demo for the interaction pieces (GDD 13.1).
        static bool AddLeverDemo()
        {
            if (GameObject.Find("Demo_Lever") != null) return false;

            var door = Block("Demo_Door", new Vector3(-3f, 1.25f, 4f), new Vector3(2f, 2.5f, 0.3f));
            var lever = Block("Demo_Lever", new Vector3(-1f, 1.4f, 3f), new Vector3(0.3f, 0.6f, 0.3f));
            var interactable = lever.AddComponent<Interactable>();
            interactable.Configure("Hold to open", 1f);
            var toggle = lever.AddComponent<ToggleCondition>();
            var gate = lever.AddComponent<ConditionGate>();
            var serialized = new SerializedObject(gate);
            serialized.FindProperty("condition").objectReferenceValue = toggle;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddVoidPersistentListener(interactable.Interacted, toggle.Toggle);
            UnityEventTools.AddBoolPersistentListener(gate.Opened, door.SetActive, false);
            return true;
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
