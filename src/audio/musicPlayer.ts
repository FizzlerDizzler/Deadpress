/// <reference types="vite/client" />
import pressTrackUrl from './tracks/bunker_press.mp3';
import tensionTrackUrl from './tracks/clamp_tension.mp3';
import shopTrackUrl from './tracks/shop_crucible.mp3';

export type MusicCue = 'press' | 'tension' | 'shop';

const TRACK_URLS: Readonly<Record<MusicCue, string>> = {
  press: pressTrackUrl,
  tension: tensionTrackUrl,
  shop: shopTrackUrl,
};

const MUSIC_STORAGE_KEY = 'deadpress.musicMuted.v1';
const BASE_MUSIC_GAIN = 0.32;
const CROSSFADE_CUE_SEC = 1.2;

/**
 * Converts a decoded MP3 AudioBuffer into a seamlessly loopable buffer:
 * 1. Trims leading/trailing encoder delay & near-silence.
 * 2. Drops short intro/outro transitions when the clip is long enough (> 22s).
 * 3. Equal-power crossfades the tail over the head (cosine/sine curve) so the
 *    wrap point produces zero clicks, gaps, or abrupt volume dips.
 */
export function buildSeamlessLoopBuffer(ctx: AudioContext, raw: AudioBuffer): AudioBuffer {
  const channels = raw.numberOfChannels;
  const sampleRate = raw.sampleRate;
  const totalFrames = raw.length;
  if (totalFrames < sampleRate * 4) {
    return raw;
  }

  // Find active bounds across channels
  const threshold = 0.008;
  let startFrame = 0;
  let endFrame = totalFrames - 1;

  const chData: Float32Array[] = [];
  for (let c = 0; c < channels; c += 1) {
    chData.push(raw.getChannelData(c));
  }

  outerStart: for (let i = 0; i < totalFrames; i += 1) {
    for (let c = 0; c < channels; c += 1) {
      if (Math.abs(chData[c][i]) > threshold) {
        startFrame = i;
        break outerStart;
      }
    }
  }
  outerEnd: for (let i = totalFrames - 1; i > startFrame; i -= 1) {
    for (let c = 0; c < channels; c += 1) {
      if (Math.abs(chData[c][i]) > threshold) {
        endFrame = i;
        break outerEnd;
      }
    }
  }

  let activeLen = endFrame - startFrame + 1;
  // Trim minor Lyria intro/outro phrasing when long enough to keep pure steady-state core
  if (activeLen > sampleRate * 22) {
    startFrame += Math.round(sampleRate * 1.2);
    endFrame -= Math.round(sampleRate * 1.8);
    activeLen = endFrame - startFrame + 1;
  }

  const fadeFrames = Math.min(
    Math.round(sampleRate * 3.0),
    Math.floor(activeLen * 0.14),
  );
  const loopFrames = activeLen - fadeFrames;
  if (loopFrames <= sampleRate * 2 || fadeFrames <= 16) {
    return raw;
  }

  const out = ctx.createBuffer(channels, loopFrames, sampleRate);
  for (let c = 0; c < channels; c += 1) {
    const src = chData[c];
    const dst = out.getChannelData(c);

    // Crossfade tail into the beginning of the loop with equal-power curve
    for (let i = 0; i < fadeFrames; i += 1) {
      const t = i / fadeFrames;
      const headWeight = Math.sin(t * Math.PI * 0.5);
      const tailWeight = Math.cos(t * Math.PI * 0.5);
      dst[i] =
        src[startFrame + i] * headWeight +
        src[startFrame + loopFrames + i] * tailWeight;
    }

    // Copy the remaining steady-state body untouched
    for (let i = fadeFrames; i < loopFrames; i += 1) {
      dst[i] = src[startFrame + i];
    }
  }

  return out;
}

function readStoredMusicMuted(): boolean {
  if (typeof window === 'undefined') return false;
  try {
    return window.localStorage.getItem(MUSIC_STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}

function writeStoredMusicMuted(muted: boolean): void {
  if (typeof window === 'undefined') return;
  try {
    window.localStorage.setItem(MUSIC_STORAGE_KEY, muted ? 'true' : 'false');
  } catch {
    /* ignore storage errors */
  }
}

/**
 * Adaptive Web Audio loopable soundtrack player backed by Lyria 4 MP3 assets.
 * Crossfades cleanly between `press`, `tension`, and `shop` cues and ducks
 * smoothly during Guillotine chops and Front-Page headline reveals.
 */
export class MusicPlayer {
  private ctx: AudioContext | null = null;
  private musicGain: GainNode | null = null;
  private duckGain: GainNode | null = null;

  private readonly buffers = new Map<MusicCue, AudioBuffer>();
  private readonly loading = new Map<MusicCue, Promise<AudioBuffer | null>>();

  private desiredCue: MusicCue = 'press';
  private activeCue: MusicCue | null = null;
  private activeSource: AudioBufferSourceNode | null = null;
  private activeCueGain: GainNode | null = null;

  private muted = readStoredMusicMuted();
  private destroyed = false;

  public attach(ctx: AudioContext, dest: AudioNode): void {
    if (this.destroyed || this.ctx === ctx) return;
    this.ctx = ctx;

    this.musicGain = ctx.createGain();
    this.musicGain.gain.setValueAtTime(
      this.muted ? 0.0001 : BASE_MUSIC_GAIN,
      ctx.currentTime,
    );

    this.duckGain = ctx.createGain();
    this.duckGain.gain.setValueAtTime(1, ctx.currentTime);

    this.musicGain.connect(this.duckGain);
    this.duckGain.connect(dest);

    // Preload current cue immediately and warm remaining cues quietly in background
    void this.activateCue(this.desiredCue);
    for (const cue of ['press', 'tension', 'shop'] as const) {
      if (cue !== this.desiredCue) {
        void this.ensureLoaded(cue);
      }
    }
  }

  public isMuted(): boolean {
    return this.muted;
  }

  public setMuted(muted: boolean): void {
    this.muted = muted;
    writeStoredMusicMuted(muted);
    if (!this.ctx || !this.musicGain) return;
    const now = this.ctx.currentTime;
    this.musicGain.gain.cancelScheduledValues(now);
    this.musicGain.gain.setTargetAtTime(
      muted ? 0.0001 : BASE_MUSIC_GAIN,
      now,
      0.08,
    );
  }

  public setCue(cue: MusicCue): void {
    this.desiredCue = cue;
    if (!this.ctx || this.destroyed) return;
    if (this.activeCue === cue && this.activeSource) return;
    void this.activateCue(cue);
  }

  /** Briefly ducks the music bed (~-9 dB) for dramatic SFX & headline moments. */
  public duck(holdSec = 1.6): void {
    if (!this.ctx || !this.duckGain || this.muted) return;
    const now = this.ctx.currentTime;
    this.duckGain.gain.cancelScheduledValues(now);
    this.duckGain.gain.setValueAtTime(this.duckGain.gain.value, now);
    this.duckGain.gain.linearRampToValueAtTime(0.35, now + 0.08);
    this.duckGain.gain.setValueAtTime(0.35, now + 0.08 + holdSec);
    this.duckGain.gain.linearRampToValueAtTime(1.0, now + 0.08 + holdSec + 0.9);
  }

  private ensureLoaded(cue: MusicCue): Promise<AudioBuffer | null> {
    const cached = this.buffers.get(cue);
    if (cached) return Promise.resolve(cached);
    const inflight = this.loading.get(cue);
    if (inflight) return inflight;

    const task = (async (): Promise<AudioBuffer | null> => {
      if (!this.ctx || this.destroyed || typeof fetch === 'undefined') return null;
      try {
        const res = await fetch(TRACK_URLS[cue]);
        if (!res.ok) return null;
        const arr = await res.arrayBuffer();
        if (this.destroyed || !this.ctx) return null;
        const decoded = await this.ctx.decodeAudioData(arr);
        if (this.destroyed || !this.ctx) return null;
        const loopBuffer = buildSeamlessLoopBuffer(this.ctx, decoded);
        this.buffers.set(cue, loopBuffer);
        return loopBuffer;
      } catch {
        return null;
      } finally {
        this.loading.delete(cue);
      }
    })();

    this.loading.set(cue, task);
    return task;
  }

  private async activateCue(cue: MusicCue): Promise<void> {
    const buffer = await this.ensureLoaded(cue);
    if (!buffer || this.destroyed || !this.ctx || !this.musicGain) return;
    if (cue !== this.desiredCue) return;
    if (this.activeCue === cue && this.activeSource) return;

    const now = this.ctx.currentTime;
    const prevSource = this.activeSource;
    const prevGain = this.activeCueGain;

    // Fade out outgoing cue smoothly
    if (prevGain && prevSource) {
      try {
        prevGain.gain.cancelScheduledValues(now);
        prevGain.gain.setValueAtTime(prevGain.gain.value, now);
        prevGain.gain.linearRampToValueAtTime(0.0001, now + CROSSFADE_CUE_SEC);
        prevSource.stop(now + CROSSFADE_CUE_SEC + 0.08);
      } catch {
        /* ignore already-stopped source */
      }
    }

    // Start incoming seamless loop and fade in
    const src = this.ctx.createBufferSource();
    src.buffer = buffer;
    src.loop = true;

    const cueGain = this.ctx.createGain();
    cueGain.gain.setValueAtTime(0.0001, now);
    cueGain.gain.linearRampToValueAtTime(1.0, now + CROSSFADE_CUE_SEC);

    src.connect(cueGain);
    cueGain.connect(this.musicGain);
    src.start(now);

    this.activeCue = cue;
    this.activeSource = src;
    this.activeCueGain = cueGain;
  }

  public destroy(): void {
    this.destroyed = true;
    if (this.activeSource) {
      try {
        this.activeSource.stop();
        this.activeSource.disconnect();
      } catch {
        /* ignore */
      }
      this.activeSource = null;
    }
    this.activeCueGain?.disconnect();
    this.activeCueGain = null;
    this.musicGain?.disconnect();
    this.musicGain = null;
    this.duckGain?.disconnect();
    this.duckGain = null;
    this.ctx = null;
  }
}
