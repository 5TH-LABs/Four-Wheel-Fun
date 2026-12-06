using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace FWF.RoadBack.EditorTools
{
    public static class RoadBackTerrainTrees
    {
        public static void Repair(Terrain terrain)
        {
            var data=terrain.terrainData;
            var prototypes=data.treePrototypes;
            const string folder="Assets/_Project/Features/RoadBack/Materials/TerrainTrees";
            if(!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/_Project/Features/RoadBack/Materials","TerrainTrees");
            bool changed=false;
            foreach(var proto in prototypes)
            {
                var original=proto.prefab;
                if(!original)continue;
                var sourcePath=AssetDatabase.GetAssetPath(original);
                if(!sourcePath.StartsWith("Assets/Realistic Tree/") || original.GetComponent<MeshRenderer>())continue;
                var path=folder+"/"+original.name+".prefab";
                var ready=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!ready)
                {
                    var urp=AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath.Replace("/Standard/","/URP/"));
                    if(urp)original=urp;
                    var lods=original.GetComponentsInChildren<LODGroup>();
                    var pieces=new List<CombineInstance>();
                    var materials=new List<Material>();
                    var renderers=lods.SelectMany(l=>l.GetLODs().Last(d=>d.renderers.Any(r=>r is MeshRenderer)).renderers)
                        .OfType<MeshRenderer>().Distinct();
                    foreach(var r in renderers)
                    {
                        var input=r.GetComponent<MeshFilter>().sharedMesh;
                        for(int s=0;s<input.subMeshCount;s++)
                        {
                            pieces.Add(new CombineInstance{mesh=input,subMeshIndex=s,transform=original.transform.worldToLocalMatrix*r.transform.localToWorldMatrix});
                            materials.Add(r.sharedMaterials[Mathf.Min(s,r.sharedMaterials.Length-1)]);
                        }
                    }
                    if(pieces.Count==0) throw new System.InvalidOperationException("No source meshes for "+original.name);
                    var mesh=new Mesh{name=original.name+" distant canopy",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
                    mesh.CombineMeshes(pieces.ToArray(),false,true);mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh,folder+"/"+original.name+".asset");
                    var root=new GameObject(original.name);
                    root.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var rTree=root.AddComponent<MeshRenderer>();rTree.sharedMaterials=materials.ToArray();
                    var group=root.AddComponent<LODGroup>();
                    group.SetLODs(new[]{new LOD(.045f,new Renderer[]{rTree})});group.RecalculateBounds();
                    ready=PrefabUtility.SaveAsPrefabAsset(root,path);Object.DestroyImmediate(root);
                }
                proto.prefab=ready;changed=true;
            }
            if(!changed)return;
            data.treePrototypes=prototypes;data.RefreshPrototypes();terrain.Flush();
            EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
        }
    }
}
