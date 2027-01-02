using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Deadpress.Rendering
{
    public sealed class BunkerDitherRendererFeature : ScriptableRendererFeature
    {
        public static float RedFlash { get; set; } = 0f;
        public static bool EffectEnabled { get; set; } = true;

        [Header("Shader Reference")]
        public Shader postShader;

        [Header("Pass Settings")]
        public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;
        public Vector2 virtualResolution = new Vector2(640f, 360f);
        [Range(0f, 1f)] public float ditherStrength = 0.72f;
        [Range(4f, 64f)] public float colorLevels = 32f;
        [Range(0f, 1f)] public float scanlineStrength = 0.08f;
        [Range(0f, 1.5f)] public float vignetteStrength = 0.58f;
        [Range(0f, 0.5f)] public float grainStrength = 0.055f;

        private Material _material;
        private BunkerDitherPass _pass;

        public override void Create()
        {
            EnsureMaterial();
            _pass = new BunkerDitherPass(this)
            {
                renderPassEvent = passEvent
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!EffectEnabled)
                return;

            if (renderingData.cameraData.isPreviewCamera || renderingData.cameraData.isSceneViewCamera)
                return;

            EnsureMaterial();
            if (_material == null || _pass == null)
                return;

            _pass.renderPassEvent = passEvent;
            _pass.Setup(_material);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (_material != null)
            {
                CoreUtils.Destroy(_material);
                _material = null;
            }
        }

        private void EnsureMaterial()
        {
            if (_material != null)
                return;

            Shader shader = postShader != null ? postShader : Shader.Find("Deadpress/BunkerPost");
            if (shader == null || !shader.isSupported)
                return;

            _material = CoreUtils.CreateEngineMaterial(shader);
        }

        private sealed class BunkerDitherPass : ScriptableRenderPass
        {
            private const string ProfilerTag = "Deadpress Bunker Dither Post";

            private static readonly int TempColorId = Shader.PropertyToID("_DeadpressBunkerTemp");
            private static readonly int VirtualResId = Shader.PropertyToID("_VirtualRes");
            private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
            private static readonly int ColorLevelsId = Shader.PropertyToID("_ColorLevels");
            private static readonly int ScanlineStrengthId = Shader.PropertyToID("_ScanlineStrength");
            private static readonly int VignetteStrengthId = Shader.PropertyToID("_VignetteStrength");
            private static readonly int GrainStrengthId = Shader.PropertyToID("_GrainStrength");
            private static readonly int RedFlashId = Shader.PropertyToID("_RedFlash");
            private static readonly int VoidColorId = Shader.PropertyToID("_VoidColor");
            private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

            private readonly BunkerDitherRendererFeature _feature;
            private Material _material;

            public BunkerDitherPass(BunkerDitherRendererFeature feature)
            {
                _feature = feature;
            }

            public void Setup(Material material)
            {
                _material = material;
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (!EffectEnabled || _material == null)
                    return;

                if (renderingData.cameraData.isPreviewCamera || renderingData.cameraData.isSceneViewCamera)
                    return;

                RTHandle source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (source == null)
                    return;

                float resX = Mathf.Max(64f, _feature.virtualResolution.x);
                float resY = Mathf.Max(64f, _feature.virtualResolution.y);

                _material.SetVector(VirtualResId, new Vector4(resX, resY, 1f / resX, 1f / resY));
                _material.SetFloat(DitherStrengthId, _feature.ditherStrength);
                _material.SetFloat(ColorLevelsId, Mathf.Max(4f, _feature.colorLevels));
                _material.SetFloat(ScanlineStrengthId, _feature.scanlineStrength);
                _material.SetFloat(VignetteStrengthId, _feature.vignetteStrength);
                _material.SetFloat(GrainStrengthId, _feature.grainStrength);
                _material.SetFloat(RedFlashId, Mathf.Clamp01(RedFlash));
                _material.SetColor(VoidColorId, DeadpressPalette.BunkerVoid);
                _material.SetColor(FlashColorId, DeadpressPalette.CensorRed);

                RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;

                CommandBuffer cmd = CommandBufferPool.Get(ProfilerTag);
                cmd.GetTemporaryRT(TempColorId, descriptor, FilterMode.Point);
                cmd.Blit(source, TempColorId, _material, 0);
                cmd.Blit(TempColorId, source);
                cmd.ReleaseTemporaryRT(TempColorId);

                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
