using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Deadpress.Rendering
{
    public sealed class BunkerDitherRendererFeature : ScriptableRendererFeature
    {
        public static float RedFlash { get; set; } = 0f;
        public static float HeatLevel { get; set; } = 0f;
        public static float InkSplatterIntensity { get; set; } = 0f;
        public static float InkSplatterSeed { get; set; } = 0f;
        public static float AmberBurstFlash { get; set; } = 0f;
        public static RenderTexture CrispUiOverlayTexture { get; set; }
        public static RenderTexture CrispWorldTextOverlayTexture { get; set; }
        public static bool CrispUiOverlayPremultiplied { get; set; } = false;
        public static bool EffectEnabled { get; set; } = true;

        [Header("Shader Reference")]
        public Shader postShader;

        [Header("Pass Settings")]
        public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;
        public Vector2 virtualResolution = new Vector2(640f, 360f);
        [Range(0f, 1f)] public float ditherStrength = 0.72f;
        [Range(4f, 64f)] public float colorLevels = 32f;
        [Range(0f, 1f)] public float scanlineStrength = 0.08f;
        [Range(0f, 1.5f)] public float vignetteStrength = 0.28f;
        [Range(0f, 1.5f)] public float maxHeatVignetteStrength = 0.48f;
        [Range(0f, 0.5f)] public float grainStrength = 0.045f;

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

            if (ShouldSkipForUiOverlayTarget(ref renderingData, CrispUiOverlayTexture, CrispWorldTextOverlayTexture))
                return;

            EnsureMaterial();
            if (_material == null || _pass == null)
                return;

            _pass.renderPassEvent = passEvent;
            _pass.Setup(_material);
            renderer.EnqueuePass(_pass);
        }

        private static bool MatchesOverlayTarget(RenderTexture target, RenderTexture uiOverlay, RenderTexture worldTextOverlay)
        {
            if (target == null)
                return false;
            return (uiOverlay != null && ReferenceEquals(target, uiOverlay))
                || (worldTextOverlay != null && ReferenceEquals(target, worldTextOverlay));
        }

        private static bool ShouldSkipForUiOverlayTarget(
            ref RenderingData renderingData,
            RenderTexture uiOverlay,
            RenderTexture worldTextOverlay)
        {
            if (uiOverlay == null && worldTextOverlay == null)
                return false;

            RenderTexture dataTarget = renderingData.cameraData.targetTexture;
            RenderTexture camTarget = renderingData.cameraData.camera != null
                ? renderingData.cameraData.camera.targetTexture
                : null;
            if (MatchesOverlayTarget(dataTarget, uiOverlay, worldTextOverlay)
                || MatchesOverlayTarget(camTarget, uiOverlay, worldTextOverlay))
                return true;

            if (renderingData.cameraData.renderType == CameraRenderType.Overlay)
            {
                if (renderingData.cameraData.camera == null
                    || MatchesOverlayTarget(dataTarget, uiOverlay, worldTextOverlay))
                    return true;
                if (renderingData.cameraData.baseCamera != null
                    && MatchesOverlayTarget(renderingData.cameraData.baseCamera.targetTexture, uiOverlay, worldTextOverlay))
                    return true;
            }

            return false;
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
            private static readonly int MaxHeatVignetteStrengthId = Shader.PropertyToID("_MaxHeatVignetteStrength");
            private static readonly int GrainStrengthId = Shader.PropertyToID("_GrainStrength");
            private static readonly int HeatLevelId = Shader.PropertyToID("_HeatLevel");
            private static readonly int RedFlashId = Shader.PropertyToID("_RedFlash");
            private static readonly int InkSplatterIntensityId = Shader.PropertyToID("_InkSplatterIntensity");
            private static readonly int InkSplatterSeedId = Shader.PropertyToID("_InkSplatterSeed");
            private static readonly int AmberBurstFlashId = Shader.PropertyToID("_AmberBurstFlash");
            private static readonly int VoidColorId = Shader.PropertyToID("_VoidColor");
            private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
            private static readonly int BloodColorId = Shader.PropertyToID("_BloodColor");
            private static readonly int InkColorId = Shader.PropertyToID("_InkColor");
            private static readonly int AmberColorId = Shader.PropertyToID("_AmberColor");
            private static readonly int WorldTextOverlayTexId = Shader.PropertyToID("_WorldTextOverlayTex");
            private static readonly int HasWorldTextOverlayId = Shader.PropertyToID("_HasWorldTextOverlay");
            private static readonly int UiOverlayTexId = Shader.PropertyToID("_UiOverlayTex");
            private static readonly int HasUiOverlayId = Shader.PropertyToID("_HasUiOverlay");
            private static readonly int UiOverlayPremultipliedId = Shader.PropertyToID("_UiOverlayPremultiplied");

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

                RenderTexture uiOverlay = CrispUiOverlayTexture;
                RenderTexture worldTextOverlay = CrispWorldTextOverlayTexture;
                if (ShouldSkipForUiOverlayTarget(ref renderingData, uiOverlay, worldTextOverlay))
                    return;

                bool hasUiOverlay = uiOverlay != null && uiOverlay.IsCreated();
                bool hasWorldTextOverlay = worldTextOverlay != null && worldTextOverlay.IsCreated();

                RTHandle source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (source == null)
                    return;

                float resX = Mathf.Max(64f, _feature.virtualResolution.x);
                float resY = Mathf.Max(64f, _feature.virtualResolution.y);
                float baseVignette = Mathf.Max(0f, _feature.vignetteStrength);
                float maxHeatVignette = Mathf.Max(baseVignette, _feature.maxHeatVignetteStrength);

                _material.SetVector(VirtualResId, new Vector4(resX, resY, 1f / resX, 1f / resY));
                _material.SetFloat(DitherStrengthId, _feature.ditherStrength);
                _material.SetFloat(ColorLevelsId, Mathf.Max(4f, _feature.colorLevels));
                _material.SetFloat(ScanlineStrengthId, _feature.scanlineStrength);
                _material.SetFloat(VignetteStrengthId, baseVignette);
                _material.SetFloat(MaxHeatVignetteStrengthId, maxHeatVignette);
                _material.SetFloat(GrainStrengthId, _feature.grainStrength);
                _material.SetFloat(HeatLevelId, Mathf.Clamp01(HeatLevel));
                _material.SetFloat(RedFlashId, Mathf.Clamp01(RedFlash));
                _material.SetFloat(InkSplatterIntensityId, Mathf.Clamp01(InkSplatterIntensity));
                _material.SetFloat(InkSplatterSeedId, InkSplatterSeed);
                _material.SetFloat(AmberBurstFlashId, Mathf.Clamp01(AmberBurstFlash));
                _material.SetColor(VoidColorId, DeadpressPalette.BunkerVoid);
                _material.SetColor(FlashColorId, DeadpressPalette.CensorRed);
                _material.SetColor(BloodColorId, DeadpressPalette.BloodInk);
                _material.SetColor(InkColorId, DeadpressPalette.CharcoalIron);
                _material.SetColor(AmberColorId, DeadpressPalette.TungstenAmber);
                _material.SetTexture(WorldTextOverlayTexId, hasWorldTextOverlay ? (Texture)worldTextOverlay : Texture2D.blackTexture);
                _material.SetFloat(HasWorldTextOverlayId, hasWorldTextOverlay ? 1f : 0f);
                _material.SetTexture(UiOverlayTexId, hasUiOverlay ? (Texture)uiOverlay : Texture2D.blackTexture);
                _material.SetFloat(HasUiOverlayId, hasUiOverlay ? 1f : 0f);
                _material.SetFloat(UiOverlayPremultipliedId, CrispUiOverlayPremultiplied ? 1f : 0f);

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
