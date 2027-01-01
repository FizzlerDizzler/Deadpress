import type { AudioBus } from '../audio/audioBus';
import type { BunkerWall, DeadpressEngine, GameState } from '../contracts';
import { getWallNeighbors } from '../scenes/BunkerStage';
import { WALL_META } from './palette';

const WALL_ORDER_TABS: readonly BunkerWall[] = [
  'press',
  'crucible',
  'pneumatic',
  'breaker',
] as const;

/** Optional temporary Sprint 1/2 stub-only controls passed only in stub mode. */
export interface StubControlsHook {
  triggerProofCheckMiss(): void;
  forceNearMissNextPull(): void;
}

export interface HudCallbacks {
  onSwivelLeft: () => void;
  onSwivelRight: () => void;
  onSelectWall: (wall: BunkerWall) => void;
  onPullShortcut: () => void;
  onUserGesture: () => void;
  stubControls?: StubControlsHook;
}

/**
 * Crisp 1920s industrial editorial DOM overlay pinned around the PixiJS stage:
 * - Top status bar (4 wall tabs, economy counters, hand counters, Settings button)
 * - Active Hand Penalty alert strip when fingers are lost
 * - Left & right screen-edge swivel arrows (`A` / `D`)
 * - Bottom typewriter-clacking Ticker-Tape strip
 * - Settings drawer (Halftone/CRT shader, 5-Bit Dither, Reduced Flashing, SFX Mute, Volume)
 */
export class HudOverlay {
  private readonly host: HTMLElement;
  private readonly engine: DeadpressEngine;
  private readonly audio: AudioBus;
  private readonly callbacks: HudCallbacks;
  private readonly root: HTMLDivElement;

  private readonly wallButtons = new Map<BunkerWall, HTMLButtonElement>();
  private readonly statImpressions: HTMLSpanElement;
  private readonly statStamps: HTMLSpanElement;
  private readonly statMult: HTMLSpanElement;
  private readonly statPressure: HTMLSpanElement;
  private readonly statHands: HTMLSpanElement;
  private readonly stubBadge: HTMLSpanElement;
  private readonly penaltyStrip: HTMLDivElement;

  private readonly leftArrowBtn: HTMLButtonElement;
  private readonly leftArrowLabel: HTMLSpanElement;
  private readonly rightArrowBtn: HTMLButtonElement;
  private readonly rightArrowLabel: HTMLSpanElement;

  private readonly tickerSpeaker: HTMLSpanElement;
  private readonly tickerText: HTMLSpanElement;
  private readonly tickerBar: HTMLElement;

  private readonly settingsDrawer: HTMLElement;
  private readonly toggleCrt: HTMLInputElement;
  private readonly toggleDither: HTMLInputElement;
  private readonly toggleReduced: HTMLInputElement;
  private readonly toggleMute: HTMLInputElement;
  private readonly volumeSlider: HTMLInputElement;
  private readonly volumeReadout: HTMLSpanElement;
  private readonly stubSection: HTMLDivElement | null = null;

  private activeWall: BunkerWall = 'press';
  private settingsOpen = false;
  private reducedFlashing = false;
  private lastTickerId: string | null = null;
  private typewriterTimer: number | null = null;

  public constructor(
    host: HTMLElement,
    engine: DeadpressEngine,
    audio: AudioBus,
    callbacks: HudCallbacks,
  ) {
    this.host = host;
    this.engine = engine;
    this.audio = audio;
    this.callbacks = callbacks;

    this.root = document.createElement('div');
    this.root.className = 'dp-hud-root';

    // --- TOP BAR ---
    const topBar = document.createElement('header');
    topBar.className = 'dp-topbar';

    const brand = document.createElement('div');
    brand.className = 'dp-brand';
    brand.textContent = 'DEADPRESS';
    topBar.appendChild(brand);

    const tabStrip = document.createElement('nav');
    tabStrip.className = 'dp-wall-tabs';
    tabStrip.setAttribute('aria-label', 'Bunker walls');
    for (const wall of WALL_ORDER_TABS) {
      const meta = WALL_META[wall];
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'dp-wall-tab';
      btn.dataset.wall = wall;
      btn.textContent = `[${meta.index}] ${meta.shortName}`;
      btn.title = `${meta.code}: ${meta.title}`;
      btn.addEventListener('click', () => {
        this.callbacks.onUserGesture();
        this.callbacks.onSelectWall(wall);
      });
      this.wallButtons.set(wall, btn);
      tabStrip.appendChild(btn);
    }
    topBar.appendChild(tabStrip);

    const stats = document.createElement('div');
    stats.className = 'dp-stats';

    this.statImpressions = this.createStatChip(stats, 'IMP', '0/0');
    this.statStamps = this.createStatChip(stats, 'STAMPS', '0');
    this.statMult = this.createStatChip(stats, 'MULT', '×1.00');
    this.statPressure = this.createStatChip(stats, 'PRESS', '0');
    this.statHands = this.createStatChip(stats, 'HANDS', 'L5 R5');

    this.stubBadge = document.createElement('span');
    this.stubBadge.className = 'dp-stub-badge';
    this.stubBadge.textContent = 'STUB';
    this.stubBadge.title = 'Temporary Stub Engine Adapter';
    stats.appendChild(this.stubBadge);

    const settingsBtn = document.createElement('button');
    settingsBtn.type = 'button';
    settingsBtn.className = 'dp-icon-btn';
    settingsBtn.textContent = 'SETTINGS';
    settingsBtn.addEventListener('click', () => {
      this.callbacks.onUserGesture();
      this.settingsOpen = !this.settingsOpen;
      this.settingsDrawer.hidden = !this.settingsOpen;
    });
    stats.appendChild(settingsBtn);

    topBar.appendChild(stats);
    this.root.appendChild(topBar);

    // --- ACTIVE HAND PENALTY STRIP ---
    this.penaltyStrip = document.createElement('div');
    this.penaltyStrip.className = 'dp-penalty-strip';
    this.penaltyStrip.hidden = true;
    this.root.appendChild(this.penaltyStrip);

    // --- LEFT & RIGHT SCREEN-EDGE SWIVEL ARROWS ---
    this.leftArrowBtn = document.createElement('button');
    this.leftArrowBtn.type = 'button';
    this.leftArrowBtn.className = 'dp-edge-arrow dp-edge-left';
    this.leftArrowBtn.setAttribute('aria-label', 'Swivel Left (A)');
    const leftChevron = document.createElement('span');
    leftChevron.className = 'dp-arrow-glyph';
    leftChevron.textContent = '◀';
    this.leftArrowLabel = document.createElement('span');
    this.leftArrowLabel.className = 'dp-arrow-label';
    this.leftArrowBtn.append(leftChevron, this.leftArrowLabel);
    this.leftArrowBtn.addEventListener('click', () => {
      this.callbacks.onUserGesture();
      this.callbacks.onSwivelLeft();
    });
    this.root.appendChild(this.leftArrowBtn);

    this.rightArrowBtn = document.createElement('button');
    this.rightArrowBtn.type = 'button';
    this.rightArrowBtn.className = 'dp-edge-arrow dp-edge-right';
    this.rightArrowBtn.setAttribute('aria-label', 'Swivel Right (D)');
    const rightChevron = document.createElement('span');
    rightChevron.className = 'dp-arrow-glyph';
    rightChevron.textContent = '▶';
    this.rightArrowLabel = document.createElement('span');
    this.rightArrowLabel.className = 'dp-arrow-label';
    this.rightArrowBtn.append(rightChevron, this.rightArrowLabel);
    this.rightArrowBtn.addEventListener('click', () => {
      this.callbacks.onUserGesture();
      this.callbacks.onSwivelRight();
    });
    this.root.appendChild(this.rightArrowBtn);

    // --- BOTTOM TICKER-TAPE STRIP ---
    this.tickerBar = document.createElement('footer');
    this.tickerBar.className = 'dp-ticker-bar';
    const tickerTag = document.createElement('span');
    tickerTag.className = 'dp-ticker-tag';
    tickerTag.textContent = 'TICKER';
    this.tickerSpeaker = document.createElement('span');
    this.tickerSpeaker.className = 'dp-ticker-speaker';
    this.tickerText = document.createElement('span');
    this.tickerText.className = 'dp-ticker-text';
    const keyHint = document.createElement('span');
    keyHint.className = 'dp-key-hint';
    keyHint.textContent = 'A / D SWIVEL · 1-4 WALL · SPACE PULL';
    this.tickerBar.append(tickerTag, this.tickerSpeaker, this.tickerText, keyHint);
    this.root.appendChild(this.tickerBar);

    // --- SETTINGS DRAWER ---
    this.settingsDrawer = document.createElement('aside');
    this.settingsDrawer.className = 'dp-settings-drawer';
    this.settingsDrawer.hidden = true;

    const drawerTitle = document.createElement('div');
    drawerTitle.className = 'dp-settings-title';
    drawerTitle.textContent = 'DISPLAY & AUDIO';
    this.settingsDrawer.appendChild(drawerTitle);

    this.toggleCrt = this.createToggle('Halftone / CRT Shader', (checked) => {
      this.engine.updateSettings({ crtHalftoneEnabled: checked });
    });
    this.toggleDither = this.createToggle('5-Bit Ordered Dither', (checked) => {
      this.engine.updateSettings({ ditherEnabled: checked });
    });
    this.toggleReduced = this.createToggle('Reduced Flashing', (checked) => {
      this.engine.updateSettings({ reducedFlashing: checked });
    });
    this.toggleMute = this.createToggle('Mute Web Audio SFX', (checked) => {
      this.engine.updateSettings({ sfxMuted: checked });
    });

    // Master Volume Slider
    const volWrap = document.createElement('div');
    volWrap.className = 'dp-slider-row';
    const volHeader = document.createElement('div');
    volHeader.className = 'dp-slider-header';
    const volLabel = document.createElement('span');
    volLabel.textContent = 'Master Volume';
    this.volumeReadout = document.createElement('span');
    this.volumeReadout.textContent = '65%';
    volHeader.append(volLabel, this.volumeReadout);

    this.volumeSlider = document.createElement('input');
    this.volumeSlider.type = 'range';
    this.volumeSlider.min = '0';
    this.volumeSlider.max = '100';
    this.volumeSlider.step = '5';
    this.volumeSlider.value = '65';
    this.volumeSlider.addEventListener('input', () => {
      this.callbacks.onUserGesture();
      const pct = Number(this.volumeSlider.value);
      this.volumeReadout.textContent = `${pct}%`;
      this.engine.updateSettings({ masterVolume: pct / 100 });
    });
    volWrap.append(volHeader, this.volumeSlider);
    this.settingsDrawer.appendChild(volWrap);

    // Optional Stub QA hooks (only displayed while running against temporary stub engine)
    if (this.callbacks.stubControls) {
      const section = document.createElement('div');
      section.className = 'dp-stub-qa';
      const qaTitle = document.createElement('div');
      qaTitle.className = 'dp-stub-qa-title';
      qaTitle.textContent = 'STUB QA CONTROLS';
      section.appendChild(qaTitle);

      const slowRollBtn = document.createElement('button');
      slowRollBtn.type = 'button';
      slowRollBtn.className = 'dp-qa-btn';
      slowRollBtn.textContent = 'STUB: QUEUE COL-5 SLOW-ROLL';
      slowRollBtn.addEventListener('click', () => {
        this.callbacks.onUserGesture();
        this.callbacks.stubControls?.forceNearMissNextPull();
        this.settingsOpen = false;
        this.settingsDrawer.hidden = true;
      });
      section.appendChild(slowRollBtn);

      const missBtn = document.createElement('button');
      missBtn.type = 'button';
      missBtn.className = 'dp-qa-btn is-danger';
      missBtn.textContent = 'STUB: TRIGGER PROOF MISS';
      missBtn.addEventListener('click', () => {
        this.callbacks.onUserGesture();
        this.callbacks.stubControls?.triggerProofCheckMiss();
        this.settingsOpen = false;
        this.settingsDrawer.hidden = true;
      });
      section.appendChild(missBtn);

      this.stubSection = section;
      this.settingsDrawer.appendChild(section);
    }

    const resetBtn = document.createElement('button');
    resetBtn.type = 'button';
    resetBtn.className = 'dp-reset-btn';
    resetBtn.textContent = 'RESET RUN';
    resetBtn.addEventListener('click', () => {
      this.callbacks.onUserGesture();
      this.engine.resetRun();
    });
    this.settingsDrawer.appendChild(resetBtn);

    this.root.appendChild(this.settingsDrawer);
    this.host.appendChild(this.root);

    window.addEventListener('keydown', this.handleKeyDown);
    this.setActiveWall(this.activeWall);
    this.update(engine.getState());
  }

  public setActiveWall(wall: BunkerWall): void {
    this.activeWall = wall;
    for (const [w, btn] of this.wallButtons.entries()) {
      btn.classList.toggle('is-active', w === wall);
    }
    const neighbors = getWallNeighbors(wall);
    this.leftArrowLabel.textContent = `[A] ${WALL_META[neighbors.left].shortName}`;
    this.rightArrowLabel.textContent = `[D] ${WALL_META[neighbors.right].shortName}`;
    this.root.dataset.activeWall = wall;
  }

  public update(state: GameState): void {
    this.reducedFlashing = state.settings.reducedFlashing;
    this.statImpressions.textContent = `${state.cycle.bankedImpressions}/${state.quota.finalQuota}`;
    this.statStamps.textContent = String(state.economy.brassStamps);
    this.statMult.textContent = `×${state.economy.editionMult.toFixed(2)}`;
    const pressureTotal = state.cycle.pressure + state.cycle.pityValvePressure;
    this.statPressure.textContent = String(pressureTotal);
    this.statHands.textContent = `L${state.hands.effectiveLeftFingers} R${state.hands.effectiveRightFingers}`;
    this.statHands.classList.toggle('is-danger', state.hands.totalFingersLost > 0);
    this.stubBadge.style.display = state.isStubMode ? 'inline-block' : 'none';
    if (this.stubSection) {
      this.stubSection.style.display = state.isStubMode ? 'flex' : 'none';
    }

    const activePenalties = state.hands.penalties.activePenalties;
    if (activePenalties.length > 0) {
      this.penaltyStrip.hidden = false;
      this.penaltyStrip.textContent = `HAND PENALTY: ${activePenalties.map((p) => p.label.toUpperCase()).join('  ·  ')}`;
    } else {
      this.penaltyStrip.hidden = true;
      this.penaltyStrip.textContent = '';
    }

    const latest = state.tickerLog[state.tickerLog.length - 1];
    if (latest && latest.id !== this.lastTickerId) {
      this.lastTickerId = latest.id;
      this.tickerSpeaker.textContent = `${latest.speakerLabel}:`;
      this.tickerBar.dataset.tone = latest.tone;
      this.playTickerTypewriter(latest.text);
    }

    this.toggleCrt.checked = state.settings.crtHalftoneEnabled;
    this.toggleDither.checked = state.settings.ditherEnabled;
    this.toggleReduced.checked = state.settings.reducedFlashing;
    this.toggleMute.checked = state.settings.sfxMuted;
    const pct = Math.round(state.settings.masterVolume * 100);
    this.volumeSlider.value = String(pct);
    this.volumeReadout.textContent = `${pct}%`;
  }

  private playTickerTypewriter(fullText: string): void {
    if (this.typewriterTimer !== null) {
      window.clearInterval(this.typewriterTimer);
      this.typewriterTimer = null;
    }
    if (this.reducedFlashing || fullText.length === 0) {
      this.tickerText.textContent = fullText;
      return;
    }
    let cursor = 0;
    this.tickerText.textContent = '';
    let tickCount = 0;
    this.typewriterTimer = window.setInterval(() => {
      cursor = Math.min(fullText.length, cursor + 2);
      this.tickerText.textContent = fullText.slice(0, cursor);
      tickCount += 1;
      if (tickCount % 3 === 1) {
        this.audio.playTickerClick();
      }
      if (cursor >= fullText.length && this.typewriterTimer !== null) {
        window.clearInterval(this.typewriterTimer);
        this.typewriterTimer = null;
      }
    }, 18);
  }

  private createStatChip(
    parent: HTMLElement,
    label: string,
    initialValue: string,
  ): HTMLSpanElement {
    const chip = document.createElement('div');
    chip.className = 'dp-stat-chip';
    const l = document.createElement('span');
    l.className = 'dp-stat-label';
    l.textContent = label;
    const v = document.createElement('span');
    v.className = 'dp-stat-value';
    v.textContent = initialValue;
    chip.append(l, v);
    parent.appendChild(chip);
    return v;
  }

  private createToggle(
    labelText: string,
    onChange: (checked: boolean) => void,
  ): HTMLInputElement {
    const row = document.createElement('label');
    row.className = 'dp-toggle-row';
    const input = document.createElement('input');
    input.type = 'checkbox';
    input.addEventListener('change', () => {
      this.callbacks.onUserGesture();
      onChange(input.checked);
    });
    const text = document.createElement('span');
    text.textContent = labelText;
    row.append(input, text);
    this.settingsDrawer.appendChild(row);
    return input;
  }

  private readonly handleKeyDown = (event: KeyboardEvent): void => {
    const target = event.target as HTMLElement | null;
    if (
      target &&
      (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA' || target.isContentEditable)
    ) {
      return;
    }
    const key = event.key.toLowerCase();
    if (key === 'a' || event.key === 'ArrowLeft') {
      event.preventDefault();
      this.callbacks.onUserGesture();
      this.callbacks.onSwivelLeft();
    } else if (key === 'd' || event.key === 'ArrowRight') {
      event.preventDefault();
      this.callbacks.onUserGesture();
      this.callbacks.onSwivelRight();
    } else if (key === '1') {
      this.callbacks.onUserGesture();
      this.callbacks.onSelectWall('press');
    } else if (key === '2') {
      this.callbacks.onUserGesture();
      this.callbacks.onSelectWall('crucible');
    } else if (key === '3') {
      this.callbacks.onUserGesture();
      this.callbacks.onSelectWall('pneumatic');
    } else if (key === '4') {
      this.callbacks.onUserGesture();
      this.callbacks.onSelectWall('breaker');
    } else if (event.code === 'Space' && this.activeWall === 'press') {
      event.preventDefault();
      this.callbacks.onUserGesture();
      this.callbacks.onPullShortcut();
    }
  };

  public destroy(): void {
    if (this.typewriterTimer !== null) {
      window.clearInterval(this.typewriterTimer);
      this.typewriterTimer = null;
    }
    window.removeEventListener('keydown', this.handleKeyDown);
    this.root.remove();
  }
}
