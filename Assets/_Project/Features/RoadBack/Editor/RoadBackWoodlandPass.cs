using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackWoodlandPass
    {
        const string SurfaceDir = "Assets/_Project/Features/RoadBack/Materials";
        const string TreeDir = "Assets/Realistic Tree/Prefabs/URP/";
        static readonly string[] Trees = { "Spruce/Spruce 2", "Spruce/Spruce 5", "Spruce/Spruce 7", "Ash/Ash 3", "Birch/Birch 5", "Chestnut/Chestnut 2" };

        [MenuItem("Tools/FWF/RoadBack/Refresh Woodland Art")]
        public static void Refresh()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != RoadBackGrayboxBuilder.ScenePath)
                throw new InvalidOperationException("Open the Road Back scene in Edit Mode first.");
            Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed.");
            AssetDatabase.SaveAssets();
        }

        internal static void Apply(Scene scene)
        {
            Physics.SyncTransforms();
            var dressing = scene.GetRootGameObjects().Single(o => o.name == "VisualDressing").transform;
            var terrain = dressing.GetComponentInChildren<Terrain>();
            var walk = GameObject.Find("Environment/NavWalkable").transform;
            var previous = dressing.Find("Woodland Art");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            var art = Child("Woodland Art", dressing);
            var canopy = dressing.Find("DenseVegetation/ForestCanopy");
            foreach (var t in canopy.Cast<Transform>().Where(t => t.name.StartsWith("Tree_")).ToArray())
                Object.DestroyImmediate(t.gameObject);
            var infra = dressing.Find("UtilityInfrastructure");
            foreach (var t in infra.Cast<Transform>().Where(t => t.name.StartsWith("UtilityPole_")).ToArray())
                Object.DestroyImmediate(t.gameObject);

            PlantCanopy(terrain, Child("Canopy", art));
            PaintVerge(terrain);
            BuildPoles(terrain, Child("Utility Line", art));
            SeatRocks(dressing, terrain);
            foreach (string path in new[]{"HairpinRoad", "ForestSpurTrail", "ShelteredQuietLedge", "RescueSwitchbackDescent"})
            {
                if (path == "RescueSwitchbackDescent" && walk.Find(path + " Collision") != null)
                    RoadBackBlenderVisualPass.BuildDescentSurface(walk, art, terrain);
                else
                    BuildPath(walk, art, terrain, path);
            }
            LightScene();
            RoadBackSetDressing.Dress(art,terrain);
            ThinGroundMist();
            RoadBackNightPass.Apply();
        }

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static bool Protect(float x, float z, float margin)
        {
            return RoadBackEnvironmentDresser.IsInsideWalkableSurface(x, z, margin)
                || (x > 71 && x < 107 && z > 61 && z < 78)
                || (x > 54 && x < 70 && Mathf.Abs(z - Mathf.Lerp(64,58,(x-54)/16)) < 1.7f);
        }

        static void PlantCanopy(Terrain terrain, Transform canopy)
        {
            var rng = new System.Random(1229);
            float Roll() => (float)rng.NextDouble();
            var prefabs = Trees.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(TreeDir+n+".prefab")).ToArray();
            if (prefabs.Any(p => !p)) throw new InvalidOperationException("Missing woodland tree prefab.");
            // Jittered groves with tall trees along the enclosed roads and a deliberately open lookout.
            for (float z = -12; z < 123; z += 5.0f)
            for (float x = -12; x < 192; x += 5.0f)
            {
                float px=x+(Roll()-.5f)*4, pz=z+(Roll()-.5f)*4;
                if (Protect(px,pz,0.8f)) continue;
                if (Mathf.PerlinNoise(px*.08f,pz*.08f)<.37f && Roll()<.48f) continue;
                Plant(px,pz,rng.Next(prefabs.Length),10f+Roll()*7f);
            }
            // Frame the player's first turn. Root positions sit on the banks outside the road and its trail junction.
            Plant(17,31,3,17); Plant(22,19.4f,1,15); Plant(28,36,4,16);
            Plant(28,15,0,14); Plant(37,23,5,17); Plant(42,34,1,13);
            Plant(19,34,2,13); Plant(38,46.9f,3,15);

            void Plant(float px,float pz,int species,float h)
            {
                var prefab=prefabs[species];
                var pos = new Vector3(px,0,pz);
                pos.y = terrain.SampleHeight(pos)+terrain.transform.position.y-.18f;
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,canopy);
                go.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,360*Roll(),0));
                var renderers=go.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name.EndsWith("LOD0")).ToArray();
                var bounds=renderers[0].bounds;
                foreach(var r in renderers) bounds.Encapsulate(r.bounds);
                go.transform.localScale *= h/Mathf.Max(.1f,bounds.size.y);
                // Vendor billboard bounds extend below the trunk and cannot be used to seat the roots.
                go.transform.position+=Vector3.up*(pos.y-renderers.Min(r=>r.bounds.min.y));
                foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled=false;
                var lod=go.GetComponentInChildren<LODGroup>();
                if(lod!=null)
                {
                    var levels=lod.GetLODs();
                    float[] thresholds={.82f,.52f,.31f,.12f};
                    for(int i=0;i<Mathf.Min(levels.Length,thresholds.Length);i++)
                        levels[i].screenRelativeTransitionHeight=thresholds[i];
                    lod.SetLODs(levels);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(lod);
                }
                foreach(var ps in go.GetComponentsInChildren<ParticleSystem>())
                {
                    var main=ps.main;main.playOnAwake=false;
                    var emission=ps.emission;emission.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
                }
            }
        }

        static void ThinGroundMist()
        {
            var effects=GameObject.Find("HorrorAtmosphereFX").transform;
            foreach(Transform effect in effects)
            {
                if(!effect.name.StartsWith("GroundFog_"))continue;
                // Depth fog provides atmosphere on the paths. The only low rolling mist sits over the river.
                bool onRiver=effect.name=="GroundFog_4"||effect.name=="GroundFog_5";
                effect.gameObject.SetActive(onRiver);
                PrefabUtility.RecordPrefabInstancePropertyModifications(effect.gameObject);
                if(!onRiver)continue;
                foreach(var ps in effect.GetComponentsInChildren<ParticleSystem>())
                {
                    var main=ps.main;main.startColor=new Color(.68f,.71f,.70f,.075f);main.maxParticles=12;
                    var emission=ps.emission;emission.rateOverTime=1.4f;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
                }
            }
        }

        static void PaintVerge(Terrain terrain)
        {
            var td=terrain.terrainData;
            const int res=256;
            td.SetDetailResolution(res,16);
            string[] names={"Grass_B","Grass_C","Fern_A"};
            td.detailPrototypes=names.Select((name,i)=>new DetailPrototype {
                prototype=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TerrainSampleAssets/Prefabs/"+name+".prefab"),
                usePrototypeMesh=true, useInstancing=true, renderMode=DetailRenderMode.VertexLit,
                minWidth=.63f,maxWidth=1.12f,minHeight=.48f,maxHeight=.91f,noiseSpread=.42f,
                healthyColor=Color.white,dryColor=Color.white
            }).ToArray();
            for(int layer=0;layer<names.Length;layer++)
            {
                var density=new int[res,res];
                for(int z=0;z<res;z++)
                for(int x=0;x<res;x++)
                {
                    float wx=terrain.transform.position.x+(x+.5f)*td.size.x/res;
                    float wz=terrain.transform.position.z+(z+.5f)*td.size.z/res;
                    if(RoadBackEnvironmentDresser.IsInsideWalkableSurface(wx,wz,-.65f)) continue;
                    float patch=Mathf.PerlinNoise(wx*.17f+layer*31,wz*.19f+layer*7);
                    int peak=td.detailScatterMode==DetailScatterMode.CoverageMode?190:6;
                    if(layer==2) density[z,x]=patch>.64f?peak/3:0;
                    else density[z,x]=Mathf.RoundToInt(Mathf.Clamp01((patch-.28f)*2)*peak);
                }
                td.SetDetailLayer(0,0,layer,density);
            }
            terrain.detailObjectDensity=1;
            terrain.detailObjectDistance=40;
            EditorUtility.SetDirty(td);
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(RoadBackAssetPipeline.MaterialsDir+"/"+name+".mat");

        static void BuildPoles(Terrain terrain, Transform line)
        {
            const string model="Assets/_Project/Art/PolyHaven/Models/modular_electricity_poles/modular_electricity_poles_1k.fbx";
            var parts=AssetDatabase.LoadAssetAtPath<GameObject>(model).GetComponentsInChildren<MeshFilter>();
            var wood=Mat("M_PH_modular_electricity_poles");
            var pole=parts.Single(f=>f.name=="pole");
            var arm=parts.Single(f=>f.name=="connection_large_01");
            var cable=Mat("M_RB_OfficialRadioDark");
            Vector2[] coords={new(9,29),new(31,31),new(40,47),new(55,72),new(71,75),new(106,78),new(120,63),new(129,51),new(151,48),new(161,43),new(178,43)};
            var last=new Vector3[2];
            for(int i=0;i<coords.Length;i++)
            {
                var p=new Vector3(coords[i].x,0,coords[i].y);
                p.y=terrain.SampleHeight(p)+terrain.transform.position.y-.16f;
                var dir=coords[Mathf.Min(coords.Length-1,i+1)]-coords[Mathf.Max(0,i-1)];
                var rotation=Quaternion.LookRotation(new Vector3(dir.x,0,dir.y));
                Part(pole,wood,line,p,rotation,6.8f,true);
                Part(arm,wood,line,p+Vector3.up*6.17f,rotation,1.8f,false);
                for(int side=0;side<2;side++)
                {
                    Vector3 end=p+Vector3.up*6.55f+rotation*Vector3.right*(side==0?-.63f:.63f);
                    if(i>0)
                    {
                        var wire=Child("Service wire",line).gameObject.AddComponent<LineRenderer>();
                        wire.sharedMaterial=cable;
                        wire.startWidth=wire.endWidth=.033f;
                        wire.positionCount=13;
                        float sag=Vector3.Distance(last[side],end)*.044f;
                        for(int k=0;k<13;k++)
                        {
                            float t=k/12f;
                            wire.SetPosition(k,Vector3.Lerp(last[side],end,t)-Vector3.up*(4*t*(1-t)*sag));
                        }
                    }
                    last[side]=end;
                }
            }
        }

        static void Part(MeshFilter source, Material material, Transform parent, Vector3 bottom, Quaternion yaw, float length, bool vertical)
        {
            var t=Child(source.name,parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            t.rotation=source.transform.rotation;
            t.localScale=source.transform.lossyScale;
            var size=r.bounds.size;
            t.localScale*=length/(vertical?size.y:Mathf.Max(size.x,size.z));
            t.rotation=yaw*t.rotation;
            var b=r.bounds;
            t.position+=bottom-new Vector3(b.center.x,b.min.y,b.center.z);
        }

        static void SeatRocks(Transform dressing, Terrain terrain)
        {
            foreach(var r in dressing.Find("PhotogrammetryBoulders").GetComponentsInChildren<MeshRenderer>())
            {
                var b=r.bounds;
                // Set pieces within a multi-rock scan individually; keep all LODs of a single rock aligned.
                var node=r.transform;
                if(node.name.Contains("LOD")) continue;
                var p=b.center;
                float y=terrain.SampleHeight(p)+terrain.transform.position.y;
                float shift=y-b.min.y-Mathf.Min(.55f,b.size.y*.22f);
                node.position+=Vector3.up*shift;
                PrefabUtility.RecordPrefabInstancePropertyModifications(node);
            }
            foreach(Transform node in dressing.Find("PhotogrammetryBoulders"))
            {
                if(!node.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.Contains("LOD"))) continue;
                var b=RoadBackAssetPipeline.CalculateBounds(node.gameObject);
                node.position+=Vector3.up*(terrain.SampleHeight(b.center)+terrain.transform.position.y-b.min.y-b.size.y*.19f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(node);
            }
        }

        internal static void BuildPath(Transform walk, Transform art, Terrain terrain, string path, Vector3[] centreline = null)
        {
            var nodes=walk.Cast<Transform>().Where(n=>n.name.StartsWith(path+"_Node_")).OrderBy(n=>int.Parse(n.name.Substring(n.name.LastIndexOf('_')+1))).ToArray();
            if(nodes.Length<2)return;
            var points=centreline ?? nodes.Select(n=>{var b=n.GetComponent<Collider>().bounds;return new Vector3(b.center.x,b.max.y,b.center.z);}).ToArray();
            var surface=nodes[0].GetComponent<Renderer>().sharedMaterial;
            foreach(Transform t in walk)
                if(t.name.StartsWith(path+"_"))t.GetComponent<MeshRenderer>().enabled=false;
            var verts=new List<Vector3>();var uv=new List<Vector2>();var center=new List<int>();var shoulder=new List<int>();
            float half=nodes[0].localScale.x*.5f;
            bool paved=path=="HairpinRoad"||path=="RescueSwitchbackDescent";
            for(int j=0;j<points.Length-1;j++)
            {
                var delta=points[j+1]-points[j];
                if(delta.sqrMagnitude<0.0001f)continue;
                int steps=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.9f));
                for(int k=0;k<=steps;k++)
                {
                    if(j>0&&k==0)continue;
                    float t=k/(float)steps;
                    var pos=Vector3.Lerp(points[j],points[j+1],t);
                    var normal=Vector3.Cross(Vector3.up,delta).normalized;
                    if(normal.sqrMagnitude<0.0001f)normal=Vector3.right;
                    if(k==0 && j>0)
                    {
                        var blended=normal+Vector3.Cross(Vector3.up,points[j]-points[j-1]).normalized;
                        if(blended.sqrMagnitude>0.0001f)normal=blended.normalized;
                    }
                    if(k==steps && j+2<points.Length)
                    {
                        var blended=normal+Vector3.Cross(Vector3.up,points[j+2]-points[j+1]).normalized;
                        if(blended.sqrMagnitude>0.0001f)normal=blended.normalized;
                    }
                    for(int c=0;c<4;c++)
                    {
                        bool edge=c==0||c==3;
                        float jitter=Mathf.PerlinNoise(pos.x*.48f+c,pos.z*.48f)-.5f;
                        var v=pos+normal*((c<2?-1:1)*(half+(edge?.74f:0)+jitter*(edge?.5f:.18f)));
                        v.y=edge?terrain.SampleHeight(v)+terrain.transform.position.y-.025f:pos.y+(paved?.038f:.018f);
                        verts.Add(v);uv.Add(new Vector2(v.x,v.z)*.14f);
                    }
                    int n=verts.Count-8;
                    if(n<0)continue;
                    for(int c=0;c<3;c++)
                    {
                        var tri=c==1?center:shoulder;
                        tri.AddRange(new[]{n+c,n+c+4,n+c+1,n+c+1,n+c+4,n+c+5});
                    }
                }
            }
            var file=SurfaceDir+"/"+path+"_Surface.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,file);}
            mesh.Clear();mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.subMeshCount=2;
            mesh.SetTriangles(center,0);mesh.SetTriangles(shoulder,1);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var road=art.Find(path+" Surface");
            if(!road)road=Child(path+" Surface",art);
            var filter=road.GetComponent<MeshFilter>();if(!filter)filter=road.gameObject.AddComponent<MeshFilter>();
            var renderer=road.GetComponent<MeshRenderer>();if(!renderer)renderer=road.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh=mesh;renderer.sharedMaterials=new[]{surface,Mat("M_RB_MudLeaves")};
        }

        static void LightScene()
        {
            var fog=new Color(.43f,.46f,.46f);
            RenderSettings.fogColor=fog; RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fog=true; RenderSettings.fogDensity=.027f;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.52f,.54f,.55f);
            RenderSettings.ambientEquatorColor=new Color(.33f,.35f,.32f);
            RenderSettings.ambientGroundColor=new Color(.19f,.18f,.15f);
            var sun=GameObject.Find("StormDirectionalLight").GetComponent<Light>();
            sun.color=new Color(.94f,.96f,1);sun.intensity=.88f;sun.shadowStrength=.66f;
            sun.transform.rotation=Quaternion.Euler(49,-64,0);
            var skyPath=SurfaceDir+"/RoadBackOvercast.mat";
            var sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if(!sky){sky=new Material(Shader.Find("Skybox/Road Back Overcast"));AssetDatabase.CreateAsset(sky,skyPath);}
            sky.SetTexture("_Tex",AssetDatabase.LoadAssetAtPath<Cubemap>(RoadBackAssetPipeline.PolyHavenRoot+"/HDRI/approaching_storm/approaching_storm_2k.hdr"));
            EditorUtility.SetDirty(sky);RenderSettings.skybox=sky;
            RenderSettings.reflectionIntensity=.35f;
            var cam=Camera.main;cam.clearFlags=CameraClearFlags.Skybox;cam.backgroundColor=fog;
            cam.farClipPlane=96;cam.fieldOfView=65;
            cam.GetComponentInChildren<Light>().intensity=2.1f;
            var profile=GameObject.Find("HorrorPostProcessVolume").GetComponent<Volume>().sharedProfile;
            if(profile.TryGet(out ColorAdjustments grade)){grade.colorFilter.Override(Color.white);grade.contrast.Override(5);grade.saturation.Override(-15);grade.postExposure.Override(.05f);}
            if(profile.TryGet(out Bloom bloom))bloom.intensity.Override(.12f);
            if(profile.TryGet(out Vignette vignette))vignette.intensity.Override(.16f);
            EditorUtility.SetDirty(profile);
            var asphalt=Mat("M_RB_WetAsphalt");
            asphalt.SetFloat("_BumpScale",.3f);asphalt.SetFloat("_Smoothness",.45f);asphalt.SetFloat("_Metallic",0);
            asphalt.SetColor("_BaseColor",new Color(.62f,.61f,.58f));
            EditorUtility.SetDirty(asphalt);
            // Single-mesh FBX lamp has a native quarter-turn around X. Position its base on the shoulder.
            foreach(var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if(r.name!="FirstTurnStreetLamp"&&!r.name.StartsWith("DescentStreetLamp_"))continue;
                var lamp=r.transform;
                var asset=PrefabUtility.GetCorrespondingObjectFromSource(lamp.gameObject);
                if(!asset)continue;
                Vector3 basePos=r.bounds.center; basePos.y=r.bounds.min.y;
                if(r.name=="FirstTurnStreetLamp")basePos=new Vector3(26.5f,1.93f,28.65f);
                lamp.rotation=Quaternion.Euler(0,145,0)*asset.transform.localRotation;
                lamp.localScale*=(r.name=="FirstTurnStreetLamp"?5.2f:3.8f)/Mathf.Max(.01f,r.bounds.size.y);
                var b=r.bounds;
                lamp.position+=basePos-new Vector3(b.center.x,b.min.y,b.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            }
            var light=GameObject.Find("FirstTurnLamp").GetComponent<Light>();
            light.transform.position=new Vector3(26.5f,6.54f,28.49f);
            light.color=new Color(1,.72f,.38f);light.range=10;light.intensity=5.5f;
        }
    }
}
