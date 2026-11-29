using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FWF.Tests.EditMode
{
    /// <summary>Guards the "URP only, no pink, builds are valid" contract for the whole project.</summary>
    public class ProjectHealthTests
    {
        // Shaders without a URP-style pass that are still fine (UI/skybox/etc. don't use LightMode passes).
        static readonly string[] AlwaysOkPrefixes =
        {
            "Universal Render Pipeline/", "Shader Graphs/", "UI/", "Sprites/", "Skybox/", "TextMeshPro/",
            "GUI/", "Hidden/", "Unlit/", "Particles/",
        };
        static readonly string[] BuiltinOnlyPrefixes = { "Standard", "Legacy Shaders/", "Mobile/", "Nature/", "Autodesk Interactive" };

        [Test]
        public void Urp_IsTheActivePipeline_ForEveryQualityLevel()
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                var rp = QualitySettings.GetRenderPipelineAssetAt(i) ?? GraphicsSettings.defaultRenderPipeline;
                Assert.IsInstanceOf<UniversalRenderPipelineAsset>(rp,
                    $"Quality level '{QualitySettings.names[i]}' does not use a URP asset.");
            }
        }

        [Test]
        public void Hdrp_IsNotInstalled()
        {
            var manifest = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Packages/manifest.json"));
            StringAssert.DoesNotContain("com.unity.render-pipelines.high-definition", manifest,
                "This project is URP only. Importing an asset pack's HDRP variant adds HDRP: remove the package.");
        }

        [Test]
        public void Materials_UseUrpCompatibleShaders()
        {
            var problems = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                var shader = mat.shader;
                if (shader == null) { problems.Add($"{path}: missing shader"); continue; }
                var n = shader.name;
                if (n == "Hidden/InternalErrorShader") { problems.Add($"{path}: error (pink) shader"); continue; }
                if (BuiltinOnlyPrefixes.Any(n.StartsWith)) { problems.Add($"{path}: Built-in shader '{n}'"); continue; }
                if (ShaderUtil.ShaderHasError(shader)) { problems.Add($"{path}: shader '{n}' has compile errors"); continue; }
                if (AlwaysOkPrefixes.Any(n.StartsWith)) continue;
                if (!HasUrpPass(mat)) problems.Add($"{path}: shader '{n}' has no URP-compatible pass");
            }
            Assert.IsEmpty(problems, "Non-URP materials (see AGENTS.md > console policy):\n" + string.Join("\n", problems));
        }

        // Reads serialized shader metadata (all subshaders/passes), so it works with no GPU / -nographics.
        static bool HasUrpPass(Material mat)
        {
            var lightMode = new ShaderTagId("LightMode");
            var data = ShaderUtil.GetShaderData(mat.shader);
            if (data == null) return false;
            for (int s = 0; s < data.SubshaderCount; s++)
            {
                var sub = data.GetSubshader(s);
                for (int p = 0; p < sub.PassCount; p++)
                {
                    var v = sub.GetPass(p).FindTagValue(lightMode).name;
                    if (v == "UniversalForward" || v == "UniversalForwardOnly" || v == "SRPDefaultUnlit" || v == "UniversalGBuffer")
                        return true;
                }
            }
            return false;
        }

        [Test]
        public void BuildSettings_HasAtLeastOneEnabledScene_AndAllExist()
        {
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
            Assert.IsNotEmpty(enabled, "No enabled scenes in Build Settings.");
            foreach (var s in enabled)
                Assert.IsTrue(File.Exists(s.path), $"Build scene missing on disk: {s.path}");
        }

        [Test]
        public void RepoContract_FilesExist()
        {
            var root = Path.GetDirectoryName(Application.dataPath);
            foreach (var f in new[] { "AGENTS.md", "CLAUDE.md", "GEMINI.md", "GDD.md", ".github/pull_request_template.md", ".githooks/commit-msg" })
                Assert.IsTrue(File.Exists(Path.Combine(root, f)), $"Missing repo file: {f}");
        }
    }
}
