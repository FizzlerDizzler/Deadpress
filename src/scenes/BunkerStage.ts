import { Application, Container } from 'pixi.js';
import {
  BUNKER_WALL_CLOCKWISE,
  type BunkerWall,
  type DeadpressEngine,
  type GameState,
} from '../contracts';
import { HEX } from '../ui/palette';
import { Wall1PressScene } from './Wall1PressScene';
import { Wall2CrucibleScene } from './Wall2CrucibleScene';
import { Wall3PneumaticScene } from './Wall3PneumaticScene';
import { Wall4BreakerScene } from './Wall4BreakerScene';
import type { BunkerWallScene } from './wallUtils';

export interface WallNeighbors {
  readonly left: BunkerWall;
  readonly right: BunkerWall;
}

/** Returns the adjacent walls when seated at the center swivel chair. */
export function getWallNeighbors(wall: BunkerWall): WallNeighbors {
  const idx = BUNKER_WALL_CLOCKWISE.indexOf(wall);
  const len = BUNKER_WALL_CLOCKWISE.length;
  return {
    left: BUNKER_WALL_CLOCKWISE[(idx - 1 + len) % len],
    right: BUNKER_WALL_CLOCKWISE[(idx + 1) % len],
  };
}

/**
 * Owns the PixiJS v8 Application and all 4 swivel bunker wall scenes.
 */
export class BunkerStage {
  private readonly host: HTMLElement;
  private readonly engine: DeadpressEngine;
  private readonly app = new Application();
  private readonly viewport = new Container();
  private readonly scenes: Record<BunkerWall, BunkerWallScene>;
  private activeWall: BunkerWall = 'press';
  private outgoingWall: BunkerWall | null = null;
  private transitionProgress = 1;
  private transitionDirection: -1 | 1 = 1;
  private transitionDurationSec = 0.22;
  private currentState: GameState;
  private onWallChange?: (wall: BunkerWall) => void;
  private resizeObserver: ResizeObserver | null = null;
  private width = 1280;
  private height = 720;
  private destroyed = false;

  public constructor(
    host: HTMLElement,
    engine: DeadpressEngine,
    onWallChange?: (wall: BunkerWall) => void,
  ) {
    this.host = host;
    this.engine = engine;
    this.onWallChange = onWallChange;
    this.currentState = engine.getState();
    this.scenes = {
      press: new Wall1PressScene(this.engine),
      crucible: new Wall2CrucibleScene(this.engine),
      pneumatic: new Wall3PneumaticScene(this.engine),
      breaker: new Wall4BreakerScene(this.engine),
    };
  }

  public async init(): Promise<void> {
    this.width = Math.max(320, this.host.clientWidth || window.innerWidth || 1280);
    this.height = Math.max(240, this.host.clientHeight || window.innerHeight || 720);

    await this.app.init({
      width: this.width,
      height: this.height,
      backgroundColor: HEX.charcoal,
      antialias: true,
      autoDensity: true,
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

  public getActiveWall(): BunkerWall {
    return this.activeWall;
  }

  public swivelLeft(): BunkerWall {
    const target = getWallNeighbors(this.activeWall).left;
    this.transitionTo(target, -1);
    return target;
  }

  public swivelRight(): BunkerWall {
    const target = getWallNeighbors(this.activeWall).right;
    this.transitionTo(target, 1);
    return target;
  }

  public goToWall(wall: BunkerWall): void {
    if (wall === this.activeWall) return;
    const neighbors = getWallNeighbors(this.activeWall);
    const direction: -1 | 1 = neighbors.left === wall ? -1 : 1;
    this.transitionTo(wall, direction);
  }

  public renderState(state: GameState): void {
    this.currentState = state;
    if (!this.app.renderer) return;
    for (const wall of BUNKER_WALL_CLOCKWISE) {
      this.scenes[wall].update(state, this.width, this.height);
    }
  }

  private transitionTo(target: BunkerWall, direction: -1 | 1): void {
    if (target === this.activeWall) return;
    const instant = this.currentState.settings.reducedFlashing;

    if (this.outgoingWall && this.outgoingWall !== target) {
      this.scenes[this.outgoingWall].view.visible = false;
      this.scenes[this.outgoingWall].view.x = 0;
    }

    this.outgoingWall = this.activeWall;
    this.activeWall = target;
    this.transitionDirection = direction;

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
    this.renderState(this.currentState);
    if (this.transitionProgress >= 1) {
      this.scenes[this.activeWall].view.x = 0;
    }
  };

  private tick(deltaSec: number): void {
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
