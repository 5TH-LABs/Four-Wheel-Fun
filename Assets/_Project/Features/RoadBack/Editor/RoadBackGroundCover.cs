using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.EditorTools
{
    internal static class RoadBackGroundCover
    {
        internal const string Dir="Assets/_Project/Features/RoadBack/Materials/";
        internal static Material MaterialAsset(string file)
        {
            var m=AssetDatabase.LoadAssetAtPath<Material>(Dir+file+".mat");
            if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m,Dir+file+".mat");
            return m;
        }

        internal static Mesh MeshAsset(string file)
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Dir+file+".asset");
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Dir+file+".asset");}
            mesh.Clear();
            return mesh;
        }

        static Mesh Tuft(string name,int blades)
        {
            var rng=new System.Random(815);
            float Rand()=>(float)rng.NextDouble();
            var v=new List<Vector3>();var uv=new List<Vector2>();var norm=new List<Vector3>();var tris=new List<int>();
            for(int b=0;b<blades;b++)
            {
                float a=Rand()*Mathf.PI*2, radius=.34f*Mathf.Sqrt(Rand()), heading=a+(Rand()-.5f)*2;
                var root=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                var dir=new Vector3(Mathf.Cos(heading),0,Mathf.Sin(heading));
                var side=Vector3.Cross(Vector3.up,dir);
                float h=.23f+Rand()*.48f, reach=.14f+Rand()*.36f;
                float w=(.011f+Rand()*.014f)*(blades<25?1.45f:1);
                float band=rng.Next(8)/8f, u=band+.0625f;
                int idx=v.Count;
                for(int j=0;j<3;j++)
                {
                    float t=j*.40f;
                    var axis=root+Vector3.up*h*t+dir*reach*t*t;
                    float width=w*(1-t*.66f);
                    v.Add(axis-side*width);v.Add(axis+side*width);
                    uv.Add(new Vector2(u-.055f,t));uv.Add(new Vector2(u+.055f,t));
                    norm.Add((Vector3.up*.85f+dir*.33f-side*.13f).normalized);
                    norm.Add((Vector3.up*.85f+dir*.33f+side*.13f).normalized);
                }
                v.Add(root+Vector3.up*(h*.92f)+dir*reach);
                uv.Add(new Vector2(u,1));norm.Add(Vector3.up);
                int[] indices={0,2,1,1,2,3,2,4,3,3,4,5,4,6,5};
                foreach(int n in indices)tris.Add(idx+n);
            }
            var mesh=MeshAsset(name);mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetNormals(norm);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);return mesh;
        }

        public static void Plant(Transform root,Terrain terrain,Transform walk)
        {
            var mat=MaterialAsset("RB_RainSedge");
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"RB_SedgeBlades.png"));
            mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Cull",0);mat.doubleSidedGI=true;
            mat.SetFloat("_Smoothness",.18f);mat.enableInstancing=true;EditorUtility.SetDirty(mat);
            var near=Tuft("RB_SedgeNear",48);var far=Tuft("RB_SedgeFar",17);
            var rng=new System.Random(4192);
            float Roll()=>(float)rng.NextDouble();
            var patches=new List<RoadBackGrassField.Patch>();
            var td=terrain.terrainData;
            var origin=terrain.GetPosition();
            var slabs=walk.GetComponentsInChildren<BoxCollider>().Select(c=>(c.bounds,c.transform.worldToLocalMatrix,c.size,c.center)).ToArray();
            // Mask the actual footprint of the hard surfaces instead of clearing wide rectangles around every zone.
            bool HardGround(float x,float z)
            {
                if(x>80&&x<95&&z>38&&z<82)return true;
                if(x>59&&x<65.9f&&z>63&&z<70.5f)return true;
                foreach(var (bounds,inverse,size,center) in slabs)
                {
                    if(x<bounds.min.x || x>bounds.max.x || z<bounds.min.z || z>bounds.max.z)continue;
                    var local=inverse.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z))-center;
                    if(Mathf.Abs(local.x)<size.x*.49f && Mathf.Abs(local.z)<size.z*.49f)return true;
                }
                return false;
            }
            for(float z=origin.z;z<origin.z+td.size.z;z+=10)
            for(float x=origin.x;x<origin.x+td.size.x;x+=10)
            {
                var list=new List<Vector4>(330);
                var bounds=new Bounds();bool first=true;
                for(float dz=.25f;dz<10;dz+=.54f)
                for(float dx=.25f;dx<10;dx+=.54f)
                {
                    float wx=x+dx+(Roll()-.5f)*.48f,wz=z+dz+(Roll()-.5f)*.48f;
                    if(wx>origin.x+td.size.x || wz>origin.z+td.size.z || HardGround(wx,wz)) continue;
                    float cover=Mathf.PerlinNoise(wx*.108f+15,wz*.108f);
                    float scale=Mathf.Lerp(.56f,1.39f,cover)*(.73f+Roll()*.55f);
                    var p=new Vector3(wx,0,wz);
                    p.y=terrain.SampleHeight(p)+origin.y-.018f;
                    list.Add(new Vector4(p.x,p.y,p.z,scale));
                    if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);
                }
                if(list.Count==0)continue;
                bounds.Expand(3f);
                patches.Add(new RoadBackGrassField.Patch{bounds=bounds,plants=list.ToArray()});
            }
            root.gameObject.AddComponent<RoadBackGrassField>().Configure(near,far,mat,patches.ToArray());
        }
    }
}
