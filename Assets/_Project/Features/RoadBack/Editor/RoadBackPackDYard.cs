using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackPackDYard
    {
        const string Art = RoadBackBlenderAssetImporter.PackD;
        const string Group = "Forestry yard and field equipment";
        static Terrain ground;
        static readonly Vector3 Front = new(47, 2.98f, 54);
        static GameObject Model(string name, Transform parent, Vector3 pos, float yaw = 0)
        {
            string path = AssetDatabase.FindAssets(name+" t:Model",new[]{Art.TrimEnd('/')})
                .Select(AssetDatabase.GUIDToAssetPath).Single(p=>Path.GetFileNameWithoutExtension(p)==name);
            var model = new GameObject(name);
            model.transform.SetParent(parent,false);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),model.transform);
            model.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
            return model;
        }
        static Transform Part(GameObject model,string name) =>
            model.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
        static Bounds BoundsOf(Transform t)
        {
            var renderers=t.GetComponentsInChildren<Renderer>(true);
            var b=renderers[0].bounds;
            foreach(var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }
        static GameObject Box(Transform root,string name,Vector3 center,Vector3 size,bool trigger=false)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(root,true); obj.transform.position=center;
            var box=obj.AddComponent<BoxCollider>(); box.size=size; box.isTrigger=trigger;
            if(!trigger && size.y>2 && size.x*size.z>1) {
                var obstacle=obj.AddComponent<NavMeshObstacle>(); obstacle.shape=NavMeshObstacleShape.Box; obstacle.size=size; obstacle.carving=true;
            }
            return obj;
        }
        static void Action(GameObject obj,YardAction action,Transform hardware=null) =>
            obj.AddComponent<RoadBackYardInteraction>().Configure(action,hardware);
        static GameObject Wall(Transform root,Vector3 a,Vector3 b,int variation)
        {
            string[] names={"WallPattern_A_IntactWeathered_4m","WallPattern_C_ButtressPatch_4m","WallPattern_B_BrokenParapet_4m"};
            Vector3 delta=b-a;
            float yaw=Mathf.Atan2(-delta.z,delta.x)*Mathf.Rad2Deg;
            Vector3 center=(a+b)*.5f;
            float baseY=center.y;
            if(ground) foreach(var p in new[]{a,b,center}) baseY=Mathf.Min(baseY,ground.SampleHeight(p)+ground.transform.position.y-.08f);
            center.y=baseY;
            var wall=Model(names[variation%3],root,center,yaw);
            wall.transform.localScale=new Vector3(delta.magnitude/4,1+(a.y-baseY)/2.69f,1);
            var col=wall.AddComponent<BoxCollider>(); col.center=new Vector3(0,1.25f,0); col.size=new Vector3(4,3.2f,.46f);
            return wall;
        }
        static void Run(Transform root,Vector3 a,Vector3 b)
        {
            int n=Mathf.Max(1,Mathf.RoundToInt(Vector3.Distance(a,b)/4f));
            for(int i=0;i<n;i++)Wall(root,Vector3.Lerp(a,b,(float)i/n),Vector3.Lerp(a,b,(float)(i+1)/n),i);
        }
        static Vector3 Ground(float x,float z)=>new(x,Front.y,z);

        [MenuItem("Tools/FWF/RoadBack/Install Pack D in Road Back")]
        public static void Install()
        {
            if(Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before installing Pack D.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=RoadBackGrayboxBuilder.ScenePath){
                if(scene.isDirty) throw new InvalidOperationException("Save the open scene first.");
                scene=EditorSceneManager.OpenScene(RoadBackGrayboxBuilder.ScenePath);
            }
            RoadBackBlenderAssetImporter.PreparePackD();
            Assemble();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the forestry yard.");
            AssetDatabase.SaveAssets();
        }

        internal static void Assemble()
        {
            var old=GameObject.Find(Group);
            if(old)Object.DestroyImmediate(old);
            var player=Object.FindAnyObjectByType<RoadBackPlayerController>();
            var camera=player.GetComponentInChildren<Camera>();
            foreach(var child in camera.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Held inspection torch"||t.name=="Held forestry handset").ToArray())
                Object.DestroyImmediate(child.gameObject);
            var root=new GameObject(Group).transform;
            ground=Object.FindAnyObjectByType<Terrain>();
            
            var scene=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach(var t in scene)
            {
                if(t.name.StartsWith("RunoffRock") || t.name.StartsWith("CampWall") || t.name=="CampFenceCollider" || t.name.StartsWith("CampChainlink"))
                    t.gameObject.SetActive(false);
                var r=t.GetComponent<MeshRenderer>(); if(!r)continue;
                var p=r.bounds.center;
                if((p.x>60 && p.x<65.6f && p.z>65 && p.z<68 && t.name.Contains("rock",StringComparison.OrdinalIgnoreCase) && r.bounds.size.y<1.3f) ||
                   (p.x>38 && p.x<57 && p.z>53 && p.z<69 && t.name.StartsWith("Fence_Creosote"))) t.gameObject.SetActive(false);
            }
            var front=Model("24_Compound_Brick_Wall_Gate_Ladder",root,Front);
            var ladder=Part(front,"Compound_Ladder");
            var lockPart=Part(front,"Compound_Gate_Padlock");
            // Point the lock face and the climbing side toward the incoming forest trail.
            if(BoundsOf(ladder).center.z>Front.z)front.transform.Rotate(0,180,0);
            float side=Mathf.Sign(BoundsOf(ladder).center.x-Front.x);
            float left=Front.x+(side>0?-6.76f:-4.62f),right=Front.x+(side>0?4.62f:6.76f);
            Box(root,"Gate and masonry collision",Ground((left+right)*.5f,54)+Vector3.up*1.36f,new Vector3(right-left,3.18f,.43f));
            Box(root,"Blind masonry return",Ground(Front.x+side*4.62f,52.83f)+Vector3.up*1.3f,new Vector3(.44f,3.05f,2.34f));
            var lockBounds=BoundsOf(lockPart);
            Action(Box(root,"Padlock interaction",lockBounds.center+Vector3.back*.15f,new Vector3(2.95f,2.15f,.52f),true),YardAction.Gate,lockPart);
            float west=37,east=57,north=70;
            // An offset return screens the ladder from the gate approach. Leave a walkable lane behind it.
            Run(root,Ground(Front.x+side*2.25f,51.6f),Ground(Front.x+side*5.3f,51.6f));
            // Walkable, weathered threshold beds support the gate even on the sloping verge.
            var footing=GameObject.CreatePrimitive(PrimitiveType.Cube);
            footing.name="Concrete gate sill";footing.transform.SetParent(root);
            footing.transform.position=Ground((left+right)*.5f,54)-Vector3.up*.23f;
            footing.transform.localScale=new Vector3(right-left,.45f,1.05f);
            footing.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/24/M_Compound_CrackedConcrete.mat");
            Run(root,Ground(west,54),Ground(left,54)); Run(root,Ground(right,54),Ground(east,54));
            Run(root,Ground(west,54),Ground(west,north)); Run(root,Ground(west,north),Ground(east,north));
            Run(root,Ground(east,54),Ground(east,64)); Run(root,Ground(east,68),Ground(east,north));
            var door=Model("24_Compound_Brick_Wall_Gate_Ladder",root,Ground(east,66),90);
            // Only the two steel leaves form the inside-operated sliding service shutter.
            foreach(var r in door.GetComponentsInChildren<MeshRenderer>())
                if(!r.name.StartsWith("Compound_GateLeaf")) { r.enabled=false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
            door.transform.localScale=new Vector3(1.13f,1,1);
            var doorCollider=door.AddComponent<BoxCollider>(); doorCollider.center=new Vector3(0,1.2f,0); doorCollider.size=new Vector3(3.6f,3.2f,.42f);
            Action(door,YardAction.Exit);

            var lb=BoundsOf(ladder);
            float lx=lb.center.x, topY=Mathf.Max(Front.y+3.03f,BoundsOf(Part(front,"Compound_Ladder_Landing")).max.y+.04f);
            var mount=new Vector3(lx,Front.y+.05f,Front.z-.67f);
            var crest=new Vector3(lx,topY+.05f,mount.z);
            var top=new Vector3(lx,topY+.04f,Front.z+.32f);
            Box(root,"Ladder crest footing",new Vector3(lx,topY-.1f,Front.z+.14f),new Vector3(1.25f,.2f,1.12f));
            var climb=Box(root,"Maintenance ladder rungs",mount+Vector3.up*1.35f,new Vector3(.85f,2.8f,.55f),true);
            climb.AddComponent<RoadBackYardInteraction>().Configure(YardAction.Ladder,null,mount,crest,top);

            var bench=Model("23_Battery_Bay_And_Maintenance_Bench",root,Ground(lx,57.6f));
            if(BoundsOf(Part(bench,"BatteryBay_Tray")).center.z>bench.transform.position.z)bench.transform.Rotate(0,180,0);
            var bb=BoundsOf(Part(bench,"Maintenance_Bench_Frame"));
            bench.transform.position+=Vector3.up*(3-bb.min.y);
            var benchHull=Box(root,"Workbench frame collision",new Vector3(lx,3.4f,57.6f),new Vector3(1.51f,.8f,.65f));
            float shelfX=lx-Mathf.Sign(BoundsOf(Part(bench,"BatteryBay_Tray")).center.x-lx)*.4f;
            var radio=Model("22_Handheld_Walkie_Talkie",root,new Vector3(shelfX,3.511f,57.43f));
            var rb=BoundsOf(radio.transform); radio.transform.position+=Vector3.up*(3.511f-rb.min.y);
            var pickup=radio.AddComponent<BoxCollider>();pickup.center=new Vector3(0,.08f,-.09f);pickup.size=new Vector3(.36f,.48f,.44f);pickup.isTrigger=true;
            Action(radio,YardAction.Handset);
            // Limit the bench collision to its back so the recessed shelf can be targeted.
            benchHull.transform.position+=Vector3.forward*.16f;benchHull.GetComponent<BoxCollider>().size=new Vector3(1.51f,.8f,.33f);
            var light=new GameObject("Maintenance bench task light").AddComponent<Light>();
            light.transform.SetParent(root); light.transform.position=new Vector3(lx,4.8f,56.8f);light.type=LightType.Point;light.range=4;light.intensity=1.4f;light.color=new Color(1,.74f,.44f);

            var torch=Model("21_Inspection_Torch",camera.transform,Vector3.zero);
            var held=Model("22_Handheld_Walkie_Talkie",camera.transform,Vector3.zero);
            torch.name="Held inspection torch";held.name="Held forestry handset";
            torch.transform.SetLocalPositionAndRotation(new Vector3(.15f,-.145f,.38f),Quaternion.identity);
            held.transform.SetLocalPositionAndRotation(new Vector3(.13f,-.16f,.4f),Quaternion.identity);
            if(torch.transform.InverseTransformPoint(BoundsOf(Part(torch,"Torch_Lens")).center).z<0)torch.transform.Rotate(0,180,0);
            if(held.transform.InverseTransformPoint(BoundsOf(Part(held,"Walkie_Receive_LED")).center).z>0)held.transform.Rotate(0,180,0);
            var beam=GameObject.Find("PlayerFlashlight").GetComponent<Light>();
            var kit=player.GetComponent<RoadBackFieldKit>()??player.gameObject.AddComponent<RoadBackFieldKit>();
            kit.Configure(torch,held,beam,Part(held,"Walkie_Receive_LED").GetComponent<Renderer>());
            held.SetActive(false);
            EditorUtility.SetDirty(kit);
            var hull=GameObject.Find("WreckCollider").GetComponent<Collider>();
            var starter=Box(root,"Coupe ignition",hull.bounds.center+Vector3.left*(hull.bounds.extents.x+.1f),new Vector3(.45f,1.6f,1.35f),true);
            Action(starter,YardAction.Ignition);
            var signPost=GameObject.CreatePrimitive(PrimitiveType.Cube);
            signPost.name="Forestry depot marker post";
            signPost.transform.SetParent(root,false);
            signPost.transform.position=new Vector3(26.4f,2.8f,27.6f);
            signPost.transform.localScale=new Vector3(.10f,1.8f,.10f);
            signPost.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Features/RoadBack/Materials/Blender/24/M_Compound_ChainIron.mat");
            RoadBackRoadWorks.Placard(root,"FORESTRY DEPOT   /   BATTERY SERVICE",new Vector3(26.32f,3.55f,27.6f),1.48f,90);
            RoadBackRoadWorks.Placard(door.transform,"RUNOFF ACCESS   /   LIFT LATCH",new Vector3(east-.18f,4.28f,66),1.15f,90);
            // Wing walls close the shoulder between the yard shutter and the two sides of the bore.
            Run(root,Ground(east,64),Ground(59.4f,68.36f));
            Run(root,Ground(east,68),Ground(59.4f,70.24f));
            Run(root,Ground(59.4f,68.36f),Ground(62.5f,68.36f));
            Run(root,Ground(59.4f,70.24f),Ground(62.5f,70.24f));
            // Two adjoining collapsed retaining walls funnel the player to the tube bore.
            Run(root,Ground(62.5f,56.4f),Ground(62.5f,68.38f)); Run(root,Ground(62.5f,70.22f),Ground(62.5f,82.22f));
            Box(root,"Culvert roof anti-bypass",new Vector3(62.5f,5.65f,69.3f),new Vector3(.5f,2.9f,1.9f));
            // Start the crouch before the standing capsule touches the arch at either end.
            var crawl=GameObject.Find("TubeCrawlZone").GetComponent<BoxCollider>();
            var crawlSize=crawl.size;
            crawlSize.x=7.55f/Mathf.Abs(crawl.transform.lossyScale.x);
            crawl.size=crawlSize;
            EditorUtility.SetDirty(crawl);
            foreach(var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(l.type==LightType.Directional || l.shadows==LightShadows.None)continue;
                var data=l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() ??
                    l.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                var so=new SerializedObject(data);
                so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=l.name=="PlayerFlashlight"?1:0;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            }
            Physics.SyncTransforms();
        }
    }
}
