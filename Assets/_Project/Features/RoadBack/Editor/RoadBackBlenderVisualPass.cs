using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        const string RootName="BlenderHyperrealAssets";
        const string Attachment="Blender attached visual";
        readonly Dictionary<int,MeshRenderer[]> models=new();
        readonly Transform root;
        readonly Transform[] scene;
        readonly Terrain terrain;
        RoadBackBlenderVisualPass()
        {
            var dressing=GameObject.Find("VisualDressing").transform;
            var previous=dressing.Find(RootName);if(previous)Object.DestroyImmediate(previous.gameObject);
            scene=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach(var t in scene.Where(t=>t.name==Attachment).ToArray())if(t)Object.DestroyImmediate(t.gameObject);
            scene=scene.Where(t=>t).ToArray();
            root=RoadBackNightRoad.Child(dressing,RootName);
            terrain=dressing.GetComponentInChildren<Terrain>();
            foreach(string path in RoadBackBlenderAssetImporter.Models()){
                int id=int.Parse(path.Substring(RoadBackBlenderAssetImporter.Root.Length,2));
                models.Add(id,AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>(true));}
            if(models.Count!=19)throw new InvalidOperationException("Expected the coupe and 18 environment packs.");
        }
        [MenuItem("Tools/FWF/RoadBack/Apply custom models and night lighting")]
        public static void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.path!=RoadBackGrayboxBuilder.ScenePath)throw new InvalidOperationException("Open Road Back in Edit Mode.");
            Apply();
            var nav=Object.FindAnyObjectByType<NavMeshSurface>();
            if(nav)nav.BuildNavMesh();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the scene.");
            AssetDatabase.SaveAssets();
        }
        internal static void Apply()
        {
            var pass=new RoadBackBlenderVisualPass();pass.Structures();pass.Equipment();pass.Fences();
            pass.FitRescueDescent();pass.GroundAndLight();RoadBackPackDYard.Assemble();Physics.SyncTransforms();
        }
        Transform Find(string name)=>scene.First(t=>t && t.name==name);
        void Hide(params string[] names)
        {
            foreach(var t in scene.Where(t=>t && names.Contains(t.name)))
                foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true)){
                    r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
        }
        static Vector3 P(float x,float y,float z)=>new(x,y,z);
        static Bounds BoundsOf(Transform t)
        {
            var rs=t.GetComponentsInChildren<MeshRenderer>(true);var b=rs[0].bounds;
            foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
        }
        static Vector3 Foot(Bounds b)=>new(b.center.x,b.min.y,b.center.z);
        Transform Set(int id,string name,Vector3 p,float yaw,Func<string,bool> include)
        {
            // With bakeAxisConversion enabled the source district's south entrance faces -Z.
            var group=RoadBackNightRoad.Child(root,name);group.SetPositionAndRotation(p,Quaternion.Euler(0,yaw-180f,0));
            foreach(var src in models[id].Where(r=>include(r.name) && !r.name.StartsWith("Overgrowth_"))){
                var part=RoadBackNightRoad.Child(group,src.name);
                part.localPosition=src.transform.position;part.localRotation=src.transform.rotation;part.localScale=src.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=src.GetComponent<MeshFilter>().sharedMesh;
                var rr=part.gameObject.AddComponent<MeshRenderer>();rr.sharedMaterials=src.sharedMaterials;
                if(src.name.Contains("Shell")||src.name.Contains("Roof")||src.name.Contains("Deck_Main")||src.name.Contains("Timber_Walls")){
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject,StaticEditorFlags.ContributeGI|StaticEditorFlags.OccludeeStatic);
                    rr.scaleInLightmap=.28f;
                }
            }
            if(group.childCount>0)return group;
            throw new InvalidOperationException("No model parts for "+name+" in pack "+id);
        }
        Transform Part(int id,string name,Vector3 feet,float yaw=180,Vector3 dimensions=default)
        {
            var t=Set(id,name,Vector3.zero,0,s=>s==name);
            var b=BoundsOf(t);
            if(dimensions!=default)t.localScale=P(dimensions.x/b.size.x,dimensions.y/b.size.y,dimensions.z/b.size.z);
            t.rotation=Quaternion.Euler(0,yaw,0);t.position+=feet-Foot(BoundsOf(t));return t;
        }
        void Attach(Transform visual,Transform anchor)
        {
            var holder=RoadBackNightRoad.Child(anchor,Attachment);
            visual.SetParent(holder,true);
        }
        void Match(int id,string mesh,string anchor,float yaw=180)
        {
            var a=Find(anchor);var rr=a.GetComponent<MeshRenderer>();Bounds b=rr.bounds;
            var g=Part(id,mesh,Foot(b),yaw);Attach(g,a);rr.enabled=false;
        }
        void LightAt(string name,Transform g,string part,Vector3 offset)
        {
            var t=g.Find(part);if(t)Find(name).position=BoundsOf(t).center+offset;
        }
        void Structures()
        {
            Hide("Fresh side-impact wreck","Forestry camp – split timber store","Galvanized lean-to over sorting bench","Exposed rafter","Camp front lintel","Cable store with cut-through doors","Pumping house","Radio dispatch cabin","Valve house annex","Bridge repair plank","BridgePillarW1","BridgePillarW2","BridgePillarE1","BridgePillarE2","Pump intake manifold","Dispatch service conduit");
            foreach(var t in scene.Where(t=>t.name.StartsWith("ShelterPost")||t.name.StartsWith("ShedWall")||t.name.StartsWith("PumpWall")||t.name.StartsWith("RadioWall")||t.name.StartsWith("LookoutPost")||t.name.StartsWith("LookoutRail"))) {
                var r=t.GetComponent<MeshRenderer>();if(r)r.enabled=false;}
            Hide("ShedRoof","PumpRoof","RadioRoof","ShelterRoof","LookoutCardPost","LookoutTinRoof","LookoutPad","LookoutOilLamp","CampHangingLamp","CampLadder","CampOilLamp","CampJerrycan","ShedBarrel","ShedWallCables","ShedMetalRack","ShedToolChest","ShedExteriorUtilityBox","PumpInteriorPipes","PumpExitLampModel","ShedWallLampModel");
            var car=Set(0,"Vintage coupe",P(24.4f,2.05f,26.64f),112,_=>true);
            var wheel=car.Find("Wheel_FL").GetComponent<MeshRenderer>();car.position+=Vector3.up*(2.044f-wheel.bounds.min.y);
            var previousImpact=Object.FindAnyObjectByType<RoadBackOpeningImpact>();
            if(previousImpact)Object.DestroyImmediate(previousImpact);
            Find("Detached bumper rail").GetComponent<RoadBackNoteInteractable>().Configure("wreck_impact","Inspect the bumper","AT THE POINT OF IMPACT","Rain beads on the torn edge of the bumper. Two black tyre marks end at the crushed wing. From inside the coupe, the hazard relay keeps clicking.");
            var nose=BoundsOf(car.Find("Lights_Front_Headlights_Signals")).center;
            var lens=nose+car.right*.62f;
            Find("HazardBulb").position=lens;Find("HazardLight").position=lens+car.forward*.20f;
            Find("Surviving crash headlamp").position=nose-car.right*.60f+car.forward*.1f;
            Find("Surviving crash headlamp").rotation=Quaternion.LookRotation(car.forward-Vector3.up*.12f);
            Find("WreckCollider").rotation=car.rotation;
            // Only the stone drain and ditch belong beside this open stretch of road.
            Set(6,"Roadside storm drain",P(22,1.70f,20.35f),0,n=>n!="Road_Asphalt_Sliver"&&!n.StartsWith("Guardrail_"));
            var camp=Set(1,"Forestry sorting shelter",P(47,2.99f,63.9f),180,n=>!n.StartsWith("Crate_")&&n!="Maintenance_Tag_Board");
            LightAt("CampLight",camp,"Shelter_Caged_Lamp",P(0,-.13f,-.18f));
            var shed=Set(2,"Ravine cable store",P(102,3.972f,70.5f),180,n=>!n.StartsWith("Door_")&&!n.StartsWith("Cable_Reel")&&n!="Pickup_Cable_Coil");
            LightAt("ShedBeaconLamp",shed,"Entry_Red_Caged_Lamp",P(-.17f,0,0));
            var pump=Set(3,"Station pump house",P(133.5f,7.974f,71),180,n=>!n.StartsWith("Door_"));
            var radio=Set(4,"District radio cabin",P(149,7.97f,77),180,n=>!n.StartsWith("Door_")&&n!="Radio_Equipment_Console"&&n!="Radio_Dispatch_Desk"&&n!="Radio_Desk_Lamp");
            FitCabinDoorway(radio.Find("RadioCabin_LapSiding_Brick_Shell").GetComponent<MeshFilter>());
            FitCabinProps(radio, Find("OC_Headphones"));
            LightAt("RadioDoorBeacon",radio,"West_Entry_Red_Beacon",P(-.18f,0,0));
            foreach(var side in new[]{"West","East"}){
                var pivot=Find("Radio"+side+"DoorPivot");
                var door=Set(4,"Dispatch "+side+" door",Vector3.zero,180,n=>n=="Door_"+side+"_Leaf");
                // Blender doors are exported posed open. Align the hinge and the long horizontal edge with the gameplay door.
                float open=side=="West"?68:-68;
                door.Rotate(0,open,0,Space.World);
                var b=BoundsOf(door);door.position+=P(pivot.position.x,pivot.position.y,pivot.position.z+.775f)-Foot(b);
                var initial=pivot.localRotation;pivot.localRotation=Quaternion.identity;
                Attach(door,pivot);pivot.localRotation=initial;Hide(side+"DoorLeaf");
            }
            var bridge=Set(5,"Maintenance bridge",P(88,4.012f,68),180,n=>!n.StartsWith("Bridge_Foliage"));
            // The competition bridge supplies the walkable hero object. Keep its original geometry below the replacement deck.
            var official=Find("OC_Bridge_Hero");
            foreach(var r in official.GetComponentsInChildren<MeshRenderer>()){
                r.enabled=r.name=="Bridge";
                if(!r.enabled)continue;
                var f=r.GetComponent<MeshFilter>();
                var source=PrefabUtility.GetCorrespondingObjectFromSource(f);
                var mesh=Object.Instantiate(source?source.sharedMesh:f.GetComponent<MeshCollider>().sharedMesh);
                var heights=mesh.vertices.Select(v=>f.transform.TransformPoint(v).y).ToArray();
                for(int s=0;s<mesh.subMeshCount;s++){
                    var triangles=mesh.GetTriangles(s);var beams=new List<int>();
                    for(int i=0;i<triangles.Length;i+=3){
                        if(Mathf.Max(heights[triangles[i]],Mathf.Max(heights[triangles[i+1]],heights[triangles[i+2]]))>3.90f)continue;
                        beams.Add(triangles[i]);beams.Add(triangles[i+1]);beams.Add(triangles[i+2]);
                    }
                    mesh.SetTriangles(beams,s);
                }
                f.sharedMesh=SaveFittedMesh(mesh,"BridgeUnderDeck");PrefabUtility.RecordPrefabInstancePropertyModifications(f);
            }
            var lookout=Set(9,"Ravine lookout shelter",P(73,4.015f,68),180,n=>true);
            OpenLookoutRail(lookout);
            FitRavineApproach(lookout, Find("PatrolRampNorthToBridge"), terrain);
            var card=Find("LookoutFieldCard");var clip=lookout.Find("Lookout_Lectern_Clipboard");
            if(clip){card.position=BoundsOf(clip).center;card.GetComponent<MeshRenderer>().enabled=false;}
            Hide("TubeWallSouth","TubeWallNorth","TubeRoofTop","TubeRoofSlopeS","TubeRoofSlopeN");
            var tube=Set(10,"Drainage tunnel",P(62.5f,3.015f,69.3f),180,n=>true);
            LightAt("TubeExitLight",tube,"Tube_Exit_Bulkhead_Lamp",P(.12f,-.08f,0));
            Hide("RadioTowerMast");var tower=Set(7,"Relay tower",P(149,8,83.1f),180,n=>!n.StartsWith("Overgrowth"));
            var beacon=tower.Find("Tower_Aviation_Beacon");var light=RoadBackNightRoad.Child(root,"Relay aviation light");
            light.position=BoundsOf(beacon).center+Vector3.up*.12f;
            light.gameObject.AddComponent<Light>();light.gameObject.AddComponent<RoadBackRelayBeacon>();
        }
        static void OpenLookoutRail(Transform lookout)
        {
            var part=lookout.Find("Lookout_Timber_Deck_And_Rails");var f=part.GetComponent<MeshFilter>();
            var mesh=Object.Instantiate(f.sharedMesh);var vv=mesh.vertices.Select(v=>part.TransformPoint(v)).ToArray();
            for(int s=0;s<mesh.subMeshCount;s++){
                var ix=mesh.GetTriangles(s);var kept=new List<int>(ix.Length);
                for(int i=0;i<ix.Length;i+=3){
                    var a=vv[ix[i]];var b=vv[ix[i+1]];var c=vv[ix[i+2]];
                    if(Mathf.Min(a.x,Mathf.Min(b.x,c.x))>75.55f && Mathf.Min(a.y,Mathf.Min(b.y,c.y))>4.04f &&
                        Mathf.Max(a.z,Mathf.Max(b.z,c.z))>67.1f && Mathf.Min(a.z,Mathf.Min(b.z,c.z))<68.9f)continue;
                    kept.Add(ix[i]);kept.Add(ix[i+1]);kept.Add(ix[i+2]);}
                mesh.SetTriangles(kept,s);}
            f.sharedMesh=SaveFittedMesh(mesh,"LookoutPassage");
        }
        static Mesh SaveFittedMesh(Mesh mesh,string name)
        {
            mesh.name=name;
            string path=RoadBackBlenderAssetImporter.Root+name+".asset";
            var prior=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(prior){EditorUtility.CopySerialized(mesh,prior);Object.DestroyImmediate(mesh);mesh=prior;}else AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
    }
}
