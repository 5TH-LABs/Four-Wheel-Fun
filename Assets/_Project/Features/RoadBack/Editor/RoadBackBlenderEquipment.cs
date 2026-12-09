using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        void Equipment()
        {
            Hide("GateWallNorth","GateWallSouth","GateHingePost","GateIronLeaf","GateChainlinkLeaf","GateLeafFallback");
            var gate=Set(12,"Wind gate passage",P(114,5.005f,60.8f),180,n=>n!="WindGate_Iron_Leaf"&&n!="WindGate_Timber_Wedge");
            LightAt("WindGateLight",gate,"WindGate_Bulkhead_Lamp",P(0,0,-.14f));
            var hinge=Find("HingePivot");
            var leaf=Set(12,"Working iron gate",Vector3.zero,152,n=>n=="WindGate_Iron_Leaf");
            leaf.position+=hinge.position-leaf.GetChild(0).position;Attach(leaf,hinge);
            FitWindGate(hinge, leaf);
            Match(12,"WindGate_Timber_Wedge","GateWedge_Interactable");
            Match(12,"WindGate_Timber_Wedge","PlacedGateWedge");
            Hide("CampBarrel1","CampBarrel2","CampStumpSeat","YardTank","YardFloodlightStand","RepairPowerBoxModel","CheckpointPostSouth","CheckpointPostNorth","TownSignPost","TownSignBoard","Checkpoint placard","CheckpointBarrierS","CheckpointBarrierN","RadioDoorBeaconModel");
            // Keep assembled furniture sets together so the lantern, firewood, stool and axe retain their supports.
            Set(15,"West camp workbench",P(43.4f,3.01f,58.4f),90,n=>n=="Camp_Work_Table"||n=="Camp_Table_Lantern"||n=="Camp_Folding_Stool");
            Part(15,"Camp_Rusted_Wheelbarrow",P(51.7f,3,56.5f),-40);
            Part(15,"Camp_Burn_Barrel",P(50.6f,3,57.75f));Part(15,"Camp_Jerrycan",P(51.8f,3,58));
            Part(15,"Camp_Supply_Crate",P(42.5f,3,64.9f));
            var stump=Part(15,"Camp_Chopping_Stump",P(42.6f,3,60.4f));
            Part(15,"Camp_Forestry_Axe",P(42.6f,BoundsOf(stump).max.y-.08f,60.4f),135);
            Part(16,"Ravine_Cableway_Winch_Gantry",P(78.6f,Ground(78.6f,74),74),90);
            foreach(var pair in new[]{("A","LandmarkA_Beam"),("B","LandmarkB_ShedCorner"),("C","LandmarkC_FencePost")}){
                var b=Find(pair.Item2).GetComponent<MeshRenderer>().bounds;Part(16,"Patrol_Pylon_"+pair.Item1,Foot(b),90);
                Hide(pair.Item2);
                var label=scene.Select(t=>t.GetComponent<TextMesh>()).FirstOrDefault(t=>t&&t.text==pair.Item1);
                if(label)label.GetComponent<MeshRenderer>().enabled=false;
            }
            Part(17,"Hideout_Tally_Concrete_Pier",P(96.4f,3,61.2f));
            Part(17,"Hideout_Tarp_Cardboard_Clues",P(97.3f,3,61.5f),85);
            Part(17,"Hideout_Field_Thermos",P(97.3f,3.035f,62.15f));Part(17,"Hideout_Wet_CardboardBox",P(97.9f,3,61.4f));
            var trunk=Part(17,"Storm_Fallen_Trunk",P(44.2f,3.85f,43),180,P(4.2f,.78f,.85f));
            FitFallenTrunk(trunk);
            var fork=Find("Woodland Art").Cast<Transform>().First(t=>t.name.StartsWith("tree_stump") &&
                Mathf.Abs(t.position.x-45.95f)<.18f && Mathf.Abs(t.position.z-43.1f)<.18f);
            // Keep the split eastern end resting in the stump fork while preserving the crawl clearance.
            var forkScale=fork.localScale;forkScale.y*=1.92f/BoundsOf(fork).size.y;fork.localScale=forkScale;
            Part(17,"Storm_Uprooted_RootMass",P(42.1f,2.43f,43),180,P(1.4f,2.03f,1.65f));
            foreach(var t in scene.Where(t=>t.parent && t.parent.name=="Woodland Art" && Mathf.Abs(t.position.x-44.1f)<.2f && Mathf.Abs(t.position.z-43)<.3f))HideDirect(t);
            Match(17,"Crash_Torn_Bumper_Wreckage","Detached bumper rail",95);
            Match(14,"Prop_Station_Fuse","Pickup_Fuse");Match(14,"Prop_Generator_Lever","GeneratorLever");
            Part(14,"Prop_Generator_Switchgear",P(131,8,58.96f),180,P(1.38f,1.58f,.48f));
            Match(14,"Prop_Hanging_Tin_Tag","TagPanel");
            var can=Part(14,"Prop_Trap_Rusted_Can",P(99.5f,4.81f,68.88f));Attach(can,Find("TagPanel").parent);
            Find("CrookedReflector_Wreck").gameObject.SetActive(false);
            Match(14,"Prop_Surveyor_Trail_Stake","SpurMarkerPost");Hide("SpurSurveyorTape");
            var slip=Find("RoadClue_DeliverySlip");var clip=Part(14,"Prop_Delivery_Clipboard",Vector3.zero);
            var cb=BoundsOf(clip);clip.position-=cb.center;var mounted=RoadBackNightRoad.Child(root,"Dashboard clipboard");
            clip.SetParent(mounted,true);mounted.rotation=Quaternion.Euler(-66,10,0);mounted.position=slip.position;
            var pencil=Part(14,"Prop_Green_Pencil",mounted.position+P(.07f,.014f,-.015f));pencil.SetParent(mounted,true);
            Attach(mounted,slip);slip.GetComponent<MeshRenderer>().enabled=false;
            Match(14,"Prop_Station_Logbook","StationLogAndNote");
            Part(18,"Yard_Pipe_Manifold_And_Bund",P(140,8,64.25f),180,P(3.82f,2.25f,3.31f));
            var annex=Part(18,"Yard_Valve_House_Annex",P(134,8,82.04f),180,P(5.8f,3.95f,3.6f));
            var pallet=Part(18,"Yard_Wooden_Pallet",P(146,8,57.1f));var top=BoundsOf(pallet).max.y;
            Part(18,"Yard_Drum_01",P(145.69f,top,57.14f));Part(18,"Yard_Drum_02",P(146.31f,top,57.14f));
            Part(18,"Yard_Pallet_Crate",P(147.3f,8,57.4f));
            var cage=Part(18,"Yard_Padlocked_Equipment_Cage",P(151,8,59.4f));
            Solid(cage);Part(18,"Yard_Tripod_Floodlight_Mast",P(151.4f,8,64.7f));
            for(int i=0;i<4;i++)Part(18,"Yard_Cable_Trench_Grate",P(134.5f+i*2.25f,8.012f,62.1f),180,P(2.22f,.025f,.46f));
            foreach(var t in scene.Where(t=>t.parent && t.parent.name=="Woodland Art" && t.position.x>139.9f&&t.position.x<140.1f && t.position.z>64&&t.position.z<66.3f))HideDirect(t);
            Part(11,"Checkpoint3_Boom_Pedestal",P(161,2,35.6f));
            Part(11,"Checkpoint3_Catch_Post",P(161,2,40.4f));
            var boom=Part(11,"Checkpoint3_Boom_Arm",P(161,3.02f,38),90,P(4.8f,.18f,.13f));
            Attach(boom,Find("CheckpointBarrierPivot"));Hide("CheckpointBarrierArm");
            Part(11,"Sign_TownCauseway_Checkpoint3",P(166,2,35),90);
            foreach(var text in scene.Select(t=>t.GetComponent<TextMesh>()).Where(t=>t&&(t.text=="CHECKPOINT 3"||t.text.StartsWith("TOWN"))))
                text.GetComponent<MeshRenderer>().enabled=false;
            Hide("Washed-out lane closure","Closure trestle","Faded closure reflector","Guardrail post","Roadside reflector");
            MountSign("FieldStore04","FORESTRY  /  FIELD STORE  04",P(47,5.35f,61.61f),Vector3.back);
            MountSign("CableStores","CABLE   STORES",P(98.91f,5.78f,72.35f),Vector3.left);
            MountSign("Pump02","PUMP  02",P(131.15f,9.72f,67.86f),Vector3.back);
            MountSign("DistrictRadio","DISTRICT  RADIO",P(144.87f,9.75f,78.25f),Vector3.left);
            Part(19,"Storm_Landslide_Mound_Cones",P(15.8f,2,46),90,P(2.9f,1.31f,5.75f));Hide("DeadEndBarrier1","DeadEndBarrier2");
            foreach(var item in new[]{(164.35f,55.1f,88f),(160.7f,47.0f,70f)}){
                Part(19,"Switchback_Curved_Guardrail",P(item.Item1,Ground(item.Item1,item.Item2)-.06f,item.Item2),item.Item3);}
            Part(19,"Sign_Curve_Chevron_1",P(39.6f,Ground(39.6f,30),30),95);
            Part(19,"Sign_Curve_Chevron_2",P(155.55f,Ground(155.55f,49),49),65);
            Hide("Hairpin Crash Rail");
        }

        static void FitWindGate(Transform hinge, Transform leaf)
        {
            var mesh = leaf.GetComponentInChildren<MeshFilter>();
            Bounds LeafBounds()
            {
                var points = mesh.sharedMesh.vertices;
                var bounds = new Bounds(hinge.InverseTransformPoint(mesh.transform.TransformPoint(points[0])), Vector3.zero);
                foreach (Vector3 point in points)
                    bounds.Encapsulate(hinge.InverseTransformPoint(mesh.transform.TransformPoint(point)));
                return bounds;
            }

            // The closed leaf must span the passage on hinge-local Z. The old Blender attachment ran along X.
            var bounds = LeafBounds();
            var axis = bounds.size.x > bounds.size.z
                ? Vector3.right * Mathf.Sign(bounds.center.x)
                : Vector3.forward * Mathf.Sign(bounds.center.z);
            var turn = Quaternion.AngleAxis(Vector3.SignedAngle(axis, Vector3.forward, Vector3.up), Vector3.up);
            var offset = hinge.InverseTransformPoint(leaf.position);
            leaf.position = hinge.TransformPoint(turn * offset);
            leaf.rotation = hinge.rotation * turn * Quaternion.Inverse(hinge.rotation) * leaf.rotation;

            bounds = LeafBounds();
            var solid = hinge.Find("GateLeafCol").GetComponent<BoxCollider>();
            var strike = hinge.Find("GateStrikeTrigger").GetComponent<BoxCollider>();
            FitBox(solid, 0.18f);
            FitBox(strike, 0.95f);

            void FitBox(BoxCollider box, float thickness)
            {
                box.transform.localPosition = bounds.center;
                box.transform.localRotation = Quaternion.identity;
                box.transform.localScale = Vector3.one;
                box.center = Vector3.zero;
                box.size = new Vector3(Mathf.Max(thickness, bounds.size.x), bounds.size.y, bounds.size.z);
            }
        }
        void MountSign(string mesh,string oldLabel,Vector3 wall,Vector3 outward)
        {
            Hide(oldLabel,oldLabel+" enamel sign");
            var plate=Part(11,"Placard_"+mesh,Vector3.zero,0);
            var filter=plate.GetComponentInChildren<MeshFilter>();
            var render=filter.GetComponent<MeshRenderer>();
            var face=Array.FindIndex(render.sharedMaterials,m=>m.name.IndexOf("placard",StringComparison.OrdinalIgnoreCase)>=0);
            if(face<0)throw new InvalidOperationException("Missing printed face on "+mesh);
            var indices=filter.sharedMesh.GetTriangles(face);var normals=filter.sharedMesh.normals;
            var normal=filter.transform.TransformDirection(normals[indices[0]]);
            plate.Rotate(Vector3.up,Vector3.SignedAngle(Vector3.ProjectOnPlane(normal,Vector3.up),outward,Vector3.up),Space.World);
            var b=BoundsOf(plate);float thickness=Mathf.Abs(Vector3.Dot(b.extents,outward));
            plate.position+=wall+outward*(thickness+.006f)-b.center;
        }
        static void FitFallenTrunk(Transform trunk)
        {
            // The scan is diagonal within its export bounds. Level its centreline before fitting it over the crawl gap.
            var f=trunk.GetComponentInChildren<MeshFilter>();var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);
            var v=mesh.vertices.Select(f.transform.TransformPoint).ToArray();var center=BoundsOf(trunk).center;
            var rotation=Quaternion.AngleAxis(-8.6f,Vector3.forward);
            for(int i=0;i<v.Length;i++)v[i]=rotation*(v[i]-center);
            var bounds=new Bounds(v[0],Vector3.zero);foreach(var vertex in v)bounds.Encapsulate(vertex);
            var size=P(4.38f,.71f,.83f);var scale=P(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
            for(int i=0;i<v.Length;i++)v[i]=f.transform.InverseTransformPoint(P(44.16f,4.205f,43)+Vector3.Scale(v[i]-bounds.center,scale));
            mesh.vertices=v;mesh.RecalculateBounds();mesh.RecalculateNormals();mesh.RecalculateTangents();
            f.sharedMesh=SaveFittedMesh(mesh,"FallenTrunkSpan");
        }
        static void HideDirect(Transform t){foreach(var r in t.GetComponentsInChildren<MeshRenderer>())r.enabled=false;}
        static void Solid(Transform t){
            var b=BoundsOf(t);var g=RoadBackNightRoad.Child(t,"Collision");g.rotation=Quaternion.identity;g.position=b.center;
            g.gameObject.AddComponent<BoxCollider>().size=b.size;var nav=g.gameObject.AddComponent<NavMeshObstacle>();
            nav.shape=NavMeshObstacleShape.Box;nav.size=b.size;nav.carving=true;
        }
        void Fences()
        {
            Hide("Weathered perimeter pale","Creosote fence post");
            foreach(var t in scene.Where(t=>t.name.StartsWith("CampWall")||t.name=="CampSafeCoverWall"||t.name.StartsWith("YardWall"))){
                var r=t.GetComponent<MeshRenderer>();if(!r)continue;var b=r.bounds;bool alongX=b.size.x>b.size.z;
                bool yard=t.name.StartsWith("Yard");float length=alongX?b.size.x:b.size.z;
                int count=Mathf.Max(1,Mathf.RoundToInt(length/4));
                for(int i=0;i<count;i++){
                    var p=Foot(b)+(alongX?Vector3.right:Vector3.forward)*((i+.5f)*length/count-length*.5f);
                    string mesh=yard?"Wall_Compound_Concrete_4m":i%4==2?"Fence_Creosote_Broken_4m":"Fence_Creosote_Straight_4m";
                    Part(13,mesh,p,alongX?180:90,P(length/count,b.size.y,yard?.45f:.22f));}
                r.enabled=false;
            }
        }
    }
}
