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
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.045
        _RedFlash ("Red Flash", Range(0, 1)) = 0.0
        _VoidColor ("Void Color", Color) = (0.03137, 0.02745, 0.02745, 1.0)
        _FlashColor ("Flash Color", Color) = (0.75686, 0.07059, 0.12157, 1.0)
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

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _VirtualRes;
                float _DitherStrength;
                float _ColorLevels;
                float _ScanlineStrength;
                float _VignetteStrength;
                float _GrainStrength;
                float _RedFlash;
                half4 _VoidColor;
                half4 _FlashColor;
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

                half4 sampled = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, snappedUV);
                half3 col = LinearToGammaApprox(saturate(sampled.rgb));
                half3 voidCol = LinearToGammaApprox(saturate(_VoidColor.rgb));
                half3 flashCol = LinearToGammaApprox(saturate(_FlashColor.rgb));

                float luma = dot((float3)col, float3(0.299, 0.587, 0.114));

                // 4x4 Bayer ordered dithering weighted heavier in dark-to-mid luminance
                // so tungsten light stipples into #080707.
                float shadowWeight = lerp(1.65, 0.35, smoothstep(0.06, 0.78, luma));
                float levels = max(4.0, _ColorLevels);
                float dither = Bayer4x4((int2)virtCoord) * _DitherStrength * shadowWeight;
                float stepSize = 1.0 / (levels - 1.0);
                half3 dithered = saturate(col + (half)(dither * stepSize * 1.45));
                half3 quantized = floor(dithered * (half)(levels - 1.0) + 0.5h) * (half)stepSize;

                float voidMask = smoothstep(0.0, 0.035, luma + dither * 0.09);
                col = lerp(voidCol, quantized, (half)voidMask);

                // Subtle horizontal CRT / halftone print-line modulation on virtual rows.
                float scanWave = 0.5 + 0.5 * sin(virtCoord.y * 3.14159265);
                float scanMod = 1.0 - _ScanlineStrength * (0.35 + 0.65 * scanWave);
                col *= (half)scanMod;

                // Subtle high-frequency film grain keyed to virtual pixels and 24 fps cadence.
                float frameSeed = floor(_Time.y * 24.0) * 1.37;
                float grain = (Hash12(virtCoord + frameSeed) - 0.5) * _GrainStrength;
                float grainMask = lerp(1.0, 0.45, smoothstep(0.15, 0.9, luma));
                col = saturate(col + (half)(grain * grainMask));

                // Soft elliptical edge vignette anchoring the extreme perimeter into BunkerVoid.
                float2 centered = (snappedUV - 0.5) * float2(1.18, 1.05);
                float distSq = dot(centered, centered);
                float vignette = smoothstep(0.52, 1.38, distSq) * _VignetteStrength;
                col = lerp(col, voidCol, (half)saturate(vignette));

                // Guillotine chop shock flash driven by BunkerDitherRendererFeature.RedFlash.
                float flashAmt = saturate(_RedFlash);
                float flashEdge = saturate(flashAmt * (0.45 + 0.85 * saturate(distSq * 1.8)));
                col = lerp(col, flashCol, (half)(flashEdge * 0.78));
                col = saturate(col + flashCol * (half)(flashAmt * 0.18));

                return half4(GammaToLinearApprox(saturate(col)), 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
