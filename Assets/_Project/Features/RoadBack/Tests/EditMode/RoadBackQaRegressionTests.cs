using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FWF.RoadBack.Tests.EditMode
{
    public sealed class RoadBackQaRegressionTests
    {
        [Test]
        public void RuntimeScripts_ContainZeroAiSlopDashesOrDoubleUnderscores()
        {
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Features", "RoadBack", "Scripts");
            Assert.IsTrue(Directory.Exists(scriptsRoot), "RoadBack Scripts folder must exist.");

            var stringLitRegex = new Regex("\"([^\"\\r\\n]*)\"", RegexOptions.Compiled);
            var cssTokenRegex = new Regex("^[a-z0-9-]+$", RegexOptions.Compiled);

            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                    foreach (Match m in stringLitRegex.Matches(lines[i]))
                    {
                        string val = m.Groups[1].Value;
                        if (val == "__preview__" || val.StartsWith("rb-") || val.StartsWith("jeep-")) continue;
                        if (cssTokenRegex.IsMatch(val)) continue;

                        bool hasBad = val.Contains("\u2014") || val.Contains("\u2013")
                            || val.Contains("\\u2014") || val.Contains("\\u2013")
                            || val.Contains("--") || val.Contains("__");
                        Assert.IsFalse(hasBad,
                            $"AI-slop punctuation found in {Path.GetFileName(file)}:{i + 1}: \"{val}\"");
                    }
                }
            }
        }

        [Test]
        public void BatteryIconTexture_LoadsForFieldKitInventory()
        {
            var tex = Resources.Load<Texture2D>("Textures/ui_item_battery");
            Assert.IsNotNull(tex, "ui_item_battery.png must be loadable from Resources/Textures for Field Kit Item.Battery (RB-22).");
        }

        [Test]
        public void RadioCabinDoorwayBoth_MeshAssetExistsAndHasValidGeometry()
        {
            const string path = "Assets/_Project/Art/RoadBackModels/RadioCabinDoorwayBoth.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Assert.IsNotNull(mesh, "Clipped West+East doorway RadioCabinDoorwayBoth.asset must exist (RB-19).");
            Assert.Greater(mesh.vertexCount, 1000, "RadioCabinDoorwayBoth.asset must retain full cabin geometry.");
        }

        [Test]
        public void VitalsBadge_ShowsBothCardinalAndHdgDegrees()
        {
            var badge = new RoadBackVitalsBadge();
            badge.SetVitals(1f, 1f, 37f, false, true);
            Assert.AreEqual("NE", badge.CardinalText);
            var degLabel = badge.Q<Label>("compass-degrees");
            Assert.IsNotNull(degLabel);
            Assert.AreEqual("HDG 37°", degLabel.text);
        }
    }
}
