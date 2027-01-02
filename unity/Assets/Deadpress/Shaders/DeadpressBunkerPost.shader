Shader "Deadpress/BunkerPost"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _VirtualRes ("Virtual Resolution", Vector) = (640, 360, 0, 0)
        _DitherStrength ("Dither Strength", Range(0, 1)) = 0.72
        _ColorLevels ("Color Levels", Range(4, 64)) = 32
        _ScanlineStrength ("Scanline Strength", Range(0, 1)) = 0.08
        _VignetteStrength ("Vignette Strength", Range(0, 1.5)) = 0.28
        _MaxHeatVignetteStrength ("Max Heat Vignette Strength", Range(0, 1.5)) = 0.48
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.045
        _HeatLevel ("Heat Level", Range(0, 1)) = 0.0
        _RedFlash ("Red Flash", Range(0, 1)) = 0.0
        _VoidColor ("Void Color", Color) = (0.03137, 0.02745, 0.02745, 1.0)
        _FlashColor ("Flash Color", Color) = (0.75686, 0.07059, 0.12157, 1.0)
        _BloodColor ("Blood Color", Color) = (0.34510, 0.03529, 0.05882, 1.0)
        _WorldTextOverlayTex ("World Text Overlay", 2D) = "black" {}
        _HasWorldTextOverlay ("Has World Text Overlay", Float) = 0.0
        _UiOverlayTex ("UI Overlay", 2D) = "black" {}
        _HasUiOverlay ("Has UI Overlay", Float) = 0.0
        _UiOverlayPremultiplied ("UI Overlay Premultiplied", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "DeadpressBunkerPostPass"
            Blend One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_WorldTextOverlayTex);
            SAMPLER(sampler_WorldTextOverlayTex);
            TEXTURE2D(_UiOverlayTex);
            SAMPLER(sampler_UiOverlayTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _VirtualRes;
                float _DitherStrength;
                float _ColorLevels;
                float _ScanlineStrength;
                float _VignetteStrength;
                float _MaxHeatVignetteStrength;
                float _GrainStrength;
                float _HeatLevel;
                float _RedFlash;
                float _HasWorldTextOverlay;
                float _HasUiOverlay;
                float _UiOverlayPremultiplied;
                half4 _VoidColor;
                half4 _FlashColor;
                half4 _BloodColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            half3 LinearToGammaApprox(half3 c)
            {
                return pow(max(c, 0.0h), (half)(1.0 / 2.2));
            }

            half3 GammaToLinearApprox(half3 c)
            {
                return pow(max(c, 0.0h), (half)2.2);
            }

            float Bayer4x4(int2 pixelPos)
            {
                float x = (float)((uint)pixelPos.x & 3u);
                float y = (float)((uint)pixelPos.y & 3u);

                float4 colMask = saturate(1.0 - abs(float4(0.0, 1.0, 2.0, 3.0) - x));
                float4 rowMask = saturate(1.0 - abs(float4(0.0, 1.0, 2.0, 3.0) - y));
                float4 row = float4( 0.0,  8.0,  2.0, 10.0) * rowMask.x
                           + float4(12.0,  4.0, 14.0,  6.0) * rowMask.y
                           + float4( 3.0, 11.0,  1.0,  9.0) * rowMask.z
                           + float4(15.0,  7.0, 13.0,  5.0) * rowMask.w;
                return dot(row, colMask) / 16.0 - 0.5;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half3 BlendCrispOverlay(half3 baseCol, half4 overlaySample, half levels, half stepSize, half3 flashCol, float flashAmt, float premultiplied)
            {
                half alpha = saturate(overlaySample.a);
                if (alpha <= 0.001h)
                {
                    return baseCol;
                }

                half3 overlayLinear = saturate(overlaySample.rgb);
                if (premultiplied > 0.5)
                {
                    overlayLinear = saturate(overlayLinear / max(alpha, 0.001h));
                }
                half3 overlayGamma = LinearToGammaApprox(overlayLinear);
                half3 overlayQuantized = floor(saturate(overlayGamma) * (levels - 1.0h) + 0.5h) * stepSize;
                half3 overlayFinal = lerp(overlayGamma, overlayQuantized, 0.45h);
                overlayFinal = lerp(overlayFinal, flashCol, (half)(flashAmt * 0.22));
                overlayFinal = saturate(overlayFinal + flashCol * (half)(flashAmt * 0.08));
                return lerp(baseCol, overlayFinal, alpha);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 virtRes = max(_VirtualRes.xy, float2(64.0, 36.0));
                float2 virtCoord = floor(input.uv * virtRes);
                float2 snappedUV = (virtCoord + 0.5) / virtRes;
                float2 texel = 1.0 / virtRes;
                float2 halfTexel = 0.5 * texel;

                half4 sampled = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, snappedUV);
                half3 col = LinearToGammaApprox(saturate(sampled.rgb));
                half3 voidCol = LinearToGammaApprox(saturate(_VoidColor.rgb));
                half3 flashCol = LinearToGammaApprox(saturate(_FlashColor.rgb));
                half3 bloodCol = LinearToGammaApprox(saturate(_BloodColor.rgb));

                // Cheap 2-tap neighbor contrast check on the 640x360 grid to keep bright
                // AgedNewsprint/LampHot edges (price tags, decree slips, proof plates) sharp.
                float2 rightUV = clamp(snappedUV + float2(texel.x, 0.0), halfTexel, 1.0 - halfTexel);
                float2 upUV = clamp(snappedUV + float2(0.0, texel.y), halfTexel, 1.0 - halfTexel);
                half3 colRight = LinearToGammaApprox(saturate(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rightUV).rgb));
                half3 colUp = LinearToGammaApprox(saturate(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, upUV).rgb));

                float luma = dot((float3)col, float3(0.299, 0.587, 0.114));
                float lumaRight = dot((float3)colRight, float3(0.299, 0.587, 0.114));
                float lumaUp = dot((float3)colUp, float3(0.299, 0.587, 0.114));
                float edgeContrast = max(abs(luma - lumaRight), abs(luma - lumaUp));
                float peakLuma = max(luma, max(lumaRight, lumaUp));
                float brightMask = smoothstep(0.42, 0.72, peakLuma);
                float legibilityProtect = saturate(smoothstep(0.09, 0.28, edgeContrast) * brightMask);
                float brightFaceProtect = smoothstep(0.68, 0.88, luma) * 0.35;
                float textProtect = max(legibilityProtect, brightFaceProtect);

                // Elliptical distance shared by shadow heat stippling, vignette, and chop shock.
                float2 centered = (snappedUV - 0.5) * float2(1.18, 1.05);
                float distSq = dot(centered, centered);
                float outerEdge = smoothstep(0.32, 1.32, distSq);

                // Dynamic press-heat tension rising smoothly from 0.34 toward 0.86.
                float heatT = smoothstep(0.34, 0.86, saturate(_HeatLevel));
                float pulseFreq = lerp(1.8, 3.8, heatT);
                float heatPulse = 0.5 + 0.5 * sin(_Time.y * pulseFreq);

                // 4x4 Bayer ordered dithering weighted heavier in dark-to-mid luminance
                // so tungsten light stipples into BunkerVoid (warmed toward BloodInk at high heat).
                float bayer = Bayer4x4((int2)virtCoord);
                float shadowWeight = lerp(1.65, 0.35, smoothstep(0.06, 0.78, luma));
                float levels = max(4.0, _ColorLevels);
                float dither = bayer * _DitherStrength * shadowWeight;
                float stepSize = 1.0 / (levels - 1.0);
                half3 dithered = saturate(col + (half)(dither * stepSize * 1.45));
                half3 quantized = floor(dithered * (half)(levels - 1.0) + 0.5h) * (half)stepSize;

                float shadowHeatMix = saturate(heatT * (0.28 + 0.42 * outerEdge) * lerp(0.85, 1.15, heatPulse));
                half3 shadowAnchor = lerp(voidCol, bloodCol, (half)shadowHeatMix);
                float voidMask = smoothstep(0.0, 0.035, luma + dither * 0.09);
                col = lerp(shadowAnchor, quantized, (half)voidMask);

                // Subtle horizontal CRT / halftone print-line modulation, dampened on bright text edges.
                float effScanlineStrength = _ScanlineStrength * lerp(1.0, 0.15, textProtect);
                float scanWave = 0.5 + 0.5 * sin(virtCoord.y * 3.14159265);
                float scanMod = 1.0 - effScanlineStrength * (0.35 + 0.65 * scanWave);
                col *= (half)scanMod;

                // Subtle high-frequency film grain keyed to virtual pixels and 24 fps cadence,
                // dampened on bright high-contrast newsprint and lamp-hot edges.
                float effGrainStrength = _GrainStrength * lerp(1.0, 0.10, textProtect);
                float frameSeed = floor(_Time.y * 24.0) * 1.37;
                float grain = (Hash12(virtCoord + frameSeed) - 0.5) * effGrainStrength;
                float grainMask = lerp(1.0, 0.45, smoothstep(0.15, 0.9, luma));
                col = saturate(col + (half)(grain * grainMask));

                // Soft elliptical edge vignette creeping from _VignetteStrength to _MaxHeatVignetteStrength
                // with subtle breathing pulse and Bayer-stippled BloodInk/CensorRed outer tension.
                float targetMaxVignette = max(_VignetteStrength, _MaxHeatVignetteStrength);
                float effectiveVignette = lerp(_VignetteStrength, targetMaxVignette, heatT) + heatT * (heatPulse - 0.5) * 0.05;
                float vignette = smoothstep(0.52, 1.38, distSq) * effectiveVignette;
                half3 vignetteAnchor = lerp(voidCol, bloodCol, (half)(heatT * lerp(0.32, 0.52, heatPulse)));
                col = lerp(col, vignetteAnchor, (half)saturate(vignette));

                float stippleMask = saturate(outerEdge * 1.15 + bayer * 0.55);
                float bloodTension = saturate(stippleMask * heatT * lerp(0.34, 0.56, heatPulse));
                float censorRim = saturate(smoothstep(0.62, 1.38, distSq) * heatT * (0.14 + 0.16 * heatPulse) * saturate(0.65 + bayer * 0.7));
                col = lerp(col, bloodCol, (half)(bloodTension * 0.35));
                col = lerp(col, flashCol, (half)(censorRim * 0.42));

                // Guillotine chop shock flash driven exclusively by BunkerDitherRendererFeature.RedFlash.
                float flashAmt = saturate(_RedFlash);
                float flashEdge = saturate(flashAmt * (0.45 + 0.85 * saturate(distSq * 1.8)));
                col = lerp(col, flashCol, (half)(flashEdge * 0.78));
                col = saturate(col + flashCol * (half)(flashAmt * 0.18));

                // Crisp native-resolution world-space text overlay composite (no 640x360 snap, scanlines, grain, or dither).
                if (_HasWorldTextOverlay > 0.5)
                {
                    half4 worldTextSample = SAMPLE_TEXTURE2D_LOD(_WorldTextOverlayTex, sampler_WorldTextOverlayTex, input.uv, 0.0);
                    col = BlendCrispOverlay(col, worldTextSample, (half)levels, (half)stepSize, flashCol, flashAmt, _UiOverlayPremultiplied);
                }

                // Crisp native-resolution UI overlay composite (no 640x360 snap, scanlines, grain, or dither).
                if (_HasUiOverlay > 0.5)
                {
                    half4 uiSample = SAMPLE_TEXTURE2D_LOD(_UiOverlayTex, sampler_UiOverlayTex, input.uv, 0.0);
                    col = BlendCrispOverlay(col, uiSample, (half)levels, (half)stepSize, flashCol, flashAmt, _UiOverlayPremultiplied);
                }

                return half4(GammaToLinearApprox(saturate(col)), 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
