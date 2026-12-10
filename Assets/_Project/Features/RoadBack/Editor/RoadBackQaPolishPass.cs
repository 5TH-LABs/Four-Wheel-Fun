using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    /// <summary>
    /// Idempotent scene polish &amp; anti-bypass pass for RoadBack_Graybox.unity:
    /// - C-4: AAA diegetic forest &amp; Jeep-track bypass barriers (padlocked forestry logging boom gate,
    ///        real PolyHaven mossy cliff rockfalls &amp; deadfall timber — zero invisible walls).
    /// - C-9 (RB-19): Clears any conduit/pipe/bar overlapping the open Radio Room west doorway.
    /// - M-13 (RB-16/17/18): Clears boulders off red-lit paved approach, hides indoor Radio Room teal tarp,
    ///        tones down neon-orange light spill on roadside boulders.
    /// - L-2 &amp; M-0 (RB-24/RB-07/RB-05): Adds diegetic guide lights (ladder lamp, maintenance bench boost,
    ///        enlarged handset trigger, maintenance tag catch light, Loop 2 tarp &amp; tower stairs guide bulbs,
    ///        stronger base PlayerFlashlight beam).
    /// Safe to re-run at any time. All generated materials are persisted as URP .mat assets on disk.
    /// </summary>
    public static class RoadBackQaPolishPass
    {
        private const string PolishRootName = "FWF_QaScenePolish";
        private const string MatFolder = "Assets/_Project/Features/RoadBack/Materials/QaPolish";
        private const string BoulderFbxPath = "Assets/_Project/Art/PolyHaven/Models/boulder_01/boulder_01_2k.fbx";
        private const string DeadTreeFbxPath = "Assets/_Project/Art/PolyHaven/Models/dead_tree_trunk/dead_tree_trunk_2k.fbx";

        [MenuItem("Tools/FWF/RoadBack/Apply QA Polish Pass")]
        public static void ApplyAndSave()
        {
            var scene = EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open RoadBack_Graybox.unity.");

            var existing = GameObject.Find(PolishRootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            EnsureFolder(MatFolder);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material rockMat = FindSceneMaterial("boulder_01") ?? FindSceneMaterial("rock_moss_set_01")
                ?? GetOrCreateMaterialAsset("M_QaPolish_Rock.mat", urpLit, new Color(0.24f, 0.25f, 0.23f), 0.0f, 0.22f);
            Material barkMat = FindSceneMaterial("dead_tree_trunk") ?? FindSceneMaterial("M_RB_ForestMud")
                ?? GetOrCreateMaterialAsset("M_QaPolish_DeadfallBark.mat", urpLit, new Color(0.20f, 0.16f, 0.12f), 0.0f, 0.16f);
            Material rustySteelMat = GetOrCreateMaterialAsset("M_QaPolish_RustySteel.mat", urpLit, new Color(0.28f, 0.24f, 0.21f), 0.72f, 0.32f);
            Material hazardRedMat = GetOrCreateMaterialAsset("M_QaPolish_HazardRed.mat", urpLit, new Color(0.62f, 0.14f, 0.11f), 0.18f, 0.36f);
            Material hazardWhiteMat = GetOrCreateMaterialAsset("M_QaPolish_HazardWhite.mat", urpLit, new Color(0.78f, 0.75f, 0.68f), 0.10f, 0.30f);
            Material concreteMat = GetOrCreateMaterialAsset("M_QaPolish_Concrete.mat", urpLit, new Color(0.35f, 0.35f, 0.33f), 0.0f, 0.20f);
            AssetDatabase.SaveAssets();

            var boulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoulderFbxPath);
            var deadTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DeadTreeFbxPath);

            var root = new GameObject(PolishRootName);

            // 1. C-9 (RB-19): Inspect and clear any horizontal strip/conduit/pipe crossing the open Radio Room west doorway!
            FixRadioDoorwayObstructions();

            // 2. M-13 (RB-16, RB-17, RB-18): Clear stray boulders from paved passage, hide indoor teal tarp, calm neon-orange spill.
            FixPavedPassageRocks();
            FixIndoorRadioRoomTarp();
            FixOrangeRoadsideRockLights();

            // 3. L-2 & M-0 (RB-24, RB-07, RB-05): Brighten bench, widen handset trigger, add sightline lamps, boost torch.
            FixBenchAndDiegeticSightlines(root.transform);

            // 4. C-4: AAA physical anti-bypass barriers (padlocked logging boom gate + real 3D rockfalls & fallen trunks).
            // Positioned across eastbound Jeep track at (52.0, 2.25, 21.7), safely east of ForestSpurTrail_Node_2 (42, 21) & Node_3 (46, 32)!
            BuildPadlockedLoggingGate(root.transform, new Vector3(52.0f, 2.25f, 21.7f), -12.5f,
                rustySteelMat, hazardRedMat, hazardWhiteMat, concreteMat);
            BuildForestBypassRockfallAndDeadfall(root.transform, boulderPrefab, deadTreePrefab, rockMat, barkMat);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save RoadBack_Graybox.unity after QA Polish Pass.");

            Debug.Log("[RoadBackQaPolishPass] Successfully applied and saved all Phase 3 scene fixes.");
        }

        private static void FixRadioDoorwayObstructions()
        {
            // Radio Room west doorway opening sits at X=145.0, Y=8.0..10.4, Z=75.2..76.8
            var doorwayBounds = new Bounds(new Vector3(145.0f, 9.15f, 76.0f), new Vector3(0.75f, 1.90f, 1.40f));

            // First, audit every single active Renderer intersecting the open west doorway so we never guess!
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.bounds.Intersects(doorwayBounds)) continue;
                string path = GetHierarchyPath(r.transform);
                string lower = path.ToLowerInvariant();
                Debug.Log($"[RoadBackQaPolishPass][DoorwayAudit] Intersecting renderer: '{path}' bounds={r.bounds} pos={r.transform.position} scl={r.transform.localScale}");

                // Ignore the structural cabin walls/floor/door itself or lights/signs mounted above the doorway
                bool isDoorOrWall = lower.Contains("radiowall") || lower.Contains("radiowestdoor")
                    || lower.Contains("radioroof") || lower.Contains("floor") || lower.Contains("ground")
                    || lower.Contains("terrain") || lower.Contains("radiodoorbeacon") || lower.Contains("beacon_radiocabin")
                    || lower.Contains("district radio cabin") || lower.Contains("radio dispatch cabin");

                if (!isDoorOrWall && r.bounds.size.y < 0.75f && (r.bounds.size.z > 0.8f || r.bounds.size.x > 0.8f))
                {
                    // Thin horizontal pipe / conduit / rail / strip spanning the doorway!
                    if (lower.Contains("conduit") || lower.Contains("cable") || lower.Contains("pipe")
                        || lower.Contains("rail") || lower.Contains("bar") || lower.Contains("trim") || lower.Contains("strip"))
                    {
                        // Lift cleanly above the door lintel (Y=10.75) so it routes overhead instead of across the walkway!
                        var top = FindMoveableRoot(r.transform);
                        top.position = new Vector3(top.position.x, Mathf.Max(top.position.y, 10.75f), top.position.z);
                        Debug.Log($"[RoadBackQaPolishPass] Lifted doorway-crossing horizontal strip '{top.name}' cleanly to Y={top.position.y:F2}.");
                    }
                }
            }

            // Explicit known check: Dispatch service conduit mounted along X=144.59 at chest height Y=9.20!
            var conduit = GameObject.Find("Dispatch service conduit");
            if (conduit != null && conduit.transform.position.y < 10.5f)
            {
                conduit.transform.position = new Vector3(conduit.transform.position.x, 10.85f, conduit.transform.position.z);
                Debug.Log($"[RoadBackQaPolishPass] Raised 'Dispatch service conduit' above Radio Room west lintel to {conduit.transform.position}.");
            }

            // Also clip any wainscot belt-course / lap-siding strip crossing the WEST doorway (X~145, Z=75.22..76.78, Y=8.00..10.35)
            // from District radio cabin's RadioCabin_LapSiding_Brick_Shell (RoadBackRoutePolish only clipped the East doorway!).
            var districtCabin = GameObject.Find("District radio cabin");
            if (districtCabin != null)
            {
                var shellTf = districtCabin.transform.Find("RadioCabin_LapSiding_Brick_Shell");
                var mf = shellTf != null ? shellTf.GetComponent<MeshFilter>() : null;
                if (mf != null && mf.sharedMesh != null)
                {
                    ClipWestDoorway(mf);
                }
            }
        }

        private static void ClipWestDoorway(MeshFilter filter)
        {
            const string origDoorwayPath = "Assets/_Project/Art/RoadBackModels/RadioCabinDoorway.asset";
            const string assetPath = "Assets/_Project/Art/RoadBackModels/RadioCabinDoorwayBoth.asset";

            // Always start from the original East-clipped RadioCabinDoorway.asset (or current readable mesh)
            // so re-running the pass is 100% idempotent and never reads an empty mesh.
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(origDoorwayPath) ?? filter.sharedMesh;
            if (source == null) return;

            var positions = source.vertices.ToList();
            if (positions.Count == 0)
            {
                Debug.LogError("[RoadBackQaPolishPass] Source mesh for RadioCabin_LapSiding_Brick_Shell had 0 vertices!");
                return;
            }
            var normals = source.normals.ToList();
            var uv = source.uv.ToList();
            var lightmap = source.uv2.ToList();
            var world = positions.Select(filter.transform.TransformPoint).ToList();

            // West doorway opening: X in [144.60, 145.40], Z in [75.22, 76.78], Y in [8.00, 10.36]
            var door = new Rect(75.22f, 8.00f, 1.56f, 2.36f);
            var submeshes = new List<int>[source.subMeshCount];
            var planes = new (int axis, float edge, float direction)[]
            {
                (2, door.xMin, 1f), (2, door.xMax, -1f),
                (1, door.yMin, 1f), (1, door.yMax, -1f)
            };

            int clippedTriangles = 0;
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                var indices = source.GetTriangles(submesh);
                var kept = submeshes[submesh] = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    var p = world[a];
                    var q = world[b];
                    var r = world[c];
                    if (Mathf.Min(p.x, q.x, r.x) < 144.55f || Mathf.Max(p.x, q.x, r.x) > 145.45f ||
                        Mathf.Max(p.z, q.z, r.z) <= door.xMin || Mathf.Min(p.z, q.z, r.z) >= door.xMax ||
                        Mathf.Max(p.y, q.y, r.y) <= door.yMin || Mathf.Min(p.y, q.y, r.y) >= door.yMax)
                    {
                        kept.Add(a);
                        kept.Add(b);
                        kept.Add(c);
                        continue;
                    }

                    clippedTriangles++;
                    var polygon = new List<int> { a, b, c };
                    foreach (var plane in planes)
                    {
                        var inside = new List<int>();
                        var outside = new List<int>();
                        for (int j = 0; j < polygon.Count; j++)
                        {
                            int from = polygon[j];
                            int to = polygon[(j + 1) % polygon.Count];
                            float start = (world[from][plane.axis] - plane.edge) * plane.direction;
                            float end = (world[to][plane.axis] - plane.edge) * plane.direction;
                            (start < 0f ? outside : inside).Add(from);
                            if ((start < 0f) == (end < 0f)) continue;
                            float t = start / (start - end);
                            int cut = positions.Count;
                            positions.Add(Vector3.Lerp(positions[from], positions[to], t));
                            world.Add(Vector3.Lerp(world[from], world[to], t));
                            normals.Add(Vector3.Lerp(normals[from], normals[to], t).normalized);
                            uv.Add(Vector2.Lerp(uv[from], uv[to], t));
                            if (lightmap.Count > 0) lightmap.Add(Vector2.Lerp(lightmap[from], lightmap[to], t));
                            inside.Add(cut);
                            outside.Add(cut);
                        }

                        for (int j = 1; j + 1 < outside.Count; j++)
                        {
                            kept.Add(outside[0]);
                            kept.Add(outside[j]);
                            kept.Add(outside[j + 1]);
                        }
                        polygon = inside;
                        if (polygon.Count < 3) break;
                    }
                }
            }

            if (clippedTriangles == 0)
            {
                Debug.Log("[RoadBackQaPolishPass] West doorway of RadioCabin_LapSiding_Brick_Shell is already clean (0 triangles clipped).");
                return;
            }

            // Build a brand-new writable Mesh (never Instantiate a non-readable Mesh!)
            var mesh = new Mesh { name = "RadioCabinDoorwayBoth" };
            mesh.indexFormat = positions.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            if (lightmap.Count == positions.Count) mesh.SetUVs(1, lightmap);
            mesh.subMeshCount = submeshes.Length;
            for (int s = 0; s < submeshes.Length; s++) mesh.SetTriangles(submeshes[s], s, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();

            if (mesh.vertexCount < 500)
                throw new InvalidOperationException($"RadioCabinDoorwayBoth vertex count unexpectedly low ({mesh.vertexCount}).");

            var existingAsset = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existingAsset != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            AssetDatabase.SaveAssets();
            filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            Debug.Log($"[RoadBackQaPolishPass] Clipped {clippedTriangles} waist-trim/siding triangles spanning Radio Room WEST doorway ({mesh.vertexCount} verts) -> '{assetPath}'.");
        }

        private static void FixPavedPassageRocks()
        {
            // RB-16: Clear BOTH TrailBoulder1 (106.55, 4.85, 61.33) and rock_moss_set_02_rock07 (106.50, 3.64, 61.50),
            // plus any other rock/boulder encroaching on the Wind Gate / paved approach corridor (X 104..132, Z 57.5..64.8).
            var passageBox = new Bounds(new Vector3(115.0f, 5.2f, 61.0f), new Vector3(24.0f, 4.6f, 6.2f));
            foreach (var tf in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (tf.parent != null && tf.parent.name.Contains("Polish")) continue;
                string lower = tf.name.ToLowerInvariant();
                if (!lower.Contains("rock") && !lower.Contains("boulder")) continue;
                // Keep Wind Gate decorative roof moss (Y > 7.2) intact
                if (lower.Contains("topmoss") || tf.position.y > 7.2f) continue;

                bool isKnownObstacle = tf.name == "TrailBoulder1" || tf.name == "rock_moss_set_02_rock07";
                bool inPassage = false;
                if (!isKnownObstacle && tf.TryGetComponent<Renderer>(out var r))
                {
                    inPassage = r.bounds.Intersects(passageBox) && r.bounds.center.y < 7.0f;
                }

                if ((isKnownObstacle || inPassage) && tf.position.x >= 104.0f && tf.position.x <= 130.0f && tf.position.z >= 57.5f && tf.position.z <= 64.8f)
                {
                    Vector3 oldPos = tf.position;
                    // Move cleanly onto the south embankment well off the paved walking slab
                    tf.position = new Vector3(oldPos.x, oldPos.y - 0.35f, 55.2f);
                    Debug.Log($"[RoadBackQaPolishPass] Cleared paved-passage rock '{tf.name}' from {oldPos} to {tf.position}.");
                }
            }
        }

        private static void FixIndoorRadioRoomTarp()
        {
            // RB-17: Disable outdoor teal tarp meshes ("Tarp" & "Tarp fold") on indoor FirstLoopOnly Jeep Station Battery!
            var stationBat = GameObject.Find("Jeep Station Battery");
            if (stationBat == null) return;
            foreach (var r in stationBat.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("tarp") || n.Contains("sheet") || n.Contains("cover") || n.Contains("slab"))
                {
                    r.gameObject.SetActive(false);
                    Debug.Log($"[RoadBackQaPolishPass] Disabled indoor teal tarp mesh '{r.name}' on Jeep Station Battery.");
                }
            }
        }

        private static void FixOrangeRoadsideRockLights()
        {
            // RB-18: FirstTurnLamp baked spill (I=13 neon orange!) + SpurBeaconLight (I=8.5) + FirstTurnLamp (I=4.6)
            // blasted HeroRock_boulder_01_24 (23.68, 1.98, 32.24) into a glowing bright orange slab with torch off!
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.name == "FirstTurnLamp baked spill")
                {
                    light.intensity = Mathf.Min(light.intensity, 2.2f);
                    light.range = Mathf.Min(light.range, 7.5f);
                    light.color = new Color(1.0f, 0.48f, 0.22f);
                }
                else if (light.name == "SpurBeaconLight")
                {
                    light.intensity = Mathf.Min(light.intensity, 3.0f);
                    light.range = Mathf.Min(light.range, 9.5f);
                    light.color = new Color(1.0f, 0.56f, 0.24f);
                }
                else if (light.name == "FirstTurnLamp")
                {
                    light.intensity = Mathf.Min(light.intensity, 2.2f);
                    light.range = Mathf.Min(light.range, 8.5f);
                    light.color = new Color(1.0f, 0.45f, 0.20f);
                }
            }
        }

        private static void FixBenchAndDiegeticSightlines(Transform polishRoot)
        {
            // RB-24: Brighten Maintenance bench task light & handset LED + enlarge handset collider for standing approach!
            var benchLightObj = GameObject.Find("Maintenance bench task light");
            if (benchLightObj != null && benchLightObj.TryGetComponent<Light>(out var benchLight))
            {
                benchLight.intensity = 4.0f;
                benchLight.range = 6.8f;
            }
            var haloObj = GameObject.Find("ShelfWalkieLedHalo");
            if (haloObj != null && haloObj.TryGetComponent<Light>(out var haloLight))
            {
                haloLight.intensity = 1.35f;
                haloLight.range = 1.8f;
            }

            foreach (var yi in UnityEngine.Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Include))
            {
                if (yi.Action == YardAction.Handset)
                {
                    if (yi.TryGetComponent<BoxCollider>(out var box))
                    {
                        box.size = new Vector3(
                            Mathf.Max(box.size.x, 1.05f),
                            Mathf.Max(box.size.y, 0.90f),
                            Mathf.Max(box.size.z, 1.05f));
                    }
                    else if (yi.TryGetComponent<SphereCollider>(out var sph))
                    {
                        sph.radius = Mathf.Max(sph.radius, 0.70f);
                    }
                }
                else if (yi.Action == YardAction.Ladder)
                {
                    // M-0 Diegetic Sightline: warm weathered guide lamp right beside the recessed wall ladder!
                    AddGuideLight(polishRoot, "LadderGuideLamp", yi.transform.position + new Vector3(0f, 2.25f, -0.55f),
                        new Color(1.0f, 0.68f, 0.24f), 2.8f, 6.2f);
                }
            }

            // RB-07: Warm subtle lantern catch right in front of the Maintenance Tag beside the crates
            var tagCard = GameObject.Find("MaintenanceTagCard");
            if (tagCard != null)
            {
                AddGuideLight(polishRoot, "MaintenanceTagCatchLight", tagCard.transform.position + new Vector3(0.45f, 0.25f, -0.35f),
                    new Color(1.0f, 0.82f, 0.52f), 1.8f, 3.0f);
            }

            // Loop 2 Spare Battery tarp warm spill so it catches the eye from the coast road
            var spareBat = GameObject.Find("Jeep Spare Battery");
            if (spareBat != null)
            {
                AddGuideLight(polishRoot, "TarpBatteryCatchLight", spareBat.transform.position + new Vector3(0.3f, 1.35f, 0.4f),
                    new Color(1.0f, 0.72f, 0.32f), 2.0f, 4.6f);
            }

            // Loop 2 Tower stairs base warm guiding lamp
            AddGuideLight(polishRoot, "TowerStairsGuideLamp", new Vector3(153.8f, 10.2f, 77.2f),
                new Color(1.0f, 0.70f, 0.26f), 2.6f, 7.5f);

            // RB-05: Boost PlayerFlashlight base reach so dark roads & clues stay crisp even on Low preset!
            var flashlight = GameObject.Find("PlayerFlashlight");
            if (flashlight != null && flashlight.TryGetComponent<Light>(out var spot))
            {
                spot.intensity = Mathf.Max(spot.intensity, 6.8f);
                spot.range = Mathf.Max(spot.range, 32f);
                spot.innerSpotAngle = Mathf.Max(spot.innerSpotAngle, 30f);
                spot.spotAngle = Mathf.Max(spot.spotAngle, 60f);
            }

            // Anti-vault: nudge camp tires & wheelbarrow slightly away from south brick perimeter wall
            foreach (var name in new[] { "Camp_Tires", "Camp_Rusted_Wheelbarrow" })
            {
                var prop = GameObject.Find(name);
                if (prop != null && prop.transform.position.z < 58.0f)
                {
                    prop.transform.position = new Vector3(prop.transform.position.x, prop.transform.position.y, 58.35f);
                }
            }
        }

        private static void BuildPadlockedLoggingGate(Transform parent, Vector3 pos, float yaw,
            Material steelMat, Material redMat, Material whiteMat, Material concreteMat)
        {
            var gateRoot = new GameObject("ForestTrackLoggingGate");
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.position = GroundAt(pos, pos.y);
            gateRoot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Concrete anchor bases flanking the Jeep forest track (width ~6.4m)
            MakeBox(gateRoot.transform, "PillarBase_Left", new Vector3(0f, 0.55f, -3.2f), new Vector3(0.9f, 1.1f, 0.9f), concreteMat, collider: true);
            MakeBox(gateRoot.transform, "PillarBase_Right", new Vector3(0f, 0.55f, 3.2f), new Vector3(0.9f, 1.1f, 0.9f), concreteMat, collider: true);
            MakeBox(gateRoot.transform, "HingePost_Left", new Vector3(0f, 1.40f, -3.2f), new Vector3(0.26f, 1.65f, 0.26f), steelMat, collider: true);
            MakeBox(gateRoot.transform, "CatchPost_Right", new Vector3(0f, 1.30f, 3.2f), new Vector3(0.26f, 1.45f, 0.26f), steelMat, collider: true);

            // Swinging boom arm pivot at Left HingePost (rotates around local X to lift vertically up!)
            var armPivot = new GameObject("BoomArmPivot").transform;
            armPivot.SetParent(gateRoot.transform, false);
            armPivot.localPosition = new Vector3(0f, 1.22f, -3.05f);

            // Alternating weathered red/white steel logging barrier beam spanning 6.1m across the track
            for (int i = 0; i < 6; i++)
            {
                MakeBox(armPivot, $"BoomStripe_{i}", new Vector3(0f, 0f, 0.5f + i * 1.0f),
                    new Vector3(0.14f, 0.16f, 0.98f), (i % 2 == 0) ? redMat : whiteMat, collider: false);
            }
            // Lower brace skirt & vertical pickets so players cannot crouch underneath the closed gate!
            MakeBox(armPivot, "BoomLowerSkirt", new Vector3(0f, -0.58f, 3.05f),
                new Vector3(0.08f, 0.10f, 5.9f), steelMat, collider: false);
            for (int i = 0; i < 5; i++)
            {
                MakeBox(armPivot, $"BoomStrut_{i}", new Vector3(0f, -0.30f, 0.8f + i * 1.1f),
                    new Vector3(0.06f, 0.56f, 0.06f), steelMat, collider: false);
            }

            // Solid blocking collider (disabled automatically by ForestTrackGateController once opened!)
            var blockerObj = new GameObject("ForestTrackGateBlocker");
            blockerObj.transform.SetParent(gateRoot.transform, false);
            blockerObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            var blockerCol = blockerObj.AddComponent<BoxCollider>();
            blockerCol.size = new Vector3(0.95f, 3.0f, 6.9f);

            // Red/amber beacon atop the left post so the closed logging barrier reads clearly in the storm
            var beacon = AddGuideLight(gateRoot.transform, "LoggingGateBeacon", new Vector3(0f, 2.35f, -3.2f),
                new Color(1.0f, 0.28f, 0.10f), 2.4f, 6.8f);

            // Interactable trigger collider right on the gate center
            var triggerCol = gateRoot.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 1.25f, 0f);
            triggerCol.size = new Vector3(1.8f, 2.2f, 6.2f);

            var ctrl = gateRoot.AddComponent<ForestTrackGateController>();
            ctrl.Configure(armPivot, blockerCol, beacon);
        }

        private static void BuildForestBypassRockfallAndDeadfall(Transform parent,
            GameObject boulderPrefab, GameObject deadTreePrefab, Material rockMat, Material barkMat)
        {
            var barrierGroup = new GameObject("NaturalAntiBypassFormations").transform;
            barrierGroup.SetParent(parent, false);

            // 1. South Shoulder of Logging Gate (prevents walking south around gate pillar into woods at X~50..52, Z~6..17)
            Vector3[] southGateShoulder =
            {
                new Vector3(51.4f, 2.1f, 16.5f),
                new Vector3(50.8f, 2.0f, 12.0f),
                new Vector3(50.2f, 2.0f, 7.5f),
            };
            for (int i = 0; i < southGateShoulder.Length; i++)
                PlaceRockfall(barrierGroup, $"SouthGateShoulderRock_{i}", southGateShoulder[i], 2.2f, i * 47f, boulderPrefab, rockMat);
            PlaceDeadfall(barrierGroup, "SouthGateShoulderDeadfall", new Vector3(51.0f, 2.1f, 14.2f), 5.2f, 96f, deadTreePrefab, barkMat);

            // 2. North of Logging Gate up to Brick Compound Wall (62.5, 44.16)
            // Completely seals the forest bypass between ForestSpurTrail (X<=46) and Ravine/Station Yard,
            // while keeping ForestSpurTrail_Node_2 (42,21), Node_3 (46,32), Node_4 (45.5,41) 100% open!
            Vector3[] eastForestCliff =
            {
                new Vector3(52.8f, 2.3f, 26.8f),
                new Vector3(55.4f, 2.6f, 31.4f),
                new Vector3(58.0f, 2.9f, 36.0f),
                new Vector3(60.4f, 3.1f, 40.4f),
                new Vector3(62.2f, 3.1f, 43.8f),
            };
            for (int i = 0; i < eastForestCliff.Length; i++)
                PlaceRockfall(barrierGroup, $"EastForestRockfall_{i}", eastForestCliff[i], 2.4f, i * 39f, boulderPrefab, rockMat);
            PlaceDeadfall(barrierGroup, "EastForestDeadfall_0", new Vector3(54.1f, 2.5f, 29.1f), 5.6f, 56f, deadTreePrefab, barkMat);
            PlaceDeadfall(barrierGroup, "EastForestDeadfall_1", new Vector3(56.7f, 2.8f, 33.7f), 5.8f, 54f, deadTreePrefab, barkMat);
            PlaceDeadfall(barrierGroup, "EastForestDeadfall_2", new Vector3(59.3f, 3.0f, 38.2f), 5.6f, 58f, deadTreePrefab, barkMat);

            // 3. North Camp Flank Seal (north of WallPattern Z=69.6, prevents circling behind Camp into Ravine)
            Vector3[] northCampCliff =
            {
                new Vector3(38.0f, 3.0f, 72.6f),
                new Vector3(43.2f, 3.0f, 73.2f),
                new Vector3(48.6f, 3.0f, 73.4f),
                new Vector3(54.2f, 3.0f, 73.4f),
                new Vector3(59.6f, 3.0f, 73.4f),
            };
            for (int i = 0; i < northCampCliff.Length; i++)
                PlaceRockfall(barrierGroup, $"NorthCampRockfall_{i}", northCampCliff[i], 2.3f, i * 53f, boulderPrefab, rockMat);
            PlaceDeadfall(barrierGroup, "NorthCampDeadfall_0", new Vector3(45.9f, 3.1f, 73.3f), 6.2f, 4f, deadTreePrefab, barkMat);
            PlaceDeadfall(barrierGroup, "NorthCampDeadfall_1", new Vector3(56.8f, 3.1f, 73.4f), 6.0f, -5f, deadTreePrefab, barkMat);

            // 4. Wind Gate Outer Shoulder Seals (tight against existing WindGateSeal_S3 (114.5, 54.1) & N2 (118.4, 65.1),
            // leaving Jeep track Waypoints 10..12 at Z=46..49 completely clear!)
            PlaceRockfall(barrierGroup, "WindGateOuterShoulder_S", new Vector3(114.8f, 5.8f, 52.4f), 1.9f, 28f, boulderPrefab, rockMat);
            PlaceRockfall(barrierGroup, "WindGateOuterShoulder_N0", new Vector3(118.8f, 6.8f, 67.6f), 2.1f, 115f, boulderPrefab, rockMat);
            PlaceRockfall(barrierGroup, "WindGateOuterShoulder_N1", new Vector3(119.4f, 6.9f, 71.2f), 2.2f, 148f, boulderPrefab, rockMat);
        }

        private static void PlaceRockfall(Transform parent, string name, Vector3 pos, float uniformScale, float yaw,
            GameObject boulderPrefab, Material fallbackMat)
        {
            Vector3 grounded = GroundAt(pos, pos.y);
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = grounded;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (boulderPrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab);
                inst.name = name + "_Mesh";
                inst.transform.SetParent(holder.transform, false);
                inst.transform.localPosition = new Vector3(0f, -0.15f, 0f);
                inst.transform.localScale = Vector3.one * uniformScale;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sph.transform.SetParent(holder.transform, false);
                sph.transform.localPosition = new Vector3(0f, uniformScale * 0.45f, 0f);
                sph.transform.localScale = new Vector3(uniformScale * 1.4f, uniformScale * 1.2f, uniformScale * 1.4f);
                var r = sph.GetComponent<Renderer>();
                r.sharedMaterial = fallbackMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                UnityEngine.Object.DestroyImmediate(sph.GetComponent<Collider>());
            }

            // Tall, clean physical box collider matching the outcrop silhouette so players cannot jump-vault over
            var box = holder.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.55f, 0f);
            box.size = new Vector3(uniformScale * 1.65f, 3.2f, uniformScale * 1.65f);
        }

        private static void PlaceDeadfall(Transform parent, string name, Vector3 pos, float length, float yaw,
            GameObject deadTreePrefab, Material fallbackMat)
        {
            Vector3 grounded = GroundAt(pos, pos.y);
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = grounded + new Vector3(0f, 0.35f, 0f);
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (deadTreePrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(deadTreePrefab);
                inst.name = name + "_Trunk";
                inst.transform.SetParent(holder.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, 84f);
                inst.transform.localScale = Vector3.one * Mathf.Clamp(length * 0.24f, 0.9f, 1.6f);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.transform.SetParent(holder.transform, false);
                cyl.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                cyl.transform.localScale = new Vector3(0.85f, length * 0.5f, 0.85f);
                var r = cyl.GetComponent<Renderer>();
                r.sharedMaterial = fallbackMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                UnityEngine.Object.DestroyImmediate(cyl.GetComponent<Collider>());
            }

            var box = holder.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.05f, 0f);
            box.size = new Vector3(length, 2.5f, 1.35f);
        }

        private static GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Light AddGuideLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Vector3 GroundAt(Vector3 p, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 8f, p.z), Vector3.down, out var hit, 24f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return new Vector3(p.x, fallbackY, p.z);
        }

        private static Transform FindMoveableRoot(Transform t)
        {
            var cur = t;
            while (cur.parent != null && cur.parent.name != "Woodland Art" && cur.parent.name != "InteractablesAndProps"
                && cur.parent.name != "AreaE_StationYard" && cur.parent.name != "BlenderHyperrealAssets"
                && cur.parent.name != "Pack30_Yard_And_Interior_Clutter" && cur.parent.name != "Environment")
            {
                cur = cur.parent;
            }
            return cur;
        }

        private static string GetHierarchyPath(Transform t)
        {
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }

        private static Material FindSceneMaterial(string matName)
        {
            string[] guids = AssetDatabase.FindAssets($"t:Material {matName}", new[] { "Assets/_Project" });
            if (guids != null && guids.Length > 0)
                return AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[0]));
            return null;
        }

        private static Material GetOrCreateMaterialAsset(string fileName, Shader shader, Color color, float metallic, float smoothness)
        {
            string path = $"{MatFolder}/{fileName}";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (existing.shader != shader) existing.shader = shader;
                existing.SetColor("_BaseColor", color);
                existing.SetFloat("_Metallic", metallic);
                existing.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string leaf = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
