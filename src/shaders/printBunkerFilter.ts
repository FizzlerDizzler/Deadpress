import { Filter, GlProgram, UniformGroup } from 'pixi.js';
import type { AccessibilitySettings } from '../contracts';

const VERTEX_SHADER = `
in vec2 aPosition;
out vec2 vTextureCoord;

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
}
`;

const FRAGMENT_SHADER = `
in vec2 vTextureCoord;
out vec4 finalColor;

uniform sampler2D uTexture;
uniform float uTime;
uniform float uHalftone;
uniform float uDither;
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

void main(void) {
  vec4 src = texture(uTexture, vTextureCoord);
  vec3 col = src.rgb;

  // Un-premultiply before color grading
  if (src.a > 0.0) {
    col /= src.a;
  }

  // 1. 5-bit (32-level) ordered Bayer dither for subtle 1920s ink-press feel
  if (uDither > 0.5) {
    float threshold = (bayer4x4(floor(gl_FragCoord.xy)) - 0.5) * 0.032;
    vec3 dithered = floor((col + threshold) * 31.0 + 0.5) / 31.0;
    col = mix(col, clamp(dithered, 0.0, 1.0), 0.42);
  }

  // 2. Subtle newsprint halftone dots + fine CRT scanlines + warm tungsten corner falloff
  if (uHalftone > 0.5) {
    float scan = sin(gl_FragCoord.y * 1.570796) * 0.015;
    vec2 cell = mod(gl_FragCoord.xy, 6.0) - 3.0;
    float dotDist = length(cell) / 3.0;
    float luma = dot(col, vec3(0.299, 0.587, 0.114));
    float halftone = smoothstep(0.68, 0.96, dotDist) * (1.0 - luma * 0.55) * 0.022;
    float flicker = (uReducedFlashing > 0.5) ? 0.0 : sin(uTime * 19.0) * 0.005;
    col -= vec3(scan + halftone);
    col += vec3(flicker, flicker * 0.8, flicker * 0.45);
  }

  // 3. Censor-red (#C1121F) chop / blackout flash (clamped gently if reduced flashing is ON)
  if (uRedFlash > 0.001) {
    vec3 censorRed = vec3(0.757, 0.071, 0.122);
    vec2 centered = vTextureCoord - 0.5;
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
 * toggleable 5-bit ordered dither, subtle halftone/CRT scanlines, and
 * censor-red Guillotine/Blackout flash.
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
    return this.halftone || this.dither || this.redFlash > 0.001;
  }
}
