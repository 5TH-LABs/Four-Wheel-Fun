using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        static readonly Vector3[] Descent={new(153.2f,8,75),new(158.5f,7.7f,75),new(161.5f,6.05f,66),new(160.8f,4.05f,54),new(157,2.10f,44),new(158,2,38)};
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
            RoadBackWoodlandPass.BuildPath(walk,art,terrain,name);
            var road=art.Find(name+" Surface");var mesh=road.GetComponent<MeshFilter>().sharedMesh;
            var v=mesh.vertices;var left=v.Where((p,i)=>i%4==1).ToArray();var right=v.Where((p,i)=>i%4==2).ToArray();
            var lo=mesh.bounds.min;var size=mesh.bounds.size;
            mesh.uv2=v.Select(p=>new Vector2(.01f+.98f*(p.x-lo.x)/size.x,.01f+.98f*(p.z-lo.z)/size.z)).ToArray();
            var paint=Find("Night Road").Find(name+" Road Paint");if(paint)Object.DestroyImmediate(paint.gameObject);
            RoadBackNightRoad.Mark(Find("Night Road"),name+" Road Paint",left,right,RoadBackGroundCover.MaterialAsset("RB_RoadPaint"));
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
        void Link(string name,Vector3 a,Vector3 b)
        {
            var link=RoadBackNightRoad.Child(root,name).gameObject.AddComponent<NavMeshLink>();
            link.startPoint=a;link.endPoint=b;link.width=.58f;link.bidirectional=true;
        }
    }
}
