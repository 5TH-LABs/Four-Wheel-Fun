using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FWF.Island.EditorTools;

namespace FWF.Tests.EditMode
{
    /// <summary>Dressing must not block the paths or blow the WebGL budget (GDD 8, 13.2).</summary>
    public class IslandDressingTests
    {
        const string IslandPath = "Assets/_Project/Features/Island/Prefabs/Island.prefab";
        static GameObject Island => AssetDatabase.LoadAssetAtPath<GameObject>(IslandPath);

        static Transform Dressing
        {
            get
            {
                var dressing = Island.transform.Find(IslandDressingBuilder.RootName);
                Assert.IsNotNull(dressing, "not dressed: run Tools/FWF/Island/Apply Dressing");
                return dressing;
            }
        }

        [Test]
        public void TheIsland_IsDressed_WithNothingMissing()
        {
            var renderers = Dressing.GetComponentsInChildren<MeshRenderer>(true);
            Assert.Greater(renderers.Length, 200);
            foreach (var renderer in renderers)
            {
                Assert.IsNotNull(renderer.GetComponent<MeshFilter>().sharedMesh, "no mesh on " + renderer.name);
                Assert.IsFalse(renderer.sharedMaterials.Any(m => m == null), "no material on " + renderer.name);
            }
        }

        [Test]
        public void Dressing_StaysInsideTheTriangleBudget()
        {
            long triangles = 0;
            foreach (var filter in Island.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }
            Assert.Less(triangles, 400000, "the whole island, before culling; GDD allows 500k visible");
        }

        [Test]
        public void SolidThings_KeepOffThePaths()
        {
            var settings = IslandTerrainBuilder.Settings();
            foreach (var collider in Dressing.GetComponentsInChildren<Collider>(true))
            {
                var point = new Vector2(collider.transform.position.x, collider.transform.position.z);
                foreach (var end in settings.pathEnds)
                {
                    float along = Mathf.Clamp01(Vector2.Dot(point, end) / end.sqrMagnitude);
                    Assert.Greater(Vector2.Distance(point, end * along), settings.pathHalfWidth, collider.name + " on a path at " + point);
                }
            }
        }
    }
}
