using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    internal static class RoadBackSetDressing
    {
        const string Root = "Assets/_Project/Art/PolyHaven/Models/";
        static MeshFilter[] Parts(string model)
        {
            string guid=AssetDatabase.FindAssets("t:Model",new[]{Root+model})[0];
            return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<MeshFilter>();
        }

        static MeshRenderer Place(Transform parent,MeshFilter source,Material material,Vector3 basePos,float yaw,Vector3 dimensions)
        {
            // The parent axes are the placed prop's axes. FBX meshes retain their authored up-axis.
            var mount=new GameObject(source.name).transform;
            mount.SetParent(parent,false);
            var t=new GameObject("Mesh").transform;
            t.SetParent(mount,false);
            t.rotation=source.transform.rotation;
            t.localScale=source.transform.lossyScale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            var b=r.bounds;
            var size=b.size;
            t.position-=new Vector3(b.center.x,b.min.y,b.center.z);
            float uniform=dimensions.y/Mathf.Max(.001f,size.y);
            mount.localScale=new Vector3(dimensions.x>0?dimensions.x/Mathf.Max(.001f,size.x):uniform,uniform,dimensions.z>0?dimensions.z/Mathf.Max(.001f,size.z):uniform);
            mount.SetPositionAndRotation(basePos,Quaternion.Euler(0,yaw,0));
            return r;
        }

        static Material Surface(string id) => AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_PH_"+id+".mat");

        static void Hide(string name)
        {
            var g=GameObject.Find(name);
            if(!g)return;
            foreach(var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        public static void Dress(Transform art,Terrain terrain)
        {
            var rng=new System.Random(173);
            float Roll()=>(float)rng.NextDouble();
            float Ground(float x,float z)=>terrain.SampleHeight(new Vector3(x,0,z))+terrain.transform.position.y;
            foreach(string id in new[]{"fern_02","grass_medium_01","shrub_04"})
            {
                var mat=Surface(id);
                var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Features/RoadBack/Materials/"+id+"_cutout.png");
                mat.SetTexture("_BaseMap",atlas);mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.42f);
                mat.SetFloat("_Smoothness",.14f);mat.SetFloat("_Cull",0);mat.SetFloat("_BumpScale",.42f);
                mat.SetColor("_BaseColor",new Color(.71f,.73f,.64f));
                mat.EnableKeyword("_ALPHATEST_ON");mat.SetOverrideTag("RenderType","TransparentCutout");mat.renderQueue=2450;
                EditorUtility.SetDirty(mat);
            }
            var fern=Parts("fern_02").First(m=>m.name.EndsWith("_a"));
            var grass=Parts("grass_medium_01").First(m=>m.name.Contains("tall_a"));
            var fernMat=Surface("fern_02");var grassMat=Surface("grass_medium_01");
            var verge=new GameObject("Fern and sedge banks").transform;verge.SetParent(art,false);
            // The earlier set dresser used the import-sheet bounds for whole clumps. Keep one plant at
            // its recorded planting point so a specimen elsewhere on the sheet cannot cover a trail.
            var legacy=GameObject.Find("DenseVegetation").transform;
            foreach(var group in legacy.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("PH_")).ToArray())
            {
                var fields=group.name.Split('_');
                if(fields.Length<4 || !int.TryParse(fields[fields.Length-2],out int x) || !int.TryParse(fields[fields.Length-1],out int z))continue;
                group.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(group.gameObject);
                if(RoadBackEnvironmentDresser.IsInsideWalkableSurface(x,z,0))continue;
                bool isGrass=group.name.Contains("Grass");
                Place(verge,isGrass?grass:fern,isGrass?grassMat:fernMat,new Vector3(x,Ground(x,z)-.03f,z),Roll()*360,
                    new Vector3(0,isGrass?.38f:.46f,0));
            }
            DressForestFloor(terrain);
            // Plant from the road edge outward in patches, where the player sees individual fronds.
            var walk=GameObject.Find("NavWalkable").transform;
            foreach(string path in new[]{"HairpinRoad","ForestSpurTrail","RescueSwitchbackDescent","ShelteredQuietLedge"})
            {
                var nodes=walk.Cast<Transform>().Where(n=>n.name.StartsWith(path+"_Node_")).OrderBy(n=>int.Parse(n.name.Substring(n.name.LastIndexOf('_')+1))).ToArray();
                for(int i=1;i<nodes.Length;i++)
                {
                    Vector3 a=nodes[i-1].position,b=nodes[i].position;
                    var dir=(b-a).normalized;var across=Vector3.Cross(Vector3.up,dir).normalized;
                    float half=nodes[i].localScale.x*.5f;
                    for(float t=.2f;t<Vector3.Distance(a,b);t+=.24f)
                    for(int side=-1;side<=1;side+=2)
                    {
                        var p=a+t*dir+side*(half+.3f+Roll()*2.4f)*across;
                        if(RoadBackEnvironmentDresser.IsInsideWalkableSurface(p.x,p.z,-1.08f))continue;
                        bool useFern=Roll()<.44f;
                        p.y=Ground(p.x,p.z)-.035f;
                        float h=useFern?.29f+Roll()*.48f:.27f+Roll()*.32f;
                        Place(verge,useFern?fern:grass,useFern?fernMat:grassMat,p,360*Roll(),new Vector3(0,h,0));
                    }
                }
            }

            // Only one specimen belongs at each landmark. The downloaded scans contain whole sets laid out side by side.
            var moss=Parts("rock_moss_set_02").First();
            var root=Parts("dead_tree_trunk").First();
            var cliffs=GameObject.Find("PhotogrammetryBoulders").transform;
            foreach(Transform group in cliffs)
            {
                var renderers=group.GetComponentsInChildren<MeshRenderer>();
                if(renderers.Length==0)continue;
                bool kit=renderers.Any(r=>r.name.StartsWith("rock_moss_set_"));
                if(!kit && !group.name.StartsWith("HeroRock_rock_face"))continue;
                var original=PrefabUtility.GetCorrespondingObjectFromSource(group.gameObject);
                if(!original)continue;
                var src=original.GetComponentsInChildren<MeshFilter>().First();
                var centre=group.position;
                // The source roots of these FBX kits are offset from their meshes. Use the original cluster envelope in X/Z.
                var bounds=renderers[0].bounds;
                foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                centre.x=bounds.center.x;centre.z=bounds.center.z;
                float h=group.name.StartsWith("Ravine")?2.6f:1.25f;
                centre.y=Ground(centre.x,centre.z)-h*.32f;
                var mat=renderers[0].sharedMaterial;
                foreach(var r in renderers){r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
                Place(art,src,mat,centre,group.eulerAngles.y,new Vector3(2*h,h,1.55f*h));
            }
            foreach(string name in new[]{"TreeBankRockW","TreeBankRockE","FallenTreeVisual","LowTrunkHopSection","FallenTreePad","FallenTreeStump","YardTank","YardPropaneTank1","YardTankPipes","PumpInteriorPipes"}) Hide(name);
            Place(art,moss,Surface("rock_moss_set_02"),new Vector3(42.2f,2.22f,43),10,new Vector3(2.7f,1.85f,2.0f));
            Place(art,moss,Surface("rock_moss_set_02"),new Vector3(49.1f,2.19f,43.2f),-18,new Vector3(2.5f,1.43f,2));
            Place(art,root,Surface("dead_tree_trunk"),new Vector3(44.1f,3.85f,43),0,new Vector3(4.25f,.72f,.86f));
            Place(art,Parts("tree_stump_02").First(),Surface("tree_stump_02"),new Vector3(42.48f,2.39f,43),35,new Vector3(1.05f,1.79f,1.05f));
            Place(art,root,Surface("dead_tree_trunk"),new Vector3(46.9f,2.6f,43.4f),0,new Vector3(1.67f,.44f,.63f));
            Place(art,Parts("tree_stump_02").First(),Surface("tree_stump_02"),new Vector3(45.95f,2.55f,43.1f),9,new Vector3(.5f,1.4f,.63f));
            for(int i=0;i<3;i++)
            {
                Hide("RunoffRockDress"+(i+1));
                var step=GameObject.Find("RunoffRock"+(i+1)).GetComponent<Collider>().bounds;
                var p=step.center;p.y=step.max.y-.52f;
                Place(art,moss,Surface("rock_moss_set_02"),p,12*i,new Vector3(step.size.x,.51f,step.size.z));
                GameObject.Find("RunoffRock"+(i+1)).GetComponent<MeshRenderer>().enabled=false;
            }
            var tank=Parts("propane_tank").First();
            Place(art,tank,Surface("propane_tank"),new Vector3(140,7.95f,64.25f),0,new Vector3(3.8f,2.65f,3.25f));
            var pipe=Parts("modular_industrial_pipes_01").First(f=>f.name.EndsWith("pipe01"));
            Place(art,pipe,Surface("modular_industrial_pipes_01"),new Vector3(140,8.2f,66.05f),0,new Vector3(2.6f,.22f,.25f));
            Place(art,pipe,Surface("modular_industrial_pipes_01"),new Vector3(130.5f,9.2f,71),90,new Vector3(4.3f,.18f,.2f));

            ApplyOpacity(Surface("street_lamp_01"),"LampGlass");
            const string wirePath="Assets/_Project/Features/RoadBack/Materials/ChainlinkWire.mat";
            var fenceMat=Surface("modular_chainlink_fence");
            var wire=AssetDatabase.LoadAssetAtPath<Material>(wirePath);
            if(!wire){wire=new Material(fenceMat);AssetDatabase.CreateAsset(wire,wirePath);}
            ApplyOpacity(wire,"FenceWire");
            var panel=Parts("modular_chainlink_fence").Single(f=>f.name.EndsWith("_double"));
            for(int i=0;i<2;i++)
            {
                Hide("CampChainlink"+(i+1));
                var r=Place(art,panel,fenceMat,new Vector3(55.2f,3f,57f+4*i),90,new Vector3(4f,2.5f,.16f));
                bool firstIsWire=panel.sharedMesh.GetIndexCount(0)<panel.sharedMesh.GetIndexCount(1);
                r.sharedMaterials=firstIsWire?new[]{wire,fenceMat}:new[]{fenceMat,wire};
            }

            // Attach the visible bulb inside the lantern, which is open on its four sides.
            var bulb=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name="Amber streetlamp glass";Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(art,false);bulb.transform.localScale=new Vector3(.18f,.29f,.18f);
            bulb.transform.position=new Vector3(26.5f,6.57f,28.65f);
            bulb.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_RB_AmberEmissive.mat");
            var hazard=GameObject.Find("HazardBulb").transform;
            hazard.position=new Vector3(22.24f,2.64f,28.76f);hazard.localScale=new Vector3(.13f,.09f,.06f);
            GameObject.Find("HazardLight").GetComponent<Light>().intensity=2.1f;
            var groundMat=AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_RB_MudLeaves.mat");
            groundMat.SetFloat("_Smoothness",.18f);groundMat.SetFloat("_BumpScale",.44f);
            groundMat.SetColor("_BaseColor",new Color(.40f,.39f,.34f));EditorUtility.SetDirty(groundMat);

            // Use the organizer's bridge deck for the full span. Its source model includes a separate diorama base.
            var bridge=GameObject.Find("OC_Bridge_Hero").transform;
            var deck=bridge.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Bridge");
            var bnd=deck.GetComponent<MeshRenderer>().bounds;
            bridge.localScale*=16.15f/bnd.size.x;
            bnd=deck.GetComponent<MeshRenderer>().bounds;
            bridge.position+=new Vector3(88-bnd.center.x,4.03f-(bnd.min.y+.587f*bnd.size.y),68-bnd.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
            foreach(string n in new[]{"BridgeDeckEast","BridgeDeckCreakyCenter","BridgeDeckWest","BridgeRailNorth","BridgeRailSouth"})Hide(n);
        }

        static void ApplyOpacity(Material mat,string texture)
        {
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Features/RoadBack/Materials/"+texture+"Cutout.png"));
            mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.55f);mat.SetFloat("_Cull",0);
            mat.EnableKeyword("_ALPHATEST_ON");mat.SetOverrideTag("RenderType","TransparentCutout");mat.renderQueue=2450;
            EditorUtility.SetDirty(mat);
        }

        static void DressForestFloor(Terrain terrain)
        {
            var data=terrain.terrainData;
            var layers=data.terrainLayers;
            string[] ids={"mud_forest","leaves_forest_ground","mossy_rock","brown_mud_leaves_01","leaves_forest_ground"};
            for(int i=0;i<Mathf.Min(layers.Length,ids.Length);i++)
            {
                var file="Assets/_Project/Features/RoadBack/Materials/ForestFloor"+i+".terrainlayer";
                var layer=AssetDatabase.LoadAssetAtPath<TerrainLayer>(file);
                if(!layer){layer=new TerrainLayer();AssetDatabase.CreateAsset(layer,file);}
                var texDir=RoadBackAssetPipeline.PolyHavenRoot+"/Textures/"+ids[i]+"/";
                var maps=AssetDatabase.FindAssets("t:Texture2D",new[]{texDir.TrimEnd('/')}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                layer.diffuseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(maps.First(m=>m.Contains("_diff_")));
                layer.normalMapTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(maps.First(m=>m.Contains("_nor_gl_")));
                layer.tileSize=Vector2.one*(i==2?3.7f:2.8f);layer.normalScale=.6f;layer.smoothness=.14f;
                layer.diffuseRemapMax=new Vector4(.76f,.75f,.69f,1);
                EditorUtility.SetDirty(layer);layers[i]=layer;
            }
            data.terrainLayers=layers;EditorUtility.SetDirty(data);
        }
    }
}
