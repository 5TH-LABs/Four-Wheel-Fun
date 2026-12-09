using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FWF.RoadBack.EditorTools
{
    public sealed class RoadBackBlenderAssetImporter : AssetPostprocessor
    {
        internal const string Root="Assets/_Project/Art/RoadBackModels/";
        internal const string PackD="Assets/_Project/Art/RoadBackPackD/";
        // The medic pack came in as a .glb and was converted through Blender like the rest, but it
        // is loaded at runtime, so it lives under Resources instead of the art folders.
        internal const string Medkit="Assets/_Project/Features/RoadBack/Resources/RoadBack/MedicPack/";
        const string Materials="Assets/_Project/Features/RoadBack/Materials/Blender";
        [Serializable] class Catalog { public Entry[] items; }
        [Serializable] class Entry {
            public string id,name,@base,normal,mask,occlusion,emission,mode;
            public float[] color,glow,scale,offset;
            public float rough,metal;
        }
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith(Root+"Textures/") && !assetPath.StartsWith(PackD+"Textures/")
               && !assetPath.StartsWith(Medkit+"Textures/"))return;
            var t=(TextureImporter)assetImporter;
            string stem=Path.GetFileNameWithoutExtension(assetPath);
            if(stem.EndsWith("_normal"))t.textureType=TextureImporterType.NormalMap;
            t.sRGBTexture=!(stem.EndsWith("_mask")||stem.EndsWith("_occlusion")||stem.EndsWith("_normal"));
            if(stem.Contains("torch_lens_base"))t.alphaIsTransparency=true;
            // A 30 cm case never needs 2048; everything else keeps the pack-art budget.
            t.maxTextureSize=assetPath.StartsWith(Medkit)?512:2048;
            t.textureCompression=TextureImporterCompression.Compressed;
        }
        void OnPreprocessModel()
        {
            if(!assetPath.StartsWith(Root) && !assetPath.StartsWith(PackD) && !assetPath.StartsWith(Medkit))return;
            var model=(ModelImporter)assetImporter;
            model.importAnimation=false;model.importLights=false;model.importCameras=false;model.addCollider=false;
            // The medic pack was exported already facing the way Unity wants it, so converting
            // its axes again would lay the case on its side.
            model.bakeAxisConversion=!assetPath.StartsWith(Medkit);
            model.globalScale=1;model.useFileScale=true;
            model.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        }
        internal static string[] Models()=>Models(Root);
        static string[] Models(string root)=>AssetDatabase.FindAssets("t:Model",new[]{root.TrimEnd('/')})
            .Select(AssetDatabase.GUIDToAssetPath).Where(x=>x.EndsWith(".fbx")).OrderBy(x=>x).ToArray();
        static Texture2D Tex(string root,string name)=>string.IsNullOrEmpty(name)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(root+"Textures/"+name);
        [MenuItem("Tools/FWF/RoadBack/Repair All Blender Materials (00-25)")]
        public static void PrepareAll() { Prepare(Root); Prepare(PackD); }
        public static void Prepare()=>Prepare(Root);
        public static void PreparePackD()=>Prepare(PackD);
        static void Prepare(string root)
        {
            var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(root+"MaterialBindings.json"));
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            foreach(string path in Models(root)){
                string id=path.Substring(root.Length,2),dir=Materials+"/"+id;
                if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder(Materials,id);
                var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                foreach(var e in catalog.items.Where(x=>x.id==id)){
                    string safe=string.Concat(e.name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
                    string file=dir+"/"+safe+".mat";
                    var m=AssetDatabase.LoadAssetAtPath<Material>(file);
                    if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,file);}
                    m.name=e.name;
                    m.SetColor("_BaseColor",new Color(e.color[0],e.color[1],e.color[2],e.color[3]).gamma);
                    // The rubber scan supplies occlusion in its colour slot. Tint the pale scan to weathered charcoal.
                    if(e.name=="M_Floor_RubberMat")m.SetColor("_BaseColor",new Color(.17f,.18f,.17f,1));
                    m.SetTexture("_BaseMap",Tex(root,e.@base));
                    m.SetTextureScale("_BaseMap",new Vector2(e.scale[0],e.scale[1]));
                    m.SetTextureOffset("_BaseMap",new Vector2(e.offset[0],1-e.scale[1]-e.offset[1]));
                    var bump=Tex(root,e.normal);m.SetTexture("_BumpMap",bump);if(bump)m.EnableKeyword("_NORMALMAP");
                    m.SetFloat("_BumpScale",1f);
                    var maskTex=Tex(root,e.mask);
                    m.SetTexture("_MetallicGlossMap",maskTex);
                    if(maskTex)m.EnableKeyword("_METALLICSPECGLOSSMAP"); else m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    // URP Lit reads Ambient Occlusion from the Green channel; Pack D _mask.png packs AO into G!
                    var occlusion=Tex(root,e.occlusion) ?? (root==PackD ? maskTex : null);
                    if(occlusion){m.SetTexture("_OcclusionMap",occlusion);m.EnableKeyword("_OCCLUSIONMAP");m.SetFloat("_OcclusionStrength",.75f);}
                    else {m.SetTexture("_OcclusionMap",null);m.DisableKeyword("_OCCLUSIONMAP");}
                    string name=e.name.ToLowerInvariant();bool metal=e.metal>.55f && !name.Contains("rust");
                    m.SetFloat("_Metallic",e.metal);
                    m.SetFloat("_Smoothness",root==PackD ? (maskTex==null?Mathf.Clamp01(1-e.rough):1f) : Mathf.Clamp(1-e.rough,metal?.39f:.15f,metal?.55f:.33f));
                    bool glass=e.mode=="BLEND"||name.Contains("glass")&&!name.Contains("fiberglass");
                    if(glass){
                        if(string.IsNullOrEmpty(e.@base)){
                            var c=m.GetColor("_BaseColor");c.a=Mathf.Clamp(c.a,.12f,.48f);m.SetColor("_BaseColor",c);
                        }else{
                            m.SetColor("_BaseColor",Color.white);
                        }
                        m.SetFloat("_Surface",1);m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite",0);
                        m.SetFloat("_Smoothness",maskTex==null?Mathf.Clamp(1-e.rough,.88f,.98f):1f);
                        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;
                    }else if(e.mode=="MASK"){
                        m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.42f);m.SetFloat("_Cull",0);
                        m.EnableKeyword("_ALPHATEST_ON");m.SetOverrideTag("RenderType","TransparentCutout");m.renderQueue=2450;}
                    var glow=new Color(e.glow[0],e.glow[1],e.glow[2]);
                    if(e.name=="M_Walkie_ReceiveLED")glow=new Color(1,.46f,.04f);
                    if(glow.maxColorComponent>.01f||!string.IsNullOrEmpty(e.emission)){
                        // Clear EmissiveIsBlack so URP never strips _EMISSION on save/reimport!
                        m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor",glow*(e.name=="M_Walkie_ReceiveLED"?6.8f:2.8f));
                        if(!string.IsNullOrEmpty(e.emission))m.SetTexture("_EmissionMap",Tex(root,e.emission));
                    }else{
                        m.DisableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor",Color.black);
                        m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                    }
                    m.enableInstancing=true;EditorUtility.SetDirty(m);
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),e.name),m);
                }
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }
    }
}
