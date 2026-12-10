using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    public class LabradorAssetsTests
    {
        private const string ModelPath = "Assets/_Project/Features/RoadBack/Resources/Labrador/LabradorDog.fbx";
        private const string CompanionClipRoot = "Labrador/CompanionAnimations/";
        private const string AlbedoPath = "Assets/_Project/Features/RoadBack/Resources/Labrador/Textures/Labrador_Albedo.png";
        private const string NormalPath = "Assets/_Project/Features/RoadBack/Resources/Labrador/Textures/Labrador_Normal.png";
        private const string MetalSmoothPath = "Assets/_Project/Features/RoadBack/Resources/Labrador/Textures/Labrador_MetallicSmoothness.png";

        [Test]
        public void LabradorModel_ImportsAsGenericAnimatedWithoutBuiltinMaterials()
        {
            var prefab = Resources.Load<GameObject>("Labrador/LabradorDog");
            Assert.IsNotNull(prefab, "LabradorDog.fbx must load from Resources/Labrador/LabradorDog.");

            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            Assert.IsNotNull(importer, "ModelImporter missing for LabradorDog.fbx.");
            Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);
            Assert.IsTrue(importer.importAnimation);
            Assert.AreEqual(ModelImporterMaterialImportMode.None, importer.materialImportMode,
                "LabradorDog.fbx must not import Built-in Standard materials (URP Lit is applied at runtime).");
        }

        [Test]
        public void LabradorModel_ContainsAllRequiredEnhancedAnimations()
        {
            var clips = Resources.LoadAll<AnimationClip>("Labrador/LabradorDog");
            Assert.IsNotEmpty(clips, "Expected imported animation clips inside LabradorDog.fbx.");

            string[] required =
            {
                "Run_Gallop",
                "Walk_Natural",
                "Idle_TailWag",
                "Bark_Alert",
                "Idle_HeadTilt",
                "Greeting_TippyTap",
                "Cute_SniffLookUp"
            };

            foreach (string token in required)
            {
                bool found = clips.Any(c =>
                    c != null &&
                    c.length > 0.1f &&
                    c.name.IndexOf("__preview__", StringComparison.OrdinalIgnoreCase) < 0 &&
                    c.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
                Assert.IsTrue(found, $"Missing required Labrador animation clip matching '{token}'.");
            }
        }

        [Test]
        public void LabradorTextures_ExistAndHaveValidImportSettings()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("Labrador/Textures/Labrador_Albedo"));
            Assert.IsNotNull(Resources.Load<Texture2D>("Labrador/Textures/Labrador_Normal"));
            Assert.IsNotNull(Resources.Load<Texture2D>("Labrador/Textures/Labrador_MetallicSmoothness"));

            var albedo = AssetImporter.GetAtPath(AlbedoPath) as TextureImporter;
            var normal = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            var ms = AssetImporter.GetAtPath(MetalSmoothPath) as TextureImporter;
            Assert.IsNotNull(albedo);
            Assert.IsNotNull(normal);
            Assert.IsNotNull(ms);

            Assert.AreEqual(TextureImporterType.NormalMap, normal.textureType);
            Assert.IsFalse(ms.sRGBTexture, "MetallicSmoothness map must be linear (non-sRGB).");
            Assert.LessOrEqual(albedo.maxTextureSize, 2048);
        }

        [TestCase("Labrador_Walk", true)]
        [TestCase("Labrador_Trot", true)]
        [TestCase("Labrador_Idle_Seated", true)]
        [TestCase("Labrador_Sit_Down", false)]
        [TestCase("Labrador_Stand_Up", false)]
        [TestCase("Labrador_Turn_Left_90", false)]
        [TestCase("Labrador_Turn_Right_90", false)]
        public void CompanionAnimations_BindToLabradorSkeleton(string clipName, bool loops)
        {
            var model = Resources.Load<GameObject>("Labrador/LabradorDog");
            var clip = Resources.Load<AnimationClip>(CompanionClipRoot + clipName);
            Assert.IsNotNull(model);
            Assert.IsNotNull(clip, $"Missing companion clip {clipName}.");
            Assert.AreEqual(loops, clip.isLooping);
            Assert.Greater(clip.length, 0.1f);

            var bindings = AnimationUtility.GetCurveBindings(clip);
            Assert.IsNotEmpty(bindings);
            foreach (var binding in bindings)
            {
                Assert.AreEqual(typeof(Transform), binding.type);
                Assert.That(binding.path, Does.StartWith("Labrador_Rig/Body"));
                Assert.IsNotNull(model.transform.Find(binding.path), $"Missing Labrador bone {binding.path}.");
            }
        }
    }
}
