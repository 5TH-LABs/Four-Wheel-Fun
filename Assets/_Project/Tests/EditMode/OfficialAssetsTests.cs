using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FWF.Tests.EditMode
{
    /// <summary>The organizer asset pack is mandatory for the entry, so keep it usable.</summary>
    public class OfficialAssetsTests
    {
        const string Root = "Assets/_Project/Art/Official";

        static readonly string[] Prefabs =
        {
            "Bridge/Prefabs/OC_Bridge",
            "Crate/Prefabs/OC_Crate",
            "PowerCable/Prefabs/OC_PowerCable",
            "RadioKit/Prefabs/OC_Ampfilter",
            "RadioKit/Prefabs/OC_HandRadio",
            "RadioKit/Prefabs/OC_Headphones",
            "RadioKit/Prefabs/OC_HeadphonesHolder",
            "RadioKit/Prefabs/OC_Radio",
            "RadioKit/Prefabs/OC_RadioBattery",
            "RadioKit/Prefabs/OC_Telephone",
            "RadioKit/Prefabs/OC_WalkieTalkieHolder",
            "RadioKit/Prefabs/OC_WalkieTalkie_battery",
            "RadioKit/Prefabs/OC_WalkieTalkie_empty",
            "RadioKit/Prefabs/OC_WalkieTalkie_GPS",
            "RadioKit/Prefabs/OC_WalkieTalkie_LongAntenna",
            "RadioKit/Prefabs/OC_WalkieTalkie_ShortAntenna",
        };

        static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{name}.prefab");
            Assert.IsNotNull(prefab, $"Missing official prefab: {name}");
            return prefab;
        }

        [TestCaseSource(nameof(Prefabs))]
        public void Prefab_HasMeshes_OurMaterials_AndACollider(string name)
        {
            var prefab = Load(name);
            var filters = prefab.GetComponentsInChildren<MeshFilter>();
            Assert.IsNotEmpty(filters, "No meshes.");
            Assert.IsTrue(filters.All(f => f.sharedMesh != null), "A mesh reference is broken.");
            foreach (var material in prefab.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials))
            {
                Assert.IsNotNull(material, "Empty material slot.");
                StringAssert.StartsWith(Root, AssetDatabase.GetAssetPath(material), "Slot does not use our URP material.");
            }
            Assert.IsNotEmpty(prefab.GetComponentsInChildren<Collider>(), "No collider.");
        }

        [Test]
        public void Textures_StayWithinBudget_AndNormalMapsAreMarked()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root });
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.LessOrEqual(Mathf.Max(texture.width, texture.height), 1024, path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (path.Contains("_Normal"))
                    Assert.AreEqual(TextureImporterType.NormalMap, importer.textureType, path);
            }
        }

        [Test]
        public void Bridge_DeckIsSolid_AndWaterIsNot()
        {
            var bridge = Object.Instantiate(Load("Bridge/Prefabs/OC_Bridge"));
            try
            {
                Physics.SyncTransforms();
                var deck = bridge.GetComponentsInChildren<MeshCollider>().Single(c => c.name == "Bridge");
                var bounds = deck.bounds;
                var ray = new Ray(new Vector3(bounds.center.x, bounds.max.y + 1f, bounds.center.z), Vector3.down);
                Assert.IsTrue(deck.Raycast(ray, out _, bounds.size.y + 2f), "Nothing to stand on mid-bridge.");
                Assert.IsFalse(bridge.GetComponentsInChildren<Collider>().Any(c => c.name == "Water"));
            }
            finally { Object.DestroyImmediate(bridge); }
        }
    }
}
