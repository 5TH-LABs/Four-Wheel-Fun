using System.Linq;
using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        static readonly Vector3[] Descent={new(154.65f,8,75),new(158.5f,7.7f,75),new(161.5f,6.05f,66),new(160.8f,4.05f,54),new(157,2.10f,44),new(158,2,38)};
        static float RoadDistance(float x,float z,out float grade)
        {
            float best=float.MaxValue;grade=0;
            for(int i=1;i<Descent.Length;i++){
                var a=Descent[i-1];var b=Descent[i];var d=new Vector2(b.x-a.x,b.z-a.z);
                float t=Mathf.Clamp01(Vector2.Dot(new Vector2(x-a.x,z-a.z),d)/d.sqrMagnitude);
                var p=Vector3.Lerp(a,b,t);float dist=new Vector2(x-p.x,z-p.z).magnitude;
                if(dist<best){best=dist;grade=p.y;}}
            return best;
        }
        void FitRescueDescent()
        {
            const string name="RescueSwitchbackDescent";var walk=Find("NavWalkable");var art=Find("Woodland Art");
            for(int i=0;i<Descent.Length;i++){
                var node=Find(name+"_Node_"+i);node.position=Descent[i]-Vector3.up*node.localScale.y*.5f;
                if(i==0)continue;
                var seg=Find(name+"_Seg_"+(i-1));var delta=Descent[i]-Descent[i-1];
                seg.rotation=Quaternion.LookRotation(delta,Vector3.up);
                seg.position=(Descent[i]+Descent[i-1])*.5f-seg.up*1.5f;
                seg.localScale=P(4.2f,3,delta.magnitude+.45f);
            }
            var data=terrain.terrainData;int n=data.heightmapResolution;var origin=terrain.GetPosition();
            var heights=data.GetHeights(0,0,n,n);
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                float x=origin.x+data.size.x*i/(n-1),z=origin.z+data.size.z*j/(n-1);
                if(x<155.5f||x>171||z<35||z>80)continue;
                float d=RoadDistance(x,z,out float y);
                if(d<6){float verge=Mathf.Clamp01((d-2.55f)/3.45f);
                    float target=(y-.075f-origin.y)/data.size.y;
                    // Seat both shoulders of the road in the hillside, including low ground outside the yard.
                    float allowance=verge*verge*8/data.size.y;
                    heights[j,i]=Mathf.Clamp(heights[j,i],target-allowance,target+allowance);}}
            data.SetHeights(0,0,heights);
            data.SetTreeInstances(data.treeInstances.Where(v=>RoadDistance(origin.x+data.size.x*v.position.x,origin.z+data.size.z*v.position.z,out _)>2.9f).ToArray(),false);
            for(int k=0;k<data.detailPrototypes.Length;k++){
                int w=data.detailWidth,h=data.detailHeight;var layer=data.GetDetailLayer(0,0,w,h,k);
                for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                    float x=origin.x+(i+.5f)*data.size.x/w,z=origin.z+(j+.5f)*data.size.z/h;
                    if(x>150&&x<165&&z>35&&z<80&&RoadDistance(x,z,out _)<2.36f)layer[j,i]=0;}
                data.SetDetailLayer(0,0,k,layer);}
            foreach(string parent in new[]{"Canopy","Understorey and fixtures","Fern and sedge banks","FernsAndGrass","UndergrowthBushes"})
                foreach(Transform t in Find(parent)){
                    var p=t.position;if(p.x>150&&p.x<165&&p.z>35&&p.z<80&&RoadDistance(p.x,p.z,out _)<2.77f)t.gameObject.SetActive(false);}
            terrain.Flush();Physics.SyncTransforms();
            var road = BuildDescentSurface(walk, art, terrain);
            var paint=Find("Night Road").Find(name+" Road Paint");if(paint)Object.DestroyImmediate(paint.gameObject);
            MarkDescent(Find("Night Road"), road, RoadBackGroundCover.MaterialAsset("RB_RoadPaint"));
            foreach(var pair in new[]{(0,164.3f,66f),(1,164f,55.3f),(2,159.8f,44f)}){
                var p=P(pair.Item2,Ground(pair.Item2,pair.Item3),pair.Item3);
                var lamp=Find("DescentLampLight_"+pair.Item1);
                var pole=scene.FirstOrDefault(t=>t.name=="DescentStreetLamp_"+pair.Item1 && t.GetComponentInChildren<MeshRenderer>());
                if(pole){var b=BoundsOf(pole);pole.position+=p-Foot(b);}
                lamp.position=p+P(-.5f,3.5f,0);
                var spill=scene.FirstOrDefault(t=>t && t.name=="DescentLampLight_"+pair.Item1+" baked spill");
                if(spill)spill.position=lamp.position;}
            Link("Lookout ramp seam",P(69.3f,4,68),P(71.5f,4,68));
            Link("Far bank south apron seam",P(95.8f,4,67.1f),P(98.65f,4,67.1f));
        }

        internal static Transform BuildDescentSurface(Transform walk, Transform art, Terrain terrain)
        {
            const string name = "RescueSwitchbackDescent";
            // Round the bends before building the ribbon. A sharp join folded the inner asphalt over itself.
            var sections = new List<Vector3> { Descent[0] };
            for (int i = 1; i < Descent.Length - 1; i++)
            {
                Vector3 previous = Descent[i - 1], corner = Descent[i], next = Descent[i + 1];
                float entryFraction = i == 1 ? .8f : .48f;
                Vector3 entry = Vector3.MoveTowards(corner, previous, Mathf.Min(2.65f, (corner - previous).magnitude * entryFraction));
                Vector3 exit = Vector3.MoveTowards(corner, next, Mathf.Min(2.65f, (corner - next).magnitude * .48f));
                for (int part = 0; part <= 8; part++)
                {
                    float t = part / 8f;
                    sections.Add(Vector3.Lerp(Vector3.Lerp(entry, corner, t), Vector3.Lerp(corner, exit, t), t));
                }
            }
            sections.Add(Descent[Descent.Length - 1]);
            RoadBackWoodlandPass.BuildPath(walk, art, terrain, name, sections.ToArray());
            var road = art.Find(name + " Surface");
            var mesh = road.GetComponent<MeshFilter>().sharedMesh;
            var lo = mesh.bounds.min;
            var size = mesh.bounds.size;
            mesh.uv2 = mesh.vertices.Select(p => new Vector2(.01f + .98f * (p.x - lo.x) / size.x,
                .01f + .98f * (p.z - lo.z) / size.z)).ToArray();
            FitDescentCollision(walk, road, terrain);
            return road;
        }

        static void FitDescentCollision(Transform walk, Transform road, Terrain terrain)
        {
            const string name = "RescueSwitchbackDescent";
            var surface = road.GetComponent<MeshFilter>().sharedMesh;
            var holder = walk.Find(name + " Collision");
            if (holder == null) holder = RoadBackNightRoad.Child(walk, name + " Collision");
            holder.SetPositionAndRotation(road.position, road.rotation);
            holder.localScale = road.lossyScale;
            var collider = holder.GetComponent<MeshCollider>();
            if (collider == null) collider = holder.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = null;
            collider.sharedMesh = surface;

            foreach (Transform item in walk)
            {
                if (item.name.StartsWith(name + "_Node_", StringComparison.Ordinal) ||
                    item.name.StartsWith(name + "_Seg_", StringComparison.Ordinal))
                    item.GetComponent<BoxCollider>().enabled = false;
            }

            // Where the embankment pokes through the asphalt, leave a small clearance under the paved mesh.
            var paved = new PavedSurface(road.GetComponent<MeshFilter>());
            var data = terrain.terrainData;
            var basePosition = terrain.GetPosition();
            var scale = data.heightmapScale;
            var bounds = road.GetComponent<Renderer>().bounds;
            int minX = Mathf.Max(0, Mathf.FloorToInt((bounds.min.x - basePosition.x) / scale.x));
            int minZ = Mathf.Max(0, Mathf.FloorToInt((bounds.min.z - basePosition.z) / scale.z));
            int maxX = Mathf.Min(data.heightmapResolution - 1, Mathf.CeilToInt((bounds.max.x - basePosition.x) / scale.x));
            int maxZ = Mathf.Min(data.heightmapResolution - 1, Mathf.CeilToInt((bounds.max.z - basePosition.z) / scale.z));
            var heights = data.GetHeights(minX, minZ, maxX - minX + 1, maxZ - minZ + 1);
            bool changed = false;
            for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                var point = basePosition + new Vector3(x * scale.x, 0f, z * scale.z);
                if (!paved.TryHeight(point, out float roadHeight)) continue;
                float target = Mathf.Clamp01((roadHeight - basePosition.y - .04f) / data.size.y);
                if (heights[z - minZ, x - minX] <= target) continue;
                heights[z - minZ, x - minX] = target;
                changed = true;
            }

            if (changed)
            {
                data.SetHeights(minX, minZ, heights);
                EditorUtility.SetDirty(data);
                terrain.Flush();
            }
        }

        internal static void MarkDescent(Transform parent, Transform road, Material paint)
        {
            // The first stretch is a pedestrian apron outside the cabin door.
            var vertices = road.GetComponent<MeshFilter>().sharedMesh.vertices;
            var sections = Enumerable.Range(0, vertices.Length / 4)
                .Select(i => (left: road.TransformPoint(vertices[i * 4 + 1]), right: road.TransformPoint(vertices[i * 4 + 2])))
                .SkipWhile(section => (section.left.x + section.right.x) * .5f < 155.3f)
                .ToArray();
            RoadBackNightRoad.Mark(parent, "RescueSwitchbackDescent Road Paint",
                sections.Select(section => section.left).ToArray(), sections.Select(section => section.right).ToArray(), paint);
        }

        // Height at a point projected onto just the asphalt triangles, excluding dirt shoulders.
        sealed class PavedSurface
        {
            readonly Vector3[] vertices;
            readonly int[] triangles;

            internal PavedSurface(MeshFilter filter)
            {
                vertices = filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
                triangles = filter.sharedMesh.GetTriangles(0);
            }

            internal bool TryHeight(Vector3 point, out float height)
            {
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]];
                    var b = vertices[triangles[i + 1]] - a;
                    var c = vertices[triangles[i + 2]] - a;
                    float determinant = Cross(b, c);
                    if (Mathf.Abs(determinant) < 1e-5f) continue;
                    float u = Cross(point - a, c) / determinant;
                    float v = Cross(b, point - a) / determinant;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    height = a.y + u * b.y + v * c.y;
                    return true;
                }
                height = 0f;
                return false;
            }

            static float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;
        }
        void Link(string name,Vector3 a,Vector3 b)
        {
            var link=RoadBackNightRoad.Child(root,name).gameObject.AddComponent<NavMeshLink>();
            link.startPoint=a;link.endPoint=b;link.width=.58f;link.bidirectional=true;
        }
    }
}
