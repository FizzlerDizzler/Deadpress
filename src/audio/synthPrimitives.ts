/**
 * Pure Web Audio API synthesis primitives (zero external audio files).
 * Used by `AudioBus` to synthesize 1920s industrial print-bunker foley.
 */

const noiseBufferCache = new WeakMap<AudioContext, AudioBuffer>();

/** Generates (and caches per AudioContext) a 1.5s white noise buffer. */
export function getNoiseBuffer(ctx: AudioContext): AudioBuffer {
  const cached = noiseBufferCache.get(ctx);
  if (cached) return cached;

  const length = Math.floor(ctx.sampleRate * 1.5);
  const buffer = ctx.createBuffer(1, length, ctx.sampleRate);
  const data = buffer.getChannelData(0);
  // Deterministic LCG so noise generation stays repeatable without Math.random().
  let seed = 0x1924dead;
  for (let i = 0; i < length; i += 1) {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    data[i] = (seed / 0xffffffff) * 2 - 1;
  }
  noiseBufferCache.set(ctx, buffer);
  return buffer;
}

export interface NoiseBurstOptions {
  readonly durationSec: number;
  readonly filterType: BiquadFilterType;
  readonly startFreqHz: number;
  readonly endFreqHz?: number;
  readonly q?: number;
  readonly gainPeak: number;
  readonly delaySec?: number;
  readonly attackSec?: number;
}

/** Plays a filtered procedural noise burst with optional frequency sweep. */
export function playNoiseBurst(
  ctx: AudioContext,
  dest: AudioNode,
  opts: NoiseBurstOptions,
): void {
  const start = ctx.currentTime + (opts.delaySec ?? 0);
  const attack = Math.max(0.002, opts.attackSec ?? 0.005);
  const end = start + Math.max(attack + 0.01, opts.durationSec);

  const src = ctx.createBufferSource();
  src.buffer = getNoiseBuffer(ctx);

  const filter = ctx.createBiquadFilter();
  filter.type = opts.filterType;
  filter.Q.setValueAtTime(opts.q ?? 1.2, start);
  filter.frequency.setValueAtTime(Math.max(40, opts.startFreqHz), start);
  if (opts.endFreqHz !== undefined) {
    filter.frequency.exponentialRampToValueAtTime(Math.max(40, opts.endFreqHz), end);
  }

  const gain = ctx.createGain();
  gain.gain.setValueAtTime(0.0001, start);
  gain.gain.exponentialRampToValueAtTime(Math.max(0.0001, opts.gainPeak), start + attack);
  gain.gain.exponentialRampToValueAtTime(0.0001, end);

  src.connect(filter);
  filter.connect(gain);
  gain.connect(dest);

  src.start(start);
  src.stop(end + 0.03);
}

/** Synthesizes a tarnished brass-bell chime using 3 inharmonic partials. */
export function playMetallicBell(
  ctx: AudioContext,
  dest: AudioNode,
  baseHz: number,
  durationSec: number,
  gainPeak: number,
  delaySec = 0,
): void {
  const start = ctx.currentTime + delaySec;
  const partials: readonly { ratio: number; weight: number; decayMult: number }[] = [
    { ratio: 1.0, weight: 0.65, decayMult: 1.0 },
    { ratio: 2.02, weight: 0.25, decayMult: 0.65 },
    { ratio: 3.17, weight: 0.14, decayMult: 0.42 },
  ];

  for (const p of partials) {
    const osc = ctx.createOscillator();
    osc.type = p.ratio === 1 ? 'triangle' : 'sine';
    osc.frequency.setValueAtTime(baseHz * p.ratio, start);

    const gain = ctx.createGain();
    const peak = Math.max(0.0001, gainPeak * p.weight);
    const tail = start + Math.max(0.04, durationSec * p.decayMult);
    gain.gain.setValueAtTime(0.0001, start);
    gain.gain.exponentialRampToValueAtTime(peak, start + 0.006);
    gain.gain.exponentialRampToValueAtTime(0.0001, tail);

    osc.connect(gain);
    gain.connect(dest);
    osc.start(start);
    osc.stop(tail + 0.02);
  }
}

/** Synthesizes a heavy cast-iron pitch-drop impact thump. */
export function playImpactThump(
  ctx: AudioContext,
  dest: AudioNode,
  startHz: number,
  endHz: number,
  durationSec: number,
  gainPeak: number,
  delaySec = 0,
): void {
  const start = ctx.currentTime + delaySec;
  const end = start + Math.max(0.03, durationSec);

  const osc = ctx.createOscillator();
  osc.type = 'triangle';
  osc.frequency.setValueAtTime(Math.max(25, startHz), start);
  osc.frequency.exponentialRampToValueAtTime(Math.max(20, endHz), end);

  const gain = ctx.createGain();
  gain.gain.setValueAtTime(0.0001, start);
  gain.gain.exponentialRampToValueAtTime(Math.max(0.0001, gainPeak), start + 0.005);
  gain.gain.exponentialRampToValueAtTime(0.0001, end);

  osc.connect(gain);
  gain.connect(dest);
  osc.start(start);
  osc.stop(end + 0.02);
}
