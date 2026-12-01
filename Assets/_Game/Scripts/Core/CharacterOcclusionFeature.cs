using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Survival2D.Core
{
    /// <summary>
    /// URP ScriptableRendererFeature that renders characters (Player and Enemies) cleanly when occluded
    /// behind buildings, roofs, walls, cars, or trees:
    /// 1. Marks occluded character pixels via Stencil (Bit 1) using visible character Stencil (Bit 0) to eliminate self-occlusion.
    /// 2. Resets depth buffer strictly on occluded pixels so characters preserve full self-depth sorting.
    /// 3. Draws the preserved character body ("OccludedBody" pass) with full textures and cel shading.
    /// 4. Draws a crisp colored cartoon border strictly outside the occluded silhouette.
    /// </summary>
    public class CharacterOcclusionFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingOpaques;

            [Header("Layer Filtering")]
            public LayerMask playerLayerMask = 1 << 6;
            public LayerMask enemyLayerMask = 1 << 8;

            [Header("Border Appearance")]
            public Color playerBorderColor = new Color(0.0f, 0.92f, 1.0f, 1.0f);
            public Color enemyBorderColor = new Color(1.0f, 0.22f, 0.26f, 1.0f);

            [Range(0.005f, 0.12f)]
            public float borderWidth = 0.036f;

            [Header("Helper Shader")]
            public Shader occlusionHelperShader;
        }

        public Settings settings = new Settings();

        private CharacterOcclusionPass renderPass;
        private Material helperMat;
        private Material playerBorderMat;
        private Material enemyBorderMat;

        private static readonly int BorderColorId = Shader.PropertyToID("_BorderColor");
        private static readonly int BorderWidthId = Shader.PropertyToID("_BorderWidth");

        public override void Create()
        {
            if (settings.occlusionHelperShader == null)
            {
                settings.occlusionHelperShader = Shader.Find("Survival2D/CharacterOcclusionSilhouetteURP");
            }

            EnsureMaterials();
            renderPass = new CharacterOcclusionPass(this);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(helperMat);
            CoreUtils.Destroy(playerBorderMat);
            CoreUtils.Destroy(enemyBorderMat);
            helperMat = null;
            playerBorderMat = null;
            enemyBorderMat = null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (renderingData.cameraData.isPreviewCamera) return;
            if (renderingData.cameraData.cameraType != CameraType.Game &&
                renderingData.cameraData.cameraType != CameraType.SceneView)
            {
                return;
            }

            if (!EnsureMaterials()) return;

            SyncMaterialProperties();
            renderPass.renderPassEvent = settings.passEvent;
            renderer.EnqueuePass(renderPass);
        }

        private bool EnsureMaterials()
        {
            if (settings.occlusionHelperShader == null)
            {
                settings.occlusionHelperShader = Shader.Find("Survival2D/CharacterOcclusionSilhouetteURP");
            }

            if (settings.occlusionHelperShader == null) return false;

            if (helperMat == null) helperMat = CoreUtils.CreateEngineMaterial(settings.occlusionHelperShader);
            if (playerBorderMat == null) playerBorderMat = CoreUtils.CreateEngineMaterial(settings.occlusionHelperShader);
            if (enemyBorderMat == null) enemyBorderMat = CoreUtils.CreateEngineMaterial(settings.occlusionHelperShader);

            return helperMat != null && playerBorderMat != null && enemyBorderMat != null;
        }

        private void SyncMaterialProperties()
        {
            playerBorderMat.SetColor(BorderColorId, settings.playerBorderColor);
            playerBorderMat.SetFloat(BorderWidthId, settings.borderWidth);

            enemyBorderMat.SetColor(BorderColorId, settings.enemyBorderColor);
            enemyBorderMat.SetFloat(BorderWidthId, settings.borderWidth);
        }

        private class CharacterOcclusionPass : ScriptableRenderPass
        {
            private readonly CharacterOcclusionFeature feature;
            private readonly List<ShaderTagId> forwardShaderTags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"),
                new ShaderTagId("UniversalForwardOnly"),
                new ShaderTagId("SRPDefaultUnlit")
            };
            private readonly ShaderTagId occludedBodyTag = new ShaderTagId("OccludedBody");

            private class PassData
            {
                public RendererListHandle markOccludedList;
                public RendererListHandle occludedBodyList;
                public RendererListHandle playerBorderList;
                public RendererListHandle enemyBorderList;
                public Material helperMat;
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
                    passData.helperMat = feature.helperMat;

                    builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.ReadWrite);

                    var sortOpaque = cameraData.defaultOpaqueSortFlags;

                    // 1. Mark occluded pixels where visible Stencil Bit 0 == 0 and depth fails (ZTest Greater)
                    var markDs = RenderingUtils.CreateDrawingSettings(forwardShaderTags, renderingData, cameraData, lightData, sortOpaque);
                    markDs.overrideMaterial = feature.helperMat;
                    markDs.overrideMaterialPassIndex = 0; // MarkOccluded
                    var markFs = new FilteringSettings(RenderQueueRange.opaque, combinedMask);
                    passData.markOccludedList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, markDs, markFs));
                    builder.UseRendererList(passData.markOccludedList);

                    // 2. Occluded body pass using each character's own toon material's "OccludedBody" pass
                    var bodyDs = RenderingUtils.CreateDrawingSettings(occludedBodyTag, renderingData, cameraData, lightData, sortOpaque);
                    var bodyFs = new FilteringSettings(RenderQueueRange.opaque, combinedMask);
                    passData.occludedBodyList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, bodyDs, bodyFs));
                    builder.UseRendererList(passData.occludedBodyList);

                    // 3. Player outer border
                    var playerBorderDs = RenderingUtils.CreateDrawingSettings(forwardShaderTags, renderingData, cameraData, lightData, sortOpaque);
                    playerBorderDs.overrideMaterial = feature.playerBorderMat;
                    playerBorderDs.overrideMaterialPassIndex = 2; // OccludedBorder
                    var playerFs = new FilteringSettings(RenderQueueRange.opaque, feature.settings.playerLayerMask);
                    passData.playerBorderList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, playerBorderDs, playerFs));
                    builder.UseRendererList(passData.playerBorderList);

                    // 4. Enemy outer border
                    var enemyBorderDs = RenderingUtils.CreateDrawingSettings(forwardShaderTags, renderingData, cameraData, lightData, sortOpaque);
                    enemyBorderDs.overrideMaterial = feature.enemyBorderMat;
                    enemyBorderDs.overrideMaterialPassIndex = 2; // OccludedBorder
                    var enemyFs = new FilteringSettings(RenderQueueRange.opaque, feature.settings.enemyLayerMask);
                    passData.enemyBorderList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, enemyBorderDs, enemyFs));
                    builder.UseRendererList(passData.enemyBorderList);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext rgContext) =>
                    {
                        var cmd = rgContext.cmd;

                        // Step A: Mark occluded silhouette into Stencil Bit 1 (value 2)
                        cmd.DrawRendererList(data.markOccludedList);

                        // Step B: Reset depth buffer to Far ONLY where Stencil Bit 1 == 2
                        cmd.DrawProcedural(Matrix4x4.identity, data.helperMat, 1, MeshTopology.Triangles, 3);

                        // Step C: Render preserved character bodies with clean ZTest LEqual + ZWrite On
                        cmd.DrawRendererList(data.occludedBodyList);

                        // Step D: Render clean outer cartoon borders strictly outside (Stencil Bits 0 & 1 == 0)
                        cmd.DrawRendererList(data.playerBorderList);
                        cmd.DrawRendererList(data.enemyBorderList);
                    });
                }
            }
        }
    }
}
