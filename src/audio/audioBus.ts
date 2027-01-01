import type { AccessibilitySettings, EngineEvents } from '../contracts';
import { MusicPlayer, type MusicCue } from './musicPlayer';
import {
  playBubbleChatter,
  playImpactThump,
  playMetallicBell,
  playNoiseBurst,
  playVacuumWhoosh,
} from './synthPrimitives';

interface SlowRollNodes {
  osc: OscillatorNode;
  subOsc: OscillatorNode;
  filter: BiquadFilterNode;
  gain: GainNode;
}

/**
 * DEADPRESS Procedural Web Audio SFX Synth (Zero External Asset Dependencies).
 *
 * Routes every synthesized sound through a DynamicsCompressorNode -> master GainNode
 * so rapid tally cascades never clip. Safe to instantiate headless or before unlock.
 */
export class AudioBus {
  private ctx: AudioContext | null = null;
  private masterGain: GainNode | null = null;
  private compressor: DynamicsCompressorNode | null = null;
  private muted = false;
  private masterVolume = 0.65;
  private slowRoll: SlowRollNodes | null = null;
  private lastSpinTickMs = 0;
  private lastClampHeatTickMs = -1000;
  private readonly music = new MusicPlayer();

  public unlock(): void {
    if (typeof window === 'undefined') return;
    if (!this.ctx) {
      const AudioCtor =
        window.AudioContext ??
        (window as unknown as { webkitAudioContext?: typeof AudioContext })
          .webkitAudioContext;
      if (!AudioCtor) return;
      try {
        this.ctx = new AudioCtor();
        this.compressor = this.ctx.createDynamicsCompressor();
        this.compressor.threshold.setValueAtTime(-16, this.ctx.currentTime);
        this.compressor.knee.setValueAtTime(14, this.ctx.currentTime);
        this.compressor.ratio.setValueAtTime(4, this.ctx.currentTime);
        this.compressor.attack.setValueAtTime(0.004, this.ctx.currentTime);
        this.compressor.release.setValueAtTime(0.12, this.ctx.currentTime);

        this.masterGain = this.ctx.createGain();
        this.syncGain();
        this.compressor.connect(this.masterGain);
        this.masterGain.connect(this.ctx.destination);
      } catch {
        this.ctx = null;
        this.compressor = null;
        this.masterGain = null;
      }
    }
    if (this.ctx && this.ctx.state === 'suspended') {
      void this.ctx.resume().catch(() => {
        /* ignore autoplay rejection until next gesture */
      });
    }
    if (this.ctx && this.masterGain) {
      this.music.attach(this.ctx, this.masterGain);
    }
  }

  public setMusicCue(cue: MusicCue): void {
    this.music.setCue(cue);
  }

  public setMusicMuted(muted: boolean): void {
    this.music.setMuted(muted);
  }

  public isMusicMuted(): boolean {
    return this.music.isMuted();
  }

  public duckMusic(holdSec = 1.6): void {
    this.music.duck(holdSec);
  }

  public applySettings(settings: AccessibilitySettings): void {
    this.muted = settings.sfxMuted;
    this.masterVolume = Math.max(0, Math.min(1, settings.masterVolume));
    this.syncGain();
  }

  public createEngineHooks(): EngineEvents {
    let prevHeldColumns: boolean[] | null = null;
    return {
      onStateChanged: (state) => {
        this.applySettings(state.settings);
        const nextHeld = state.cycle.heldColumns;
        const heldCount = nextHeld.filter(Boolean).length;
        if (prevHeldColumns !== null && heldCount >= 2) {
          const prevCount = prevHeldColumns.filter(Boolean).length;
          const newlyHeld = nextHeld.some((flag, i) => flag && !prevHeldColumns![i]);
          if (heldCount > prevCount || newlyHeld) {
            this.playClampHeatTick(heldCount);
          }
        }
        prevHeldColumns = [...nextHeld];
      },
      onCycleModeSelected: () => this.playBreakerSnap(),
      onLeverJammed: () => this.playLeverJam(),
      onCrucibleGrafted: () => this.playMoltenHiss(),
      onBrassSplintCast: () => this.playSplintCast(),
      onDumbwaiterPurchased: () => this.playPneumaticThwump(),
      onDumbwaiterRestocked: () => this.playPneumaticThwump(),
      onDispatchSelected: () => this.playDispatchVacuumWhoosh(),
      onCensorDecreeIssued: () => this.playCensorDecreeStamp(),
      onSlugMutated: () => this.playSlugMutated(),
      onBreakerChanged: () => this.playBreakerSnap(),
      // Note: Staggered cylinder stops, slow-roll whirr, blackout slams,
      // redaction rattles, guillotine SHING-THUNK, and rising pattern chimes
      // are triggered directly by PressAnimator & Wall1PressScene in exact visual sync.
    };
  }

  private getReadyBus(): { ctx: AudioContext; dest: AudioNode } | null {
    if (this.muted || !this.ctx || !this.compressor || this.ctx.state !== 'running') {
      return null;
    }
    return { ctx: this.ctx, dest: this.compressor };
  }

  private syncGain(): void {
    if (!this.ctx || !this.masterGain) return;
    const target = this.muted ? 0.0001 : Math.max(0.0001, this.masterVolume);
    this.masterGain.gain.setTargetAtTime(target, this.ctx.currentTime, 0.015);
  }

  /** Heavy cast-iron lever throw clunk + brass latch + spring rattle. */
  public playLeverClunk(dragFactor = 1): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    const stretch = Math.max(0.9, Math.min(2.0, dragFactor));
    playImpactThump(bus.ctx, bus.dest, 135 / stretch, 44, 0.14 * stretch, 0.34);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.08 * stretch,
      filterType: 'bandpass',
      startFreqHz: 950 / stretch,
      endFreqHz: 320,
      q: 2.2,
      gainPeak: 0.18,
      delaySec: 0.03 * stretch,
    });
    playMetallicBell(bus.ctx, bus.dest, 240, 0.09, 0.07, 0.06 * stretch);
  }

  /** Crippled-grip metallic double-bind screech + dead thud. */
  public playLeverJam(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 98, 42, 0.12, 0.28);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.16,
      filterType: 'bandpass',
      startFreqHz: 2100,
      endFreqHz: 680,
      q: 5.5,
      gainPeak: 0.2,
      delaySec: 0.02,
    });
    playImpactThump(bus.ctx, bus.dest, 88, 36, 0.11, 0.22, 0.11);
  }

  /** Subtle brass escapement click throttled during vertical reel spin. */
  public playReelSpinTick(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    const nowMs = performance.now();
    if (nowMs - this.lastSpinTickMs < 62) return;
    this.lastSpinTickMs = nowMs;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.024,
      filterType: 'highpass',
      startFreqHz: 1900,
      q: 1.5,
      gainPeak: 0.06,
      attackSec: 0.002,
    });
  }

  /** Descending-resonance heavy cylinder ratchet stop thunk for columns 0..4. */
  public playCylinderStop(colIndex: number): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    const baseHz = 160 - colIndex * 11;
    playImpactThump(bus.ctx, bus.dest, baseHz, 46, 0.11, 0.3);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.045,
      filterType: 'bandpass',
      startFreqHz: 1450 - colIndex * 110,
      endFreqHz: 420,
      q: 2.5,
      gainPeak: 0.16,
      attackSec: 0.002,
    });
    playMetallicBell(bus.ctx, bus.dest, 420 - colIndex * 28, 0.08, 0.06);
  }

  /** Sustained rising mechanical whirr during Column 5 65% speed slow-roll. */
  public startSlowRollWhirr(): void {
    this.stopSlowRollWhirr();
    const bus = this.getReadyBus();
    if (!bus) return;
    const now = bus.ctx.currentTime;

    const osc = bus.ctx.createOscillator();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(118, now);
    osc.frequency.exponentialRampToValueAtTime(285, now + 1.15);

    const subOsc = bus.ctx.createOscillator();
    subOsc.type = 'triangle';
    subOsc.frequency.setValueAtTime(59, now);
    subOsc.frequency.exponentialRampToValueAtTime(142, now + 1.15);

    const filter = bus.ctx.createBiquadFilter();
    filter.type = 'bandpass';
    filter.Q.setValueAtTime(3.2, now);
    filter.frequency.setValueAtTime(380, now);
    filter.frequency.exponentialRampToValueAtTime(1650, now + 1.15);

    const gain = bus.ctx.createGain();
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(0.11, now + 0.08);

    osc.connect(filter);
    subOsc.connect(filter);
    filter.connect(gain);
    gain.connect(bus.dest);

    osc.start(now);
    subOsc.start(now);
    this.slowRoll = { osc, subOsc, filter, gain };
  }

  /** Cleanly stops any active Column 5 slow-roll tension whirr. */
  public stopSlowRollWhirr(): void {
    if (!this.slowRoll) return;
    const nodes = this.slowRoll;
    this.slowRoll = null;
    try {
      const now = this.ctx?.currentTime ?? 0;
      nodes.gain.gain.cancelScheduledValues(now);
      nodes.gain.gain.setTargetAtTime(0.0001, now, 0.02);
      nodes.osc.stop(now + 0.08);
      nodes.subOsc.stop(now + 0.08);
    } catch {
      /* ignore already-stopped oscillators */
    }
  }

  /** Rising brass-bell pattern chime (+8% semitone progression per pattern). */
  public playScoreChime(cascadeIndex: number, isFinal = false): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    const pitch = 310 * Math.pow(1.08, Math.min(cascadeIndex, 22));
    playMetallicBell(
      bus.ctx,
      bus.dest,
      pitch,
      isFinal ? 0.55 : 0.22,
      isFinal ? 0.28 : 0.16,
    );
    if (isFinal) {
      this.playInkStampHit();
    }
  }

  /** Heavy proof-sheet ink-stamp slam accompanying final tally hold. */
  public playInkStampHit(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 118, 36, 0.22, 0.42);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.11,
      filterType: 'lowpass',
      startFreqHz: 1100,
      endFreqHz: 180,
      gainPeak: 0.22,
      attackSec: 0.003,
    });
  }

  /** Tense metallic scrape / rising hum when the Guillotine blade arms. */
  public playGuillotineArm(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.34,
      filterType: 'highpass',
      startFreqHz: 1400,
      endFreqHz: 3200,
      q: 2.0,
      gainPeak: 0.13,
      attackSec: 0.06,
    });
    playMetallicBell(bus.ctx, bus.dest, 196, 0.45, 0.11, 0.04);
  }

  /** Heavy iron clamp jaws slamming shut + slow ominous steel blade SHING rise. */
  public playGuillotineClampLock(): void {
    this.duckMusic(2.0);
    const bus = this.getReadyBus();
    if (!bus) return;
    // Heavy jaw lock slam
    playImpactThump(bus.ctx, bus.dest, 165, 55, 0.12, 0.34);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.08,
      filterType: 'bandpass',
      startFreqHz: 1100,
      endFreqHz: 420,
      q: 2.6,
      gainPeak: 0.2,
      attackSec: 0.004,
    });
    // Slow ominous steel blade draw-back SHING
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.34,
      filterType: 'bandpass',
      startFreqHz: 1800,
      endFreqHz: 4800,
      q: 3.8,
      gainPeak: 0.22,
      delaySec: 0.08,
      attackSec: 0.04,
    });
    playMetallicBell(bus.ctx, bus.dest, 980, 0.36, 0.09, 0.09);
  }

  /** Brutal layered cast-iron blade strike THUNK synced to the exact impact frame. */
  public playGuillotineImpact(): void {
    this.duckMusic(2.0);
    const bus = this.getReadyBus();
    if (!bus) return;
    // Sub-bass cast-iron punch
    playImpactThump(bus.ctx, bus.dest, 130, 22, 0.38, 0.62);
    // Heavy anvil crunch
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.19,
      filterType: 'lowpass',
      startFreqHz: 2200,
      endFreqHz: 110,
      gainPeak: 0.42,
      attackSec: 0.002,
    });
    // Crisp wet snap
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.075,
      filterType: 'bandpass',
      startFreqHz: 1400,
      endFreqHz: 420,
      q: 1.9,
      gainPeak: 0.3,
      attackSec: 0.002,
    });
    // Resonant low iron ring
    playMetallicBell(bus.ctx, bus.dest, 140, 0.62, 0.22, 0.01);
  }

  /** Signature Guillotine metallic SHING-THUNK sequence. */
  public playGuillotineChop(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    this.playGuillotineClampLock();
    const delayCtx = bus.ctx;
    const delayDest = bus.dest;
    playImpactThump(delayCtx, delayDest, 130, 22, 0.38, 0.56, 0.5);
    playNoiseBurst(delayCtx, delayDest, {
      durationSec: 0.19,
      filterType: 'lowpass',
      startFreqHz: 2200,
      endFreqHz: 110,
      gainPeak: 0.38,
      delaySec: 0.5,
      attackSec: 0.002,
    });
    playMetallicBell(delayCtx, delayDest, 140, 0.55, 0.18, 0.51);
  }

  /** Warning metallic rattle for 1–2 Redacted Bars on the sheet. */
  public playRedactedRattle(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.11,
      filterType: 'bandpass',
      startFreqHz: 480,
      endFreqHz: 220,
      q: 1.8,
      gainPeak: 0.18,
    });
    playImpactThump(bus.ctx, bus.dest, 95, 58, 0.09, 0.16, 0.05);
  }

  /** Heavy Censor Blackout shutter slam (or Bypass Fuse arc if absorbed). */
  public playBlackoutSlam(bypassed = false): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    if (bypassed) {
      playNoiseBurst(bus.ctx, bus.dest, {
        durationSec: 0.24,
        filterType: 'bandpass',
        startFreqHz: 2400,
        endFreqHz: 900,
        q: 4.0,
        gainPeak: 0.22,
      });
      playMetallicBell(bus.ctx, bus.dest, 520, 0.35, 0.2, 0.04);
      return;
    }
    playImpactThump(bus.ctx, bus.dest, 92, 26, 0.42, 0.5);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.36,
      filterType: 'lowpass',
      startFreqHz: 980,
      endFreqHz: 120,
      gainPeak: 0.28,
      attackSec: 0.004,
    });
  }

  /** Molten lead sizzling steam hiss for Wall 2 Crucible smelting & grafting. */
  public playMoltenHiss(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.48,
      filterType: 'bandpass',
      startFreqHz: 3400,
      endFreqHz: 1850,
      q: 1.4,
      gainPeak: 0.18,
      attackSec: 0.03,
    });
    playImpactThump(bus.ctx, bus.dest, 110, 56, 0.18, 0.12);
  }

  /** Molten lead sizzling steam hiss + cast brass ring for Brass Splints. */
  public playSplintCast(): void {
    this.playMoltenHiss();
    const bus = this.getReadyBus();
    if (!bus) return;
    playMetallicBell(bus.ctx, bus.dest, 220, 0.35, 0.16, 0.18);
  }

  /** Heavy cast-iron stamp platen slam + resonant low brass ring for Censor Decrees. */
  public playCensorDecreeStamp(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 128, 28, 0.3, 0.52);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.14,
      filterType: 'lowpass',
      startFreqHz: 1450,
      endFreqHz: 150,
      gainPeak: 0.3,
      attackSec: 0.002,
    });
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.06,
      filterType: 'bandpass',
      startFreqHz: 1850,
      endFreqHz: 620,
      q: 2.4,
      gainPeak: 0.16,
      attackSec: 0.002,
    });
    playMetallicBell(bus.ctx, bus.dest, 165, 0.65, 0.2, 0.015);
  }

  /** Molten lead bubbling + brass matrix chatter when a Living Slug mutates. */
  public playSlugMutated(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playBubbleChatter(bus.ctx, bus.dest, 240, 5, 0.048, 0.16);
    playImpactThump(bus.ctx, bus.dest, 112, 62, 0.16, 0.09);
  }

  /** Swept vacuum tube whoosh + pneumatic capsule thump for Dispatch selection. */
  public playDispatchVacuumWhoosh(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 205, 56, 0.14, 0.24);
    playVacuumWhoosh(bus.ctx, bus.dest, 0.42, 0.22);
  }

  /** Throttled metallic thermal expansion tick (>= 450ms) when 2+ clamps hold cylinders. */
  public playClampHeatTick(heldCount = 2): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    const nowMs = typeof performance !== 'undefined' ? performance.now() : Date.now();
    if (nowMs - this.lastClampHeatTickMs < 450) return;
    this.lastClampHeatTickMs = nowMs;
    const clamps = Math.max(2, Math.min(5, Math.floor(heldCount)));
    const heatRatio = clamps - 2;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.028,
      filterType: 'highpass',
      startFreqHz: 2450 + heatRatio * 220,
      q: 2.2,
      gainPeak: 0.11 + heatRatio * 0.018,
      attackSec: 0.002,
    });
    playMetallicBell(bus.ctx, bus.dest, 640 + heatRatio * 95, 0.09, 0.075 + heatRatio * 0.015);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.02,
      filterType: 'bandpass',
      startFreqHz: 3100 + heatRatio * 180,
      q: 3.5,
      gainPeak: 0.065,
      delaySec: 0.045,
      attackSec: 0.002,
    });
  }

  /** Pneumatic air-tube suction thwump for Wall 3 Dumbwaiter & Dispatch Board. */
  public playPneumaticThwump(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 195, 52, 0.16, 0.28);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.22,
      filterType: 'bandpass',
      startFreqHz: 720,
      endFreqHz: 240,
      q: 2.8,
      gainPeak: 0.16,
      delaySec: 0.02,
      attackSec: 0.015,
    });
  }

  /** Crisp telegraph ratchet click(s) as Ticker-Tape text prints. */
  public playTickerClick(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.018,
      filterType: 'highpass',
      startFreqHz: 2600,
      gainPeak: 0.055,
      attackSec: 0.001,
    });
  }

  /** Metallic galley-chute slide clank + hot lead steam hiss when a slug ejects. */
  public playSlugEjectHiss(scored = true): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, scored ? 168 : 118, 52, 0.09, scored ? 0.28 : 0.16);
    playMetallicBell(bus.ctx, bus.dest, scored ? 490 : 280, scored ? 0.14 : 0.08, scored ? 0.1 : 0.05, 0.015);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: scored ? 0.34 : 0.12,
      filterType: 'bandpass',
      startFreqHz: scored ? 3200 : 1900,
      endFreqHz: scored ? 1600 : 900,
      q: 1.7,
      gainPeak: scored ? 0.16 : 0.08,
      delaySec: 0.04,
      attackSec: 0.02,
    });
  }

  /** Crisp mechanical Linotype keycap clack for HOLD keys & keyboard controls. */
  public playKeyClack(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.022,
      filterType: 'highpass',
      startFreqHz: 2200,
      q: 1.4,
      gainPeak: 0.14,
      attackSec: 0.001,
    });
    playImpactThump(bus.ctx, bus.dest, 320, 120, 0.032, 0.1);
  }

  /** Heavy iron toggle switch snap for Wall 4 Breaker Panel. */
  public playBreakerSnap(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 240, 88, 0.055, 0.2);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.03,
      filterType: 'highpass',
      startFreqHz: 2100,
      gainPeak: 0.12,
      attackSec: 0.002,
    });
  }

  /** Mechanical swivel chair creak/detent between bunker walls. */
  public playSwivel(): void {
    const bus = this.getReadyBus();
    if (!bus) return;
    playImpactThump(bus.ctx, bus.dest, 118, 72, 0.09, 0.12);
    playNoiseBurst(bus.ctx, bus.dest, {
      durationSec: 0.075,
      filterType: 'bandpass',
      startFreqHz: 420,
      endFreqHz: 290,
      q: 2.0,
      gainPeak: 0.07,
      delaySec: 0.015,
    });
  }

  public playClick(): void {
    this.playBreakerSnap();
  }

  public destroy(): void {
    this.stopSlowRollWhirr();
    this.music.destroy();
    if (this.ctx) {
      void this.ctx.close().catch(() => {
        /* ignore close errors */
      });
      this.ctx = null;
      this.compressor = null;
      this.masterGain = null;
    }
  }
}
