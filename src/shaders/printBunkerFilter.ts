import { Filter, GlProgram, UniformGroup } from 'pixi.js';
import type { AccessibilitySettings } from '../contracts';

const VERTEX_SHADER = `
in vec2 aPosition;
out vec2 vTextureCoord;
out vec2 vScreenUv;

uniform vec4 uInputSize;
uniform vec4 uOutputFrame;
uniform vec4 uOutputTexture;

vec4 filterVertexPosition(void) {
  vec2 position = aPosition * uOutputFrame.zw + uOutputFrame.xy;
  position.x = position.x * (2.0 / uOutputTexture.x) - 1.0;
  position.y = position.y * (2.0 * uOutputTexture.z / uOutputTexture.y) - uOutputTexture.z;
  return vec4(position, 0.0, 1.0);
}

vec2 filterTextureCoord(void) {
  return aPosition * (uOutputFrame.zw * uInputSize.zw);
}

void main(void) {
  gl_Position = filterVertexPosition();
  vTextureCoord = filterTextureCoord();
  vScreenUv = aPosition;
}
`;

const FRAGMENT_SHADER = `
in vec2 vTextureCoord;
in vec2 vScreenUv;
out vec4 finalColor;

uniform sampler2D uTexture;
uniform float uTime;
uniform float uHalftone;
uniform float uDither;
uniform float uSpotlight;
uniform float uRedFlash;
uniform float uReducedFlashing;

// 4x4 Bayer ordered dither threshold matrix normalized to [0..1]
float bayer4x4(vec2 pos) {
  int x = int(mod(pos.x, 4.0));
  int y = int(mod(pos.y, 4.0));
  int index = x + y * 4;
  float m = 0.0;
  if (index == 0) m = 0.0;
  else if (index == 1) m = 8.0;
  else if (index == 2) m = 2.0;
  else if (index == 3) m = 10.0;
  else if (index == 4) m = 12.0;
  else if (index == 5) m = 4.0;
  else if (index == 6) m = 14.0;
  else if (index == 7) m = 6.0;
  else if (index == 8) m = 3.0;
  else if (index == 9) m = 11.0;
  else if (index == 10) m = 1.0;
  else if (index == 11) m = 9.0;
  else if (index == 12) m = 15.0;
  else if (index == 13) m = 7.0;
  else if (index == 14) m = 13.0;
  else if (index == 15) m = 5.0;
  return (m + 0.5) / 16.0;
}

float hash21(vec2 p) {
  p = fract(p * vec2(123.34, 456.21));
  p += dot(p, p + 45.32);
  return fract(p.x * p.y);
}

void main(void) {
  vec4 src = texture(uTexture, vTextureCoord);
  vec3 col = src.rgb;

  // Un-premultiply before color grading
  if (src.a > 0.0) {
    col /= src.a;
  }

  // 0. Molten Lead Pot warm key light + Linotype workspace falling hard to true black
  if (uSpotlight > 0.5) {
    float furnacePulse = (uReducedFlashing > 0.5) ? 0.0 : sin(uTime * 3.1) * 0.024 + sin(uTime * 7.4) * 0.01;
    // Left-flank Molten Lead Pot acting as the single warm orange-amber light source
    float dPot = length((vScreenUv - vec2(0.19, 0.42)) * vec2(1.25, 1.38));
    float potPool = clamp((1.0 - smoothstep(0.16, 0.62, dPot)) * (0.98 + furnacePulse), 0.0, 1.0);
    // Main Linotype matrix / Quota register workspace pool fed by furnace spill
    float dPress = length((vScreenUv - vec2(0.50, 0.40)) * vec2(0.92, 1.24));
    float pressPool = 1.0 - smoothstep(0.30, 0.68, dPress);
    // Operator keyboard & weathered hands spill
    float dHands = length((vScreenUv - vec2(0.50, 0.80)) * vec2(0.96, 1.85));
    float handsPool = (1.0 - smoothstep(0.24, 0.60, dHands)) * 0.94;
    float light = clamp(max(max(pressPool, handsPool), potPool * 0.96), 0.0, 1.0);
    // Keep top outer corners pitch-black while lighting giant Quota Register & center Editor toast
    float topCenterMask = 1.0 - smoothstep(0.24, 0.42, abs(vScreenUv.x - 0.5));
    float topFade = smoothstep(0.01, 0.055, vScreenUv.y);
    light *= mix(mix(0.22, 0.96, topCenterMask), 1.0, topFade);
    float potTintWeight = clamp(potPool * (1.0 - smoothstep(0.18, 0.68, vScreenUv.x)), 0.0, 1.0);
    vec3 warmTint = mix(vec3(0.92, 0.84, 0.78), vec3(1.10, 0.99, 0.86), light);
    warmTint = mix(warmTint, vec3(1.16, 0.96, 0.78), potTintWeight * 0.55);
    col = col * warmTint * pow(light, 1.02);
    col *= smoothstep(0.008, 0.055, light);
  }

  // 1. Ordered Bayer dither (chunky 2x2 chiaroscuro on Wall 1, gentle 1x1 on Walls 2-4)
  if (uDither > 0.5) {
    if (uSpotlight > 0.5) {
      vec2 chunky = floor(gl_FragCoord.xy * 0.5);
      float threshold = (bayer4x4(chunky) - 0.5) * 0.088;
      vec3 dithered = floor((col + threshold) * 21.0 + 0.5) / 21.0;
      col = mix(col, clamp(dithered, 0.0, 1.0), 0.72);
      float luma = dot(col, vec3(0.299, 0.587, 0.114));
      float timeStep = (uReducedFlashing > 0.5) ? 0.0 : floor(uTime * 12.0) * 0.37;
      float grain = (hash21(chunky + timeStep) - 0.5) * 0.022 * smoothstep(0.04, 0.25, luma);
      col += vec3(grain);
    } else {
      float threshold = (bayer4x4(floor(gl_FragCoord.xy)) - 0.5) * 0.032;
      vec3 dithered = floor((col + threshold) * 31.0 + 0.5) / 31.0;
      col = mix(col, clamp(dithered, 0.0, 1.0), 0.42);
    }
  }

  // 2. Subtle newsprint halftone dots + fine CRT scanlines + warm tungsten corner falloff
  if (uHalftone > 0.5) {
    float scan = sin(gl_FragCoord.y * 1.570796) * 0.015;
    vec2 cell = mod(gl_FragCoord.xy, 6.0) - 3.0;
    float dotDist = length(cell) / 3.0;
    float luma = dot(col, vec3(0.299, 0.587, 0.114));
    float halftone = smoothstep(0.68, 0.96, dotDist) * (1.0 - luma * 0.55) * 0.022;
    float flicker = (uReducedFlashing > 0.5) ? 0.0 : sin(uTime * 19.0) * 0.005;
    float vis = (uSpotlight > 0.5) ? smoothstep(0.02, 0.12, luma) : 1.0;
    col -= vec3(scan + halftone) * vis;
    col += vec3(flicker, flicker * 0.8, flicker * 0.45) * vis;
  }

  // 3. Censor-red (#C1121F) chop / blackout flash (clamped gently if reduced flashing is ON)
  if (uRedFlash > 0.001) {
    vec3 censorRed = vec3(0.757, 0.071, 0.122);
    vec2 centered = vScreenUv - 0.5;
    float edge = clamp(length(centered) * 1.65, 0.0, 1.0);
    float strength = (uReducedFlashing > 0.5)
      ? uRedFlash * edge * 0.28
      : uRedFlash * (0.24 + edge * 0.42);
    col = mix(col, censorRed, clamp(strength, 0.0, 0.72));
  }

  // Premultiply back
  col = clamp(col, 0.0, 1.0) * src.a;
  finalColor = vec4(col, src.a);
}
`;

/**
 * PixiJS v8 WebGL post-processing filter implementing DEADPRESS's
 * toggleable 5-bit ordered dither, subtle halftone/CRT scanlines,
 * Wall 1 chiaroscuro spotlight falloff, and censor-red Guillotine/Blackout flash.
 */
export class PrintBunkerFilter extends Filter {
  public constructor() {
    const glProgram = GlProgram.from({
      vertex: VERTEX_SHADER,
      fragment: FRAGMENT_SHADER,
      name: 'print-bunker-filter',
    });

    super({
      glProgram,
      resources: {
        bunkerUniforms: new UniformGroup({
          uTime: { value: 0, type: 'f32' },
          uHalftone: { value: 1, type: 'f32' },
          uDither: { value: 1, type: 'f32' },
          uSpotlight: { value: 1, type: 'f32' },
          uRedFlash: { value: 0, type: 'f32' },
          uReducedFlashing: { value: 0, type: 'f32' },
        }),
      },
    });
  }

  private get uniforms() {
    return this.resources.bunkerUniforms.uniforms;
  }

  public get time(): number {
    return this.uniforms.uTime;
  }
  public set time(value: number) {
    this.uniforms.uTime = value;
  }

  public get halftone(): boolean {
    return this.uniforms.uHalftone > 0.5;
  }
  public set halftone(enabled: boolean) {
    this.uniforms.uHalftone = enabled ? 1 : 0;
  }

  public get dither(): boolean {
    return this.uniforms.uDither > 0.5;
  }
  public set dither(enabled: boolean) {
    this.uniforms.uDither = enabled ? 1 : 0;
  }

  public get spotlight(): boolean {
    return this.uniforms.uSpotlight > 0.5;
  }
  public set spotlight(enabled: boolean) {
    this.uniforms.uSpotlight = enabled ? 1 : 0;
  }

  public get redFlash(): number {
    return this.uniforms.uRedFlash;
  }
  public set redFlash(intensity: number) {
    this.uniforms.uRedFlash = Math.max(0, Math.min(1, intensity));
  }

  public get reducedFlashing(): boolean {
    return this.uniforms.uReducedFlashing > 0.5;
  }
  public set reducedFlashing(enabled: boolean) {
    this.uniforms.uReducedFlashing = enabled ? 1 : 0;
    if (enabled) {
      this.uniforms.uTime = 0;
    }
  }

  public applySettings(settings: AccessibilitySettings): void {
    this.halftone = settings.crtHalftoneEnabled;
    this.dither = settings.ditherEnabled;
    this.reducedFlashing = settings.reducedFlashing;
  }

  public isActive(): boolean {
    return this.halftone || this.dither || this.spotlight || this.redFlash > 0.001;
  }
}
