using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    internal static class RoadBackScenicHighway
    {
        static float Center(float x)
        {
            if(x<4)return 25+10*Mathf.SmoothStep(0,1,Mathf.Clamp01((-x-8)/72));
            return 25-10*Mathf.SmoothStep(0,1,Mathf.Clamp01((x-31)/56));
        }
        static float Grade(float x)
        {
            if(x<=4)return 2.037f+.011f*Mathf.Max(0,-x-6);
            // The gated service spur crosses this lane at x=43. Raise the crown to meet its gravel.
            float crossing=Mathf.Max(0,1-Mathf.Abs(x-43.5f)/8.5f);
            return 2.007f+.013f*Mathf.Max(0,x-36)+.33f*Mathf.SmoothStep(0,1,crossing);
        }
        static bool InCut(float x,float z,float halfWidth)=>(x<=4.25f || x>=29 && x<=105) && Mathf.Abs(z-Center(x))<halfWidth;

        internal static void Build(Transform root,Terrain terrain)
        {
            var group=RoadBackNightRoad.Child(root,"Scenic highway");
            ShapeCorridor(terrain);
            Ribbon(group,-96,4,"West approach");
            Ribbon(group,29,105,"Old through road");
            var west=GameObject.Find("BendBankWestEnd").GetComponent<BoxCollider>();
            west.size=new Vector3(1.5f,8,19);west.transform.position=new Vector3(3,4,25);
            var east=RoadBackNightRoad.Child(group,"Closed through lane boundary");
            east.position=new Vector3(37.8f,5,24.4f);
            east.gameObject.AddComponent<BoxCollider>().size=new Vector3(.8f,7,6.4f);
            var shoulder=RoadBackRoadWorks.Surface("WetPlanks");
            var faded=RoadBackGroundCover.MaterialAsset("RB_AgedReflector");
            for(int x=-84;x<98;x+=12){
                if(x>3 && x<34)continue;
                foreach(int side in new[]{-1,1}){
                    var p=new Vector3(x,Grade(x),Center(x)+side*3.43f);
                    RoadBackRoadWorks.Board(group,"Highway delineator",p+Vector3.up*.42f,new Vector3(.12f,.85f,.14f),shoulder);
                    RoadBackRoadWorks.Board(group,"Reflective cap",p+Vector3.up*.74f,new Vector3(.128f,.09f,.148f),faded);}}
            var closure=RoadBackRoadWorks.Board(group,"Washed-out lane closure",new Vector3(38,2.72f,24.5f),new Vector3(.09f,.24f,3.95f),shoulder,9);
            foreach(int side in new[]{-1,1})
                RoadBackRoadWorks.Board(group,"Closure trestle",closure.transform.position+new Vector3(0,-.28f,side*1.4f),new Vector3(.25f,.79f,.18f),shoulder);
            for(int i=-3;i<=3;i++){
                Vector3 p=closure.transform.position+closure.transform.forward*(i*.48f)-closure.transform.right*.052f;
                RoadBackRoadWorks.Board(group,"Faded closure reflector",p,new Vector3(.015f,.141f,.20f),faded,9);}
            var origin=terrain.GetPosition();
            var rng=new System.Random(658);var source=GameObject.Find("VisualDressing/Woodland Art/Canopy").transform;
            var sample=source.Cast<Transform>().Where(t=>t.gameObject.activeSelf && t.GetComponentInChildren<LODGroup>()).Take(15).ToArray();
            for(int x=-90;sample.Length>0 && x<origin.x+1;x+=4){
                foreach(int side in new[]{-1,1}){
                    float z=Center(x)+side*(7+(float)rng.NextDouble()*11);
                    var tree=UnityEngine.Object.Instantiate(sample[rng.Next(sample.Length)].gameObject,group).transform;
                    tree.SetPositionAndRotation(new Vector3(x,Grade(x)-.61f,z),Quaternion.Euler(0,rng.Next(360),0));}}
        }

        static void ShapeCorridor(Terrain t)
        {
            var td=t.terrainData;var p=t.GetPosition();var size=td.size;
            int res=td.heightmapResolution;var heights=td.GetHeights(0,0,res,res);
            for(int j=0;j<res;j++)for(int i=0;i<res;i++){
                float x=p.x+i*size.x/(res-1),z=p.z+j*size.z/(res-1);
                if(!InCut(x,z,10))continue;
                float bank=Mathf.Pow(Mathf.Max(0,Mathf.Abs(z-Center(x))-3.25f),1.6f)*.50f;
                heights[j,i]=Mathf.Min(heights[j,i],(Grade(x)-.11f+bank-p.y)/size.y);}
            td.SetHeights(0,0,heights);
            var trees=td.treeInstances.Where(a=>!InCut(p.x+a.position.x*size.x,p.z+a.position.z*size.z,4.15f)).ToArray();
            td.SetTreeInstances(trees,true);
            for(int k=0;k<td.detailPrototypes.Length;k++){
                int w=td.detailWidth,h=td.detailHeight;var data=td.GetDetailLayer(0,0,w,h,k);
                for(int j=0;j<h;j++)for(int i=0;i<w;i++)
                    if(InCut(p.x+(i+.5f)*size.x/w,p.z+(j+.5f)*size.z/h,3.05f))data[j,i]=0;
                td.SetDetailLayer(0,0,k,data);}
            foreach(string path in new[]{"VisualDressing/Woodland Art/Canopy","Night Road/Understorey and fixtures"}){
                var g=GameObject.Find(path);if(!g)continue;
                foreach(Transform tree in g.transform){
                    var q=tree.position;if(!InCut(q.x,q.z,10))continue;
                    if(InCut(q.x,q.z,4.15f))tree.gameObject.SetActive(false);
                    q.y=Mathf.Min(q.y,t.SampleHeight(q)+p.y-.13f);tree.position=q;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tree);PrefabUtility.RecordPrefabInstancePropertyModifications(tree.gameObject);}}
            var field=UnityEngine.Object.FindAnyObjectByType<RoadBackGrassField>();
            if(field)field.RefitGround(v=>!InCut(v.x,v.z,2.84f),v=>InCut(v.x,v.z,10)?t.SampleHeight(new Vector3(v.x,0,v.z))+p.y-.018f:v.y);
            EditorUtility.SetDirty(td);t.Flush();
        }

        static void Ribbon(Transform root,int start,int end,string name)
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var road=new List<int>();var soil=new List<int>();
            var left=new List<Vector3>();var right=new List<Vector3>();
            for(int x=start;x<=end;x++){
                float center=Center(x),y=Grade(x);
                float skirt=x< -17?24f:3.7f;
                float[] widths={-skirt,-3.08f,-2.60f,2.60f,3.08f,skirt};
                for(int j=0;j<widths.Length;j++){
                    float lift=j==0||j==5?-.51f:j==1||j==4?-.065f:0;
                    var pos=new Vector3(x,y+lift,center+widths[j]);v.Add(pos);uv.Add(new Vector2(x*.25f,widths[j]*.25f));
                    if(j==2)left.Add(pos);if(j==3)right.Add(pos);
                    if(x==start||j==0)continue;int n=v.Count-1;
                    (j==3?road:soil).AddRange(new[]{n-7,n-6,n,n-7,n,n-1});}}
            var mesh=RoadBackGroundCover.MeshAsset(name);mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=2;
            mesh.SetTriangles(road,0);mesh.SetTriangles(soil,1);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var obj=RoadBackNightRoad.Child(root,name).gameObject;
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterials=new[]{RoadBackRoadWorks.Surface("WetAsphalt"),RoadBackRoadWorks.Surface("MudLeaves")};
            obj.AddComponent<MeshCollider>().sharedMesh=mesh;
            int merge=start>0?8:0;
            RoadBackNightRoad.Mark(root,name+" paint",right.Skip(merge).ToArray(),left.Skip(merge).ToArray(),RoadBackGroundCover.MaterialAsset("RB_RoadPaint"));
        }
    }
}
