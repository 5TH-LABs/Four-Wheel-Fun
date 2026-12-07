using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>Adds the left-hand phone map to the Road Back scene. Safe to re-run.</summary>
    public static class RoadBackPhoneMapInstaller
    {
        const string Folder = "Assets/_Project/Features/RoadBack/Materials/";
        const string PhoneName = "Held phone map";
        static readonly Vector2 ScreenSize = new Vector2(0.085f, 0.15f);

        [MenuItem("Tools/FWF/RoadBack/Install phone map")]
        public static void Install()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var camera = player.GetComponentInChildren<Camera>(true).transform;
            var walkable = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .First(t => t.name == "NavWalkable");

            var old = camera.Find(PhoneName);
            if (old) Object.DestroyImmediate(old.gameObject);

            var phone = new GameObject(PhoneName).transform;
            phone.SetParent(camera, false);
            phone.localPosition = new Vector3(-0.17f, -0.095f, 0.36f);
            phone.localRotation = Quaternion.Euler(0f, -16f, 3f); // turned slightly towards the eyes

            var caseMaterial = Material("M_RB_PhoneCase", new Color(0.035f, 0.038f, 0.045f));
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Phone body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(phone, false);
            body.transform.localPosition = new Vector3(0f, 0f, 0.006f);
            body.transform.localScale = new Vector3(ScreenSize.x + 0.01f, ScreenSize.y + 0.022f, 0.01f);
            Setup(body.GetComponent<MeshRenderer>(), caseMaterial);

            var screen = Surface("Phone screen", phone, 0f, Material("M_RB_PhoneScreen", Color.white));
            var dot = Surface("You are here", phone, -0.0015f, Material("M_RB_PhoneDot", new Color(0.1f, 0.5f, 1f)));

            var map = player.GetComponent<RoadBackPhoneMap>();
            if (!map) map = player.gameObject.AddComponent<RoadBackPhoneMap>();
            map.Configure(phone, screen, dot, walkable, ScreenSize,
                new[] { "Wreck", "Camp", "Lookout", "Cable shed", "Station" },
                new[]
                {
                    new Vector2(18f, 25f), new Vector2(48f, 61f), new Vector2(73f, 68f),
                    new Vector2(101f, 70f), new Vector2(141.5f, 69.5f)
                });
            phone.gameObject.SetActive(false);

            EditorUtility.SetDirty(map);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[FWF] Phone map installed.");
        }

        static MeshRenderer Surface(string name, Transform parent, float depth, Material material)
        {
            var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(parent, false);
            surface.transform.localPosition = new Vector3(0f, 0f, depth);
            var renderer = surface.GetComponent<MeshRenderer>();
            Setup(renderer, material);
            return renderer;
        }

        static void Setup(MeshRenderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Unlit, so the screen reads like a lit display in the dark.
        static Material Material(string name, Color colour)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", colour);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
