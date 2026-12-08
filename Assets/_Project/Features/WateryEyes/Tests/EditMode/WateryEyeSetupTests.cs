using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FWF.WateryEyes.Tests
{
    public class WateryEyeSetupTests
    {
        [TestCase("Assets/Settings/PC_Renderer.asset")]
        [TestCase("Assets/Settings/Mobile_Renderer.asset")]
        public void RendererHasTheFeatureWithItsShader(string path)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            var feature = data.rendererFeatures.OfType<WateryEyeRendererFeature>().SingleOrDefault();
            Assert.IsNotNull(feature, "Run Tools > FWF > Watery Eyes > Install renderer feature.");
            Assert.IsNotNull(feature.Shader);
        }

        [TestCase(ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64)]
        [TestCase(ShaderCompilerPlatform.GLES3x, BuildTarget.WebGL)]
        public void ShaderCompilesFor(ShaderCompilerPlatform platform, BuildTarget target)
        {
            var shader = Shader.Find("Hidden/FWF/WateryEyeRain");
            var pass = ShaderUtil.GetShaderData(shader).GetSubshader(0).GetPass(0);
            var result = pass.CompileVariant(ShaderType.Fragment, new string[0], platform, target);
            Assert.IsTrue(result.Success, string.Join("\n", result.Messages.Select(m => m.message)));
        }
    }
}
