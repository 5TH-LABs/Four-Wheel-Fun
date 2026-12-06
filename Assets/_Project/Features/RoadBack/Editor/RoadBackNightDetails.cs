using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    internal static class RoadBackNightDetails
    {
        public static void Apply(Transform root,Terrain terrain)
        {
            var prior=root.Find("Understorey and fixtures");
            if(prior)Object.DestroyImmediate(prior.gameObject);
            var details=RoadBackNightRoad.Child(root,"Understorey and fixtures");
            var kit=GameObject.Find("PhotogrammetryBoulders").transform.Find("HeroRock_pine_roots_19");
            if(kit)
            {
                var renderer=kit.GetComponentsInChildren<MeshRenderer>(true).First();
                var filter=renderer.GetComponent<MeshFilter>();
                var source=PrefabUtility.GetCorrespondingObjectFromSource(filter);
                if(source)
                {
                    var prop=RoadBackNightRoad.Child(details,"Exposed pine roots");
                    prop.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                    var r=prop.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=renderer.sharedMaterial;
                    prop.rotation=Quaternion.Euler(0,30,0)*source.transform.rotation;prop.localScale=source.transform.lossyScale;
                    var b=r.bounds;prop.localScale*=2.45f/Mathf.Max(b.size.x,b.size.z);b=r.bounds;
                    var target=new Vector3(18.7f,0,32);
                    target.y=terrain.SampleHeight(target)+terrain.GetPosition().y-.18f;
                    prop.position+=target-new Vector3(b.center.x,b.min.y,b.center.z);
                    kit.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(kit.gameObject);
                }
            }
            var signMat=AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_RB_OfficialRadioDark.mat");
            foreach(var label in Object.FindObjectsByType<TextMesh>())
            {
                var p=label.transform.position;
                if(label.text.StartsWith("["))
                {
                    var crate=label.transform.parent;
                    var face=crate.Find("OC_Crate_Visual");
                    if(!face)continue;
                    var b=RoadBackAssetPipeline.CalculateBounds(face.gameObject);
                    p=new Vector3(b.center.x,b.center.y,b.min.z-.025f);
                    Fit(label,p,0,Mathf.Min(.76f,b.size.x*.85f));
                }
                else if(label.text.StartsWith("TAG:"))
                {
                    var card=GameObject.Find("MaintenanceTagCard").GetComponent<Renderer>().bounds;
                    label.color=new Color(.13f,.12f,.10f);
                    Fit(label,new Vector3(card.center.x,card.center.y,card.min.z-.014f),0,card.size.x*.90f);
                }
                else if(label.text.StartsWith("TOWN"))
                    Fit(label,new Vector3(166,4.05f,35.08f),180,2.12f);
                else if(label.text=="CHECKPOINT 3")
                {
                    var back=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(back.GetComponent<Collider>());back.name="Checkpoint placard";back.transform.SetParent(details,false);
                    back.transform.position=new Vector3(161,3.77f,40.4f);back.transform.localScale=new Vector3(.08f,.44f,1.3f);
                    back.GetComponent<Renderer>().sharedMaterial=signMat;
                    Fit(label,new Vector3(160.95f,3.77f,40.4f),90,1.11f);
                }
                else if(label.text=="A"||label.text=="B"||label.text=="C")
                    Fit(label,p,90,.23f);
            }
            foreach(string head in new[]{"TruckHeadlightL","TruckHeadlightR"})
            {
                var l=GameObject.Find(head).GetComponent<Light>();
                l.intensity=15;l.range=23;l.color=new Color(1,.87f,.70f);
            }
            PlantYoungTrees(details,terrain);
        }

        static void Fit(TextMesh text,Vector3 p,float yaw,float width)
        {
            text.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
            text.transform.localScale=Vector3.one;
            float natural=text.GetComponent<MeshRenderer>().localBounds.size.x;
            text.transform.localScale=Vector3.one*(width/Mathf.Max(.001f,natural));
        }

        static void PlantYoungTrees(Transform parent,Terrain terrain)
        {
            string[] types={"Spruce/Spruce 2","Birch/Birch 5","Ash/Ash 3"};
            var prefabs=types.Select(t=>AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Realistic Tree/Prefabs/URP/"+t+".prefab")).ToArray();
            var rng=new System.Random(3814);
            float Roll()=>(float)rng.NextDouble();
            for(int i=0;i<430;i++)
            {
                float x=-5+Roll()*194,z=-6+Roll()*123;
                if(!RoadBackEnvironmentDresser.IsNearRoute(x,z,14) || RoadBackEnvironmentDresser.IsInsideWalkableSurface(x,z,1.1f))continue;
                if(x>54&&x<107&&z>54&&z<78)continue;
                if(Mathf.PerlinNoise(x*.13f,z*.08f)<.47f)continue;
                var p=new Vector3(x,0,z);p.y=terrain.SampleHeight(p)+terrain.GetPosition().y-.09f;
                var g=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[rng.Next(prefabs.Length)],parent);
                g.transform.SetPositionAndRotation(p,Quaternion.Euler(0,Roll()*360,0));
                var r=g.GetComponentsInChildren<MeshRenderer>().Where(m=>m.name.EndsWith("LOD0")).ToArray();
                var b=r[0].bounds;foreach(var m in r)b.Encapsulate(m.bounds);
                g.transform.localScale*=Mathf.Lerp(1.8f,4.4f,Roll())/b.size.y;
                g.transform.position+=Vector3.up*(p.y-r.Min(m=>m.bounds.min.y));
                foreach(var col in g.GetComponentsInChildren<Collider>())col.enabled=false;
                foreach(var ps in g.GetComponentsInChildren<ParticleSystem>())
                {var main=ps.main;main.playOnAwake=false;var em=ps.emission;em.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(ps);}
            }
        }
    }
}
