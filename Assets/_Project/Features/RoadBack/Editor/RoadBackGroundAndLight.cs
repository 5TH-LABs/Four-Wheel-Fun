using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public sealed partial class RoadBackBlenderVisualPass
    {
        float Ground(float x,float z)
        {
            var p=P(x,0,z);var origin=terrain.GetPosition();
            if(x>=origin.x && x<=origin.x+terrain.terrainData.size.x && z>=origin.z && z<=origin.z+terrain.terrainData.size.z)
                return terrain.SampleHeight(p)+origin.y;
            var hits=Physics.RaycastAll(P(x,40,z),Vector3.down,80,~0,QueryTriggerInteraction.Ignore);
            var road=hits.FirstOrDefault(h=>h.collider.name=="West approach");
            return road.collider?road.point.y:1.45f;
        }
        int moved;
        void Seat(Transform t,MeshRenderer[] rs,float burial,bool usePads,bool rooted=false)
        {
            if(rs.Length==0)return;
            var bottom=rs.OrderBy(r=>r.bounds.min.y).First().bounds;
            var p=bottom.center;
            float y=Ground(p.x,p.z);
            if(usePads){
                foreach(var hit in Physics.RaycastAll(P(p.x,32,p.z),Vector3.down,52,~0,QueryTriggerInteraction.Ignore))
                    if(hit.normal.y>.65f && hit.collider.transform.IsChildOf(Find("NavWalkable")))y=Mathf.Max(y,hit.point.y);}
            float delta=y-bottom.min.y-burial;
            // On slopes the canopy centre can be metres uphill of the trunk itself.
            if(rooted)delta=Mathf.Min(delta,Ground(t.position.x,t.position.z)-burial-t.position.y);
            if(Mathf.Abs(delta)<.008f)return;
            t.position+=Vector3.up*delta;moved++;PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        void GroundAndLight()
        {
            Physics.SyncTransforms();
            WaterSpray("RunoffSprayFX",P(62.4f,2.64f,65.1f));
            WaterSpray("RavineSprayFX",P(87.5f,1.15f,78.8f));
            var td=terrain.terrainData;var tp=td.treePrototypes;var trees=td.treeInstances;
            int singleAsh=Array.FindIndex(tp,q=>q.prefab.name=="Ash 1"),singleSpruce=Array.FindIndex(tp,q=>q.prefab.name=="Spruce 1");
            int repaired=0;
            for(int i=0;i<trees.Length;i++){
                var tree=trees[i];string n=tp[tree.prototypeIndex].prefab.name;
                if((n=="Ash 3"||n=="Ash 5")&&singleAsh>=0){tree.prototypeIndex=singleAsh;repaired++;}
                if(n.StartsWith("Spruce Group")&&singleSpruce>=0){tree.prototypeIndex=singleSpruce;repaired++;}
                var p=tree.position;var world=terrain.GetPosition()+Vector3.Scale(p,td.size);
                var baseY=tp[tree.prototypeIndex].prefab.GetComponent<MeshRenderer>().localBounds.min.y;
                p.y=(Ground(world.x,world.z)-terrain.GetPosition().y-Mathf.Max(0,baseY)*tree.heightScale-.16f)/td.size.y;
                tree.position=p;trees[i]=tree;}
            td.SetTreeInstances(trees,false);EditorUtility.SetDirty(td);terrain.Flush();
            foreach(string parent in new[]{"Canopy","Understorey and fixtures","Scenic highway","FernsAndGrass","UndergrowthBushes","Fern and sedge banks"}){
                foreach(Transform t in Find(parent)){
                    if(!t.gameObject.activeInHierarchy && parent!="Canopy")continue;
                    var groups=t.GetComponentsInChildren<LODGroup>(true);
                    bool woody=groups.Length>0;
                    if(!woody&&(parent=="Understorey and fixtures"||parent=="Scenic highway"||parent=="Canopy"))continue;
                    var rs=woody?groups.SelectMany(g=>g.GetLODs().First().renderers).OfType<MeshRenderer>().ToArray():t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
                    Seat(t,rs,woody?.18f:.055f,false,woody);
                }}
            foreach(Transform group in Find("PhotogrammetryBoulders")){
                if(!group.gameObject.activeInHierarchy)continue;
                var rs=group.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray();
                if(group.GetComponentInChildren<LODGroup>()||rs.Length<=1)Seat(group,rs,.13f,false);
                else foreach(var r in rs)Seat(r.transform,new[]{r},.11f,false);}
            foreach(Transform t in Find("Woodland Art")){
                if(!t.name.StartsWith("rock_") && !t.name.StartsWith("tree_stump"))continue;
                // Stepping stones in the stream have authored, above-water tops.
                if(t.position.x>59&&t.position.x<66&&t.position.z>64&&t.position.z<68)continue;
                Seat(t,t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray(),.10f,true);}
            foreach(string n in new[]{"DeadEndBarrier1","DeadEndBarrier2","CampBarrel1","CampBarrel2","CampStumpSeat","YardBarrel1","YardBarrel2","GeneratorJerrycan","PortableGeneratorModel","ShedBarrel","RescueRoadBoulder","Single bridge cover stone","CheckpointBarrierN","CheckpointBarrierS","ForestSpurMarker"}){
                var t=scene.FirstOrDefault(x=>x&&x.name==n);if(!t||!t.gameObject.activeInHierarchy||n=="ForestSpurMarker")continue;
                Seat(t,t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled).ToArray(),.028f,true);}
            var field=Object.FindAnyObjectByType<RoadBackGrassField>();
            field.RefitGround(v=>v.x<150||v.x>165||v.z<35||v.z>80||RoadDistance(v.x,v.z,out _)>2.32f,v=>Ground(v.x,v.z)-.026f);EditorUtility.SetDirty(field);
            var sky=RenderSettings.skybox;
            if(sky&&sky.HasProperty("_NightExposure")){sky.SetFloat("_NightExposure",.075f);EditorUtility.SetDirty(sky);}
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.042f;
            RenderSettings.fogColor=new Color(.105f,.133f,.15f);RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.18f,.235f,.27f);RenderSettings.ambientEquatorColor=new Color(.095f,.119f,.13f);
            RenderSettings.ambientGroundColor=new Color(.048f,.054f,.05f);RenderSettings.reflectionIntensity=.13f;
            var moon=Find("StormDirectionalLight").GetComponent<Light>();moon.intensity=.19f;moon.shadowStrength=.84f;
            var profile=Find("HorrorPostProcessVolume").GetComponent<Volume>().sharedProfile;
            if(profile.TryGet(out ColorAdjustments grade)){grade.postExposure.Override(-.58f);grade.saturation.Override(-25);grade.contrast.Override(12);EditorUtility.SetDirty(grade);}
            foreach(var l in Object.FindObjectsByType<Light>()){
                switch(l.name){
                    case "PlayerFlashlight": l.intensity=3.6f;l.shadows=LightShadows.Soft;break;
                    case "WindGateLight": case "ShedBeaconLamp": case "RadioDoorBeacon": l.shadows=LightShadows.Soft;l.intensity=3.1f;break;
                    case "DescentLampLight_0":case "DescentLampLight_2":l.intensity=4.6f;break;
                    case "TowerTopRedBeacon":l.enabled=false;break;
                }}
            Camera.main.backgroundColor=RenderSettings.fogColor;EditorUtility.SetDirty(profile);
            Debug.Log($"[Road Back] Refitted {moved} scenery groups and seated {trees.Length} terrain trees ({repaired} substitute tree meshes).");
        }
        void WaterSpray(string name,Vector3 surface)
        {
            var group=Find(name);
            group.position=surface;group.gameObject.SetActive(true);
            foreach(var spray in group.GetComponentsInChildren<ParticleSystem>(true)){
                bool show=spray.name=="WaterMain Spray";
                var emission=spray.emission;emission.enabled=show;
                var renderer=spray.GetComponent<ParticleSystemRenderer>();renderer.enabled=show;
                if(show){
                    spray.gameObject.SetActive(true);spray.transform.position=surface;
                    var main=spray.main;main.startColor=new Color(.58f,.64f,.65f,.21f);
                    main.startSize=new ParticleSystem.MinMaxCurve(.18f,.38f);
                    main.startLifetime=new ParticleSystem.MinMaxCurve(.32f,.68f);
                    main.startSpeed=new ParticleSystem.MinMaxCurve(.24f,.53f);
                    var shape=spray.shape;shape.scale=Vector3.one*.34f;shape.radius=.32f;
                    emission.rateOverTime=8;
                    var noise=spray.noise;noise.enabled=false;
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(spray);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(spray.transform);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(group.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(group);
        }
    }
}
