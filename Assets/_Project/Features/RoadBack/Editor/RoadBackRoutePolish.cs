using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        public static void PolishExistingRoute()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != RoadBackGrayboxBuilder.ScenePath)
                throw new InvalidOperationException("Open Road Back in Edit Mode.");

            Transform FindActive(string name) => GameObject.Find(name).transform;
            var hinge = FindActive("WindGateController").Find("HingePivot");
            FitWindGate(hinge, hinge.Find(Attachment + "/Working iron gate"));

            var road = BuildDescentSurface(FindActive("NavWalkable"),
                FindActive("VisualDressing/Woodland Art"), Terrain.activeTerrain);
            var paint = FindActive("RescueSwitchbackDescent Road Paint");
            var parent = paint.parent;
            var material = paint.GetComponent<MeshRenderer>().sharedMaterial;
            Object.DestroyImmediate(paint.gameObject);
            MarkDescent(parent, road, material);

            FitRavineApproach(FindActive("Ravine lookout shelter"), FindActive("PatrolRampNorthToBridge"), Terrain.activeTerrain);
            var cabin = FindActive("District radio cabin");
            FitCabinDoorway(cabin.Find("RadioCabin_LapSiding_Brick_Shell").GetComponent<MeshFilter>());
            FitCabinProps(cabin, FindActive("OC_Headphones"));

            var sign = FindActive("VisualDressing/" + RootName + "/Sign_Curve_Chevron_2");
            var signFoot = new Vector3(155.55f, 0f, 49f);
            signFoot.y = Terrain.activeTerrain.SampleHeight(signFoot) + Terrain.activeTerrain.GetPosition().y;
            sign.position += signFoot - Foot(BoundsOf(sign));
            foreach (Transform rail in FindActive("Pack26_Highway_Guardrails"))
            {
                if (!rail.name.StartsWith("GR_HairpinE_", StringComparison.Ordinal)) continue;
                var point = rail.position;
                float rise = Terrain.activeTerrain.SampleHeight(new Vector3(39.9f, point.y, point.z))
                    - Terrain.activeTerrain.SampleHeight(point);
                rail.position = new Vector3(39.9f, point.y + rise, point.z);
            }
            var lamp = FindActive("BlockadePierLampLight").GetComponent<Light>();
            lamp.range = 4.25f;
            var color = new Color(1f, .50f, .25f);
            var lightEffect = lamp.GetComponent<RoadBackHorrorLightFX>();
            lightEffect.Configure(HorrorLightMode.DimmingBulkhead, lamp, color, 1.45f, .25f, 1.1f,
                (lamp.transform.localPosition.x + lamp.transform.localPosition.z) * .37f);

            RoadBackCampPass.SetHeldAxePose(Camera.main.transform.Find("Held forestry axe"));
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void FitRavineApproach(Transform lookout, Transform ramp, Terrain terrain)
        {
            var vines = lookout.Find("Lookout_Vines_And_Leaves").GetComponent<MeshFilter>();
            if (vines.sharedMesh.name != "LookoutVinesClearPassage")
            {
                var clipped = Object.Instantiate(vines.sharedMesh);
                var vertices = clipped.vertices.Select(vines.transform.TransformPoint).ToArray();
                for (int section = 0; section < clipped.subMeshCount; section++)
                {
                    var triangles = clipped.GetTriangles(section);
                    var kept = new List<int>(triangles.Length);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var centre = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                        // Remove the low strand crossing the bridge path and keep the vines on the shelter.
                        if (centre.x > 75.55f && centre.x < 75.99f && centre.y > 4.55f && centre.y < 5.50f &&
                            centre.z > 66.58f && centre.z < 69.42f) continue;
                        kept.Add(triangles[i]);
                        kept.Add(triangles[i + 1]);
                        kept.Add(triangles[i + 2]);
                    }
                    clipped.SetTriangles(kept, section);
                }
                vines.sharedMesh = SaveFittedMesh(clipped, "LookoutVinesClearPassage");
            }

            var barrel = lookout.Find("Lookout_Rain_Barrel");
            var foot = Foot(BoundsOf(barrel));
            float ground = terrain.SampleHeight(foot) + terrain.GetPosition().y;
            barrel.position += Vector3.up * (ground - foot.y - .02f);

            // Keep the walkable slope and eliminate the side faces of the old graybox slab on the bank.
            var filter = ramp.GetComponent<MeshFilter>();
            if (filter.sharedMesh.name != "RavinePatrolRampTop")
            {
                var top = new Mesh
                {
                    vertices = new[] { new Vector3(-.5f,.5f,-.5f), new Vector3(-.5f,.5f,.5f),
                        new Vector3(.5f,.5f,.5f), new Vector3(.5f,.5f,-.5f) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 }
                };
                top.RecalculateNormals();
                top.RecalculateTangents();
                filter.sharedMesh = SaveFittedMesh(top, "RavinePatrolRampTop");
            }
        }

        static void FitCabinProps(Transform cabin, Transform headphones)
        {
            // Lay the headphones on their side next to the log. Keep their lowest point on the desk.
            headphones.rotation = Quaternion.Euler(0f, 35f, 84f);
            headphones.position += new Vector3(148.82f, 8.862f, 78.98f) - Foot(BoundsOf(headphones));
            // The Blender stool was inside the two drawers of the installed double desk.
            var stool = cabin.Find("RadioCabin_Dispatch_Stool");
            stool.position += new Vector3(146.65f, 8.025f, 78.52f) - Foot(BoundsOf(stool));
        }

        static void FitCabinDoorway(MeshFilter filter)
        {
            const string fittedName = "RadioCabinDoorway";
            var source = filter.sharedMesh;
            if (source.name == fittedName) return;
            var mesh = Object.Instantiate(source);
            var positions = mesh.vertices.ToList();
            var normals = mesh.normals.ToList();
            var uv = mesh.uv.ToList();
            var lightmap = mesh.uv2.ToList();
            var world = positions.Select(filter.transform.TransformPoint).ToList();
            var door = new Rect(74.31f, 8.02f, 1.38f, 2.28f);
            var submeshes = new List<int>[mesh.subMeshCount];
            var planes = new (int axis, float edge, float direction)[]
            {
                (2, door.xMin, 1f), (2, door.xMax, -1f),
                (1, door.yMin, 1f), (1, door.yMax, -1f)
            };

            // The Blender siding strips span the opening that already exists in the cabin's colliders.
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                var indices = mesh.GetTriangles(submesh);
                var kept = submeshes[submesh] = new List<int>(indices.Length);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    var p = world[a];
                    var q = world[b];
                    var r = world[c];
                    if (Mathf.Min(p.x, q.x, r.x) < 152.82f || Mathf.Max(p.x, q.x, r.x) > 153.19f ||
                        Mathf.Max(p.z, q.z, r.z) <= door.xMin || Mathf.Min(p.z, q.z, r.z) >= door.xMax ||
                        Mathf.Max(p.y, q.y, r.y) <= door.yMin || Mathf.Min(p.y, q.y, r.y) >= door.yMax)
                    {
                        kept.Add(a);
                        kept.Add(b);
                        kept.Add(c);
                        continue;
                    }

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
            if (positions.Count > ushort.MaxValue)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            if (lightmap.Count > 0) mesh.SetUVs(1, lightmap);
            mesh.subMeshCount = submeshes.Length;
            for (int i = 0; i < submeshes.Length; i++) mesh.SetTriangles(submeshes[i], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            filter.sharedMesh = SaveFittedMesh(mesh, fittedName);
        }
    }
}
