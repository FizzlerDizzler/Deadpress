import { Application, Container, Rectangle } from 'pixi.js';
import type { AudioBus } from '../audio/audioBus';
import {
  BUNKER_WALL_CLOCKWISE,
  isWall4Enabled,
  type BunkerWall,
  type DeadpressEngine,
  type EditorLineEvent,
  type GameState,
  type HandSide,
  type QuotaRevealEvent,
} from '../contracts';
import { PrintBunkerFilter } from '../shaders/printBunkerFilter';
import { HEX } from '../ui/palette';
import { Wall1PressScene } from './Wall1PressScene';
import { Wall2CrucibleScene } from './Wall2CrucibleScene';
import { Wall3PneumaticScene } from './Wall3PneumaticScene';
import { Wall4BreakerScene } from './Wall4BreakerScene';
import type { BunkerWallScene, StageJuiceHooks } from './wallUtils';

export interface WallNeighbors {
  readonly left: BunkerWall;
  readonly right: BunkerWall;
}

const JAM_WALL_ORDER: readonly [BunkerWall, BunkerWall, BunkerWall] = [
  'press',
  'pneumatic',
  'crucible',
] as const;

/** Returns the adjacent walls when seated at the center swivel chair. */
export function getWallNeighbors(wall: BunkerWall, jamMode = false): WallNeighbors {
  const order: readonly BunkerWall[] = jamMode ? JAM_WALL_ORDER : BUNKER_WALL_CLOCKWISE;
  const idx = Math.max(0, order.indexOf(wall));
  const len = order.length;
  return {
    left: order[(idx - 1 + len) % len],
    right: order[(idx + 1) % len],
  };
}

/**
 * Owns the PixiJS v8 WebGL Application, `PrintBunkerFilter` post-processing,
 * camera jolt / pitch / red-flash juice, and all 4 swivel bunker wall scenes.
 */
export class BunkerStage {
  private readonly host: HTMLElement;
  private readonly engine: DeadpressEngine;
  private readonly audio: AudioBus;
  private readonly app = new Application();
  private readonly viewport = new Container();
  private readonly scenes: Record<BunkerWall, BunkerWallScene>;
  private bunkerFilter: PrintBunkerFilter | null = null;

  private activeWall: BunkerWall = 'press';
  private outgoingWall: BunkerWall | null = null;
  private transitionProgress = 1;
  private transitionDirection: -1 | 1 = 1;
  private transitionDurationSec = 0.22;

  private shakeMagnitude = 0;
  private shakeClock = 0;
  private targetPitchY = 0;
  private currentPitchY = 0;
  private redFlash = 0;
  private shaderClock = 0;

  private currentState: GameState;
  private onWallChange?: (wall: BunkerWall) => void;
  private resizeObserver: ResizeObserver | null = null;
  private width = 1280;
  private height = 720;
  private destroyed = false;

  public constructor(
    host: HTMLElement,
    engine: DeadpressEngine,
    audio: AudioBus,
    onWallChange?: (wall: BunkerWall) => void,
    options?: {
      onPullVisualSettled?: () => void;
      onViewHeadline?: () => void;
    },
  ) {
    this.host = host;
    this.engine = engine;
    this.audio = audio;
    this.onWallChange = onWallChange;
    this.currentState = engine.getState();

    const juice: StageJuiceHooks = {
      audio: this.audio,
      triggerCameraJolt: (px) => this.triggerCameraJolt(px),
      setCameraPitchOffset: (offsetY) => {
        this.targetPitchY = offsetY;
      },
      triggerRedFlash: (intensity) => this.triggerRedFlash(intensity),
    };

    this.scenes = {
      press: new Wall1PressScene(this.engine, juice, {
        onPullVisualSettled: options?.onPullVisualSettled,
        onViewHeadline: options?.onViewHeadline,
      }),
      crucible: new Wall2CrucibleScene(this.engine, juice),
      pneumatic: new Wall3PneumaticScene(this.engine, juice),
      breaker: new Wall4BreakerScene(this.engine, juice),
    };
  }

  private isWall4Open(): boolean {
    return isWall4Enabled(this.currentState, this.engine);
  }

  public isJamMode(): boolean {
    return Boolean(this.engine.getJamSnapshot?.().jamRuleset ?? this.currentState.jamRuleset);
  }

  public isPressBusy(): boolean {
    const pressScene = this.scenes.press;
    return pressScene instanceof Wall1PressScene ? pressScene.isBusy() : false;
  }

  public showEditorReaction(event: EditorLineEvent): void {
    const pressScene = this.scenes.press;
    if (pressScene instanceof Wall1PressScene) {
      pressScene.showEditorReaction(event);
    }
  }

  public showHoldRefusal(reason: string): void {
    const pressScene = this.scenes.press;
    if (pressScene instanceof Wall1PressScene) {
      pressScene.showHoldRefusal(reason);
    }
  }

  public showQuotaReveal(reveal: QuotaRevealEvent): void {
    const pressScene = this.scenes.press;
    if (pressScene instanceof Wall1PressScene) {
      pressScene.showQuotaReveal(reveal);
    }
  }

  public chooseGuillotineHandShortcut(hand: HandSide): void {
    if (this.activeWall !== 'press') return;
    const pressScene = this.scenes.press;
    if (pressScene instanceof Wall1PressScene) {
      pressScene.chooseGuillotineHandShortcut(hand);
    }
  }

  public async init(): Promise<void> {
    this.width = Math.max(320, this.host.clientWidth || window.innerWidth || 1280);
    this.height = Math.max(240, this.host.clientHeight || window.innerHeight || 720);

    await this.app.init({
      width: this.width,
      height: this.height,
      backgroundColor: HEX.trueBlack,
      antialias: true,
      autoDensity: true,
      preference: 'webgl',
      resolution: Math.min(window.devicePixelRatio || 1, 2),
    });

    if (this.destroyed) {
      this.app.destroy(true, { children: true });
      return;
    }

    this.app.canvas.style.display = 'block';
    this.app.canvas.style.width = '100%';
    this.app.canvas.style.height = '100%';
    this.host.appendChild(this.app.canvas);

    this.app.stage.addChild(this.viewport);
    this.viewport.filterArea = new Rectangle(0, 0, this.width, this.height);
    try {
      this.bunkerFilter = new PrintBunkerFilter();
      this.bunkerFilter.applySettings(this.currentState.settings);
      this.bunkerFilter.spotlight = this.isJamMode() || this.activeWall === 'press';
      this.syncFilters();
    } catch {
      this.bunkerFilter = null;
    }

    for (const wall of BUNKER_WALL_CLOCKWISE) {
      const scene = this.scenes[wall];
      scene.view.visible = wall === this.activeWall;
      this.viewport.addChild(scene.view);
    }

    this.renderState(this.currentState);

    this.app.ticker.add((ticker) => {
      const deltaSec = Math.min(0.05, ticker.deltaMS / 1000);
      this.tick(deltaSec);
    });

    if (typeof ResizeObserver !== 'undefined') {
      this.resizeObserver = new ResizeObserver(() => this.handleResize());
      this.resizeObserver.observe(this.host);
    } else {
      window.addEventListener('resize', this.handleResize);
    }
  }

  public triggerPullShortcut(): void {
    if (this.activeWall !== 'press') return;
    const pressScene = this.scenes.press;
    if (pressScene instanceof Wall1PressScene) {
      pressScene.requestPull();
    } else {
      this.engine.pullLever();
    }
  }

  public getActiveWall(): BunkerWall {
    return this.activeWall;
  }

  public swivelLeft(): BunkerWall {
    const target = getWallNeighbors(this.activeWall, !this.isWall4Open()).left;
    this.transitionTo(target, -1);
    return target;
  }

  public swivelRight(): BunkerWall {
    const target = getWallNeighbors(this.activeWall, !this.isWall4Open()).right;
    this.transitionTo(target, 1);
    return target;
  }

  public goToWall(wall: BunkerWall): void {
    const wall4Open = this.isWall4Open();
    if (!wall4Open && wall === 'breaker') return;
    if (wall === this.activeWall) return;
    const neighbors = getWallNeighbors(this.activeWall, !wall4Open);
    const direction: -1 | 1 = neighbors.left === wall ? -1 : 1;
    this.transitionTo(wall, direction);
  }

  public triggerCameraJolt(pixels: number): void {
    const cap = this.currentState.settings.reducedFlashing ? 4 : 18;
    this.shakeMagnitude = Math.min(cap, Math.max(this.shakeMagnitude, pixels));
  }

  public triggerRedFlash(intensity: number): void {
    const clamped = Math.max(0, Math.min(1, intensity));
    this.redFlash = Math.max(this.redFlash, clamped);
    this.syncFilters();
  }

  public renderState(state: GameState): void {
    this.currentState = state;
    if (this.bunkerFilter) {
      this.bunkerFilter.applySettings(state.settings);
      this.bunkerFilter.spotlight = this.isJamMode() || this.activeWall === 'press';
      this.syncFilters();
    }
    if (!this.app.renderer) {
      if (this.activeWall === 'breaker' && !this.isWall4Open()) {
        this.activeWall = 'press';
        this.onWallChange?.('press');
      }
      return;
    }
    for (const wall of BUNKER_WALL_CLOCKWISE) {
      this.scenes[wall].update(state, this.width, this.height);
    }
    if (this.activeWall === 'breaker' && !this.isWall4Open()) {
      this.transitionTo('press', 1);
    }
  }

  private syncFilters(): void {
    if (!this.bunkerFilter) return;
    this.bunkerFilter.redFlash = this.redFlash;
    this.viewport.filters = this.bunkerFilter.isActive() ? [this.bunkerFilter] : null;
  }

  private transitionTo(target: BunkerWall, direction: -1 | 1): void {
    if (target === this.activeWall) return;
    const instant = this.currentState.settings.reducedFlashing;

    // Reset pitch tilt when leaving Wall 1
    if (target !== 'press') {
      this.targetPitchY = 0;
    }

    if (this.outgoingWall && this.outgoingWall !== target) {
      this.scenes[this.outgoingWall].view.visible = false;
      this.scenes[this.outgoingWall].view.x = 0;
    }

    this.outgoingWall = this.activeWall;
    this.activeWall = target;
    this.transitionDirection = direction;
    if (this.bunkerFilter) {
      this.bunkerFilter.spotlight = this.isJamMode() || target === 'press';
      this.syncFilters();
    }

    const incomingView = this.scenes[target].view;
    incomingView.visible = true;

    if (instant) {
      this.transitionProgress = 1;
      incomingView.x = 0;
      if (this.outgoingWall) {
        this.scenes[this.outgoingWall].view.visible = false;
        this.scenes[this.outgoingWall].view.x = 0;
      }
      this.outgoingWall = null;
    } else {
      this.transitionProgress = 0;
      incomingView.x = direction * this.width;
    }

    this.onWallChange?.(target);
  }

  private readonly handleResize = (): void => {
    if (this.destroyed || !this.app.renderer) return;
    const nextW = Math.max(320, this.host.clientWidth || window.innerWidth);
    const nextH = Math.max(240, this.host.clientHeight || window.innerHeight);
    if (nextW === this.width && nextH === this.height) return;
    this.width = nextW;
    this.height = nextH;
    this.app.renderer.resize(nextW, nextH);
    this.viewport.filterArea = new Rectangle(0, 0, nextW, nextH);
    this.renderState(this.currentState);
    if (this.transitionProgress >= 1) {
      this.scenes[this.activeWall].view.x = 0;
    }
  };

  private tick(deltaSec: number): void {
    // 1. Horizontal wall swivel easing
    if (this.transitionProgress < 1 && this.outgoingWall) {
      this.transitionProgress = Math.min(
        1,
        this.transitionProgress + deltaSec / this.transitionDurationSec,
      );
      const eased = 1 - Math.pow(1 - this.transitionProgress, 3);
      this.scenes[this.activeWall].view.x =
        (1 - eased) * this.transitionDirection * this.width;
      this.scenes[this.outgoingWall].view.x =
        -eased * this.transitionDirection * this.width;

      if (this.transitionProgress >= 1) {
        this.scenes[this.activeWall].view.x = 0;
        this.scenes[this.outgoingWall].view.visible = false;
        this.scenes[this.outgoingWall].view.x = 0;
        this.outgoingWall = null;
      }
    }

    // 2. Camera shake & downward Guillotine pitch damping
    this.shakeClock += deltaSec;
    this.currentPitchY += (this.targetPitchY - this.currentPitchY) * Math.min(1, deltaSec * 8);
    let joltX = 0;
    let joltY = 0;
    if (this.shakeMagnitude > 0.1) {
      joltX = Math.sin(this.shakeClock * 73) * this.shakeMagnitude;
      joltY = Math.cos(this.shakeClock * 61) * this.shakeMagnitude * 0.7;
      this.shakeMagnitude *= Math.pow(0.008, deltaSec);
    } else {
      this.shakeMagnitude = 0;
    }
    this.viewport.position.set(joltX, this.currentPitchY + joltY);

    // 3. WebGL shader uniform updates
    if (this.bunkerFilter) {
      if (!this.currentState.settings.reducedFlashing) {
        this.shaderClock += deltaSec;
        this.bunkerFilter.time = this.shaderClock;
      } else {
        this.bunkerFilter.time = 0;
      }
      if (this.redFlash > 0.001) {
        this.redFlash = Math.max(0, this.redFlash - deltaSec * 2.1);
        this.syncFilters();
      }
    }

    this.scenes[this.activeWall].tick(deltaSec);
    if (this.outgoingWall) {
      this.scenes[this.outgoingWall].tick(deltaSec);
    }
  }

  public destroy(): void {
    this.destroyed = true;
    this.resizeObserver?.disconnect();
    window.removeEventListener('resize', this.handleResize);
    for (const wall of BUNKER_WALL_CLOCKWISE) {
      this.scenes[wall].destroy();
    }
    try {
      this.app.destroy(true, { children: true });
    } catch {
      /* ignore teardown race if init was unfinished */
    }
  }
}
