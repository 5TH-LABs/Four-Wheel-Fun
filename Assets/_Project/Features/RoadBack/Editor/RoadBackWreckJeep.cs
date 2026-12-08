using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// One vehicle in the story: the wreck you find on the road is the station's rescue Jeep from the end of the
    /// last loop. This hides the old coupe's meshes and puts a crashed copy of the rescue Jeep (PR #24's model) in
    /// its place, as a child of the coupe, so the opening impact, the hazard lights, the collider and the bonnet
    /// seat all keep working unchanged. Re-runnable. Tools > FWF > RoadBack > Swap wreck to Jeep.
    /// </summary>
    public static class RoadBackWreckJeep
    {
        const string JeepFbx = "Assets/_Project/Art/RoadBackModels/08_Rescue_Utility_Truck/08_Rescue_Utility_Truck.fbx";
        public const string JeepName = "Wreck Jeep";
        const float RoadY = 2.044f;             // the road surface under the wreck (RoadBackBlenderVisualPass)
        // The model's nose points along its local -Z (the rescue pass turns it -90 to face +X).
        const float ModelYaw = 180f;
        // Crash pose: nose down on a burst front tyre, rolled toward the verge, a little sunk.
        static readonly Vector3 CrashTilt = new Vector3(3.5f, 0f, -4f);
        const float Sink = 0.08f;

        [MenuItem("Tools/FWF/RoadBack/Swap wreck to Jeep")]
        public static void Swap()
        {
            var car = GameObject.Find("Vintage coupe")?.transform;
            var hull = GameObject.Find("WreckCollider")?.GetComponent<BoxCollider>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(JeepFbx);
            if (car == null || hull == null || prefab == null)
                throw new InvalidOperationException("Open RoadBack_Graybox first (coupe, WreckCollider or the Jeep model missing).");

            var old = car.Find(JeepName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            // Hide the coupe, keep its object: the impact animation, the hazard bulb and tests refer to it.
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Wreck Jeep");
                r.enabled = false;
            }

            var jeep = (GameObject)PrefabUtility.InstantiatePrefab(prefab, car);
            jeep.name = JeepName;
            Undo.RegisterCreatedObjectUndo(jeep, "Wreck Jeep");
            var rotation = car.rotation * Quaternion.Euler(0f, ModelYaw, 0f) * Quaternion.Euler(CrashTilt);
            jeep.transform.SetPositionAndRotation(Vector3.zero, rotation);
            var scale = car.lossyScale;
            jeep.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

            // Centre it on the wreck's collision hull and set it on the road.
            Bounds b = BoundsOf(jeep);
            Vector3 centre = hull.bounds.center;
            jeep.transform.position += new Vector3(centre.x - b.center.x, RoadY - Sink - b.min.y, centre.z - b.center.z);

            // Marker for WreckInteraction: the middle of the bonnet, used for the bonnet seat's eye height and side.
            b = BoundsOf(jeep);
            var hood = new GameObject("Hood").transform;
            hood.SetParent(jeep.transform, false);
            // The nose is the end with the hazard light (the coupe's transform.forward points the other way).
            var bulb = GameObject.Find("HazardBulb");
            Vector3 axis = Vector3.ProjectOnPlane(jeep.transform.forward, Vector3.up).normalized;
            if (bulb != null && Vector3.Dot(bulb.transform.position - b.center, axis) < 0f) axis = -axis;
            hood.position = new Vector3(b.center.x, b.max.y - 0.55f, b.center.z) + axis * 1.2f;

            SeatExistingWreck();
            int notes = RenameInNotes();
            EditorSceneManager.MarkSceneDirty(car.gameObject.scene);
            Debug.Log($"[WreckJeep] {notes} note(s) now say Jeep.");
            Debug.Log($"[WreckJeep] Jeep wreck at {jeep.transform.position}, bounds {b.size}.");
        }

        internal static void SeatExistingWreck()
        {
            var car = GameObject.Find("Vintage coupe")?.transform;
            var jeep = car != null ? car.Find(JeepName) : null;
            var terrain = Terrain.activeTerrain;
            if (jeep == null || terrain == null)
                throw new InvalidOperationException("The wreck Jeep and terrain must be present.");

            var tires = jeep.GetComponentsInChildren<MeshFilter>()
                .Where(filter => filter.transform.parent.name.StartsWith("tyre_", StringComparison.OrdinalIgnoreCase) &&
                    filter.transform.parent.name.Contains("tiretread_h_pgupdated") && filter.sharedMesh != null)
                .ToArray();
            if (tires.Length != 4)
                throw new InvalidOperationException($"Expected four Jeep tire treads, found {tires.Length}.");

            Undo.RecordObject(jeep, "Seat wreck Jeep on road");
            Vector3 previousPosition = jeep.position;
            Quaternion previousRotation = jeep.rotation;
            float yaw = (car.rotation * Quaternion.Euler(0f, ModelYaw, 0f)).eulerAngles.y;
            jeep.rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = jeep.forward;
            Vector3 right = jeep.right;
            var centers = tires.Select(tire => tire.transform.TransformPoint(tire.sharedMesh.bounds.center)).ToArray();
            Vector3 center = centers.Aggregate(Vector3.zero, (sum, point) => sum + point) / centers.Length;
            float meanHeight = RoadHeight(terrain, center);
            float forwardRun = 0f, rightRun = 0f;
            float forwardRise = 0f, rightRise = 0f;
            foreach (Vector3 p in centers)
            {
                float along = Vector3.Dot(p - center, forward);
                float across = Vector3.Dot(p - center, right);
                float rise = RoadHeight(terrain, p) - meanHeight;
                forwardRun += along * along;
                rightRun += across * across;
                forwardRise += along * rise;
                rightRise += across * rise;
            }

            Vector3 normal = Vector3.up - forward * Mathf.Clamp(forwardRise / forwardRun, -.14f, .14f)
                - right * Mathf.Clamp(rightRise / rightRun, -.14f, .14f);
            jeep.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, normal), normal);

            // Renderer bounds can extend below the actual tread after a rotation.
            float gap = float.PositiveInfinity;
            foreach (var tire in tires)
            {
                Vector3 lowest = tire.sharedMesh.vertices.Select(tire.transform.TransformPoint)
                    .Aggregate((a, b) => a.y <= b.y ? a : b);
                gap = Mathf.Min(gap, lowest.y - RoadHeight(terrain, lowest));
            }
            jeep.position -= Vector3.up * (gap + .015f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(jeep);

            // The impact script drives the wreck and its hull separately. Move the hull and light fixtures
            // with the new resting pose so the interaction targets and beams line up with the visible Jeep.
            Quaternion rotationChange = jeep.rotation * Quaternion.Inverse(previousRotation);
            foreach (var name in new[] { "WreckCollider", "HazardBulb", "HazardLight", "Surviving crash headlamp" })
            {
                var linked = GameObject.Find(name)?.transform;
                if (linked == null) continue;
                Undo.RecordObject(linked, "Align wreck attachments");
                linked.SetPositionAndRotation(jeep.position + rotationChange * (linked.position - previousPosition),
                    rotationChange * linked.rotation);
                PrefabUtility.RecordPrefabInstancePropertyModifications(linked);
            }
            Physics.SyncTransforms();
        }

        internal static float RoadHeight(Terrain terrain, Vector3 position)
        {
            float height = terrain.GetPosition().y + terrain.SampleHeight(position);
            foreach (var hit in Physics.RaycastAll(position + Vector3.up * 5f, Vector3.down, 10f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider is TerrainCollider)
                    height = Mathf.Max(height, hit.point.y);
                else if (hit.collider.name.StartsWith("HairpinRoad_Seg_", StringComparison.Ordinal))
                    height = Mathf.Max(height, hit.point.y + (RoadY - 2f));
                else if (hit.collider.name == "HairpinRoad")
                    height = Mathf.Max(height, hit.point.y);
            }
            return height;
        }

        // Note texts that still describe the old car.
        static readonly (string from, string to)[] NoteFixes =
        {
            ("delivery slip in the car.", "delivery slip in the Jeep."),
            ("From inside the coupe, the hazard relay", "From inside the Jeep, the hazard relay"),
        };

        static int RenameInNotes()
        {
            int changed = 0;
            foreach (var note in UnityEngine.Object.FindObjectsByType<RoadBackNoteInteractable>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(note);
                var body = so.FindProperty("body");
                if (body == null) continue;
                string text = body.stringValue;
                foreach (var (from, to) in NoteFixes) text = text.Replace(from, to);
                if (text == body.stringValue) continue;
                body.stringValue = text;
                so.ApplyModifiedProperties();
                changed++;
            }
            return changed;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Renders the wreck from the road, approaching from the cove, to Temp/wreck_*.png.</summary>
        [MenuItem("Tools/FWF/RoadBack/Capture wreck views")]
        static void Capture()
        {
            var hull = GameObject.Find("WreckCollider").transform.position;
            var views = new (string, Vector3, Vector3)[]
            {
                ("approach", new Vector3(13f, 3.7f, 25.5f), hull),
                ("side", hull + new Vector3(-1f, 1.8f, -6f), hull),
            };
            var main = Camera.main;
            var go = new GameObject("WreckCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 60f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            foreach (var (name, pos, target) in views)
            {
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                System.IO.File.WriteAllBytes($"Temp/wreck_{name}.png", tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[WreckJeep] Captured Temp/wreck_approach.png, wreck_side.png");
        }
    }
}
