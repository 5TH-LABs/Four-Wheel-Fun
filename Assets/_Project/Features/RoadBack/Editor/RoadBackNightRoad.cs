using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    internal static class RoadBackNightRoad
    {
        internal static Transform Child(Transform root,string name)
        {
            var t=new GameObject(name).transform;t.SetParent(root,false);return t;
        }

        static MeshRenderer Strip(Transform root,string name,List<Vector3> v,List<Vector2> uv,List<int> tri,Material mat)
        {
            var mesh=RoadBackGroundCover.MeshAsset(name);
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var g=Child(root,name).gameObject;g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;return r;
        }

        internal static void Mark(Transform parent,string name,Vector3[] left,Vector3[] right,Material paint)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            foreach(float lane in new[]{.058f,.5f,.942f})
            {
                float length=0;
                for(int i=1;i<left.Length;i++)
                {
                    Vector3 a=Vector3.Lerp(left[i-1],right[i-1],lane), b=Vector3.Lerp(left[i],right[i],lane);
                    float segment=Vector3.Distance(a,b);
                    if(segment<.001f)continue;
                    float travelled=0;
                    while(travelled<segment-.0001f)
                    {
                        float phase=Mathf.Repeat(length+travelled,5.8f);
                        bool dash=phase<2.55f;
                        float end=lane==.5f?Mathf.Min(segment,travelled+Mathf.Max(.001f,(dash?2.55f:5.8f)-phase)):segment;
                        if(lane!=.5f||dash)
                        {
                            int n=vertices.Count;
                            foreach(float dist in new[]{travelled,end})
                            {
                                float t=dist/segment;
                                var across=Vector3.Lerp(right[i-1]-left[i-1],right[i]-left[i],t).normalized;
                                var center=Vector3.Lerp(a,b,t)+Vector3.up*.012f;
                                float half=lane==.5f?.059f:.052f;
                                vertices.Add(center-across*half);vertices.Add(center+across*half);
                                uv.Add(new Vector2(0,(length+dist)*.61f));uv.Add(new Vector2(.13f,(length+dist)*.61f));
                            }
                            triangles.AddRange(new[]{n,n+2,n+1,n+1,n+2,n+3});
                        }
                        travelled=end;
                    }
                    length+=segment;
                }
            }
            Strip(parent,name,vertices,uv,triangles,paint);
        }

        static void Fixture(Transform root,string name,Vector3 position,Vector3 size,Quaternion rotation,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root,false);go.transform.SetPositionAndRotation(position,rotation);
            go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
        }

        public static void Dress(Transform root,Terrain terrain)
        {
            var paint=RoadBackGroundCover.MaterialAsset("RB_RoadPaint");
            paint.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(RoadBackGroundCover.Dir+"RB_WornRoadPaint.png"));
            paint.SetFloat("_AlphaClip",1);paint.SetFloat("_Cutoff",.45f);paint.EnableKeyword("_ALPHATEST_ON");
            paint.SetOverrideTag("RenderType","TransparentCutout");paint.renderQueue=2450;paint.SetFloat("_Smoothness",.43f);EditorUtility.SetDirty(paint);
            foreach(string path in new[]{"HairpinRoad","RescueSwitchbackDescent"})
            {
                var g=GameObject.Find(path+" Surface");var mesh=g.GetComponent<MeshFilter>().sharedMesh;
                var verts=mesh.vertices;
                if (path == "RescueSwitchbackDescent" && GameObject.Find(path + " Collision") != null)
                {
                    RoadBackBlenderVisualPass.MarkDescent(root, g.transform, paint);
                    continue;
                }
                // The authored ribbon has two shoulder points and two asphalt points in each cross-section.
                var left=new List<Vector3>();var right=new List<Vector3>();
                for(int i=0;i<verts.Length;i+=4){left.Add(g.transform.TransformPoint(verts[i+1]));right.Add(g.transform.TransformPoint(verts[i+2]));}
                Mark(root,path+" Road Paint",left.ToArray(),right.ToArray(),paint);
                var size=mesh.bounds.size;var lo=mesh.bounds.min;
                mesh.uv2=verts.Select(p=>new Vector2(.01f+.98f*(p.x-lo.x)/size.x,.01f+.98f*(p.z-lo.z)/size.z)).ToArray();
                EditorUtility.SetDirty(mesh);
            }
            Mark(root,"Rescue Highway Paint",new[]{new Vector3(158,2.012f,40.5f),new Vector3(182,2.012f,40.5f)},
                new[]{new Vector3(158,2.012f,35.5f),new Vector3(182,2.012f,35.5f)},paint);
            var steel=AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_RB_RustyMetal.mat");
            var reflect=RoadBackGroundCover.MaterialAsset("RB_AgedReflector");
            reflect.SetColor("_BaseColor",new Color(.80f,.72f,.55f));reflect.SetFloat("_Smoothness",.48f);EditorUtility.SetDirty(reflect);
            // A corrugated crash rail follows the outer shoulder, leaving the spur entrance clear.
            Vector2[] pts={new(38.45f,28.8f),new(39.65f,31),new(40.3f,34),new(40.6f,37.6f),new(40.3f,40),new(38.05f,43.3f),new(35.1f,46.8f)};
            var rv=new List<Vector3>();var ru=new List<Vector2>();var rt=new List<int>();
            float distance=0;float[] height={.42f,.45f,.52f,.59f,.66f,.73f,.76f};float[] fold={0,.045f,.096f,.03f,.096f,.045f,0};
            for(int i=0;i<pts.Length;i++)
            {
                var p=new Vector3(pts[i].x,0,pts[i].y);p.y=terrain.SampleHeight(p)+terrain.GetPosition().y;
                var d=pts[Mathf.Min(i+1,pts.Length-1)]-pts[Mathf.Max(i-1,0)];
                var forward=new Vector3(d.x,0,d.y).normalized;var normal=Vector3.Cross(Vector3.up,forward);
                var rot=Quaternion.LookRotation(forward);
                Fixture(root,"Guardrail post",p+Vector3.up*.36f,new Vector3(.13f,.86f,.12f),rot,steel);
                Fixture(root,"Roadside reflector",p+Vector3.up*.78f-normal*.06f,new Vector3(.13f,.12f,.085f),rot,reflect);
                if(i>0)distance+=Vector2.Distance(pts[i-1],pts[i]);
                for(int j=0;j<height.Length;j++)
                {
                    rv.Add(p+Vector3.up*height[j]-normal*(.08f+fold[j]));ru.Add(new Vector2(distance*.48f,height[j]*2));
                    if(i==0 || j==0)continue;
                    int n=rv.Count-1,a=n-height.Length;rt.AddRange(new[]{a-1,n-1,a,a,n-1,n});
                }
            }
            var rail=RoadBackGroundCover.MaterialAsset("RB_Guardrail");rail.CopyPropertiesFromMaterial(steel);rail.SetFloat("_Cull",0);
            EditorUtility.SetDirty(rail);Strip(root,"Hairpin Crash Rail",rv,ru,rt,rail);
        }
    }
}
