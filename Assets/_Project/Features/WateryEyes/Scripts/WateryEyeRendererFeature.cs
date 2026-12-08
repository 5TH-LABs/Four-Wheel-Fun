using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace FWF.WateryEyes
{
    /// <summary>Full-screen watery-eye pass for URP's Render Graph. It costs nothing while the eyes are dry.</summary>
    public class WateryEyeRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] Shader shader;
        [SerializeField] RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        Material material;
        WateryEyePass pass;

        public Shader Shader => shader;

        public override void Create()
        {
            pass = new WateryEyePass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            // Only the player's camera, and only when there is water to draw.
            if (!WateryEyeState.Visible || renderingData.cameraData.camera != WateryEyeState.Owner) return;
            if (!material)
            {
                if (!shader) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }

            pass.renderPassEvent = injectionPoint;
            pass.Material = material;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        class WateryEyePass : ScriptableRenderPass
        {
            static readonly int SplashesId = UnityEngine.Shader.PropertyToID("_Splashes");
            static readonly int ShapesId = UnityEngine.Shader.PropertyToID("_SplashShapes");
            static readonly int WetnessId = UnityEngine.Shader.PropertyToID("_GlobalWetness");
            static readonly int DistortionId = UnityEngine.Shader.PropertyToID("_DistortionStrength");
            static readonly int BlurId = UnityEngine.Shader.PropertyToID("_BlurRadius");
            static readonly int ChromaticId = UnityEngine.Shader.PropertyToID("_ChromaticAberration");
            static readonly int TimeId = UnityEngine.Shader.PropertyToID("_WateryTime");
            static readonly int WipeId = UnityEngine.Shader.PropertyToID("_Wipe");
            static readonly int FlipId = UnityEngine.Shader.PropertyToID("_WateryFlipY");
            static readonly Vector4 FullScale = new Vector4(1f, 1f, 0f, 0f);

            public Material Material;

            class PassData
            {
                public TextureHandle Source;
                public Material Material;
            }

            public WateryEyePass()
            {
                requiresIntermediateTexture = true; // the shader samples the camera colour
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                Material.SetVectorArray(SplashesId, WateryEyeState.Splashes);
                Material.SetVectorArray(ShapesId, WateryEyeState.Shapes);
                Material.SetFloat(WetnessId, WateryEyeState.GlobalWetness);
                Material.SetFloat(DistortionId, WateryEyeState.DistortionStrength);
                Material.SetFloat(BlurId, WateryEyeState.BlurRadius);
                Material.SetFloat(ChromaticId, WateryEyeState.ChromaticAberration);
                Material.SetFloat(TimeId, WateryEyeState.Time);
                Material.SetVector(WipeId, WateryEyeState.Wipe);

                TextureHandle source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "_WateryEyeColor";
                description.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(description);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Watery Eyes", out var data))
                {
                    data.Source = source;
                    data.Material = Material;
                    builder.UseTexture(source);
                    builder.SetRenderAttachment(destination, 0);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                    {
                        bool topLeft = context.GetTextureUVOrigin(d.Source) == TextureUVOrigin.TopLeft;
                        d.Material.SetFloat(FlipId, topLeft ? 1f : 0f);
                        Blitter.BlitTexture(context.cmd, d.Source, FullScale, d.Material, 0);
                    });
                }

                resources.cameraColor = destination; // later passes read the wet image; no copy back
            }
        }
    }
}
