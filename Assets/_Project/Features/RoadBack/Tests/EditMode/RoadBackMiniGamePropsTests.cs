using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class RoadBackMiniGamePropsTests
    {
        private const string PropsAssetRoot = "Assets/_Project/Features/RoadBack/Resources/Props/";
        private const string TexturesAssetRoot = PropsAssetRoot + "Textures/";

        private readonly struct PropSpec
        {
            public readonly string Name;
            public readonly string[] RequiredParts;

            public PropSpec(string name, params string[] requiredParts)
            {
                Name = name;
                RequiredParts = requiredParts;
            }
        }

        private static readonly PropSpec[] AllProps =
        {
            new PropSpec("CrackedChainLink",
                "ChainLink_Intact", "ChainLink_Cracked", "ChainLink_CrackGlow",
                "ChainLink_Snapped_A", "ChainLink_Snapped_B"),
            new PropSpec("RotaryPadlock",
                "Padlock_Body", "Padlock_IndexMarker", "Padlock_Dial", "Padlock_DialFace", "Padlock_Shackle"),
            new PropSpec("RustedPryBar",
                "PryBar_Body", "PryBar_RedGrip"),
            new PropSpec("YardChalkPlate",
                "ChalkPlate_Board", "ChalkPlate_Frame"),
            new PropSpec("WalkieDialAssembly",
                "Walkie_DialHousing", "Walkie_DialFace", "Walkie_Needle", "Walkie_Knob",
                "Walkie_Led_1", "Walkie_Led_2", "Walkie_Led_3"),
            new PropSpec("SpringBellCrank",
                "Bell_BasePlate", "Bell_Dome", "Bell_Spring", "Bell_Crank", "Bell_StopPin", "Bell_Striker"),
            new PropSpec("TinTagTwine",
                "TinTag_Plate", "TinTag_WireLoop", "Twine_Wrap_1", "Twine_Wrap_2", "Twine_Wrap_3", "Twine_Knot"),
            new PropSpec("HeavyTimberWedge",
                "Wedge_TimberBody", "Wedge_IronCap"),
            new PropSpec("GeneratorBreakerBox",
                "Cabinet_Chassis", "Ammeter_Bezel", "Ammeter_Face", "Ammeter_Needle",
                "Breaker_YardFault", "Breaker_DispatchRoute",
                "Breaker_Load_2A", "Breaker_Load_3A", "Breaker_Load_4A", "Breaker_Load_5A", "Breaker_Load_7A",
                "Lamp_Load_2A", "Lamp_Load_3A", "Lamp_Load_4A", "Lamp_Load_5A", "Lamp_Load_7A",
                "Start_Lever_Handle"),
            new PropSpec("DispatchShortwaveRadio",
                "Radio_Chassis", "Radio_SpeakerGrille", "Dial_Face", "Dial_Needle",
                "VU_Face", "VU_Needle", "Knob_Frequency", "Knob_Gain",
                "Lamp_RescueAmber", "Lamp_MimicGreen", "Mic_Body", "Mic_PTT_Key"),
            new PropSpec("TornNoteHalves",
                "Note_LeftHalf", "Note_RightHalf"),
            new PropSpec("CarBatteryAndClamps",
                "Battery_Case", "Terminal_Positive", "Collar_Positive_Red",
                "Terminal_Negative", "Collar_Negative_Black", "Clamp_Red_Pos", "Clamp_Black_Neg"),
            new PropSpec("JeepDashRadioAndBolts",
                "Dash_Bracket", "CabRadio_Body", "CabRadio_Dial", "CabRadio_PowerLED",
                "Bolt_Left", "Bolt_Right", "Bolt_CenterRusted"),
            new PropSpec("SteelBoxWrench",
                "Wrench_Body"),
            new PropSpec("RelaySwitchBox",
                "Box_Housing", "Conduit_Lugs", "Lever_KnifeBlade", "Lamp_Bulb", "Surge_Beacon"),
            new PropSpec("MainlandTransmitterUnit",
                "Transmitter_Chassis", "Meter_Face", "Meter_Needle", "Button_Transmit", "Guard_FlipCover")
        };

        private static readonly string[] AllDialTextures =
        {
            "Prop_PadlockDial",
            "Prop_AmmeterGauge",
            "Prop_RadioFreqDial",
            "Prop_WalkieFreqDial",
            "Prop_RadioVUMeter",
            "Prop_TornNoteLeft",
            "Prop_TornNoteRight"
        };

        private static readonly string[] AllPbrMaterialSets =
        {
            "Mat_RustedSteel",
            "Mat_OliveMilitaryMetal",
            "Mat_TarnishedBrass",
            "Mat_ChippedRedIron",
            "Mat_WeatheredWood",
            "Mat_GrimyBakelite"
        };

        [Test]
        public void AllSixteenMiniGameProps_LoadCleanlyWithUrpSafeImportSettingsUvsAndArticulatedParts()
        {
            Assert.AreEqual(16, AllProps.Length);

            foreach (PropSpec spec in AllProps)
            {
                string assetPath = PropsAssetRoot + spec.Name + ".fbx";
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                Assert.IsNotNull(importer, $"ModelImporter missing for {assetPath}.");
                Assert.AreEqual(ModelImporterMaterialImportMode.None, importer.materialImportMode,
                    $"{spec.Name}.fbx must not import Built-in Standard materials (URP Lit is applied at runtime).");
                Assert.IsTrue(importer.bakeAxisConversion, $"{spec.Name}.fbx should have bakeAxisConversion enabled.");
                Assert.IsFalse(importer.importAnimation, $"{spec.Name}.fbx should not import dummy animations.");

                var prefab = Resources.Load<GameObject>("Props/" + spec.Name);
                Assert.IsNotNull(prefab, $"Failed to load Resources/Props/{spec.Name}.");

                var meshes = prefab.GetComponentsInChildren<MeshFilter>(true);
                Assert.IsNotEmpty(meshes, $"{spec.Name}.fbx must contain at least one mesh.");
                foreach (var mf in meshes)
                {
                    Assert.IsNotNull(mf.sharedMesh, $"{spec.Name} contains null mesh on {mf.name}.");
                    Assert.Greater(mf.sharedMesh.uv.Length, 0,
                        $"{spec.Name}:{mf.name} must have UV coordinates for weathered PBR mapping.");
                }

                // Unity collapses single-object FBX exports onto the root GameObject named after the file.
                if (spec.RequiredParts.Length == 1 && prefab.GetComponent<MeshFilter>() != null)
                {
                    continue;
                }

                foreach (string part in spec.RequiredParts)
                {
                    Assert.IsTrue(HasTransformNamed(prefab.transform, part),
                        $"{spec.Name}.fbx is missing required articulated child transform '{part}'.");
                }
            }
        }

        [Test]
        public void AllDialAndWeatheredPbrTextures_LoadCleanlyWithValidUrpAndWebGlSettings()
        {
            Assert.AreEqual(7, AllDialTextures.Length);
            Assert.AreEqual(6, AllPbrMaterialSets.Length);

            foreach (string texName in AllDialTextures)
            {
                AssertTexture(texName, TextureImporterType.Default, expectSrgb: true);
            }

            foreach (string setPrefix in AllPbrMaterialSets)
            {
                AssertTexture(setPrefix + "_Albedo", TextureImporterType.Default, expectSrgb: true);
                AssertTexture(setPrefix + "_Normal", TextureImporterType.NormalMap, expectSrgb: false);
                AssertTexture(setPrefix + "_MetallicSmoothness", TextureImporterType.Default, expectSrgb: false);
            }
        }

        private static void AssertTexture(string texName, TextureImporterType expectedType, bool expectSrgb)
        {
            string assetPath = TexturesAssetRoot + texName + ".png";
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            Assert.IsNotNull(importer, $"TextureImporter missing for {assetPath}.");
            Assert.AreEqual(expectedType, importer.textureType, $"{texName}.png textureType mismatch.");
            Assert.LessOrEqual(importer.maxTextureSize, 1024, $"{texName}.png maxTextureSize should stay <= 1024.");
            Assert.AreEqual(TextureImporterCompression.Compressed, importer.textureCompression,
                $"{texName}.png must be compressed for WebGL.");
            if (expectedType == TextureImporterType.Default)
            {
                Assert.AreEqual(expectSrgb, importer.sRGBTexture, $"{texName}.png sRGB mismatch.");
            }

            var tex = Resources.Load<Texture2D>("Props/Textures/" + texName);
            Assert.IsNotNull(tex, $"Failed to load Resources/Props/Textures/{texName}.");
        }

        private static bool HasTransformNamed(Transform root, string targetName)
        {
            if (root == null) return false;
            if (string.Equals(root.name, targetName, StringComparison.Ordinal)) return true;

            for (int i = 0; i < root.childCount; i++)
            {
                if (HasTransformNamed(root.GetChild(i), targetName))
                    return true;
            }
            return false;
        }
    }
}
