using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Survival2D.Core
{
    /// <summary>
    /// URP ScriptableRendererFeature that renders characters (Player and Enemies) cleanly when occluded
    /// behind buildings, roofs, walls, cars, lamps, or trees without any colored outer border.
    /// Uses Stencil Bit 0 (written by visible characters) so self-occlusion never triggers in the open.
    /// </summary>
    public class CharacterOcclusionFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingTransparents;

            [Header("Layer Filtering")]
            public LayerMask playerLayerMask = 1 << 6;
            public LayerMask enemyLayerMask = 1 << 8;

            // Kept for serialized asset compatibility
            [HideInInspector] public Color playerBorderColor = new Color(0.0f, 0.92f, 1.0f, 1.0f);
            [HideInInspector] public Color enemyBorderColor = new Color(1.0f, 0.22f, 0.26f, 1.0f);
            [HideInInspector] public float borderWidth = 0.036f;
            [HideInInspector] public Shader occlusionHelperShader;
        }

        public Settings settings = new Settings();
        private CharacterOcclusionPass renderPass;

        public override void Create()
        {
            renderPass = new CharacterOcclusionPass(this);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.isPreviewCamera) return;
            if (renderingData.cameraData.cameraType != CameraType.Game &&
                renderingData.cameraData.cameraType != CameraType.SceneView)
            {
                return;
            }

            renderPass.renderPassEvent = settings.passEvent < RenderPassEvent.AfterRenderingTransparents
                ? RenderPassEvent.AfterRenderingTransparents
                : settings.passEvent;
            renderer.EnqueuePass(renderPass);
        }

        private class CharacterOcclusionPass : ScriptableRenderPass
        {
            private readonly CharacterOcclusionFeature feature;
            private readonly ShaderTagId occludedBodyTag = new ShaderTagId("OccludedBody");

            private class PassData
            {
                public RendererListHandle occludedBodyList;
            }

            public CharacterOcclusionPass(CharacterOcclusionFeature feature)
            {
                this.feature = feature;
                profilingSampler = new ProfilingSampler("CharacterOcclusionSilhouette");
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
                UniversalLightData lightData = frameData.Get<UniversalLightData>();
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

                if (!resourceData.activeColorTexture.IsValid() || !resourceData.activeDepthTexture.IsValid())
                    return;

                int combinedMask = feature.settings.playerLayerMask.value | feature.settings.enemyLayerMask.value;
                if (combinedMask == 0) return;

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(passName, out var passData, profilingSampler))
                {
                    builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);

                    var sortOpaque = cameraData.defaultOpaqueSortFlags;
                    var bodyDs = RenderingUtils.CreateDrawingSettings(occludedBodyTag, renderingData, cameraData, lightData, sortOpaque);
                    var bodyFs = new FilteringSettings(RenderQueueRange.opaque, combinedMask);
                    passData.occludedBodyList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, bodyDs, bodyFs));
                    builder.UseRendererList(passData.occludedBodyList);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext rgContext) =>
                    {
                        rgContext.cmd.DrawRendererList(data.occludedBodyList);
                    });
                }
            }
        }
    }
}
