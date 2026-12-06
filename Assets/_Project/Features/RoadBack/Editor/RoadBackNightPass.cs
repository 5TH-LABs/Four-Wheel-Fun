using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackNightPass
    {
        [MenuItem("Tools/FWF/RoadBack/Refresh Night Road and Ground Cover")]
        public static void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!=RoadBackGrayboxBuilder.ScenePath)
                throw new InvalidOperationException("Open RoadBack_Graybox in Edit Mode.");
            Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the night road.");
            AssetDatabase.SaveAssets();
        }

        internal static void Apply()
        {
            var dressing=GameObject.Find("VisualDressing").transform;
            var previous=dressing.Find("Night Road");
            if(previous)Object.DestroyImmediate(previous.gameObject);
            var art=RoadBackNightRoad.Child(dressing,"Night Road");
            var terrain=dressing.GetComponentInChildren<Terrain>();
            RoadBackTerrainTrees.Repair(terrain);
            var walk=GameObject.Find("Environment/NavWalkable").transform;
            RoadBackGroundCover.Plant(art,terrain,walk);
            RoadBackNightRoad.Dress(art,terrain);
            LightNight(art,terrain);
            RoadBackNightDetails.Apply(art,terrain);
            RoadBackRoadWorks.Apply();
        }

        static void LightNight(Transform root,Terrain terrain)
        {
            var sky=RenderSettings.skybox;
            if(sky&&sky.HasProperty("_NightExposure")){sky.SetFloat("_NightExposure",.17f);EditorUtility.SetDirty(sky);}
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.27f,.34f,.40f);
            RenderSettings.ambientEquatorColor=new Color(.15f,.19f,.22f);
            RenderSettings.ambientGroundColor=new Color(.085f,.098f,.085f);
            RenderSettings.reflectionIntensity=.19f;
            RenderSettings.fog=true;RenderSettings.fogColor=new Color(.16f,.205f,.228f);
            RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.031f;
            var moon=GameObject.Find("StormDirectionalLight").GetComponent<Light>();
            moon.color=new Color(.69f,.79f,.91f);moon.intensity=.27f;moon.shadowStrength=.75f;
            moon.transform.rotation=Quaternion.Euler(29,132,0);
            var cam=Camera.main;cam.backgroundColor=RenderSettings.fogColor;
            var profile=GameObject.Find("HorrorPostProcessVolume").GetComponent<Volume>().sharedProfile;
            if(profile.TryGet(out ColorAdjustments grade)){grade.postExposure.Override(-.15f);grade.saturation.Override(-19);grade.contrast.Override(8);}
            if(profile.TryGet(out Bloom bloom)){bloom.threshold.Override(.92f);bloom.intensity.Override(.20f);}
            foreach(var c in profile.components)EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(profile);
            var settingsPath=RoadBackGroundCover.Dir+"RoadBackNight.lighting";
            var settings=AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if(!settings){settings=new LightingSettings();AssetDatabase.CreateAsset(settings,settingsPath);}
            settings.bakedGI=true;settings.realtimeGI=false;settings.lightmapResolution=5;
            settings.lightmapMaxSize=1024;settings.directSampleCount=24;settings.indirectSampleCount=40;
            settings.environmentSampleCount=24;settings.maxBounces=2;
            Lightmapping.lightingSettings=settings;EditorUtility.SetDirty(settings);
            foreach(string name in new[]{"HairpinRoad Surface","ForestSpurTrail Surface","RescueSwitchbackDescent Surface","RescueRoad","StationYardPad","CampPad","CableShedPad","LookoutPad","RadioWallNorth","RadioWallSouth","PumpWallEastN","PumpWallEastS","RadioRoof","PumpRoof"})
            {
                var g=GameObject.Find(name);if(!g)continue;
                GameObjectUtility.SetStaticEditorFlags(g,GameObjectUtility.GetStaticEditorFlags(g)|StaticEditorFlags.ContributeGI);
                var r=g.GetComponent<MeshRenderer>();
                r.receiveGI=ReceiveGI.Lightmaps;r.scaleInLightmap=.75f;
            }
            GameObjectUtility.SetStaticEditorFlags(terrain.gameObject,GameObjectUtility.GetStaticEditorFlags(terrain.gameObject)|StaticEditorFlags.ContributeGI);
            var red=new Color(1,.19f,.08f);
            var redGlass=RoadBackGroundCover.MaterialAsset("RB_SignalGlass");
            redGlass.SetColor("_BaseColor",red);redGlass.EnableKeyword("_EMISSION");
            redGlass.SetColor("_EmissionColor",new Color(1,.085f,.025f)*2.8f);EditorUtility.SetDirty(redGlass);
            var lamp=GameObject.Find("Amber streetlamp glass");
            if(lamp)lamp.GetComponent<MeshRenderer>().sharedMaterial=redGlass;
            var probes=new List<Vector3>();
            foreach(string name in new[]{"FirstTurnLamp","ShedBeaconLamp","PumpRoomExitLamp","DescentLampLight_1"})
            {
                var fixture=GameObject.Find(name).GetComponent<Light>();
                fixture.color=red;fixture.intensity=name=="FirstTurnLamp"?4.6f:3.1f;
                fixture.range=name=="FirstTurnLamp"?12:9;
                var bounce=RoadBackNightRoad.Child(root,name+" baked spill").gameObject.AddComponent<Light>();
                bounce.type=LightType.Point;bounce.lightmapBakeType=LightmapBakeType.Baked;
                bounce.transform.position=fixture.transform.position-Vector3.up*.28f;
                bounce.color=red;bounce.intensity=name=="FirstTurnLamp"?13:8;bounce.range=fixture.range;
                bounce.bounceIntensity=1.25f;bounce.shadows=LightShadows.Soft;
                var pos=fixture.transform.position;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)for(int h=0;h<2;h++)
                {
                    var p=pos+new Vector3(x*4,0,z*4);p.y=terrain.SampleHeight(p)+terrain.GetPosition().y+.65f+h*2.2f;probes.Add(p);
                }
            }
            GameObject.Find("YardFloodlightFill").GetComponent<Light>().intensity=2.4f;
            GameObject.Find("CampLight").GetComponent<Light>().intensity=4.6f;
            var group=RoadBackNightRoad.Child(root,"Route light probes").gameObject.AddComponent<LightProbeGroup>();
            group.probePositions=probes.ToArray();
        }
    }
}
