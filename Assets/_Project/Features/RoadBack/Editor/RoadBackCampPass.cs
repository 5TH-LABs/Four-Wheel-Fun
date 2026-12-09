using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// The camp crate puzzle (painted rings and straps instead of named symbols), the felling axe, and the
    /// chain on the inside of the yard gate. Safe to run again; run it after rebuilding the forestry yard.
    /// </summary>
    public static class RoadBackCampPass
    {
        const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";
        const string Group = "Yard gate and axe";
        const string HeldName = "Held forestry axe";
        const string Markings = "Crate markings";

        public const string TagTitle = "CAMP MAINTENANCE TAG (TORN)";
        public const string TagBody =
            "\"Spare station fuse: the crate with the ring broken at the TOP, str—\"\n\n" +
            "The rest of the line is torn away. All three crates carry a ring.";
        public const string TagLabel = "TAG: SPARE FUSE";

        // The one that holds the fuse is the only crate that matches both the tag (top) and the walkie (blue).
        static readonly (string name, bool gapAtTop, bool blue)[] Crates =
        {
            ("Crate_45_Square", true, false),
            ("Crate_47_BrokenCircle", true, true),
            ("Crate_49_Triangle", false, true)
        };

        public static string Describe(bool gapAtTop, bool blue) =>
            $"{(blue ? "blue" : "red")} strap, ring broken at the {(gapAtTop ? "top" : "bottom")}";

        [MenuItem("Tools/FWF/RoadBack/Fit the camp puzzle and axe")]
        public static void Apply()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            MarkCrates();
            RewriteTag();
            BuildGateAndAxe();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CampPass] Fitted.");
        }

        static Transform[] All() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);

        static Transform Find(string name) => All().First(t => t.name == name);

        static void MarkCrates()
        {
            var paint = Material("M_RB_Stencil", new Color(0.82f, 0.80f, 0.70f));
            var red = Material("M_RB_StrapRed", new Color(0.50f, 0.06f, 0.04f));
            var blue = Material("M_RB_StrapBlue", new Color(0.04f, 0.14f, 0.52f));

            foreach (var (name, gapAtTop, isBlue) in Crates)
            {
                var crate = Find(name);
                foreach (var label in crate.GetComponentsInChildren<TextMesh>(true))
                    if (label.text.StartsWith("[")) Object.DestroyImmediate(label.gameObject);
                var old = crate.Find(Markings);
                if (old) Object.DestroyImmediate(old.gameObject);

                var bounds = RoadBackAssetPipeline.CalculateBounds(crate.Find("OC_Crate_Visual").gameObject);
                var marks = new GameObject(Markings).transform;
                marks.SetParent(crate, false);

                var ring = new GameObject("Painted ring", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                ring.SetParent(marks, true);
                ring.position = new Vector3(bounds.center.x - 0.13f, bounds.min.y + bounds.size.y * 0.5f, bounds.min.z - 0.008f);
                ring.GetComponent<MeshFilter>().sharedMesh = RingMesh(gapAtTop);
                ring.GetComponent<MeshRenderer>().sharedMaterial = paint;

                var strap = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                strap.name = "Strap";
                Object.DestroyImmediate(strap.GetComponent<Collider>());
                strap.SetParent(marks, true);
                strap.position = new Vector3(bounds.center.x + 0.22f, bounds.center.y - 0.04f, bounds.min.z - 0.006f);
                strap.localScale = new Vector3(0.12f, bounds.size.y * 0.82f, 0.014f);
                strap.GetComponent<Renderer>().sharedMaterial = isBlue ? blue : red;

                var interact = new SerializedObject(crate.GetComponentInChildren<CampCrateInteractable>(true));
                interact.FindProperty("symbolName").stringValue = Describe(gapAtTop, isBlue);
                interact.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // A flat painted ring facing -Z with a 70 degree gap.
        static Mesh RingMesh(bool gapAtTop)
        {
            string path = $"Assets/_Project/Features/RoadBack/Art/CrateRing{(gapAtTop ? "Top" : "Bottom")}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;

            const int segments = 28;
            const float outer = 0.13f, inner = 0.088f, gap = 70f;
            float start = (gapAtTop ? 90f : 270f) + gap * 0.5f;
            var vertices = new Vector3[(segments + 1) * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = (start + (360f - gap) * i / segments) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                vertices[i * 2] = direction * outer;
                vertices[i * 2 + 1] = direction * inner;
            }
            for (int i = 0; i < segments; i++)
            {
                int v = i * 2, t = i * 6;
                // clockwise seen from -Z
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
            }
            mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path), vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material Material(string name, Color colour)
        {
            string path = $"Assets/_Project/Features/RoadBack/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void RewriteTag()
        {
            var card = Find("MaintenanceTagCard");
            var note = new SerializedObject(card.GetComponent<RoadBackNoteInteractable>());
            note.FindProperty("title").stringValue = TagTitle;
            note.FindProperty("body").stringValue = TagBody;
            note.ApplyModifiedPropertiesWithoutUndo();
            foreach (var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
                if (label.text.StartsWith("TAG:"))
                {
                    label.text = TagLabel;
                    label.name = "Label_" + TagLabel;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                }
        }

        static void BuildGateAndAxe()
        {
            var old = All().FirstOrDefault(t => t.name == Group);
            if (old) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(Group).transform;

            var left = Find("Compound_GateLeaf_Left");
            var right = Find("Compound_GateLeaf_Right");
            foreach (var leaf in new[] { left, right })
            {
                GameObjectUtility.SetStaticEditorFlags(leaf.gameObject, 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(leaf.gameObject);
            }

            // The front wall had one collider right across the gateway: split it into wall, gate, wall.
            var wall = Find("Gate and masonry collision").gameObject;
            const float west = 40.24f, gateWest = 45.14f, gateEast = 48.86f, east = 51.62f;
            Vector3 at = wall.transform.position;
            Vector3 size = wall.GetComponent<BoxCollider>().size;
            Span(wall, west, gateWest, at, size);
            var blocker = Span(NewBlocker(root, "Gate collision"), gateWest, gateEast, at, size);
            Span(NewBlocker(root, "Gate pier collision"), gateEast, east, at, size);

            // The chain is only modelled on the road side, so hang a copy on the yard side too.
            var chain = Find("Compound_Gate_Chain");
            var padlock = Find("Compound_Gate_Padlock");
            float gateZ = left.position.z;
            var insideChain = Copy(chain, root, gateZ + 0.16f);
            var insideLock = Copy(padlock, root, gateZ + 0.19f);

            var target = new GameObject("Chain interaction");
            target.transform.SetParent(root, true);
            target.transform.position = new Vector3(47f, RoadBackAssetPipeline.CalculateBounds(insideChain).center.y, gateZ + 0.42f);
            var trigger = target.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.3f, 0.9f, 0.25f);
            var roadSide = Find("Padlock interaction").gameObject;
            target.AddComponent<YardChainInteractable>().Configure(left, right, new[]
                { chain.gameObject, padlock.gameObject, insideChain, insideLock, blocker, roadSide });

            BuildAxe(root);
        }

        static GameObject NewBlocker(Transform root, string name)
        {
            var obj = new GameObject(name, typeof(BoxCollider), typeof(NavMeshObstacle));
            obj.transform.SetParent(root, true);
            var obstacle = obj.GetComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;
            return obj;
        }

        static GameObject Span(GameObject obj, float from, float to, Vector3 at, Vector3 size)
        {
            obj.transform.position = new Vector3((from + to) * 0.5f, at.y, at.z);
            var box = obj.GetComponent<BoxCollider>();
            box.size = new Vector3(to - from, size.y, size.z);
            if (obj.TryGetComponent(out NavMeshObstacle obstacle)) obstacle.size = box.size;
            return obj;
        }

        static GameObject Copy(Transform source, Transform root, float z)
        {
            var copy = Object.Instantiate(source.gameObject, source.position, source.rotation, root);
            copy.name = source.name + " (yard side)";
            copy.transform.localScale = source.lossyScale;
            GameObjectUtility.SetStaticEditorFlags(copy, 0);
            var centre = RoadBackAssetPipeline.CalculateBounds(copy).center;
            copy.transform.RotateAround(centre, Vector3.up, 180f);
            copy.transform.position += Vector3.forward * (z - centre.z);
            return copy;
        }

        static void BuildAxe(Transform root)
        {
            var source = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
                .First(f => f.name == "Camp_Forestry_Axe");
            var bounds = source.GetComponent<Renderer>().bounds;

            var pickup = new GameObject("Axe pickup");
            pickup.transform.SetParent(root, true);
            pickup.transform.position = bounds.center;
            var trigger = pickup.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = bounds.size + Vector3.one * 0.15f;
            var take = pickup.AddComponent<AxePickupInteractable>();
            take.Configure(source.gameObject);
            source.gameObject.SetActive(true);

            var camera = Object.FindAnyObjectByType<RoadBackPlayerController>().GetComponentInChildren<Camera>().transform;
            var previous = camera.Find(HeldName);
            if (previous) Object.DestroyImmediate(previous.gameObject);

            var held = new GameObject(HeldName).transform; // pivots at the grip
            held.SetParent(camera, false);
            SetHeldAxePose(held);

            var model = new GameObject("Axe model", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            model.SetParent(held, false);
            var mesh = source.sharedMesh;
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Orient(mesh, source.transform.lossyScale, out Vector3 up, out Vector3 blade, out float length, out Vector3 centre);
            float scale = 0.62f / length;
            // Head up and a little away, blade forward.
            var pose = Quaternion.Euler(22f, -8f, -10f) * Quaternion.LookRotation(Vector3.forward, Vector3.up);
            model.localRotation = pose * Quaternion.Inverse(Quaternion.LookRotation(blade, up));
            model.localScale = source.transform.lossyScale * scale;
            model.localPosition = pose * (Vector3.up * 0.2f) - model.localRotation * (centre * scale);
            held.gameObject.SetActive(false);

            var kit = Object.FindAnyObjectByType<RoadBackFieldKit>();
            kit.ConfigureAxe(held.gameObject.AddComponent<HeldAxe>());
            EditorUtility.SetDirty(kit);
        }

        internal static void SetHeldAxePose(Transform held)
        {
            held.localPosition = new Vector3(.32f, -.47f, .59f);
            held.localRotation = Quaternion.Euler(8f, 67f, 43f);
        }


        // Finds which way the handle runs and which side the blade is on, from the vertices themselves.
        static void Orient(Mesh mesh, Vector3 scale, out Vector3 up, out Vector3 blade, out float length, out Vector3 centre)
        {
            var points = mesh.vertices.Select(v => Vector3.Scale(v, scale)).ToArray();
            // The handle is the line between the two points furthest apart.
            Vector3 a = points.OrderByDescending(p => (p - points[0]).sqrMagnitude).First();
            Vector3 b = points.OrderByDescending(p => (p - a).sqrMagnitude).First();
            Vector3 axis = (b - a).normalized;
            Vector3 mid = (a + b) * 0.5f;
            Vector3 Off(Vector3 p) => Vector3.ProjectOnPlane(p - mid, axis);

            // The head end is the wider one.
            float plus = points.Where(p => Vector3.Dot(p - mid, axis) > 0f).Max(p => Off(p).magnitude);
            float minus = points.Where(p => Vector3.Dot(p - mid, axis) <= 0f).Max(p => Off(p).magnitude);
            if (minus > plus) axis = -axis;
            up = axis;
            Vector3 head = points.Where(p => Vector3.Dot(p - mid, axis) > 0f).OrderByDescending(p => Off(p).sqrMagnitude).First();
            blade = Vector3.ProjectOnPlane(head - mid, up).normalized;
            length = (b - a).magnitude;
            centre = mid;
        }
    }
}
