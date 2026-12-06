using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackRoadWorks
    {
        internal const string Art = "Assets/_Project/Art/RoadWorks/";
        internal static Material Surface(string name) => AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/M_RB_"+name+".mat");

        [MenuItem("Tools/FWF/RoadBack/Refresh crash, buildings and rain")]
        public static void Refresh()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != RoadBackGrayboxBuilder.ScenePath) throw new InvalidOperationException("Open the Road Back scene in Edit Mode.");
            Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
            AssetDatabase.SaveAssets();
        }

        internal static void Apply()
        {
            var dressing = GameObject.Find("VisualDressing").transform;
            var old = dressing.Find("Roadside Works");
            if (old) Object.DestroyImmediate(old.gameObject);
            var root = RoadBackNightRoad.Child(dressing,"Roadside Works");
            var terrain = dressing.GetComponentInChildren<Terrain>();
            RoadBackScenicHighway.Build(root,terrain);
            DressBuildings(root);
            Crash(root);
            Rain(root);
            RoadBackBlenderVisualPass.Apply();
        }

        internal static void Hide(string name)
        {
            var g = GameObject.Find(name);
            if (!g) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.enabled=false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        }

        internal static GameObject Board(Transform root,string name,Vector3 center,Vector3 size,Material mat,float yaw=0)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name=name;g.transform.SetParent(root,false);
            g.transform.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
            g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;
            return g;
        }

        static Material ModelSurface(string id)
        {
            var normalPath=Art+id+"-normal.jpg";
            var importer=(TextureImporter)AssetImporter.GetAtPath(normalPath);
            if(importer.textureType!=TextureImporterType.NormalMap){importer.textureType=TextureImporterType.NormalMap;importer.SaveAndReimport();}
            var metalPath=Art+id+"-metal.png";
            importer=(TextureImporter)AssetImporter.GetAtPath(metalPath);
            if(importer.sRGBTexture){importer.sRGBTexture=false;importer.SaveAndReimport();}
            string path=Art+id+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+id+"-diffuse.jpg"));
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(metalPath));
            mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness",.72f);mat.SetFloat("_Cull",0);mat.enableInstancing=true;
            EditorUtility.SetDirty(mat);return mat;
        }

        static GameObject Building(Transform parent,string name,string mesh,string skin,Vector3 feet,Vector3 size,float yaw)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+mesh+".obj");
            if(!model)throw new InvalidOperationException("Missing model "+mesh);
            var g=(GameObject)PrefabUtility.InstantiatePrefab(model,parent);g.name=name;
            Bounds b=RoadBackAssetPipeline.CalculateBounds(g);
            g.transform.localScale=Vector3.Scale(g.transform.localScale,new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z));
            g.transform.rotation=Quaternion.Euler(0,yaw,0);b=RoadBackAssetPipeline.CalculateBounds(g);
            g.transform.position+=feet-new Vector3(b.center.x,b.min.y,b.center.z);
            var mat=ModelSurface(skin);
            foreach(var r in g.GetComponentsInChildren<MeshRenderer>()){
                r.sharedMaterial=mat;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
            PrefabUtility.RecordPrefabInstancePropertyModifications(g.transform);
            return g;
        }

        static void DressBuildings(Transform r)
        {
            var wood=Surface("WetPlanks");var steel=Surface("RustyMetal");
            Building(r,"Forestry camp – split timber store","timber-shed","timber-shed",new Vector3(47,2.96f,66.45f),new Vector3(7.8f,3.72f,2.1f),180);
            Hide("ShelterRoof");
            var roof=Board(r,"Galvanized lean-to over sorting bench",new Vector3(47,5.82f,63.08f),new Vector3(7.15f,.12f,4.8f),Surface("CorrugatedWorn"));
            roof.transform.rotation=Quaternion.Euler(-9,0,0);
            for(int x=44;x<=50;x+=2){
                var beam=Board(r,"Exposed rafter",new Vector3(x,5.67f,63.08f),new Vector3(.12f,.16f,4.74f),wood);
                beam.transform.rotation=roof.transform.rotation;}
            Board(r,"Camp front lintel",new Vector3(47,5.31f,61.05f),new Vector3(7.05f,.18f,.15f),wood);
            Placard(r,"FORESTRY  /  FIELD STORE  04",new Vector3(47,5.37f,60.94f),2.32f,0);
            Placard(r,"PUMP  02",new Vector3(131.08f,10.13f,67.56f),1.14f,0);
            Placard(r,"CABLE   STORES",new Vector3(98.46f,6.89f,72.18f),1.04f,90);
            Placard(r,"DISTRICT  RADIO",new Vector3(144.48f,10.55f,78.9f),1.40f,90);
            foreach(var wall in new[]{"CampWallWest","CampWallNorth","CampWallSouthEast","CampSafeCoverWall"}){
                var b=GameObject.Find(wall).GetComponent<Renderer>().bounds;Hide(wall);
                bool alongX=b.size.x>b.size.z;
                float length=alongX?b.size.x:b.size.z, yaw=alongX?0:90;
                int bays=Mathf.CeilToInt(length/1.85f);
                for(int i=0;i<=bays;i++){
                    Vector3 axis=alongX?Vector3.right:Vector3.forward;
                    var p=b.center+axis*(length*((float)i/bays-.5f));
                    Board(r,"Creosote fence post",p,new Vector3(.17f,b.size.y,.17f),wood);
                    if(i==bays)continue;
                    for(int k=0;k<5;k++){
                        var slat=p+axis*((k+.5f)*length/bays/5);
                        Board(r,"Weathered perimeter pale",slat,new Vector3(length/bays/5-.025f,b.size.y-.15f+.11f*Mathf.Sin(i*8+k),.13f),wood,yaw);}
                }}
            Building(r,"Cable store with cut-through doors","cable-shell","tin-shack",new Vector3(102,3.93f,70.5f),new Vector3(6.85f,4.42f,5.9f),0);
            Building(r,"Pumping house","cable-shell","tin-shack",new Vector3(133.5f,7.92f,71),new Vector3(7.7f,4.76f,6.7f),0);
            Building(r,"Radio dispatch cabin","radio-shell","station-office",new Vector3(149,7.93f,77),new Vector3(8.75f,4.28f,8.68f),0);
            foreach(var pair in new[]{("Shed",Surface("CorrugatedWorn")),("Pump",Surface("CorrugatedWorn")),("Radio",Surface("WetPlanks"))})
                foreach(var wall in Object.FindObjectsByType<MeshRenderer>().Where(t=>t.name.StartsWith(pair.Item1+"Wall") && t.GetComponent<BoxCollider>()))
                    wall.sharedMaterial=pair.Item2;
            // Actual complete prefabs form outbuildings behind the fenced perimeter.
            var annex=Building(r,"Valve house annex","tin-shack","tin-shack",new Vector3(134,7.85f,82.04f),new Vector3(5.8f,3.95f,3.6f),180);
            var annexBounds=RoadBackAssetPipeline.CalculateBounds(annex);
            var solid=RoadBackNightRoad.Child(r,"Valve house walls");
            solid.position=annexBounds.center;solid.gameObject.AddComponent<BoxCollider>().size=annexBounds.size;
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_industrial_pipes_01","Pump intake manifold",new Vector3(130.78f,8.08f,67.55f),90,1.48f,r);
            RoadBackAssetPipeline.SpawnPolyHavenModel("modular_electric_cables","Dispatch service conduit",new Vector3(144.59f,9.20f,79.8f),90,1.6f,r);
            for(int i=0;i<40;i++)
                Board(r,"Bridge repair plank",new Vector3(80.20f+i*.4f,3.958f,68),new Vector3(.38f,.08f,2.65f+.10f*Mathf.Sin(i*3.8f)),wood);
            foreach(var t in Object.FindObjectsByType<TextMesh>().Where(t=>t.text=="A"||t.text=="B"||t.text=="C")){
                string post=t.text=="A"?"LandmarkA_Beam":t.text=="B"?"LandmarkB_ShedCorner":"LandmarkC_FencePost";
                var b=GameObject.Find(post).GetComponent<Renderer>().bounds;
                var p=new Vector3(b.min.x-.027f,b.max.y-.25f,b.center.z);
                Board(r,"Patrol marker plate",p,new Vector3(.045f,.34f,.30f),steel);
                t.transform.SetPositionAndRotation(p+Vector3.left*.026f,Quaternion.Euler(0,90,0));}
            Hide("PaleShoulderStripe");
            var rock=GameObject.Find("FarBankCoverRock");
            if(rock){
                var source=rock.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name.Contains("rock02"));
                var stone=RoadBackNightRoad.Child(r,"Single bridge cover stone");
                stone.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var face=stone.gameObject.AddComponent<MeshRenderer>();face.sharedMaterial=source.GetComponent<Renderer>().sharedMaterial;
                stone.rotation=source.transform.rotation;stone.localScale=source.transform.lossyScale;
                var b=face.bounds;stone.localScale*=1.19f/b.size.y;b=face.bounds;
                stone.position+=new Vector3(97.25f,3.91f,68.95f)-new Vector3(b.center.x,b.min.y,b.center.z);
                Hide("FarBankCoverRock");}
        }

        internal static void Placard(Transform root,string text,Vector3 center,float width,float yaw)
        {
            Board(root,text+" enamel sign",center,new Vector3(width,.27f,.038f),Surface("OfficialRadioDark"),yaw);
            var label=RoadBackNightRoad.Child(root,text).gameObject.AddComponent<TextMesh>();
            label.transform.SetPositionAndRotation(center-Quaternion.Euler(0,yaw,0)*Vector3.forward*.024f,Quaternion.Euler(0,yaw,0));
            label.anchor=TextAnchor.MiddleCenter;label.fontSize=64;label.characterSize=.065f;label.text=text;
            label.color=new Color(.71f,.70f,.59f);
            var bounds=label.GetComponent<Renderer>().localBounds;
            label.transform.localScale=Vector3.one*Mathf.Min((width-.12f)/bounds.size.x,.19f/bounds.size.y);
        }

        static void Crash(Transform r)
        {
            Hide("WreckVehicleModel");Hide("CarBodyFallback");
            var car=Building(r,"Fresh side-impact wreck","crash-car","crash-car",new Vector3(24.4f,2.035f,26.64f),new Vector3(2.28f,1.51f,4.65f),-65);
            var col=GameObject.Find("WreckCollider").transform;
            col.SetPositionAndRotation(new Vector3(24.4f,2.78f,26.64f),car.transform.rotation);
            col.localScale=Vector3.one;col.GetComponent<BoxCollider>().size=new Vector3(1.94f,1.41f,4.19f);
            var slip=GameObject.Find("RoadClue_DeliverySlip").transform;
            slip.SetPositionAndRotation(new Vector3(23.84f,3.19f,25.62f),Quaternion.Euler(43,10,-8));
            GameObject.Find("HazardBulb").transform.position=new Vector3(22.62f,2.67f,26.69f);
            var hazard=GameObject.Find("HazardLight").GetComponent<Light>();
            hazard.transform.position=new Vector3(22.14f,2.69f,26.49f);
            hazard.intensity=2.5f;hazard.range=6.5f;hazard.color=new Color(1,.36f,.08f);
            var dipped=RoadBackNightRoad.Child(r,"Surviving crash headlamp").gameObject.AddComponent<Light>();
            dipped.type=LightType.Spot;dipped.spotAngle=55;dipped.innerSpotAngle=22;dipped.range=17;dipped.intensity=3.1f;
            dipped.color=new Color(.78f,.86f,.87f);dipped.shadows=LightShadows.Soft;
            dipped.transform.position=new Vector3(22.38f,2.72f,27.02f);dipped.transform.rotation=Quaternion.LookRotation(new Vector3(-1,-.13f,.31f));
            var spark=GameObject.Find("WreckSparksFX");if(spark)spark.transform.position=new Vector3(25.87f,2.41f,25.66f);
            var skid=RoadBackGroundCover.MaterialAsset("RB_RubberScuff");
            skid.SetColor("_BaseColor",new Color(.035f,.033f,.032f));skid.SetFloat("_Smoothness",.09f);EditorUtility.SetDirty(skid);
            for(int tire=-1;tire<=1;tire+=2)
                for(int i=0;i<10;i++){
                    float t=i/10f;
                    Board(r,"Interrupted tyre scuff",new Vector3(25.3f+i*.52f,2.043f,26.61f+tire*.74f-.85f*t*t),new Vector3(.52f,.002f,.064f+(1-t)*.047f),skid,t*15);}
            var mat=Surface("DarkSteel");
            for(int i=0;i<11;i++){
                float a=i*2.4f;
                var shard=Board(r,"Impact debris",new Vector3(25.7f+Mathf.Cos(a)*(1+i*.08f),2.067f,26.2f+Mathf.Sin(a)*.91f),new Vector3(.06f+i%4*.055f,.027f,.044f+i%3*.037f),mat,i*34);
                shard.transform.Rotate(3,0,i%3*5);}
            var bumper=Board(r,"Detached bumper rail",new Vector3(26.41f,2.14f,25.75f),new Vector3(.14f,.18f,1.14f),Surface("RustyMetal"),-44);
            var note=bumper.AddComponent<RoadBackNoteInteractable>();
            note.Configure("wreck_impact","Inspect the bumper","AT THE POINT OF IMPACT","Rain beads on the torn edge of the bumper. Two black tyre marks end at the crushed wing. From inside the coupe, the hazard relay keeps clicking.");
            bumper.AddComponent<BoxCollider>();
        }

        static void Rain(Transform parent)
        {
            foreach(string name in new[]{"RunoffSprayFX","RavineSprayFX","GroundFog_4","GroundFog_5"}) {
                var g=GameObject.Find(name);if(g){g.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(g);}}
            var legacy=GameObject.Find("Player/RainParticles");
            if(legacy)foreach(var p in legacy.GetComponentsInChildren<ParticleSystem>(true)){
                var emission=p.emission;emission.enabled=false;var main=p.main;main.playOnAwake=false;
                p.GetComponent<ParticleSystemRenderer>().enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(p);}
            var group=RoadBackNightRoad.Child(parent,"Map-wide rainfall");
            var m=AssetDatabase.LoadAssetAtPath<Material>(Art+"WorldRain.mat");
            if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Road Back/World Rain"));AssetDatabase.CreateAsset(m,Art+"WorldRain.mat");}
            var mesh=RoadBackGroundCover.MeshAsset("RB_WorldRainTile");
            const int drops=5200;
            var v=new Vector3[drops*4];var uv=new Vector2[v.Length];var tri=new int[drops*6];var rng=new System.Random(4932);
            for(int i=0;i<drops;i++){
                int j=i*4,k=i*6;
                var seed=new Vector3((float)rng.NextDouble()*32,(float)rng.NextDouble()*28,(float)rng.NextDouble()*32);
                for(int n=0;n<4;n++)v[j+n]=seed;
                uv[j]=Vector2.zero;uv[j+1]=Vector2.right;uv[j+2]=Vector2.up;uv[j+3]=Vector2.one;
                tri[k]=j;tri[k+1]=j+2;tri[k+2]=j+1;tri[k+3]=j+1;tri[k+4]=j+2;tri[k+5]=j+3;}
            mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.bounds=new Bounds(new Vector3(16,12,16),new Vector3(35,31,35));
            EditorUtility.SetDirty(mesh);
            for(int x=-96;x<210;x+=32)for(int z=-16;z<125;z+=32){
                var tile=RoadBackNightRoad.Child(group,"Rain "+x+" "+z);tile.position=new Vector3(x,0,z);
                tile.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=tile.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;}
            Shader.SetGlobalFloat("_RoadRainIntensity",.4f);
        }
    }
}
