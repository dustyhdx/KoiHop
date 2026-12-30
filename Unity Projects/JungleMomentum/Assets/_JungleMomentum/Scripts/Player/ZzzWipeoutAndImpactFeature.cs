using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace JungleMomentum.Player
{
    /// <summary>
    /// Shared lightweight state driving the Unity 6 URP Render Graph ZZZ Wipeout Backdrop
    /// and 1-2 frame Peak Monochrome Impact Flash. Zero allocation, zero overhead when inactive.
    /// </summary>
    public static class ZzzWipeoutRenderState
    {
        public static float WipeoutWeight;
        public static float ImpactFlashWeight;
        public static float ImpactInvert;
        public static Color AccentColor = new Color(1.0f, 0.82f, 0.0f, 1.0f);

        public static bool IsActive => WipeoutWeight > 0.001f || ImpactFlashWeight > 0.001f;

        public static void Reset()
        {
            WipeoutWeight = 0f;
            ImpactFlashWeight = 0f;
            ImpactInvert = 0f;
        }
    }

    /// <summary>
    /// Unity 6 URP Render Graph ScriptableRendererFeature registered on PC_Renderer.asset.
    /// Runs ONLY on the Game Base Camera when Wipeout freeze or a 1-2 frame Peak Impact Flash is active:
    /// - Desaturates + comic-halftones the background behind the Wipeout graphic overlay & foreground Poiyomi character.
    /// - Renders optional 1-2 frame high-contrast monochrome/radial-focus impact frames on peak moments.
    /// </summary>
    public class ZzzWipeoutAndImpactFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material effectMaterial;
        [SerializeField] private RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        private ZzzWipeoutAndImpactPass _pass;

        public void SetMaterial(Material mat)
        {
            effectMaterial = mat;
        }

        public override void Create()
        {
            _pass = new ZzzWipeoutAndImpactPass
            {
                renderPassEvent = injectionPoint
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!ZzzWipeoutRenderState.IsActive) return;

            var camData = renderingData.cameraData;
            if (camData.cameraType != CameraType.Game || camData.renderType != CameraRenderType.Base)
                return;

            if (effectMaterial == null) return;

            _pass.Setup(effectMaterial);
            renderer.EnqueuePass(_pass);
        }

        private sealed class ZzzWipeoutAndImpactPass : ScriptableRenderPass
        {
            private static readonly int WipeoutWeightId = Shader.PropertyToID("_WipeoutWeight");
            private static readonly int ImpactWeightId = Shader.PropertyToID("_ImpactWeight");
            private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
            private static readonly int ImpactInvertId = Shader.PropertyToID("_ImpactInvert");

            private Material _mat;

            public void Setup(Material mat)
            {
                _mat = mat;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_mat == null || !ZzzWipeoutRenderState.IsActive) return;

                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer) return;

                TextureHandle source = resourceData.activeColorTexture;
                if (!source.IsValid()) return;

                _mat.SetFloat(WipeoutWeightId, Mathf.Clamp01(ZzzWipeoutRenderState.WipeoutWeight));
                _mat.SetFloat(ImpactWeightId, Mathf.Clamp01(ZzzWipeoutRenderState.ImpactFlashWeight));
                _mat.SetColor(AccentColorId, ZzzWipeoutRenderState.AccentColor);
                _mat.SetFloat(ImpactInvertId, Mathf.Clamp01(ZzzWipeoutRenderState.ImpactInvert));

                TextureDesc desc = source.GetDescriptor(renderGraph);
                desc.depthBufferBits = 0;
                desc.clearBuffer = false;
                desc.name = "_ZzzWipeoutImpactTemp";

                TextureHandle destination = renderGraph.CreateTexture(desc);
                var blitParams = new RenderGraphUtils.BlitMaterialParameters(source, destination, _mat, 0);
                renderGraph.AddBlitPass(blitParams, "ZzzWipeoutAndImpactPass");

                resourceData.cameraColor = destination;
            }
        }
    }
}
