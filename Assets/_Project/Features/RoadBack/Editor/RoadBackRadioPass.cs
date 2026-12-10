using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Puts the organizers' walkie-talkie (OC_WalkieTalkie parts) in the left hand and on the yard shelf, and writes the
    /// first figures of the rescue band into the station log. Safe to run again.
    /// </summary>
    public static class RoadBackRadioPass
    {
        const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        const string Kit = "Assets/_Project/Art/Official/RadioKit/Prefabs/OC_WalkieTalkie";
        const string ModelName = "OC walkie-talkie";
        const string LedName = "Walkie_Receive_LED";
        const float BodyHeight = 0.16f;
        const float AntennaLength = 0.28f; // of the pack's very long whip

        internal static readonly Vector3 HeldPosition = new Vector3(-.206f, -.235f, .365f);
        internal static readonly Quaternion HeldRotation = Quaternion.Euler(-8f, -4f, -9f);

        public const string BandNote =
            "\n\nRESCUE BAND: 151.6 _ _\nThe last two figures are read out on the walkie. " +
            "Rescue breaks up in this weather. Anything that comes back clean is not rescue.";

        public const string SendNote =
            "\n\nTO SEND: their voice wanders. Chase it (A/D) and ride the gain (Z/X) until the lock is full. " +
            "Then send (E). Never sooner, whoever asks.";

        [MenuItem("Tools/FWF/RoadBack/Fit the radio pass")]
        public static void Apply()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            var held = Find("Held forestry handset");
            held.SetLocalPositionAndRotation(HeldPosition, Quaternion.identity);
            var model = Dress(held, held.parent.rotation * Quaternion.Euler(0f, 192f, 4f), true); // screen to the player
            held.localRotation = HeldRotation;

            var shelf = Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include)
                .First(i => i.Action == YardAction.Handset).transform;
            Dress(shelf, Quaternion.identity, false);

            var note = new SerializedObject(Find("StationLogAndNote").GetComponent<RoadBackNoteInteractable>());
            var right = note.FindProperty("rightColumnBody");
            if (!right.stringValue.Contains("RESCUE BAND")) right.stringValue += BandNote;
            if (!right.stringValue.Contains("TO SEND")) right.stringValue += SendNote;
            note.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[RadioPass] Fitted {model.name}.");
        }

        static Transform Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).First(t => t.name == name);

        // Hide the old walkie mesh (keeping its receive light) and stand the official radio in its place.
        static Transform Dress(Transform host, Quaternion rotation, bool viewModel)
        {
            var old = host.Find(ModelName);
            if (old) Object.DestroyImmediate(old.gameObject);
            var led = host.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == LedName);

            var replaced = host.GetComponentsInChildren<Renderer>(true).Where(r => r.transform != led).ToArray();
            var spot = Encapsulate(replaced).center;
            foreach (var renderer in replaced)
            {
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            var model = new GameObject(ModelName).transform;
            SceneManager.MoveGameObjectToScene(model.gameObject, host.gameObject.scene);
            var body = Part(model, "_empty");
            Part(model, "_battery");
            var antenna = Part(model, "_ShortAntenna");
            float root = Encapsulate(antenna.GetComponentsInChildren<Renderer>()).min.y;
            antenna.localScale = Vector3.Scale(antenna.localScale, new Vector3(1f, AntennaLength, 1f));
            antenna.localPosition += Vector3.up * (root * (1f - AntennaLength));

            var bodyBounds = Encapsulate(body.GetComponentsInChildren<Renderer>());
            float scale = BodyHeight / bodyBounds.size.y;
            model.localScale = Vector3.one * scale;
            model.rotation = rotation;
            model.position += (viewModel ? host.position : spot) - Encapsulate(body.GetComponentsInChildren<Renderer>()).center;
            model.SetParent(host, true);

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (viewModel)
            {
                foreach (var renderer in renderers)
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                var view = host.parent;
                var centre = Encapsulate(body.GetComponentsInChildren<Renderer>()).center;

                // The torch is down while the walkie is up, so its screen has to light it.
                var glow = new GameObject("Walkie backlight").AddComponent<Light>();
                glow.transform.SetParent(model, true);
                glow.transform.position = centre - view.forward * 0.12f + view.up * 0.03f;
                glow.type = LightType.Point;
                glow.color = new Color(0.55f, 1f, 0.7f);
                glow.range = 0.5f;
                glow.intensity = 0.14f;

                var screen = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
                screen.name = "Walkie screen";
                Object.DestroyImmediate(screen.GetComponent<Collider>());
                screen.SetPositionAndRotation(centre + view.up * 0.022f - view.forward * 0.03f, view.rotation);
                screen.localScale = new Vector3(0.045f, 0.028f, 1f);
                screen.SetParent(model, true);
                var lit = screen.GetComponent<Renderer>();
                lit.sharedMaterial = ScreenMaterial();
                lit.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (led)
                {
                    led.position = centre + view.up * (BodyHeight * 0.36f) - view.forward * 0.03f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(led);
                }
            }
            return model;
        }

        static Material ScreenMaterial()
        {
            const string path = "Assets/_Project/Features/RoadBack/Materials/M_RB_WalkieScreen.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(0.18f, 0.5f, 0.3f));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Transform Part(Transform parent, string suffix)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + suffix + ".prefab");
            var part = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene)).transform;
            part.SetParent(parent, false);
            foreach (var collider in part.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return part;
        }

        static Bounds Encapsulate(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
