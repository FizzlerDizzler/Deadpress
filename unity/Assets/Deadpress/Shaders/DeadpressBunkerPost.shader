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
        _InkSplatterIntensity ("Ink Splatter Intensity", Range(0, 1)) = 0.0
        _InkSplatterSeed ("Ink Splatter Seed", Float) = 0.0
        _AmberBurstFlash ("Amber Burst Flash", Range(0, 1)) = 0.0
        _VoidColor ("Void Color", Color) = (0.03137, 0.02745, 0.02745, 1.0)
        _FlashColor ("Flash Color", Color) = (0.75686, 0.07059, 0.12157, 1.0)
        _BloodColor ("Blood Color", Color) = (0.34510, 0.03529, 0.05882, 1.0)
        _InkColor ("Ink Color", Color) = (0.08627, 0.08627, 0.09412, 1.0)
        _AmberColor ("Amber Color", Color) = (0.87843, 0.62353, 0.24314, 1.0)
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
                float _InkSplatterIntensity;
                float _InkSplatterSeed;
                float _AmberBurstFlash;
                float _HasWorldTextOverlay;
                float _HasUiOverlay;
                float _UiOverlayPremultiplied;
                half4 _VoidColor;
                half4 _FlashColor;
                half4 _BloodColor;
                half4 _InkColor;
                half4 _AmberColor;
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

            // Returns (coverage, bloodMix, topRimHighlight) for one deterministic organic woodcut ink blotch
            // with satellite flecks, tapered downward drip streaks, and an overhead key-light wet rim tick.
            float3 EvalInkBlotch(
                float2 uv,
                float aspect,
                float2 baseCenter,
                float2 jitterAmp,
                float baseRadius,
                float threshold,
                float bloodBias,
                float intensity,
                float seed,
                float id)
            {
                float appear = smoothstep(threshold, min(1.0, threshold + 0.28), intensity);
                if (appear <= 0.001)
                {
                    return float3(0.0, 0.0, 0.0);
                }

                float s = id * 13.71 + seed;
                float r0 = Hash12(float2(s + 1.13, id + 0.37));
                float r1 = Hash12(float2(s + 2.71, id + 1.91));
                float r2 = Hash12(float2(s + 4.37, id + 3.17));
                float r3 = Hash12(float2(s + 6.19, id + 5.03));
                float r4 = Hash12(float2(s + 8.53, id + 7.29));

                float2 center = baseCenter + float2((r0 - 0.5) * 2.0 * jitterAmp.x, (r1 - 0.5) * 2.0 * jitterAmp.y);
                float baseR = baseRadius * lerp(0.84, 1.16, r2) * lerp(0.58, 1.06, appear);

                float2 delta = float2((uv.x - center.x) * aspect, uv.y - center.y);
                float distSq = dot(delta, delta);
                float maxR = baseR * 2.85;
                if (distSq > maxR * maxR)
                {
                    return float3(0.0, 0.0, 0.0);
                }

                float dist = sqrt(distSq);
                float safeDist = max(dist, 0.0001);
                float2 dir = delta / safeDist;
                float safeDx = (abs(delta.x) < 0.0001 && abs(delta.y) < 0.0001) ? 0.0001 : delta.x;
                float ang = atan2(delta.y, safeDx);

                float phaseA = r0 * 6.2831853;
                float phaseB = r1 * 6.2831853;
                float phaseC = r3 * 6.2831853;

                // Chunky multi-lobe body + two fused secondary globs.
                float lobe = 1.0
                    + 0.27 * sin(ang * 3.0 + phaseA)
                    + 0.19 * cos(ang * 5.0 - phaseB)
                    + 0.12 * sin(ang * 7.0 + phaseC);
                float mainEdge = baseR * lobe;
                float mainMask = 1.0 - smoothstep(mainEdge * 0.72, mainEdge * 1.12, dist);

                float2 lobeOff1 = float2(cos(phaseA), sin(phaseA)) * (baseR * 0.58);
                float2 lobeOff2 = float2(cos(phaseB + 2.25), sin(phaseB + 2.25)) * (baseR * 0.48);
                float sub1 = 1.0 - smoothstep(baseR * 0.30, baseR * 0.56, length(delta - lobeOff1));
                float sub2 = 1.0 - smoothstep(baseR * 0.24, baseR * 0.48, length(delta - lobeOff2));
                float bodyField = max(mainMask, max(sub1, sub2));

                // Three radially flung satellite flecks.
                float2 f1 = float2(cos(phaseA + 0.92), sin(phaseA + 0.92)) * (baseR * (1.28 + 0.36 * r1));
                float2 f2 = float2(cos(phaseB + 3.08), sin(phaseB + 3.08)) * (baseR * (1.42 + 0.46 * r2));
                float2 f3 = float2(cos(phaseC - 1.68), sin(phaseC - 1.68)) * (baseR * (1.16 + 0.58 * r3));
                float fleck1 = 1.0 - smoothstep(baseR * 0.085, baseR * 0.21, length(delta - f1));
                float fleck2 = 1.0 - smoothstep(baseR * 0.068, baseR * 0.175, length(delta - f2));
                float fleck3 = 1.0 - smoothstep(baseR * 0.052, baseR * 0.14, length(delta - f3));
                float fleckField = max(fleck1, max(fleck2, fleck3));

                // One or two short downward gravity drip streaks ending in a swollen bead.
                float dropY = -delta.y;
                float dripLen1 = baseR * (1.15 + 1.05 * r2);
                float dripX1 = (r3 - 0.5) * baseR * 0.72;
                float tDrip1 = saturate(dropY / max(dripLen1, 0.0001));
                float b1 = (tDrip1 - 0.93) * 7.5;
                float bead1 = exp(-b1 * b1) * 0.58;
                float wDrip1 = baseR * (lerp(0.155, 0.072, tDrip1) + 0.082 * bead1);
                float inY1 = step(0.0, dropY) * (1.0 - smoothstep(dripLen1 * 0.90, dripLen1 * 1.08, dropY));
                float drip1 = inY1 * (1.0 - smoothstep(wDrip1 * 0.52, wDrip1 * 1.15, abs(delta.x - dripX1)));

                float drip2 = 0.0;
                if (r4 > 0.30)
                {
                    float dripLen2 = baseR * (0.85 + 0.72 * r0);
                    float dripX2 = dripX1 + ((r4 > 0.65) ? 1.0 : -1.0) * baseR * 0.44;
                    float tDrip2 = saturate(dropY / max(dripLen2, 0.0001));
                    float b2 = (tDrip2 - 0.92) * 7.5;
                    float bead2 = exp(-b2 * b2) * 0.50;
                    float wDrip2 = baseR * (lerp(0.115, 0.056, tDrip2) + 0.060 * bead2);
                    float inY2 = step(0.0, dropY) * (1.0 - smoothstep(dripLen2 * 0.88, dripLen2 * 1.08, dropY));
                    drip2 = inY2 * (1.0 - smoothstep(wDrip2 * 0.52, wDrip2 * 1.15, abs(delta.x - dripX2)));
                }

                float coverage = saturate(max(bodyField, max(fleckField, max(drip1, drip2))) * appear);
                float bloodMix = saturate(lerp(0.08, 0.86, bloodBias * 0.68 + r4 * 0.32));

                // Faint specular wet rim highlight tick strictly near top key-light edge.
                float2 toLightRaw = float2((0.5 - center.x) * aspect, 1.06 - center.y);
                float toLightLen = max(length(toLightRaw), 0.0001);
                float2 toLight = toLightRaw / toLightLen;
                float lightAlign = saturate(dot(dir, toLight));
                float topFacing = saturate(dir.y);
                float rimBand = smoothstep(0.50, 0.70, bodyField) * (1.0 - smoothstep(0.78, 0.96, bodyField));
                float keyCone = smoothstep(0.24, 0.88, uv.y) * smoothstep(0.52, 0.92, topFacing * 0.58 + lightAlign * 0.42);
                float topRim = saturate(rimBand * keyCone * appear);

                return float3(coverage, bloodMix, topRim);
            }

            void AccumulateInkBlotch(float3 blotch, inout float coverage, inout float bloodMix, inout float topRim)
            {
                if (blotch.x > coverage)
                {
                    float blendT = saturate((blotch.x - coverage) * 4.0 + 0.65);
                    bloodMix = lerp(bloodMix, blotch.y, blendT);
                    coverage = blotch.x;
                }
                topRim = max(topRim, blotch.z);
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
                half3 inkCol = LinearToGammaApprox(saturate(_InkColor.rgb));
                half3 amberCol = LinearToGammaApprox(saturate(_AmberColor.rgb));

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

                // Dynamic press-heat tension rising smoothly from 0.27 toward 0.79 (-7% hold-jam curve).
                float heatT = smoothstep(0.27, 0.79, saturate(_HeatLevel));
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

                // Warm tungsten amber burst on big line-hit combos: brightens outer vignette and edge bloom
                // while remaining capped and dampened over bright newsprint so proof sheets never wash out.
                float amberAmt = saturate(_AmberBurstFlash);
                if (amberAmt > 0.001)
                {
                    float amberOuter = smoothstep(0.26, 1.28, distSq);
                    float amberBloom = saturate(amberAmt * (0.06 + 0.58 * amberOuter));
                    float amberLift = min(0.32, amberBloom * 0.42) * lerp(1.0, 0.30, smoothstep(0.55, 0.88, luma));
                    float amberTint = min(0.28, amberOuter * amberAmt * 0.34) * lerp(1.0, 0.38, smoothstep(0.58, 0.90, luma));
                    col = lerp(col, amberCol, (half)amberTint);
                    col = saturate(col + amberCol * (half)amberLift);
                }

                // Guillotine chop shock flash driven exclusively by BunkerDitherRendererFeature.RedFlash.
                float flashAmt = saturate(_RedFlash);
                float flashEdge = saturate(flashAmt * (0.45 + 0.85 * saturate(distSq * 1.8)));
                col = lerp(col, flashCol, (half)(flashEdge * 0.78));
                col = saturate(col + flashCol * (half)(flashAmt * 0.18));

                // Procedural woodcut screen-space lens ink splatters around outer viewport perimeter.
                // Leaves the central 5x3 Linotype Press proof window clear and composites strictly before
                // both _WorldTextOverlayTex (Layer 30) and _UiOverlayTex (Layer 5).
                float splatAmt = saturate(_InkSplatterIntensity);
                if (splatAmt > 0.001)
                {
                    float2 safeBox = abs(snappedUV - float2(0.5, 0.49)) - float2(0.28, 0.25);
                    float safeDist = length(max(safeBox, 0.0)) + min(max(safeBox.x, safeBox.y), 0.0);
                    float windowClear = smoothstep(0.015, 0.11, safeDist);
                    if (windowClear > 0.001)
                    {
                        float aspect = virtRes.x / virtRes.y;
                        float wrappedSeed = frac(_InkSplatterSeed * 0.38196601) * 89.73;

                        float splatCoverage = 0.0;
                        float splatBlood = 0.0;
                        float splatRim = 0.0;

                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.075, 0.865), float2(0.032, 0.045), 0.068, 0.02, 0.30, splatAmt, wrappedSeed, 0.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.925, 0.135), float2(0.032, 0.045), 0.064, 0.08, 0.62, splatAmt, wrappedSeed, 1.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.915, 0.845), float2(0.035, 0.045), 0.062, 0.16, 0.78, splatAmt, wrappedSeed, 2.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.085, 0.155), float2(0.035, 0.045), 0.060, 0.24, 0.22, splatAmt, wrappedSeed, 3.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.048, 0.505), float2(0.018, 0.095), 0.052, 0.34, 0.50, splatAmt, wrappedSeed, 4.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.952, 0.515), float2(0.018, 0.095), 0.050, 0.44, 0.70, splatAmt, wrappedSeed, 5.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.480, 0.945), float2(0.210, 0.022), 0.046, 0.54, 0.38, splatAmt, wrappedSeed, 6.0), splatCoverage, splatBlood, splatRim);
                        AccumulateInkBlotch(EvalInkBlotch(snappedUV, aspect, float2(0.520, 0.058), float2(0.210, 0.022), 0.045, 0.64, 0.84, splatAmt, wrappedSeed, 7.0), splatCoverage, splatBlood, splatRim);

                        splatCoverage *= windowClear;
                        if (splatCoverage > 0.001)
                        {
                            float splatPresent = smoothstep(0.0, 0.08, splatCoverage);
                            float ditherEdge = splatCoverage + bayer * 0.30;
                            float splatAlpha = max(smoothstep(0.54, 0.76, splatCoverage), smoothstep(0.18, 0.42, ditherEdge) * splatPresent);

                            float bloodShade = saturate(splatBlood + bayer * 0.18 + (1.0 - splatCoverage) * 0.14);
                            half3 blotchCol = lerp(inkCol, bloodCol, (half)smoothstep(0.18, 0.82, bloodShade));

                            float outerRimMask = 1.0 - smoothstep(0.82, 0.95, splatCoverage);
                            float rimStrength = saturate(splatRim * outerRimMask * windowClear * (0.28 + 0.18 * amberAmt));
                            float rimStipple = 0.65 + 0.35 * step(-0.08, bayer);
                            blotchCol = lerp(blotchCol, amberCol, (half)(rimStrength * rimStipple));
                            blotchCol = lerp(blotchCol, flashCol, (half)(flashAmt * 0.20));

                            col = lerp(col, blotchCol, (half)saturate(splatAlpha * 0.96));
                        }
                    }
                }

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
