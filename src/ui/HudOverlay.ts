import type { AudioBus } from '../audio/audioBus';
import {
  isWall4Enabled,
  type BunkerWall,
  type CensorDecree,
  type DeadpressEngine,
  type GameState,
  type HandSide,
  type TickerMessage,
} from '../contracts';
import { getWallNeighbors } from '../scenes/BunkerStage';
import { WALL_META } from './palette';
import { TickerTapeBox } from './TickerTapeBox';

const ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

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
  cycleSampleDecree?(): void;
  spawnSampleLivingSlug?(): void;
  toggleSampleDispatchRoutes?(): void;
  toggleSampleLoadouts?(): void;
}

export interface HudCallbacks {
  onSwivelLeft: () => void;
  onSwivelRight: () => void;
  onSelectWall: (wall: BunkerWall) => void;
  onPullShortcut: () => void;
  onChooseHandShortcut?: (hand: HandSide) => void;
  onUserGesture: () => void;
  jamMode?: boolean;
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
  private readonly decreePill: HTMLSpanElement;
  private readonly stubBadge: HTMLSpanElement;
  private readonly penaltyStrip: HTMLDivElement;

  private readonly leftArrowBtn: HTMLButtonElement;
  private readonly leftArrowLabel: HTMLSpanElement;
  private readonly rightArrowBtn: HTMLButtonElement;
  private readonly rightArrowLabel: HTMLSpanElement;

  private readonly tickerBox: TickerTapeBox;

  private readonly settingsBtn: HTMLButtonElement;
  private readonly settingsDrawer: HTMLElement;
  private readonly toggleCrt: HTMLInputElement;
  private readonly toggleDither: HTMLInputElement;
  private readonly toggleReduced: HTMLInputElement;
  private readonly toggleMute: HTMLInputElement;
  private readonly toggleEscapeMode: HTMLInputElement | null = null;
  private readonly volumeSlider: HTMLInputElement;
  private readonly volumeReadout: HTMLSpanElement;
  private readonly stubSection: HTMLDivElement | null = null;

  private activeWall: BunkerWall = 'press';
  private settingsOpen = false;
  private lastDecree: CensorDecree | undefined;
  private readonly jamMode: boolean;
  private readonly unsubscribeEngine: () => void;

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
    this.jamMode = Boolean(callbacks.jamMode);

    this.root = document.createElement('div');
    this.root.className = 'dp-hud-root';
    this.root.dataset.jamDark = this.jamMode ? 'true' : 'false';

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
      const label = this.jamMode && wall === 'pneumatic' ? 'SHOP' : meta.shortName;
      btn.textContent = `[${meta.index}] ${label}`;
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

    this.decreePill = document.createElement('span');
    this.decreePill.className = 'dp-decree-pill';
    this.decreePill.style.display = 'none';
    this.decreePill.style.pointerEvents = 'auto';
    this.decreePill.style.padding = '3px 8px';
    this.decreePill.style.borderRadius = '2px';
    this.decreePill.style.fontSize = '10px';
    this.decreePill.style.fontWeight = '700';
    this.decreePill.style.letterSpacing = '0.08em';
    this.decreePill.style.whiteSpace = 'nowrap';
    this.decreePill.style.overflow = 'hidden';
    this.decreePill.style.textOverflow = 'ellipsis';
    this.decreePill.style.maxWidth = 'clamp(110px, 16vw, 230px)';
    this.decreePill.style.minWidth = '0';
    this.decreePill.style.flexShrink = '1';
    this.decreePill.style.cursor = 'help';
    stats.appendChild(this.decreePill);

    this.stubBadge = document.createElement('span');
    this.stubBadge.className = 'dp-stub-badge';
    this.stubBadge.textContent = 'STUB';
    this.stubBadge.title = 'Temporary Stub Engine Adapter';
    stats.appendChild(this.stubBadge);

    this.settingsBtn = document.createElement('button');
    this.settingsBtn.type = 'button';
    this.settingsBtn.className = 'dp-icon-btn';
    this.settingsBtn.textContent = 'SETTINGS';
    this.settingsBtn.setAttribute('aria-expanded', 'false');
    this.settingsBtn.addEventListener('click', () => {
      this.callbacks.onUserGesture();
      this.settingsOpen = !this.settingsOpen;
      this.settingsDrawer.hidden = !this.settingsOpen;
      this.settingsBtn.setAttribute('aria-expanded', String(this.settingsOpen));
    });
    stats.appendChild(this.settingsBtn);

    topBar.appendChild(stats);
    this.root.appendChild(topBar);

    // --- ACTIVE HAND PENALTY STRIP ---
    this.penaltyStrip = document.createElement('div');
    this.penaltyStrip.className = 'dp-penalty-strip';
    this.penaltyStrip.setAttribute('role', 'status');
    this.penaltyStrip.setAttribute('aria-live', 'polite');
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

    // --- BOTTOM TICKER-TAPE PRINTER & EXPANDABLE DIALOGUE LOG ---
    this.tickerBox = new TickerTapeBox(this.audio, this.jamMode);
    this.root.appendChild(this.tickerBox.root);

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
    const toggleMusicMute = this.createToggle('Mute Music (Lyria)', (checked) => {
      this.audio.setMusicMuted(checked);
    });
    toggleMusicMute.checked = this.audio.isMusicMuted();

    if (typeof this.engine.setBunkerEscapeMode === 'function') {
      this.toggleEscapeMode = this.createToggle(
        'Full Bunker Escape (Wall 4 Puzzle)',
        (checked) => {
          this.engine.setBunkerEscapeMode?.(checked);
        },
      );
    }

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

      const qaActions: readonly { label: string; danger?: boolean; run: () => void }[] = [
        {
          label: 'STUB: CYCLE CENSOR DECREE',
          run: () => this.callbacks.stubControls?.cycleSampleDecree?.(),
        },
        {
          label: 'STUB: SPAWN LIVING SLUG',
          run: () => this.callbacks.stubControls?.spawnSampleLivingSlug?.(),
        },
        {
          label: 'STUB: TOGGLE DISPATCH ROUTES',
          run: () => this.callbacks.stubControls?.toggleSampleDispatchRoutes?.(),
        },
        {
          label: 'STUB: TOGGLE LOADOUTS',
          run: () => this.callbacks.stubControls?.toggleSampleLoadouts?.(),
        },
      ];
      for (const qa of qaActions) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = qa.danger ? 'dp-qa-btn is-danger' : 'dp-qa-btn';
        btn.textContent = qa.label;
        btn.addEventListener('click', () => {
          this.callbacks.onUserGesture();
          qa.run();
        });
        section.appendChild(btn);
      }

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

    this.unsubscribeEngine = this.engine.subscribe({
      onSlugMutated: (slug) => {
        const moodTag = slug.angered ? 'ANGERED' : slug.mood.toUpperCase();
        const loc = slug.cell
          ? ` [COL ${ROMAN_COLS[slug.cell.col] ?? slug.cell.col + 1} ROW ${slug.cell.row + 1}]`
          : '';
        const effectText = slug.angered
          ? slug.def.angeredEffectDescription
          : slug.def.effectDescription;
        const msg = slug.speechLine
          ? `${moodTag}${loc} -- "${slug.speechLine}"`
          : `${moodTag}${loc} -- ${effectText}`;
        const tone: TickerMessage['tone'] =
          slug.angered || slug.mood === 'angered'
            ? 'danger'
            : slug.mood === 'uneasy'
              ? 'warning'
              : slug.mood === 'mocking'
                ? 'whisper'
                : 'neutral';
        this.tickerBox.pushTransientNotice(slug.def.name.toUpperCase(), msg, tone);
      },
    });

    window.addEventListener('keydown', this.handleKeyDown);
    window.addEventListener('resize', this.handleResize);
    this.setActiveWall(this.activeWall);
    this.update(engine.getState());
  }

  private syncWallNavChrome(state: GameState): void {
    const wall4Open = isWall4Enabled(state, this.engine);
    const isJam = Boolean(
      this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset ?? this.jamMode,
    );
    this.root.dataset.jamDark = isJam ? 'true' : 'false';
    const breakerBtn = this.wallButtons.get('breaker');
    if (breakerBtn) {
      breakerBtn.hidden = !wall4Open;
      breakerBtn.style.display = wall4Open ? '' : 'none';
    }
    const pneuBtn = this.wallButtons.get('pneumatic');
    if (pneuBtn) {
      pneuBtn.textContent = `[${WALL_META.pneumatic.index}] ${isJam ? 'SHOP' : WALL_META.pneumatic.shortName}`;
    }
    const neighbors = getWallNeighbors(this.activeWall, !wall4Open);
    const leftName =
      isJam && neighbors.left === 'pneumatic' ? 'SHOP' : WALL_META[neighbors.left].shortName;
    const rightName =
      isJam && neighbors.right === 'pneumatic' ? 'SHOP' : WALL_META[neighbors.right].shortName;
    this.leftArrowLabel.textContent = `[A] ${leftName}`;
    this.rightArrowLabel.textContent = `[D] ${rightName}`;
    this.tickerBox.setWallHintCount(wall4Open ? 4 : 3);
  }

  private formatDecreePillLabel(title: string): string {
    const upper = title.trim().toUpperCase();
    const isNarrow = typeof window !== 'undefined' && window.innerWidth < 1400;
    if (!isNarrow) {
      return `DECREE: ${upper}`;
    }
    const trimmed = upper
      .replace(/\s+(DIRECTIVE|ORDER|EDICT|LAW|DECREE|MANDATE|PROTOCOL)$/i, '')
      .trim();
    if (trimmed.length <= 20) {
      return `DECREE: ${trimmed}`;
    }
    const words = trimmed.split(/\s+/);
    let short = '';
    for (const word of words) {
      const candidate = short ? `${short} ${word}` : word;
      if (candidate.length > 18 && short.length > 0) break;
      short = candidate;
    }
    return `DECREE: ${short}`;
  }

  private syncDecreePill(decree: CensorDecree | undefined): void {
    this.lastDecree = decree;
    if (!decree) {
      this.decreePill.style.display = 'none';
      this.decreePill.textContent = '';
      this.decreePill.title = '';
      return;
    }
    this.decreePill.style.display = 'inline-block';
    this.decreePill.textContent = this.formatDecreePillLabel(decree.title);
    const isNarrow = typeof window !== 'undefined' && window.innerWidth < 1400;
    this.decreePill.style.maxWidth = isNarrow ? '230px' : '280px';
    const suffix = decree.penaltyTag ? ` (${decree.penaltyTag})` : '';
    this.decreePill.title = `${decree.title} [${decree.severity.toUpperCase()}] -- ${decree.ruleSummary}${suffix}`;
    if (decree.severity === 'lethal') {
      this.decreePill.style.background = '#6A0A11';
      this.decreePill.style.border = '1px solid #C1121F';
      this.decreePill.style.color = '#E8DEC8';
    } else if (decree.severity === 'strict') {
      this.decreePill.style.background = '#161618';
      this.decreePill.style.border = '1px solid #C1121F';
      this.decreePill.style.color = '#E09F3E';
    } else {
      this.decreePill.style.background = '#161618';
      this.decreePill.style.border = '1px solid #B08D57';
      this.decreePill.style.color = '#E09F3E';
    }
  }

  public setActiveWall(wall: BunkerWall): void {
    this.activeWall = wall;
    for (const [w, btn] of this.wallButtons.entries()) {
      btn.classList.toggle('is-active', w === wall);
    }
    this.syncWallNavChrome(this.engine.getState());
    this.root.dataset.activeWall = wall;
  }

  public update(state: GameState): void {
    const totalImp = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    this.statImpressions.textContent =
      state.cycle.unbankedImpressions > 0
        ? `${totalImp}/${state.quota.finalQuota} (+${state.cycle.unbankedImpressions})`
        : `${totalImp}/${state.quota.finalQuota}`;
    this.statStamps.textContent = String(state.economy.brassStamps);
    this.statMult.textContent = `x${state.economy.editionMult.toFixed(2)}`;
    const pressureTotal = state.cycle.pressure + state.cycle.pityValvePressure;
    this.statPressure.textContent = String(pressureTotal);
    this.statHands.textContent = `L${state.hands.effectiveLeftFingers} R${state.hands.effectiveRightFingers}`;
    this.statHands.classList.toggle('is-danger', state.hands.totalFingersLost > 0);
    this.stubBadge.style.display = state.isStubMode ? 'inline-block' : 'none';
    if (this.stubSection) {
      this.stubSection.style.display = state.isStubMode ? 'flex' : 'none';
    }

    const activeDecree =
      state.quota.activeDecree ?? this.engine.getJamSnapshot?.().activeDecree;
    this.syncDecreePill(activeDecree);
    this.syncWallNavChrome(state);

    const alerts: string[] = [];
    if (state.cycle.isOvertime) {
      alerts.push('OVERTIME CYCLE');
    }
    for (const p of state.hands.penalties.activePenalties) {
      alerts.push(p.label.toUpperCase());
    }
    if (alerts.length > 0) {
      this.penaltyStrip.hidden = false;
      this.penaltyStrip.textContent = `${state.cycle.isOvertime && state.hands.penalties.activePenalties.length === 0 ? 'STATUS' : 'HAND PENALTY'}: ${alerts.join('  |  ')}`;
    } else {
      this.penaltyStrip.hidden = true;
      this.penaltyStrip.textContent = '';
    }

    const wall4Open = isWall4Enabled(state, this.engine);
    this.tickerBox.update(state, wall4Open ? 4 : 3);

    this.toggleCrt.checked = state.settings.crtHalftoneEnabled;
    this.toggleDither.checked = state.settings.ditherEnabled;
    this.toggleReduced.checked = state.settings.reducedFlashing;
    this.toggleMute.checked = state.settings.sfxMuted;
    if (this.toggleEscapeMode) {
      const isJam = Boolean(
        this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset ?? this.jamMode,
      );
      this.toggleEscapeMode.checked = !isJam;
    }
    const pct = Math.round(state.settings.masterVolume * 100);
    this.volumeSlider.value = String(pct);
    this.volumeReadout.textContent = `${pct}%`;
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
    } else if (key === '4' && isWall4Enabled(this.engine.getState(), this.engine)) {
      this.callbacks.onUserGesture();
      this.callbacks.onSelectWall('breaker');
    } else if (
      (key === 'l' || key === 'r') &&
      this.activeWall === 'press' &&
      this.engine.getState().phase === 'guillotine_choice'
    ) {
      event.preventDefault();
      this.callbacks.onUserGesture();
      this.callbacks.onChooseHandShortcut?.(key === 'l' ? 'left' : 'right');
    } else if (event.key === 'Escape') {
      if (this.settingsOpen) {
        this.settingsOpen = false;
        this.settingsDrawer.hidden = true;
        this.settingsBtn.setAttribute('aria-expanded', 'false');
      }
      if (this.tickerBox.isLogOpen()) {
        this.tickerBox.closeLog();
      }
    } else if (key === 't') {
      this.callbacks.onUserGesture();
      this.tickerBox.toggleLog();
    } else if (event.code === 'Space' && this.activeWall === 'press') {
      event.preventDefault();
      this.callbacks.onUserGesture();
      this.callbacks.onPullShortcut();
    }
  };

  private readonly handleResize = (): void => {
    this.syncDecreePill(this.lastDecree);
  };

  public destroy(): void {
    this.unsubscribeEngine();
    this.tickerBox.destroy();
    window.removeEventListener('keydown', this.handleKeyDown);
    window.removeEventListener('resize', this.handleResize);
    this.root.remove();
  }
}
