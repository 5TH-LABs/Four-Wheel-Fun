using System;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackPackDYard
    {
        const string Art = RoadBackBlenderAssetImporter.PackD;
        const string Group = "Forestry yard and field equipment";
        static Terrain ground;
        static readonly Vector3 Front = new(47f, 2.98f, 54f);

        [MenuItem("Tools/FWF/RoadBack/Fit first-person item poses")]
        public static void FitHeldItemPoses()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != RoadBackGrayboxBuilder.ScenePath)
                throw new InvalidOperationException("Open RoadBack in Edit Mode first.");

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var eye = player.GetComponentInChildren<Camera>().transform;
            var torch = eye.Find("Held inspection torch");
            var walkie = eye.Find("Held forestry handset");
            var phone = eye.Find("Held phone map");
            Undo.RecordObjects(new Object[] { torch, walkie, phone }, "Fit first-person item poses");
            var lens = PlaceHeldTorch(torch);
            walkie.SetLocalPositionAndRotation(RoadBackRadioPass.HeldPosition, RoadBackRadioPass.HeldRotation);
            RoadBackPhoneMapInstaller.PlaceInHand(phone);

            var kit = new SerializedObject(player.GetComponent<RoadBackFieldKit>());
            kit.FindProperty("torchLens").objectReferenceValue = lens;
            kit.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static Renderer PlaceHeldTorch(Transform torch)
        {
            var lens = torch.GetComponentsInChildren<Renderer>(true).First(r => r.name == "Torch_Lens");
            bool lensFacesBack = torch.InverseTransformPoint(lens.bounds.center).z < 0f;
            var angle = Quaternion.Euler(-21f, -15f, 0f);
            if (lensFacesBack) angle *= Quaternion.Euler(0f, 180f, 0f);
            torch.SetLocalPositionAndRotation(new Vector3(.265f, -.251f, .378f), angle);
            return lens;
        }

        static readonly string[] StraightWalls =
        {
            "WallPattern_A_IntactWeathered_4m",
            "WallPattern_C_ButtressPatch_4m",
            "WallPattern_B_BrokenParapet_4m"
        };

        static GameObject Model(string name, Transform parent, Vector3 pos, float yaw = 0f)
        {
            string path = AssetDatabase.FindAssets(name + " t:Model", new[] { Art.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Single(p => Path.GetFileNameWithoutExtension(p) == name);
            var model = new GameObject(name);
            model.transform.SetParent(parent, false);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), model.transform);
            model.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return model;
        }

        static Transform Part(GameObject model, string name) =>
            model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static Bounds BoundsOf(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0) renderers = t.GetComponentsInChildren<Renderer>(true);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        static float SampleGround(float x, float z) =>
            ground ? ground.SampleHeight(new Vector3(x, 0f, z)) + ground.transform.position.y : Front.y;

        static GameObject Box(Transform root, string name, Vector3 center, Vector3 size, bool trigger = false, bool carveNav = true)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root, true);
            obj.transform.position = center;
            var box = obj.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = trigger;
            if (!trigger && carveNav && size.y >= 1.0f && size.x * size.z >= 0.35f)
            {
                var obstacle = obj.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = size;
                obstacle.carving = true;
            }
            return obj;
        }

        static void AddNavCarve(GameObject obj, Vector3 center, Vector3 size)
        {
            var obstacle = obj.GetComponent<NavMeshObstacle>();
            if (!obstacle) obstacle = obj.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carving = true;
        }

        static Material LoadPackDMatOr(string primary, Material fallback)
        {
            var m = LoadPackDMat(primary);
            return m ? m : fallback;
        }

        static void Action(GameObject obj, YardAction action, Transform hardware = null) =>
            obj.AddComponent<RoadBackYardInteraction>().Configure(action, hardware);

        static Material LoadPackDMat(string rel) =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/" + rel);

        static void AddFoundationFooting(Transform parent, Vector3 a, Vector3 b, float topY, float thickness, Material mat)
        {
            float minGround = topY;
            for (int i = 0; i <= 4; i++)
            {
                var p = Vector3.Lerp(a, b, i / 4f);
                minGround = Mathf.Min(minGround, SampleGround(p.x, p.z));
            }
            float drop = topY - (minGround - 0.42f);
            if (drop < 0.08f) return;

            Vector3 delta = b - a;
            float yaw = Mathf.Atan2(-delta.z, delta.x) * Mathf.Rad2Deg;
            var plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plinth.name = "Concrete masonry footing";
            Object.DestroyImmediate(plinth.GetComponent<Collider>());
            plinth.transform.SetParent(parent, true);
            plinth.transform.SetPositionAndRotation(
                new Vector3((a.x + b.x) * 0.5f, topY - drop * 0.5f + 0.03f, (a.z + b.z) * 0.5f),
                Quaternion.Euler(0f, yaw, 0f));
            plinth.transform.localScale = new Vector3(delta.magnitude + 0.06f, drop + 0.06f, thickness);
            if (mat) plinth.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static GameObject PlaceStraightWall(
            Transform root, Vector3 a, Vector3 b, int variation, Material footingMat,
            bool flip180 = false, bool hideVines = false, float lateralNudge = 0f)
        {
            Vector3 delta = b - a;
            float len = delta.magnitude;
            float yaw = Mathf.Atan2(-delta.z, delta.x) * Mathf.Rad2Deg + (flip180 ? 180f : 0f);
            Vector3 dir = delta.normalized;
            Vector3 right = new Vector3(-dir.z, 0f, dir.x);
            Vector3 center = (a + b) * 0.5f + right * lateralNudge;
            center.y = a.y;

            var wall = Model(StraightWalls[variation % StraightWalls.Length], root, center, yaw);
            // NEVER vertically stretch masonry — keep brick courses 1:1 metric scale.
            wall.transform.localScale = new Vector3(len / 4f, 1f, 1f);

            if (hideVines)
            {
                foreach (var r in wall.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name.EndsWith("_Vines", StringComparison.OrdinalIgnoreCase))
                    {
                        r.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    }
                }
            }

            var col = wall.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.40f, 0f);
            col.size = new Vector3(4f, 3.05f, 0.48f);
            AddNavCarve(wall, new Vector3(0f, 1.40f, 0f), new Vector3(4f, 3.05f, 0.54f));
            AddFoundationFooting(root, a, b, a.y, 0.54f, footingMat);
            return wall;
        }

        static void PlaceWallRun(
            Transform root, Vector3 a, Vector3 b, Material footingMat,
            int seedOffset = 0, float lateralNudgeFirst = 0f)
        {
            float total = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(total / 4f));
            for (int i = 0; i < n; i++)
            {
                var p0 = Vector3.Lerp(a, b, (float)i / n);
                var p1 = Vector3.Lerp(a, b, (float)(i + 1) / n);
                PlaceStraightWall(
                    root, p0, p1, i + seedOffset, footingMat,
                    flip180: (i + seedOffset) % 2 == 1,
                    hideVines: (i + seedOffset) % 3 == 2,
                    lateralNudge: i == 0 ? lateralNudgeFirst : 0f);
            }
        }

        static GameObject PlaceCornerPier(Transform root, Vector3 pos, float yaw, Material footingMat)
        {
            var corner = Model("WallPattern_D_Corner90_Pier", root, pos, yaw);
            corner.transform.localScale = Vector3.one;

            // Wing 1 spans local X in [-2..0], Z = 0; Wing 2 spans local Z in [0..+2], X = 0.
            var wing1 = new GameObject("CornerWing1Col");
            wing1.transform.SetParent(corner.transform, false);
            wing1.transform.localPosition = new Vector3(-1.0f, 1.40f, 0f);
            var b1 = wing1.AddComponent<BoxCollider>();
            b1.size = new Vector3(2.34f, 3.05f, 0.56f);
            AddNavCarve(wing1, Vector3.zero, new Vector3(2.38f, 3.05f, 0.62f));

            var wing2 = new GameObject("CornerWing2Col");
            wing2.transform.SetParent(corner.transform, false);
            wing2.transform.localPosition = new Vector3(0f, 1.40f, 1.0f);
            var b2 = wing2.AddComponent<BoxCollider>();
            b2.size = new Vector3(0.56f, 3.05f, 2.34f);
            AddNavCarve(wing2, Vector3.zero, new Vector3(0.62f, 3.05f, 2.38f));

            var rot = Quaternion.Euler(0f, yaw, 0f);
            AddFoundationFooting(root, pos + rot * new Vector3(-2f, 0f, 0f), pos, pos.y, 0.66f, footingMat);
            AddFoundationFooting(root, pos, pos + rot * new Vector3(0f, 0f, 2f), pos.y, 0.66f, footingMat);
            return corner;
        }

        static Vector3 GroundAt(float x, float z) => new(x, Front.y, z);

        static GameObject CreateStyledBox(
            Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
            bool withCollider = false, bool carveNav = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!withCollider)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            else if (carveNav)
            {
                AddNavCarve(go, Vector3.zero, Vector3.one);
            }
            return go;
        }

        static void BuildEastServiceDoor(Transform root, float eastX, float southZ, float northZ)
        {
            Material ironMat = LoadPackDMat("25/M_WallPattern_RustedIron.mat");
            Material darkIronMat = LoadPackDMat("24/M_Compound_ChainIron.mat");
            Material concreteMat = LoadPackDMatOr("25/M_WallPattern_Concrete.mat", LoadPackDMat("24/M_Compound_CrackedConcrete.mat"));
            Material doorPlateMat = LoadPackDMatOr("24/M_Compound_GateSteel.mat", ironMat);

            float span = northZ - southZ; // 3.60m (64.00 .. 67.60)
            float midZ = (southZ + northZ) * 0.5f;
            float baseY = Front.y;

            var gateRoot = new GameObject("East service bulkhead and door").transform;
            gateRoot.SetParent(root, false);
            gateRoot.position = new Vector3(eastX, baseY, midZ);

            // Concrete threshold sill & top lintel beam spanning the entire 3.60m opening
            CreateStyledBox(gateRoot, "Service concrete sill", new Vector3(0f, -0.14f, 0f), new Vector3(0.72f, 0.36f, span + 0.08f), concreteMat, true, false);
            CreateStyledBox(gateRoot, "Service concrete lintel", new Vector3(0f, 2.54f, 0f), new Vector3(0.56f, 0.30f, span + 0.14f), concreteMat, true, true);

            // Riveted rusted-iron stationary side bulkheads flanking a distinct 1.56m pedestrian utility doorway
            float doorW = 1.56f;
            float doorH = 2.38f;
            float sideW = (span - doorW) * 0.5f; // 1.02m each side
            float southBulkZ = -(doorW * 0.5f + sideW * 0.5f);
            float northBulkZ = +(doorW * 0.5f + sideW * 0.5f);

            CreateStyledBox(gateRoot, "Bulkhead panel south", new Vector3(0f, 1.20f, southBulkZ), new Vector3(0.28f, 2.40f, sideW + 0.04f), ironMat, true, true);
            CreateStyledBox(gateRoot, "Bulkhead panel north", new Vector3(0f, 1.20f, northBulkZ), new Vector3(0.28f, 2.40f, sideW + 0.04f), ironMat, true, true);

            // Heavy riveted vertical jamb posts & diagonal flange straps on bulkheads
            CreateStyledBox(gateRoot, "Jamb post south", new Vector3(0f, 1.24f, -doorW * 0.5f - 0.05f), new Vector3(0.36f, 2.48f, 0.12f), darkIronMat, false);
            CreateStyledBox(gateRoot, "Jamb post north", new Vector3(0f, 1.24f, +doorW * 0.5f + 0.05f), new Vector3(0.36f, 2.48f, 0.12f), darkIronMat, false);
            CreateStyledBox(gateRoot, "Bulkhead rib south low", new Vector3(-0.15f, 0.72f, southBulkZ), new Vector3(0.05f, 0.08f, sideW - 0.08f), darkIronMat, false);
            CreateStyledBox(gateRoot, "Bulkhead rib south high", new Vector3(-0.15f, 1.88f, southBulkZ), new Vector3(0.05f, 0.08f, sideW - 0.08f), darkIronMat, false);
            CreateStyledBox(gateRoot, "Bulkhead rib north low", new Vector3(-0.15f, 0.72f, northBulkZ), new Vector3(0.05f, 0.08f, sideW - 0.08f), darkIronMat, false);
            CreateStyledBox(gateRoot, "Bulkhead rib north high", new Vector3(-0.15f, 1.88f, northBulkZ), new Vector3(0.05f, 0.08f, sideW - 0.08f), darkIronMat, false);

            // Unstretched stationary placard mounted cleanly on the south bulkhead facing into the yard (-X)
            RoadBackRoadWorks.Placard(
                gateRoot,
                "RUNOFF ACCESS   /   LIFT LATCH",
                new Vector3(eastX - 0.19f, baseY + 1.48f, midZ + southBulkZ),
                0.96f,
                90f);

            // Hinged rusted steel utility service door (hinged on south jamb, swings cleanly outward toward runoff!)
            var hingePivot = new GameObject("Service door hinge pivot").transform;
            hingePivot.SetParent(gateRoot, false);
            hingePivot.localPosition = new Vector3(0.04f, 0f, -doorW * 0.5f);

            var doorLeaf = new GameObject("Service iron door leaf");
            doorLeaf.transform.SetParent(hingePivot, false);
            doorLeaf.transform.localPosition = new Vector3(-0.04f, doorH * 0.5f, doorW * 0.5f);

            // Door steel skin + structural frame rails + crossbar + lift-latch hardware (NO "DO NOT ENTER" signs!)
            CreateStyledBox(doorLeaf.transform, "Door steel skin", Vector3.zero, new Vector3(0.08f, doorH - 0.04f, doorW - 0.04f), doorPlateMat, false);
            CreateStyledBox(doorLeaf.transform, "Door stile hinge", new Vector3(0f, 0f, -doorW * 0.5f + 0.055f), new Vector3(0.13f, doorH, 0.09f), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Door stile latch", new Vector3(0f, 0f, +doorW * 0.5f - 0.055f), new Vector3(0.13f, doorH, 0.09f), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Door rail top", new Vector3(0f, +doorH * 0.5f - 0.055f, 0f), new Vector3(0.13f, 0.09f, doorW), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Door rail mid", new Vector3(0f, -0.06f, 0f), new Vector3(0.13f, 0.10f, doorW - 0.06f), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Door rail bottom", new Vector3(0f, -doorH * 0.5f + 0.055f, 0f), new Vector3(0.13f, 0.09f, doorW), darkIronMat, false);

            // Horizontal sliding lift-latch bar + keeper bracket on the inside (-X) face
            CreateStyledBox(doorLeaf.transform, "Inside lift latch bar", new Vector3(-0.09f, -0.04f, doorW * 0.25f), new Vector3(0.05f, 0.06f, 0.58f), ironMat, false);
            CreateStyledBox(doorLeaf.transform, "Inside latch grip", new Vector3(-0.13f, 0.02f, doorW * 0.06f), new Vector3(0.04f, 0.14f, 0.05f), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Outside pull handle", new Vector3(+0.09f, -0.04f, doorW * 0.34f), new Vector3(0.04f, 0.22f, 0.04f), darkIronMat, false);

            // Hinge barrels
            CreateStyledBox(doorLeaf.transform, "Hinge barrel low", new Vector3(0.05f, -0.78f, -doorW * 0.5f + 0.01f), new Vector3(0.07f, 0.18f, 0.07f), darkIronMat, false);
            CreateStyledBox(doorLeaf.transform, "Hinge barrel high", new Vector3(0.05f, +0.78f, -doorW * 0.5f + 0.01f), new Vector3(0.07f, 0.18f, 0.07f), darkIronMat, false);

            // Solid door collider + NavMeshObstacle (disabled cleanly when swung open)
            var doorCol = doorLeaf.AddComponent<BoxCollider>();
            doorCol.size = new Vector3(0.28f, doorH, doorW);
            AddNavCarve(doorLeaf, Vector3.zero, new Vector3(0.32f, doorH, doorW));
            Action(doorLeaf, YardAction.Exit, hingePivot);
        }

        static void BuildCantileveredTopLanding(Transform root, GameObject front, float lx, float topY)
        {
            Material concreteMat = LoadPackDMatOr("24/M_Compound_CrackedConcrete.mat", LoadPackDMat("25/M_WallPattern_Concrete.mat"));
            var topLanding = new GameObject("Top cantilevered ladder landing").transform;
            topLanding.SetParent(root, false);
            topLanding.position = new Vector3(lx, topY, Front.z + 0.22f);

            // Hide the buried ground-level corbel inside Asset 24 and clone both slab + angled corbel to the top inside face!
            var groundCorbel = Part(front, "Compound_Ladder_Landing_Corbel");
            var groundSlab = Part(front, "Compound_Ladder_Landing");
            if (groundCorbel)
            {
                foreach (var r in groundCorbel.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }

            bool clonedFromAsset = false;
            if (groundSlab && groundCorbel)
            {
                var slabMf = groundSlab.GetComponentInChildren<MeshFilter>(true);
                var corbelMf = groundCorbel.GetComponentInChildren<MeshFilter>(true);
                if (slabMf && slabMf.sharedMesh && corbelMf && corbelMf.sharedMesh)
                {
                    var slabGo = new GameObject("Top landing concrete slab");
                    slabGo.transform.SetParent(topLanding, false);
                    slabGo.AddComponent<MeshFilter>().sharedMesh = slabMf.sharedMesh;
                    var slabMr = slabGo.AddComponent<MeshRenderer>();
                    slabMr.sharedMaterial = concreteMat;
                    // Rotate 180 deg around Y so the slab projects into the yard (+Z) flush with the inside wall face
                    slabGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    var sb = slabMr.bounds;
                    slabGo.transform.position += new Vector3(lx - sb.center.x, topY - sb.max.y, (Front.z + 0.18f) - sb.min.z);

                    var corbelGo = new GameObject("Top landing concrete corbel");
                    corbelGo.transform.SetParent(topLanding, false);
                    corbelGo.AddComponent<MeshFilter>().sharedMesh = corbelMf.sharedMesh;
                    var corbelMr = corbelGo.AddComponent<MeshRenderer>();
                    corbelMr.sharedMaterial = concreteMat;
                    corbelGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    var cb = corbelMr.bounds;
                    corbelGo.transform.position += new Vector3(lx - cb.center.x, (topY - 0.15f) - cb.max.y, (Front.z + 0.20f) - cb.min.z);
                    clonedFromAsset = true;
                }
            }

            if (!clonedFromAsset)
            {
                CreateStyledBox(topLanding, "Top landing concrete slab", new Vector3(0f, -0.09f, 0.42f), new Vector3(1.38f, 0.18f, 0.90f), concreteMat, false);
                CreateStyledBox(topLanding, "Top landing concrete corbel", new Vector3(0f, -0.34f, 0.24f), new Vector3(1.18f, 0.34f, 0.54f), concreteMat, false);
            }

            // Walkable landing footing collider flush with visible slab top (spanning wall coping + cantilevered slab)
            Box(root, "Ladder crest footing", new Vector3(lx, topY - 0.10f, Front.z + 0.36f), new Vector3(1.38f, 0.20f, 1.32f), false, false);
        }

        static void BuildCollapsedRunoffBank(Transform root, Material footingMat)
        {
            var bankRoot = new GameObject("Collapsed runoff bank and headwall").transform;
            bankRoot.SetParent(root, false);

            // Photorealistic collapsed mossy boulder rockslide closing the stepping-stone channel (NO flat cubes!).
            // Single compact `boulder_01` scans keep all rock geometry strictly inside X=[61.2..63.8], Z=[63.8..68.1],
            // with top height capped around Y=4.18 (unjumpable vs 0.45m jump, yet below eye sightline Y=4.88!).
            (Vector3 pos, float yaw, float scale)[] boulders =
            {
                (new Vector3(61.9f, 2.30f, 64.25f), 25f, 1.75f),
                (new Vector3(63.1f, 2.28f, 64.55f), 140f, 1.68f),
                (new Vector3(62.4f, 2.35f, 65.45f), 78f, 1.82f),
                (new Vector3(61.6f, 2.25f, 66.20f), 210f, 1.65f),
                (new Vector3(63.2f, 2.28f, 66.35f), 315f, 1.72f),
                (new Vector3(62.3f, 2.35f, 67.25f), 118f, 1.78f),
                (new Vector3(61.5f, 2.30f, 67.80f), 45f, 1.48f),
                (new Vector3(63.3f, 2.32f, 67.75f), 255f, 1.52f),
                // Culvert west mouth framing boulders (strictly outside Z=68.50..70.10 bore & east of compound wall!)
                (new Vector3(59.8f, 2.60f, 67.55f), 18f, 1.32f),
                (new Vector3(59.8f, 2.65f, 71.15f), 135f, 1.38f),
                // Culvert east mouth framing boulder (leaving ample room to stand at X=66..68!)
                (new Vector3(65.8f, 2.65f, 71.20f), 85f, 1.35f),
            };
            int idx = 0;
            foreach (var b in boulders)
            {
                RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "CollapsedBankBoulder_" + (++idx), b.pos, b.yaw, b.scale, bankRoot, false);
            }

            // Solid anti-bypass collider + NavMesh carve across collapsed bank (capped at Y = 4.28 to preserve eye sightline!)
            Box(bankRoot, "Collapsed bank blocker", new Vector3(62.45f, 3.25f, 65.95f), new Vector3(2.45f, 2.05f, 4.75f), false, true);

            // Natural fallen boulders sealing both flanks of the Fallen Tree obstacle (X < 41 and X > 49.5 at Z = 43)
            var treeBlockerRoot = new GameObject("Fallen tree bypass seals").transform;
            treeBlockerRoot.SetParent(root, false);
            Box(treeBlockerRoot, "TreeFunnelEastExt", new Vector3(55.5f, 3.4f, 43.2f), new Vector3(13.0f, 3.8f, 2.4f), false, true);
            Box(treeBlockerRoot, "TreeFunnelWestExt", new Vector3(36.5f, 3.4f, 43.0f), new Vector3(9.5f, 3.8f, 2.4f), false, true);
            (Vector3 pos, float yaw, float scale)[] treeRocks =
            {
                (new Vector3(51.4f, SampleGround(51.4f, 43.2f) - 0.18f, 43.2f), 40f, 2.65f),
                (new Vector3(54.2f, SampleGround(54.2f, 43.2f) - 0.18f, 43.3f), 145f, 2.85f),
                (new Vector3(57.2f, SampleGround(57.2f, 43.4f) - 0.18f, 43.4f), 255f, 3.05f),
                (new Vector3(39.4f, SampleGround(39.4f, 43.0f) - 0.18f, 43.0f), 85f, 2.75f),
                (new Vector3(36.8f, SampleGround(36.8f, 43.1f) - 0.18f, 43.1f), 195f, 2.70f),
            };
            int ti = 0;
            foreach (var tr in treeRocks)
            {
                RoadBackAssetPipeline.SpawnPolyHavenModel("boulder_01", "FallenTreeFlankBoulder_" + (++ti), tr.pos, tr.yaw, tr.scale, treeBlockerRoot, false);
            }
        }

        static bool IsInClearZone(Vector3 p)
        {
            // Compound interior + 1.6m wall clearance
            if (p.x >= 38.6f && p.x <= 59.2f && p.z >= 52.4f && p.z <= 71.2f) return true;
            // Front gate & recessed ladder alcove (clears Spruce 7 at (49.2, 52.49)!)
            if (p.x >= 45.2f && p.x <= 53.6f && p.z >= 49.4f && p.z <= 54.4f) return true;
            // East runoff approach & culvert embankment corridor
            if (p.x >= 57.4f && p.x <= 64.5f && p.z >= 52.4f && p.z <= 85.0f) return true;
            return false;
        }

        static void ClearCollidingVegetation()
        {
            string[] vegParents =
            {
                "Canopy",
                "Understorey and fixtures",
                "UndergrowthBushes",
                "FernsAndGrass",
                "Fern and sedge banks"
            };
            int disabledVeg = 0;
            foreach (string parentName in vegParents)
            {
                var parentGo = GameObject.Find(parentName);
                if (!parentGo) continue;
                foreach (Transform child in parentGo.transform)
                {
                    if (!child.gameObject.activeSelf) continue;
                    // Never disable non-vegetation gameplay landmarks or lights
                    if (child.GetComponentInChildren<Light>(true) || child.GetComponentInChildren<RoadBackInteractable>(true))
                        continue;
                    if (IsInClearZone(child.position))
                    {
                        child.gameObject.SetActive(false);
                        EditorUtility.SetDirty(child.gameObject);
                        disabledVeg++;
                    }
                }
            }

            int removedTerrainTrees = 0;
            if (ground && ground.terrainData)
            {
                var td = ground.terrainData;
                var origin = ground.transform.position;
                var before = td.treeInstances;
                var kept = before.Where(ti =>
                {
                    var w = origin + Vector3.Scale(ti.position, td.size);
                    return !IsInClearZone(w);
                }).ToArray();
                removedTerrainTrees = before.Length - kept.Length;
                if (removedTerrainTrees > 0)
                {
                    td.SetTreeInstances(kept, false);
                    EditorUtility.SetDirty(td);
                    ground.Flush();
                }
            }

            // Disable any legacy PhotogrammetryBoulders sitting inside the enclosed brick compound yard
            var boulderParent = GameObject.Find("PhotogrammetryBoulders");
            if (boulderParent)
            {
                foreach (Transform b in boulderParent.transform)
                {
                    if (!b.gameObject.activeSelf) continue;
                    var rs = b.GetComponentsInChildren<Renderer>(true);
                    bool insideYard = false;
                    foreach (var r in rs)
                    {
                        var c = r.bounds.center;
                        if (c.x >= 40.3f && c.x <= 57.5f && c.z >= 54.1f && c.z <= 69.5f) { insideYard = true; break; }
                    }
                    if (insideYard)
                    {
                        b.gameObject.SetActive(false);
                        EditorUtility.SetDirty(b.gameObject);
                    }
                }
            }

            // Trim RoadBackGrassField out of the gravel compound yard, front gate apron, ladder alcove, and wooden lookout deck
            var grassField = Object.FindAnyObjectByType<RoadBackGrassField>();
            if (grassField)
            {
                grassField.RefitGround(
                    v =>
                    {
                        // Keep grass outside compound yard interior
                        if (v.x >= 40.3f && v.x <= 57.5f && v.z >= 54.1f && v.z <= 69.5f) return false;
                        // Keep worn dirt apron in front of main gate & inside ladder alcove clear of tall grass
                        if (v.x >= 44.6f && v.x <= 51.8f && v.z >= 49.0f && v.z <= 54.3f) return false;
                        // Keep grass from poking through the wooden Ravine Lookout floorboards!
                        if (v.x >= 69.7f && v.x <= 76.4f && v.z >= 65.1f && v.z <= 70.9f) return false;
                        return true;
                    },
                    v => v.y);
                EditorUtility.SetDirty(grassField);
            }
            Debug.Log($"[Road Back Pack D] Cleared {disabledVeg} scene vegetation props and {removedTerrainTrees} terrain trees from compound/alcove/culvert zones.");
        }

        static void ClearStaleYardProps(Transform[] scene)
        {
            foreach (var t in scene)
            {
                if (!t) continue;
                string n = t.name;

                // Stale graybox walls, invisible CampSafeCoverWall, burn barrel clipping bench, duplicate workbench, stepping stones
                if (n.StartsWith("RunoffRock") ||
                    n.StartsWith("CampWall") ||
                    n == "CampFenceCollider" ||
                    n.StartsWith("CampChainlink") ||
                    n == "CampSafeCoverWall" ||
                    n == "Camp_Burn_Barrel" ||
                    n == "West camp workbench")
                {
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                    continue;
                }

                // Stale modular chainlink fences inside the east compound interior
                if (n.StartsWith("modular_chainlink_fence", StringComparison.OrdinalIgnoreCase) &&
                    t.position.x > 52f && t.position.x < 59f && t.position.z > 53f && t.position.z < 66f)
                {
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                    continue;
                }

                // All 3 stepping-stone Poly Haven rock parents in runoff (child renderer is named "Mesh"!)
                if (n.IndexOf("rock_moss_set_02", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    t.position.x > 59.5f && t.position.x < 66.0f && t.position.z > 64.5f && t.position.z < 68.5f)
                {
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                    continue;
                }

                // Stale creosote fence parents inside the brick compound
                if (n.StartsWith("Fence_Creosote", StringComparison.OrdinalIgnoreCase) &&
                    t.position.x > 38f && t.position.x < 58.5f && t.position.z > 52.5f && t.position.z < 71f)
                {
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                    continue;
                }

                // Nudge wheelbarrow & jerrycan clear of the ladder landing / maintenance bench approach
                if (n == "Camp_Rusted_Wheelbarrow")
                {
                    t.position = new Vector3(53.4f, 3.0f, 56.4f);
                    EditorUtility.SetDirty(t);
                }
                else if (n == "Camp_Jerrycan")
                {
                    t.position = new Vector3(52.8f, 3.0f, 57.6f);
                    EditorUtility.SetDirty(t);
                }
            }
        }

        static void ConfigureShelterLighting(Transform root, float lx)
        {
            // 1. Maintenance bench task light (soft shadows so it stays inside the yard)
            var benchLight = new GameObject("Maintenance bench task light").AddComponent<Light>();
            benchLight.transform.SetParent(root, false);
            benchLight.transform.position = new Vector3(lx, 4.45f, 57.10f);
            benchLight.type = LightType.Point;
            benchLight.range = 5.4f;
            benchLight.intensity = 2.2f;
            benchLight.color = new Color(1f, 0.72f, 0.42f);
            benchLight.shadows = LightShadows.Soft;
            benchLight.shadowStrength = 0.85f;
            benchLight.shadowBias = 0.04f;
            benchLight.shadowNormalBias = 0.25f;

            // 2. Ravine Lookout warm oil-lamp fill (previously had ZERO lights!)
            var lookoutLight = new GameObject("LookoutOilLampLight").AddComponent<Light>();
            lookoutLight.transform.SetParent(root, false);
            lookoutLight.transform.position = new Vector3(75.50f, 5.28f, 66.35f);
            lookoutLight.type = LightType.Point;
            lookoutLight.range = 6.2f;
            lookoutLight.intensity = 1.95f;
            lookoutLight.color = new Color(1f, 0.68f, 0.34f);
            lookoutLight.shadows = LightShadows.Soft;
            lookoutLight.shadowStrength = 0.80f;
            lookoutLight.shadowBias = 0.04f;

            // 3. Tighten CampLight inside the timber shelter with soft shadows (no bleed through brick walls)
            var campLightGo = GameObject.Find("CampLight");
            if (campLightGo && campLightGo.TryGetComponent<Light>(out var campLight))
            {
                campLight.transform.position = new Vector3(47.0f, 4.95f, 62.6f);
                campLight.range = 10.5f;
                campLight.intensity = 3.2f;
                campLight.shadows = LightShadows.Soft;
                campLight.shadowStrength = 0.85f;
                EditorUtility.SetDirty(campLight);
                EditorUtility.SetDirty(campLight.transform);
            }

            // 4. Frame far culvert mouth clearly
            var tubeLightGo = GameObject.Find("TubeExitLight");
            if (tubeLightGo && tubeLightGo.TryGetComponent<Light>(out var tubeLight))
            {
                tubeLight.transform.position = new Vector3(66.15f, 3.95f, 69.3f);
                tubeLight.color = new Color(0.66f, 0.86f, 0.96f);
                tubeLight.range = 6.5f;
                tubeLight.intensity = 2.4f;
                tubeLight.shadows = LightShadows.Soft;
                EditorUtility.SetDirty(tubeLight);
                EditorUtility.SetDirty(tubeLight.transform);
            }

            // 5. Fix orphaned DescentLampLight_1 baked spill (was 15.5m away from DescentLampLight_1!)
            var lamp1 = GameObject.Find("DescentLampLight_1");
            var spill1 = GameObject.Find("DescentLampLight_1 baked spill");
            if (lamp1 && spill1)
            {
                spill1.transform.position = lamp1.transform.position;
                EditorUtility.SetDirty(spill1.transform);
            }
        }

        static void ConfigureRunoffAndGlimpse()
        {
            // Safe respawn right on flat dry RunoffWestApproach pad in front of culvert mouth (clear of all walls!)
            var runoffHazardGo = GameObject.Find("RunoffWaterHazard");
            if (runoffHazardGo && runoffHazardGo.TryGetComponent<RunoffHazardTrigger>(out var hazard))
            {
                var so = new SerializedObject(hazard);
                var posProp = so.FindProperty("dryReturnPosition");
                var yawProp = so.FindProperty("dryReturnYaw");
                if (posProp != null) posProp.vector3Value = new Vector3(58.4f, 3.02f, 68.8f);
                if (yawProp != null) yawProp.floatValue = 90f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hazard);
            }

            // Reposition CampExitTrigger just outside the East Service Door and frame DistantStalkerGlimpse
            // cleanly over the waist-high collapsed runoff bank so sightline is 100% unobstructed!
            var exitTrig = GameObject.Find("CampExitTrigger");
            if (exitTrig)
            {
                exitTrig.transform.position = new Vector3(58.6f, 4.0f, 66.2f);
                if (exitTrig.TryGetComponent<BoxCollider>(out var bc))
                {
                    bc.size = new Vector3(2.0f, 2.6f, 5.2f);
                    EditorUtility.SetDirty(bc);
                }
                EditorUtility.SetDirty(exitTrig.transform);
            }

            var glimpse = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .FirstOrDefault(t => t.name == "DistantStalkerGlimpse");
            if (glimpse)
            {
                float gx = 69.5f, gz = 63.5f;
                float gy = SampleGround(gx, gz);
                glimpse.position = new Vector3(gx, gy, gz);
                glimpse.rotation = Quaternion.Euler(0f, -72f, 0f);
                EditorUtility.SetDirty(glimpse);
            }
        }

        static void ApplyDepthTestedWorldTextMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Road Back/World Text Depth");
            if (!shader) return;
            var cache = new System.Collections.Generic.Dictionary<Texture, Material>();
            string dir = "Assets/_Project/Features/RoadBack/Materials";
            int count = 0;
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            {
                var mr = tm.GetComponent<MeshRenderer>();
                if (!mr) continue;
                Texture fontTex = tm.font && tm.font.material ? tm.font.material.mainTexture
                    : (mr.sharedMaterial ? mr.sharedMaterial.mainTexture : null);
                if (!fontTex) continue;
                if (!cache.TryGetValue(fontTex, out var depthMat))
                {
                    string matPath = dir + "/M_RB_WorldTextDepth_" + count + ".mat";
                    depthMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (!depthMat)
                    {
                        depthMat = new Material(shader);
                        AssetDatabase.CreateAsset(depthMat, matPath);
                    }
                    depthMat.shader = shader;
                    depthMat.SetTexture("_MainTex", fontTex);
                    depthMat.SetColor("_Color", Color.white);
                    EditorUtility.SetDirty(depthMat);
                    cache[fontTex] = depthMat;
                    count++;
                }
                mr.sharedMaterial = depthMat;
                EditorUtility.SetDirty(mr);
            }
        }

        [MenuItem("Tools/FWF/RoadBack/Install Pack D in Road Back")]
        public static void Install()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before installing Pack D.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != RoadBackGrayboxBuilder.ScenePath)
            {
                if (scene.isDirty) throw new InvalidOperationException("Save the open scene first.");
                scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            }
            RoadBackBlenderAssetImporter.PrepareAll();
            Assemble();
            RebuildNavMeshes();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the forestry yard.");
            AssetDatabase.SaveAssets();
        }

        static void MarkNavModifier(GameObject go, bool ignoreFromBuild, int area = 1)
        {
            var mod = go.GetComponent<NavMeshModifier>();
            if (!mod) mod = go.AddComponent<NavMeshModifier>();
            mod.applyToChildren = true;
            mod.ignoreFromBuild = ignoreFromBuild;
            mod.overrideArea = !ignoreFromBuild;
            mod.area = area;
            EditorUtility.SetDirty(mod);
        }

        static void ConfigureEnvironmentNavModifiers()
        {
            var env = GameObject.Find("Environment");
            if (!env) return;
            var walkRoot = env.transform.Find("NavWalkable");

            foreach (var col in env.GetComponentsInChildren<Collider>(true))
            {
                if (!col || col.isTrigger || col is TerrainCollider) continue;
                if (walkRoot && (col.transform == walkRoot || col.transform.IsChildOf(walkRoot))) continue;

                string n = col.name;
                bool isOverhead =
                    n.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n == "BridgeFarBankLowCover" ||
                    n == "FallenTreeUpperTrunkCol" ||
                    n == "Culvert roof anti-bypass" ||
                    n.StartsWith("Landmark", StringComparison.OrdinalIgnoreCase) ||
                    n == "CampClueBoard" ||
                    n == "MaintenanceTagCard" ||
                    n == "TubeExitScratchedArrow";

                // Overhead geometry is ignored so roofs never bake cyan islands in the sky or block interiors;
                // ground-level walls, invisible boundary banks, tanks, and water are marked Not Walkable (area = 1)
                // so they carve holes in terrain/pads without creating walkable surfaces on top!
                MarkNavModifier(col.gameObject, ignoreFromBuild: isOverhead, area: 1);
            }

            // Ensure Yard/Perimeter walls in Pack D group also cleanly carve without walkable tops
            var packDRoot = GameObject.Find(Group);
            if (packDRoot)
            {
                foreach (var mod in packDRoot.GetComponentsInChildren<NavMeshModifier>(true))
                    Object.DestroyImmediate(mod);
            }
        }

        [InitializeOnLoadMethod]
        static void HideDefaultNavMeshOverlayOnEditorStart()
        {
            if (SessionState.GetBool("FWF_RoadBack_NavMeshHiddenOnce", false)) return;
            SessionState.SetBool("FWF_RoadBack_NavMeshHiddenOnce", true);
            EditorApplication.delayCall += DisableNavMeshSceneGizmoOverlay;
        }

        public static void DisableNavMeshSceneGizmoOverlay()
        {
            // Turn off Unity AI Navigation's bright cyan NavMesh Scene-view visualization by default
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var visType = asm.GetType("UnityEditor.AI.NavMeshVisualizationSettings");
                var showProp = visType?.GetProperty("showNavMesh",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (showProp != null)
                {
                    showProp.SetValue(null, false);
                    break;
                }
            }

            var au = typeof(Editor).Assembly.GetType("UnityEditor.AnnotationUtility");
            var setGizmo = au?.GetMethod("SetGizmoEnabled",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (setGizmo != null)
            {
                // classID 114 (MonoBehaviour): keep Scene view clean of cyan NavMesh slabs & modifier cone clutter
                setGizmo.Invoke(null, new object[] { 114, "NavMeshSurface", 0, false });
                setGizmo.Invoke(null, new object[] { 114, "NavMeshModifier", 0, false });
            }
            SceneView.RepaintAll();
        }

        static void RebuildNavMeshes()
        {
            ConfigureEnvironmentNavModifiers();
            Physics.SyncTransforms();
            const string navDir = "Assets/_Project/Scenes/RoadBack_Graybox";
            if (!AssetDatabase.IsValidFolder(navDir))
                AssetDatabase.CreateFolder("Assets/_Project/Scenes", "RoadBack_Graybox");

            var surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude);
            foreach (var s in surfaces)
            {
                s.RemoveData();
                s.navMeshData = null;
                s.BuildNavMesh();
                var built = s.navMeshData;
                if (built != null)
                {
                    string assetPath = navDir + "/NavMesh-" + s.name + ".asset";
                    if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null)
                        AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(built, assetPath);
                    AssetDatabase.SaveAssets();
                    s.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath);
                    s.AddData();
                }
                EditorUtility.SetDirty(s);
            }

            // Defer Stalker NavMeshAgent activation until StalkerController.Start() (after NavMeshSurface.OnEnable registers NavMeshData).
            foreach (var stalker in Object.FindObjectsByType<StalkerController>(FindObjectsInactive.Include))
            {
                var agent = stalker.GetComponent<NavMeshAgent>();
                if (agent && agent.enabled)
                {
                    agent.enabled = false;
                    EditorUtility.SetDirty(agent);
                }
            }

            DisableNavMeshSceneGizmoOverlay();
            Debug.Log($"[Road Back Pack D] Rebuilt and persisted {surfaces.Length} NavMeshSurface asset(s).");
        }

        internal static void Assemble()
        {
            var old = GameObject.Find(Group);
            if (old) Object.DestroyImmediate(old);

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var camera = player.GetComponentInChildren<Camera>();
            foreach (var child in camera.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "Held inspection torch" || t.name == "Held forestry handset")
                .ToArray())
            {
                Object.DestroyImmediate(child.gameObject);
            }

            var root = new GameObject(Group).transform;
            ground = Object.FindAnyObjectByType<Terrain>();
            Material concreteMat = LoadPackDMatOr("25/M_WallPattern_Concrete.mat", LoadPackDMat("24/M_Compound_CrackedConcrete.mat"));

            var sceneTransforms = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .ToArray();
            ClearStaleYardProps(sceneTransforms);
            ClearCollidingVegetation();

            // --- 1. FRONT UNIFIED BRICK WALL, LOCKED GATE & BLIND-CORNER LADDER ---
            var front = Model("24_Compound_Brick_Wall_Gate_Ladder", root, Front, 0f);
            var ladder = Part(front, "Compound_Ladder");
            var lockPart = Part(front, "Compound_Gate_Padlock");
            if (BoundsOf(ladder).center.z > Front.z) front.transform.Rotate(0f, 180f, 0f);

            float side = Mathf.Sign(BoundsOf(ladder).center.x - Front.x);
            float west = Front.x - 6.76f;  // 40.24 — snaps directly to Asset 24's built-in far-left corner pier!
            float right = Front.x + 4.62f; // 51.62 — Asset 24's built-in right blind-corner return wall
            float east = right + 6.00f;    // 57.62 — exact 4.00m wall + 2.00m SE corner pier!
            float north = 69.60f;          // exact 3 x 4.00m west wall + 2.00m NW corner pier!

            // Front gate & masonry colliders + NavMesh carving
            Box(root, "Gate and masonry collision", GroundAt((west + right) * 0.5f, Front.z) + Vector3.up * 1.40f, new Vector3(right - west, 3.15f, 0.48f));
            Box(root, "Far-left north return collision", GroundAt(west, Front.z + 0.85f) + Vector3.up * 1.40f, new Vector3(0.50f, 3.10f, 1.75f));
            Box(root, "Blind masonry return", GroundAt(right, Front.z - 1.18f) + Vector3.up * 1.40f, new Vector3(0.48f, 3.10f, 2.38f));

            var lockBounds = BoundsOf(lockPart);
            Action(Box(root, "Padlock interaction", lockBounds.center + Vector3.back * 0.16f, new Vector3(2.95f, 2.15f, 0.58f), true, false), YardAction.Gate, lockPart);

            // Concrete gate threshold sill
            var footing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            footing.name = "Concrete gate sill";
            footing.transform.SetParent(root, true);
            footing.transform.position = GroundAt((west + right) * 0.5f, Front.z) - Vector3.up * 0.22f;
            footing.transform.localScale = new Vector3(right - west, 0.46f, 1.10f);
            if (concreteMat) footing.GetComponent<MeshRenderer>().sharedMaterial = concreteMat;

            // Blind corner screen wall (extends to X = 48.55 so ladder at 50.32 is 100% hidden from main gate while leaving 2.55m walk-in!)
            PlaceStraightWall(root, GroundAt(Front.x + side * 1.55f, 51.45f), GroundAt(right + 0.18f, 51.45f), 2, concreteMat, flip180: false, hideVines: false);

            // --- 2. CONTINUOUS UNSTRETCHED BRICK PERIMETER + GENUINE 90-DEG CORNER PIERS ---
            // SE Front link (exact 4.00m unstretched!) + SE 90-deg corner pier
            PlaceStraightWall(root, GroundAt(right, Front.z), GroundAt(east - 2.0f, Front.z), 1, concreteMat, flip180: false, hideVines: false);
            PlaceCornerPier(root, GroundAt(east, Front.z), 0f, concreteMat);

            // West Wall (exact 3 x 4.00m unstretched, meeting Asset 24's north stub at 55.70 & NW corner at 67.60!)
            PlaceWallRun(root, GroundAt(west, 55.60f), GroundAt(west, north - 2.0f), concreteMat, seedOffset: 0, lateralNudgeFirst: -0.006f);
            PlaceCornerPier(root, GroundAt(west, north), 180f, concreteMat);

            // North Wall (3 uniform spans between NW corner 42.24 & NE corner 55.62, scale.y = 1.0!)
            PlaceWallRun(root, GroundAt(west + 2.0f, north), GroundAt(east - 2.0f, north), concreteMat, seedOffset: 2);
            PlaceCornerPier(root, GroundAt(east, north), 270f, concreteMat);

            // East Wall south of service opening (exact 2 x 4.00m unstretched: Z = 56.00 .. 64.00!)
            PlaceWallRun(root, GroundAt(east, Front.z + 2.0f), GroundAt(east, 64.00f), concreteMat, seedOffset: 1);

            // Distinct weathered steel East Service Bulkhead & Hinged Iron Door (Z = 64.00 .. 67.60)
            BuildEastServiceDoor(root, east, 64.00f, north - 2.0f);

            // --- 3. LADDER, VISIBLE CANTILEVERED TOP CONCRETE LANDING & CORBEL ---
            var lb = BoundsOf(ladder);
            float lx = lb.center.x;
            float topY = Front.y + 3.04f;
            var mount = new Vector3(lx, Front.y + 0.05f, Front.z - 0.67f);
            var crest = new Vector3(lx, topY + 0.06f, mount.z);
            var top = new Vector3(lx, topY + 0.04f, Front.z + 0.36f);
            BuildCantileveredTopLanding(root, front, lx, topY);
            var climb = Box(root, "Maintenance ladder rungs", mount + Vector3.up * 1.35f, new Vector3(0.90f, 2.85f, 0.60f), true, false);
            climb.AddComponent<RoadBackYardInteraction>().Configure(YardAction.Ladder, null, mount, crest, top);

            // --- 4. MAINTENANCE BENCH & WALKIE ON RESERVED RIGHT SHELF ABOVE EMPTY BATTERY BAY ---
            var bench = Model("23_Battery_Bay_And_Maintenance_Bench", root, new Vector3(lx, 3.00f, 57.60f), 0f);
            if (BoundsOf(Part(bench, "BatteryBay_Tray")).center.z > bench.transform.position.z)
                bench.transform.Rotate(0f, 180f, 0f);
            var frameBounds = BoundsOf(Part(bench, "Maintenance_Bench_Frame"));
            bench.transform.position += Vector3.up * (3.00f - frameBounds.min.y);

            // Solid rear bench collision leaving front shelf unobstructed for targeting the flashing handset
            Box(root, "Workbench frame collision", new Vector3(lx, 3.42f, 57.76f), new Vector3(1.52f, 0.84f, 0.34f), false, true);

            // Place walkie on the RESERVED RIGHT SHELF directly above BatteryBay_Tray, beside BenchProp_TapeRoll!
            var trayBounds = BoundsOf(Part(bench, "BatteryBay_Tray"));
            float traySide = Mathf.Sign(trayBounds.center.x - lx);
            float shelfX = lx + traySide * 0.19f;
            // On the worktop, at the front edge: on the shelf below it was in shadow and hard to aim at.
            float shelfTopY = 3.00f + 0.84f;
            var radio = Model("22_Handheld_Walkie_Talkie", root, new Vector3(shelfX, shelfTopY, 57.38f), 0f);
            // Face the glowing amber Receive LED directly south (-Z) toward the approaching player
            var shelfLedPart = Part(radio, "Walkie_Receive_LED");
            if (shelfLedPart && BoundsOf(shelfLedPart).center.z > radio.transform.position.z)
                radio.transform.Rotate(0f, 180f, 0f);
            var rb = BoundsOf(radio.transform);
            radio.transform.position += Vector3.up * (shelfTopY - rb.min.y);
            if (shelfLedPart)
            {
                var ledHalo = new GameObject("ShelfWalkieLedHalo").AddComponent<Light>();
                ledHalo.transform.SetParent(radio.transform, false);
                ledHalo.transform.position = BoundsOf(shelfLedPart).center + Vector3.back * 0.025f;
                ledHalo.type = LightType.Point;
                ledHalo.range = 0.65f;
                ledHalo.intensity = 0.34f;
                ledHalo.color = new Color(1f, 0.48f, 0.06f);
                ledHalo.shadows = LightShadows.None;
            }
            var pickup = radio.AddComponent<BoxCollider>();
            pickup.center = new Vector3(0f, 0.10f, -0.04f);
            pickup.size = new Vector3(0.34f, 0.44f, 0.42f);
            pickup.isTrigger = true;
            Action(radio, YardAction.Handset);

            // --- 5. HELD TORCH & HANDSET VIEWMODELS + ZERO SELF-SHADOW FLASHLIGHT ---
            var torch = Model("21_Inspection_Torch", camera.transform, Vector3.zero, 0f);
            var held = Model("22_Handheld_Walkie_Talkie", camera.transform, Vector3.zero, 0f);
            torch.name = "Held inspection torch";
            held.name = "Held forestry handset";
            var lens = PlaceHeldTorch(torch.transform);
            held.transform.SetLocalPositionAndRotation(RoadBackRadioPass.HeldPosition, Quaternion.identity);
            if (held.transform.InverseTransformPoint(BoundsOf(Part(held, "Walkie_Receive_LED")).center).z > 0f)
                held.transform.Rotate(0f, 180f, 0f);
            held.transform.localRotation = RoadBackRadioPass.HeldRotation * held.transform.localRotation;

            // Disable shadow casting on held FPS viewmodels so PlayerFlashlight NEVER self-shadows the beam!
            foreach (var r in torch.GetComponentsInChildren<Renderer>(true).Concat(held.GetComponentsInChildren<Renderer>(true)))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }

            var beamGo = GameObject.Find("PlayerFlashlight");
            var beam = beamGo.GetComponent<Light>();
            // Rest at the collar for the axe. The field kit moves the beam to the torch lens when held.
            beam.transform.SetParent(camera.transform, false);
            beam.transform.SetLocalPositionAndRotation(new Vector3(0.14f, -0.13f, 0.52f), Quaternion.Euler(0.4f, -0.8f, 0f));
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = 0.10f;
            EditorUtility.SetDirty(beam);
            EditorUtility.SetDirty(beam.transform);

            var kit = player.GetComponent<RoadBackFieldKit>();
            if (!kit) kit = player.gameObject.AddComponent<RoadBackFieldKit>();
            kit.Configure(torch, held, beam, Part(held, "Walkie_Receive_LED").GetComponent<Renderer>(), lens);
            held.SetActive(false);
            EditorUtility.SetDirty(kit);

            // --- 6. COUPE IGNITION & FORESTRY MAINTENANCE SIGN ---
            var hull = GameObject.Find("WreckCollider").GetComponent<Collider>();
            var starter = Box(root, "Coupe ignition", hull.bounds.center + Vector3.left * (hull.bounds.extents.x + 0.1f), new Vector3(0.48f, 1.6f, 1.35f), true, false);
            Action(starter, YardAction.Ignition);

            var signPost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            signPost.name = "Forestry depot marker post";
            signPost.transform.SetParent(root, false);
            signPost.transform.position = new Vector3(26.4f, 2.8f, 27.6f);
            signPost.transform.localScale = new Vector3(0.10f, 1.8f, 0.10f);
            signPost.GetComponent<Renderer>().sharedMaterial = LoadPackDMat("24/M_Compound_ChainIron.mat");
            RoadBackRoadWorks.Placard(root, "FORESTRY DEPOT   /   BATTERY SERVICE", new Vector3(26.32f, 3.55f, 27.6f), 1.48f, 90f);

            // --- 7. SEALED RUNOFF, COLLAPSED BANK, CULVERT HEADWALLS & ANTI-BYPASS WALLS ---
            // South shoulder from East Wall (57.62, 63.60) to Collapsed Bank (62.50, 63.60) — clear of East Service Door!
            PlaceWallRun(root, GroundAt(east, 63.60f), GroundAt(62.50f, 63.60f), concreteMat, seedOffset: 0);
            // North culvert approach wall (57.62, 70.60) to (62.50, 70.60) — strictly NORTH of TubeWallNorth (70.19), ZERO clipping!
            PlaceWallRun(root, GroundAt(east, 70.60f), GroundAt(62.50f, 70.60f), concreteMat, seedOffset: 2);
            // Close the 1.00m jog from NE Corner (57.62, 69.60) to (57.62, 70.60)
            Box(root, "NE culvert corner link", new Vector3(east, 4.40f, 70.10f), new Vector3(0.56f, 3.10f, 1.15f), false, true);

            // Seal south bypass completely: connect SE Corner (57.62, 54.00) east to (62.50, 54.00), then south to Z = 42.00!
            PlaceWallRun(root, GroundAt(east, Front.z), GroundAt(62.50f, Front.z), concreteMat, seedOffset: 2);
            PlaceWallRun(root, GroundAt(62.50f, 42.00f), GroundAt(62.50f, 63.60f), concreteMat, seedOffset: 1);

            // Seal north bypass completely: north retaining wall strictly outside TubeWallNorth (Z = 70.60 .. 88.00)
            PlaceWallRun(root, GroundAt(62.50f, 70.60f), GroundAt(62.50f, 88.00f), concreteMat, seedOffset: 0);

            // Collapsed boulder/earth bank replacing stepping stones + Fallen Tree flank seals
            BuildCollapsedRunoffBank(root, concreteMat);

            // Culvert roof anti-bypass strictly above DryDrainageTube roof (Y = 4.42..7.30)
            Box(root, "Culvert roof anti-bypass", new Vector3(62.5f, 5.85f, 69.3f), new Vector3(0.60f, 2.90f, 1.95f), false, true);

            // Keep generous crawl zone covering both culvert mouths
            var crawl = GameObject.Find("TubeCrawlZone").GetComponent<BoxCollider>();
            var crawlSize = crawl.size;
            crawlSize.x = 7.55f / Mathf.Abs(crawl.transform.lossyScale.x);
            crawl.size = crawlSize;
            EditorUtility.SetDirty(crawl);

            // --- 8. SHELTER LIGHTING, RUNOFF RESPAWN, DEPTH-TESTED LABELS & STALKER GLIMPSE SIGHTLINE ---
            ConfigureShelterLighting(root, lx);
            ConfigureRunoffAndGlimpse();
            ApplyDepthTestedWorldTextMaterials();

            // Set URP shadow resolution tiers on all shadow-casting additional lights
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type == LightType.Directional || l.shadows == LightShadows.None) continue;
                var data = l.GetComponent<UniversalAdditionalLightData>();
                if (!data) data = l.gameObject.AddComponent<UniversalAdditionalLightData>();
                var so = new SerializedObject(data);
                so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = l.name == "PlayerFlashlight" ? 1 : 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            }

            Physics.SyncTransforms();
        }
    }
}
