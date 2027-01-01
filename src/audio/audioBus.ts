import type { AccessibilitySettings, EngineEvents } from '../contracts';

/**
 * Sprint 1 Audio Bus — lightweight Web Audio API hook.
 * Zero external asset dependencies. Lazy-initializes on first user gesture.
 * Sprint 2 (`feat/ag-press-juice`) expands this into the full procedural SFX synth.
 */
export class AudioBus {
  private ctx: AudioContext | null = null;
  private muted = false;
  private masterVolume = 0.65;

  public unlock(): void {
    if (typeof window === 'undefined') return;
    if (!this.ctx) {
      const AudioCtor =
        window.AudioContext ??
        (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
      if (!AudioCtor) return;
      try {
        this.ctx = new AudioCtor();
      } catch {
        this.ctx = null;
      }
    }
    if (this.ctx && this.ctx.state === 'suspended') {
      void this.ctx.resume().catch(() => {
        /* ignore autoplay rejection */
      });
    }
  }

  public applySettings(settings: AccessibilitySettings): void {
    this.muted = settings.sfxMuted;
    this.masterVolume = Math.max(0, Math.min(1, settings.masterVolume));
  }

  public createEngineHooks(): EngineEvents {
    return {
      onStateChanged: (state) => this.applySettings(state.settings),
      onLeverPulled: (result) => {
        if (result.leverJammed) {
          this.playTone(95, 0.14, 'sawtooth', 0.18);
          return;
        }
        this.playTone(120, 0.11, 'triangle', 0.16);
        this.playTone(210, 0.08, 'square', 0.05, 0.06);
      },
      onPatternScored: (_hit, cascadeIndex) => {
        const pitch = 290 * Math.pow(1.08, Math.min(cascadeIndex, 16));
        this.playTone(pitch, 0.12, 'triangle', 0.11);
      },
      onBlackoutTriggered: () => {
        this.playTone(68, 0.35, 'sawtooth', 0.22);
      },
      onFingerSevered: () => {
        this.playTone(880, 0.09, 'sawtooth', 0.14);
        this.playTone(82, 0.25, 'square', 0.22, 0.07);
      },
      onBrassSplintCast: () => {
        this.playTone(180, 0.18, 'triangle', 0.12);
      },
      onBreakerChanged: () => {
        this.playTone(340, 0.05, 'square', 0.07);
      },
      onDispatchSelected: () => {
        this.playTone(145, 0.15, 'sine', 0.14);
      },
    };
  }

  public playSwivel(): void {
    this.playTone(115, 0.09, 'triangle', 0.08);
    this.playTone(165, 0.06, 'sine', 0.04, 0.04);
  }

  public playClick(): void {
    this.playTone(420, 0.035, 'square', 0.04);
  }

  public destroy(): void {
    if (this.ctx) {
      void this.ctx.close().catch(() => {
        /* ignore close errors */
      });
      this.ctx = null;
    }
  }

  private playTone(
    frequencyHz: number,
    durationSec: number,
    type: OscillatorType,
    gainPeak: number,
    delaySec = 0,
  ): void {
    if (this.muted || !this.ctx || this.ctx.state !== 'running') return;
    const now = this.ctx.currentTime + delaySec;
    const osc = this.ctx.createOscillator();
    const gain = this.ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(frequencyHz, now);

    const level = Math.max(0.0001, gainPeak * this.masterVolume);
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(level, now + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + durationSec);

    osc.connect(gain);
    gain.connect(this.ctx.destination);
    osc.start(now);
    osc.stop(now + durationSec + 0.02);
  }
}
