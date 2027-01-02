import { Container, Graphics, Text } from 'pixi.js';
import {
  PRESS_COLS,
  PRESS_ROWS,
  type GameState,
  type GlyphDef,
  type GlyphId,
  type PressCol,
  type PressGrid,
  type PressRow,
  type PullResult,
  type ScoringPatternHit,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import { makeText, type StageJuiceHooks } from './wallUtils';

export type PressAnimPhase =
  | 'idle'
  | 'spinning'
  | 'blackout_reveal'
  | 'tally_cascade'
  | 'final_hold';

export interface MatrixGeometry {
  readonly x: number;
  readonly y: number;
  readonly colW: number;
  readonly colGap: number;
  readonly cellAreaY: number;
  readonly cellAreaH: number;
  readonly cellH: number;
  readonly rowGap: number;
}

interface ReelColumnVisual {
  readonly col: PressCol;
  readonly windowX: number;
  readonly windowFrame: Graphics;
  readonly stripContainer: Container;
  readonly cells: {
    bg: Graphics;
    symbol: Text;
    label: Text;
  }[];
  stopped: boolean;
  stopTimeSec: number;
  scrollOffsetPx: number;
  speedPxPerSec: number;
  bounceOffsetPx: number;
  bounceVel: number;
  glyphRingIdx: number;
}

/**
 * Animated 5×3 Brass Linotype Press controller:
 * - Masked vertical spinning reel-cylinders with staggered left-to-right stops (0.9s..1.6s)
 * - 65% speed slow-roll on Column 5 with rising whirr & NEAR MISS telegraph
 * - Accelerating rising-pitch (+8%/pattern) tally cascade (x2 after #8, rapid after #14)
 * - 1.8s final-pattern ink-stamp hold + camera jolt
 * - Redacted Bar rattle & Censor Blackout shutter slam
 */
export class PressAnimator {
  public readonly view = new Container();

  private readonly juice: StageJuiceHooks;
  private readonly onRollingTally?: (deltaImpressions: number) => void;
  private readonly onSequenceComplete?: () => void;
  private readonly onPullPayout?: (pull: PullResult) => void;

  private geom: MatrixGeometry | null = null;
  private reels: ReelColumnVisual[] = [];
  private highlightLayer = new Graphics();
  private bannerGroup = new Container();
  private effectsGroup = new Container();
  private blackoutLayer = new Container();
  private slowRollTag: Container | null = null;

  private glyphCatalog: Partial<Readonly<Record<GlyphId, GlyphDef>>> = {};
  private glyphOrder: GlyphId[] = [];
  private maniculeValueOverride: number | null = null;
  private reducedFlashing = false;

  private phase: PressAnimPhase = 'idle';
  private activePull: PullResult | null = null;
  private phaseTimer = 0;
  private slowRollActive = false;
  private cascadeIndex = -1;
  private cascadeTimer = 0;
  private rollingTotal = 0;
  private lastKnownPullIndex = 0;
  private currentGrid: PressGrid | null = null;

  private static readonly BASE_STOPS: readonly [number, number, number, number, number] = [
    0.9, 1.07, 1.24, 1.42, 1.6,
  ];
  private static readonly SLOW_ROLL_COL5_STOP = 2.55;
  private static readonly BASE_SPIN_SPEED = 780; // px/sec

  public constructor(
    juice: StageJuiceHooks,
    onRollingTally?: (deltaImpressions: number) => void,
    onSequenceComplete?: () => void,
    onPullPayout?: (pull: PullResult) => void,
  ) {
    this.juice = juice;
    this.onRollingTally = onRollingTally;
    this.onSequenceComplete = onSequenceComplete;
    this.onPullPayout = onPullPayout;
  }

  public getPhase(): PressAnimPhase {
    return this.phase;
  }

  public isBusy(): boolean {
    return this.phase !== 'idle';
  }

  public getLastPullIndex(): number {
    return this.lastKnownPullIndex;
  }

  /** Resets animation state cleanly when a new run begins. */
  public reset(): void {
    this.juice.audio.stopSlowRollWhirr();
    this.phase = 'idle';
    this.activePull = null;
    this.currentGrid = null;
    this.lastKnownPullIndex = 0;
    this.phaseTimer = 0;
    this.slowRollActive = false;
    this.cascadeIndex = -1;
    this.cascadeTimer = 0;
    this.rollingTotal = 0;
    this.clearOverlays();
  }

  /** Rebuilds reel geometry whenever the viewport resizes or Wall 1 redraws. */
  public build(state: GameState, geom: MatrixGeometry, maniculeValue?: number): void {
    this.geom = geom;
    this.glyphCatalog = state.glyphCatalog;
    this.glyphOrder = Object.keys(state.glyphCatalog);
    this.maniculeValueOverride = typeof maniculeValue === 'number' ? maniculeValue : null;
    this.reducedFlashing = state.settings.reducedFlashing;

    // Reset display list cleanly (preserving animation phase timers if mid-pull).
    this.view.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.reels = [];
    this.highlightLayer = new Graphics();
    this.bannerGroup = new Container();
    this.effectsGroup = new Container();
    this.blackoutLayer = new Container();
    this.slowRollTag = null;

    const grid = this.currentGrid ?? state.lastPull?.grid ?? null;

    for (let col = 0; col < PRESS_COLS; col += 1) {
      const cx = geom.x + col * (geom.colW + geom.colGap);
      const isHeld = state.cycle.heldColumns[col];

      // Column window frame (deep cast-iron cylinder recess)
      const frame = new Graphics();
      frame
        .roundRect(cx - 2, geom.cellAreaY - 2, geom.colW + 4, geom.cellAreaH + 4, 4)
        .fill({ color: HEX.trueBlack })
        .roundRect(cx, geom.cellAreaY, geom.colW, geom.cellAreaH, 3)
        .fill({ color: HEX.ironDark })
        .stroke({ color: isHeld ? HEX.amber : HEX.brass, width: isHeld ? 2 : 1.5 });
      this.view.addChild(frame);

      // Clip mask matching cylinder window interior
      const mask = new Graphics();
      mask.rect(cx + 2, geom.cellAreaY + 2, geom.colW - 4, geom.cellAreaH - 4).fill({
        color: 0xffffff,
      });
      this.view.addChild(mask);

      const strip = new Container();
      strip.mask = mask;
      strip.position.set(cx, geom.cellAreaY);
      this.view.addChild(strip);

      // 3D cylindrical metal drum shading overlay (dark side cheeks + top/bottom roll-off)
      const drumShade = new Graphics();
      const sideW = Math.max(8, Math.round(geom.colW * 0.14));
      drumShade
        .rect(cx + 2, geom.cellAreaY + 2, sideW, geom.cellAreaH - 4)
        .fill({ color: HEX.trueBlack, alpha: 0.42 });
      drumShade
        .rect(cx + geom.colW - sideW - 2, geom.cellAreaY + 2, sideW, geom.cellAreaH - 4)
        .fill({ color: HEX.trueBlack, alpha: 0.46 });
      // Subtle specular center band running down curved cylinder
      drumShade
        .rect(cx + Math.round(geom.colW * 0.34), geom.cellAreaY + 2, Math.round(geom.colW * 0.24), geom.cellAreaH - 4)
        .fill({ color: HEX.lampHot, alpha: 0.045 });
      // Top & bottom curved roll-off shadows
      const rollH = Math.max(14, Math.round(geom.cellAreaH * 0.14));
      drumShade
        .rect(cx + 2, geom.cellAreaY + 2, geom.colW - 4, rollH)
        .fill({ color: HEX.trueBlack, alpha: 0.42 });
      drumShade
        .rect(cx + 2, geom.cellAreaY + geom.cellAreaH - rollH - 2, geom.colW - 4, rollH)
        .fill({ color: HEX.trueBlack, alpha: 0.48 });
      // Inner thin highlight line catching overhead lamp
      drumShade
        .rect(cx + 3, geom.cellAreaY + 2, geom.colW - 6, 1.5)
        .fill({ color: HEX.amber, alpha: 0.3 });
      drumShade.eventMode = 'none';
      this.view.addChild(drumShade);

      // 4 visible slots per reel strip (3 on-screen + 1 wrap cell for smooth downward spin)
      const cells: ReelColumnVisual['cells'] = [];
      for (let slot = 0; slot < PRESS_ROWS + 1; slot += 1) {
        const bg = new Graphics();
        const symbol = makeText(
          '•',
          {
            fontFamily: FONT_STACK.glyph,
            fontSize: Math.max(24, Math.min(54, Math.round(geom.cellH * 0.5))),
            fontWeight: 'bold',
            fill: HEX.amber,
          },
          geom.colW / 2,
          geom.cellH * 0.42,
        );
        const label = makeText(
          '',
          {
            fontSize: Math.max(11, Math.min(16, Math.round(geom.cellH * 0.145))),
            fontWeight: 'bold',
            fill: HEX.newsprintDim,
          },
          geom.colW / 2,
          geom.cellH - Math.max(11, Math.round(geom.cellH * 0.135)),
        );
        const rowWrap = new Container();
        rowWrap.position.set(0, slot * (geom.cellH + geom.rowGap));
        rowWrap.addChild(bg, symbol, label);
        strip.addChild(rowWrap);
        cells.push({ bg, symbol, label });
      }

      const rv: ReelColumnVisual = {
        col: col as PressCol,
        windowX: cx,
        windowFrame: frame,
        stripContainer: strip,
        cells,
        stopped: this.phase !== 'spinning' || isHeld,
        stopTimeSec: PressAnimator.BASE_STOPS[col],
        scrollOffsetPx: 0,
        speedPxPerSec: PressAnimator.BASE_SPIN_SPEED,
        bounceOffsetPx: 0,
        bounceVel: 0,
        glyphRingIdx: col * 3,
      };
      this.reels.push(rv);
      this.paintColumnRest(rv, grid, state);
    }

    // Slow-roll telegraph tag replacing COL V header solidly (no ghosting)
    const col5X = geom.x + 4 * (geom.colW + geom.colGap);
    const slowTag = new Container();
    const tagBg = new Graphics();
    const tagH = Math.max(20, Math.round(geom.cellAreaY - geom.y - 3));
    tagBg
      .roundRect(col5X, geom.y, geom.colW, tagH, 2)
      .fill({ color: HEX.amber })
      .stroke({ color: HEX.ironDark, width: 1 });
    slowTag.addChild(
      tagBg,
      makeText(
        'SLOW ROLL 65%',
        {
          fontSize: Math.max(10, Math.min(14, Math.round(geom.cellH * 0.13))),
          fontWeight: 'bold',
          fill: HEX.ironDark,
          letterSpacing: 0.5,
        },
        col5X + geom.colW / 2,
        geom.y + tagH / 2,
      ),
    );
    slowTag.visible = this.slowRollActive;
    this.slowRollTag = slowTag;
    this.view.addChild(slowTag);

    this.view.addChild(this.highlightLayer);
    this.view.addChild(this.blackoutLayer);
    this.view.addChild(this.effectsGroup);
    this.view.addChild(this.bannerGroup);
  }

  /** Kicks off the animated pull sequence whenever `state.lastPull.pullIndex` advances. */
  public startPull(result: PullResult, state: GameState, maniculeValue?: number): void {
    this.lastKnownPullIndex = result.pullIndex;
    this.activePull = result;
    this.glyphCatalog = state.glyphCatalog;
    this.glyphOrder = Object.keys(state.glyphCatalog);
    if (typeof maniculeValue === 'number') {
      this.maniculeValueOverride = maniculeValue;
    }
    this.reducedFlashing = state.settings.reducedFlashing;
    this.rollingTotal = 0;
    this.cascadeIndex = -1;
    this.cascadeTimer = 0;
    this.slowRollActive = false;
    this.clearOverlays();

    if (result.leverJammed) {
      this.phase = 'idle';
      this.juice.triggerCameraJolt(5);
      this.showCenterBanner('LEVER JAMMED — PULL AGAIN', HEX.censorRed, HEX.ironDark);
      this.onSequenceComplete?.();
      return;
    }

    this.currentGrid = result.grid;
    this.phase = 'spinning';
    this.phaseTimer = 0;

    this.juice.audio.playLeverClunk(state.hands.penalties.leverDragFactor);

    for (let c = 0; c < this.reels.length; c += 1) {
      const rv = this.reels[c];
      const held = state.cycle.heldColumns[c];
      rv.stopped = held;
      rv.stopTimeSec =
        c === 4 && result.column5SlowRoll
          ? PressAnimator.SLOW_ROLL_COL5_STOP
          : PressAnimator.BASE_STOPS[c];
      rv.speedPxPerSec = PressAnimator.BASE_SPIN_SPEED + c * 28;
      rv.scrollOffsetPx = 0;
      rv.bounceOffsetPx = 0;
      rv.bounceVel = 0;
    }
  }

  /** Allows Space key during `final_hold` to cleanly conclude the hold without dropping state. */
  public fastForwardHold(): void {
    if (this.phase === 'final_hold') {
      this.finishSequence();
    }
  }

  private paintCellGraphic(
    cell: ReelColumnVisual['cells'][number],
    glyphId: GlyphId,
    highlighted: boolean,
    isSpinning: boolean,
  ): void {
    if (!this.geom) return;
    const def = this.glyphCatalog[glyphId];
    const isHazard = def?.kind === 'hazard';
    const w = this.geom.colW;
    const h = this.geom.cellH;

    cell.bg.clear();
    // Notched brass Linotype matrix block inside machined iron drop channel
    cell.bg
      .roundRect(4, 3, w - 8, h - 6, 3)
      .fill({
        color: isHazard ? HEX.censorRedDark : highlighted ? HEX.amberDim : HEX.ironMid,
      })
      .stroke({
        color: isHazard ? HEX.censorRed : highlighted ? HEX.lampHot : HEX.brassDark,
        width: highlighted || isHazard ? 2.4 : 1.4,
      });

    // Brass matrix upper alignment lugs & center V-notch teeth
    const toothY = 3;
    cell.bg.rect(8, toothY, Math.max(10, w * 0.16), 4).fill({
      color: isHazard ? HEX.censorRed : highlighted ? HEX.lampHot : HEX.brass,
      alpha: 0.72,
    });
    cell.bg.rect(w - 8 - Math.max(10, w * 0.16), toothY, Math.max(10, w * 0.16), 4).fill({
      color: isHazard ? HEX.censorRed : highlighted ? HEX.lampHot : HEX.brass,
      alpha: 0.72,
    });
    cell.bg
      .poly([w / 2 - 10, toothY, w / 2 + 10, toothY, w / 2, toothY + 7])
      .fill({ color: HEX.trueBlack, alpha: 0.8 });

    // Molten-pot warm rim light kissing the left bevel of each brass matrix
    cell.bg.rect(5, 5, 3, h - 10).fill({
      color: isHazard ? HEX.censorRed : HEX.moltenOrange,
      alpha: highlighted ? 0.55 : 0.28,
    });

    // Bold diagonal censor smear stripes on Redacted Bar hazards
    if (isHazard) {
      for (let sx = 12; sx < w - 12; sx += 18) {
        cell.bg
          .moveTo(sx, 8)
          .lineTo(sx - 8, h - 8)
          .stroke({ color: HEX.trueBlack, width: 4, alpha: 0.52 });
      }
    }

    // Bottom recessed seam shadow
    cell.bg.rect(6, h - 6, w - 12, 2.5).fill({
      color: HEX.trueBlack,
      alpha: 0.58,
    });

    // Subtle vertical motion streak while spinning
    if (isSpinning) {
      cell.bg.rect(10, 8, w - 20, h - 16).fill({ color: HEX.moltenOrange, alpha: 0.05 });
    }

    const symText = def?.symbol ?? '?';
    const baseFont = Math.max(24, Math.min(54, Math.round(h * 0.5)));
    cell.symbol.text = symText;
    cell.symbol.style.fontFamily = FONT_STACK.glyph;
    cell.symbol.style.fontSize =
      symText.length >= 3
        ? Math.round(baseFont * 0.54)
        : symText.length === 2
          ? Math.round(baseFont * 0.78)
          : baseFont;
    cell.symbol.style.fill = isHazard
      ? HEX.censorRed
      : highlighted
        ? HEX.newsprint
        : HEX.lampHot;

    const displayedVal =
      glyphId === 'slug_manicule' && this.maniculeValueOverride !== null
        ? this.maniculeValueOverride
        : def?.baseValue;
    const rawName = def ? def.name.toUpperCase() : glyphId.toUpperCase();
    cell.label.text = isSpinning ? '' : `${rawName} (${displayedVal ?? 0})`;
    const baseLabelSize = Math.max(11, Math.min(16, Math.round(h * 0.145)));
    cell.label.style.fontSize = baseLabelSize;
    cell.label.style.fill = isHazard || highlighted ? HEX.newsprint : HEX.brassLight;
    // Clamp label font size dynamically so long names like DOUBLE DAGGER (9) never clip
    if (!isSpinning) {
      const maxLabelW = w - 16;
      if (cell.label.width > maxLabelW && cell.label.width > 0) {
        const fitted = Math.max(9, Math.floor((baseLabelSize * maxLabelW) / cell.label.width));
        cell.label.style.fontSize = fitted;
      }
      if (highlighted) {
        const pillH = Math.max(14, Number(cell.label.style.fontSize) + 5);
        cell.bg
          .roundRect(7, cell.label.y - pillH / 2, w - 14, pillH, 2)
          .fill({ color: HEX.trueBlack, alpha: 0.72 });
      }
    }
  }

  private paintColumnRest(
    rv: ReelColumnVisual,
    grid: PressGrid | null,
    state?: GameState,
  ): void {
    const winning = new Set<string>();
    if (this.phase === 'final_hold' && this.activePull) {
      for (const hit of this.activePull.patternHits) {
        for (const c of hit.cells) {
          winning.add(`${c.col},${c.row}`);
        }
      }
    }
    for (let slot = 0; slot < PRESS_ROWS + 1; slot += 1) {
      const row = (slot % PRESS_ROWS) as PressRow;
      const fallback =
        this.glyphOrder[(rv.col * 3 + row) % Math.max(1, this.glyphOrder.length)];
      const glyphId = grid ? grid[rv.col][row] : fallback;
      const isWin = slot < PRESS_ROWS && winning.has(`${rv.col},${row}`);
      this.paintCellGraphic(rv.cells[slot], glyphId, isWin, false);
      const wrap = rv.cells[slot].bg.parent;
      if (wrap) {
        wrap.y = slot * ((this.geom?.cellH ?? 60) + (this.geom?.rowGap ?? 6));
      }
    }
    rv.stripContainer.y = (this.geom?.cellAreaY ?? 0) + rv.bounceOffsetPx;

    if (state) {
      const held = state.cycle.heldColumns[rv.col];
      this.drawColumnFrame(rv, held, false);
    }
  }

  private drawColumnFrame(
    rv: ReelColumnVisual,
    held: boolean,
    slowRollHighlight: boolean,
  ): void {
    if (!this.geom) return;
    rv.windowFrame.clear();
    rv.windowFrame
      .roundRect(rv.windowX, this.geom.cellAreaY, this.geom.colW, this.geom.cellAreaH, 3)
      .fill({ color: HEX.ironDark })
      .stroke({
        color: slowRollHighlight ? HEX.amber : held ? HEX.amber : HEX.brass,
        width: slowRollHighlight ? 3 : held ? 2 : 1.5,
      });
  }

  private clearOverlays(): void {
    this.highlightLayer.clear();
    this.bannerGroup.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.effectsGroup.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.blackoutLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    if (this.slowRollTag) this.slowRollTag.visible = false;
  }

  private showEffectsBanner(pull: PullResult): void {
    this.effectsGroup.removeChildren().forEach((c) => c.destroy({ children: true }));
    if (!this.geom || pull.triggeredEffects.length === 0) return;
    const summary = pull.triggeredEffects
      .map((e) => `${e.label}: ${e.deltaDescription}`)
      .join('  ·  ');
    const clipped = summary.length > 74 ? `${summary.slice(0, 71)}…` : summary;
    const totalW =
      PRESS_COLS * this.geom.colW + (PRESS_COLS - 1) * this.geom.colGap;
    const fontSize = Math.max(12, Math.min(16, Math.round(this.geom.cellAreaH * 0.044)));
    const bx = this.geom.x + totalW / 2;
    const by = this.geom.cellAreaY + this.geom.cellAreaH - 64;
    const bw = Math.min(totalW - 24, Math.max(260, clipped.length * (fontSize * 0.62) + 32));
    const bh = fontSize + 14;

    const g = new Graphics();
    g.roundRect(bx - bw / 2, by - bh / 2, bw, bh, 3)
      .fill({ color: HEX.ironDark, alpha: 0.96 })
      .stroke({ color: HEX.brass, width: 1.5 });
    this.effectsGroup.addChild(g);
    this.effectsGroup.addChild(
      makeText(
        clipped,
        { fontSize, fontWeight: 'bold', letterSpacing: 0.5, fill: HEX.amber },
        bx,
        by,
      ),
    );
  }

  private showCenterBanner(text: string, borderHex: number, bgHex: number): void {
    this.bannerGroup.removeChildren().forEach((c) => c.destroy({ children: true }));
    if (!this.geom) return;
    const totalW =
      PRESS_COLS * this.geom.colW + (PRESS_COLS - 1) * this.geom.colGap;
    const fontSize = Math.max(14, Math.min(20, Math.round(this.geom.cellAreaH * 0.056)));
    const bx = this.geom.x + totalW / 2;
    const by = this.geom.cellAreaY + this.geom.cellAreaH - 26;
    const bw = Math.min(totalW - 24, Math.max(290, text.length * (fontSize * 0.66) + 46));
    const bh = fontSize + 18;

    const g = new Graphics();
    g.roundRect(bx - bw / 2, by - bh / 2, bw, bh, 4)
      .fill({ color: bgHex, alpha: 0.97 })
      .stroke({ color: borderHex, width: 2.2 });
    this.bannerGroup.addChild(g);
    this.bannerGroup.addChild(
      makeText(
        text,
        { fontSize, fontWeight: 'bold', letterSpacing: 1.2, fill: HEX.newsprint },
        bx,
        by,
      ),
    );
  }

  private renderPatternHitHighlight(hit: ScoringPatternHit): void {
    if (!this.geom) return;
    const g = this.highlightLayer;
    g.clear();

    // Hot glowing brass assembler lock-up bar connecting matched matrices
    if (hit.cells.length >= 2) {
      for (let i = 0; i < hit.cells.length - 1; i += 1) {
        const a = hit.cells[i];
        const b = hit.cells[i + 1];
        const ax =
          this.geom.x + a.col * (this.geom.colW + this.geom.colGap) + this.geom.colW / 2;
        const ay =
          this.geom.cellAreaY + a.row * (this.geom.cellH + this.geom.rowGap) + this.geom.cellH / 2;
        const bx =
          this.geom.x + b.col * (this.geom.colW + this.geom.colGap) + this.geom.colW / 2;
        const by =
          this.geom.cellAreaY + b.row * (this.geom.cellH + this.geom.rowGap) + this.geom.cellH / 2;
        // Outer molten-orange glow rail
        g.moveTo(ax, ay).lineTo(bx, by).stroke({
          color: HEX.moltenOrange,
          width: 14,
          alpha: this.reducedFlashing ? 0.18 : 0.3,
        });
        // Inner bright brass assembler composing rail
        g.moveTo(ax, ay).lineTo(bx, by).stroke({
          color: HEX.lampHot,
          width: 5,
          alpha: 0.78,
        });
      }
    }

    // Glowing molten-amber lock-up brackets on every matched matrix cell
    for (const c of hit.cells) {
      const cx = this.geom.x + c.col * (this.geom.colW + this.geom.colGap) + 2;
      const cy = this.geom.cellAreaY + c.row * (this.geom.cellH + this.geom.rowGap) + 2;
      const cw = this.geom.colW - 4;
      const ch = this.geom.cellH - 4;
      g.roundRect(cx, cy, cw, ch, 3).stroke({ color: HEX.moltenCore, width: 4 });
      g.roundRect(cx + 3, cy + 3, cw - 6, ch - 6, 2).stroke({
        color: HEX.lampHot,
        width: 1.6,
      });
      g.roundRect(cx + 4, cy + 4, cw - 8, ch - 8, 2).fill({
        color: HEX.moltenOrange,
        alpha: this.reducedFlashing ? 0.1 : 0.2,
      });
    }

    // Floating score tally plate
    const banner = `+${hit.score}  ·  ${hit.patternName.toUpperCase()} (×${hit.patternMult})`;
    this.showCenterBanner(banner, HEX.lampHot, HEX.ironDark);
  }

  private renderBlackoutShutter(pull: PullResult): void {
    this.blackoutLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    if (!this.geom) return;
    const totalW =
      PRESS_COLS * this.geom.colW + (PRESS_COLS - 1) * this.geom.colGap;
    const g = new Graphics();
    g.roundRect(this.geom.x, this.geom.cellAreaY, totalW, this.geom.cellAreaH, 4)
      .fill({ color: HEX.ironDark, alpha: 0.94 })
      .stroke({ color: HEX.censorRed, width: 3 });
    // Red diagonal censor slash stripes
    for (let sx = 20; sx < totalW; sx += 44) {
      g.moveTo(this.geom.x + sx, this.geom.cellAreaY + 6)
        .lineTo(this.geom.x + sx - 18, this.geom.cellAreaY + this.geom.cellAreaH - 6)
        .stroke({ color: HEX.censorRedDark, width: 6, alpha: 0.35 });
    }
    this.blackoutLayer.addChild(g);

    const cx = this.geom.x + totalW / 2;
    const cy = this.geom.cellAreaY + this.geom.cellAreaH / 2;
    const title = pull.blackoutBypassedByDieId
      ? 'BYPASS FUSE ENGAGED — BLACKOUT ABSORBED'
      : 'CENSOR BLACKOUT — PRESS JAMMED';
    const sub = pull.blackoutBypassedByDieId
      ? `+${pull.bonusPullsGranted} BONUS PULLS GRANTED`
      : `${pull.impressionsBurned} UNBANKED IMPRESSIONS BURNED (${pull.redactedCount} REDACTED BARS)`;

    const titleSize = Math.max(17, Math.min(26, Math.round(this.geom.cellAreaH * 0.072)));
    const subSize = Math.max(13, Math.min(18, Math.round(this.geom.cellAreaH * 0.05)));
    this.blackoutLayer.addChild(
      makeText(
        title,
        {
          fontFamily: FONT_STACK.serif,
          fontSize: titleSize,
          fontWeight: 'bold',
          letterSpacing: 2,
          fill: pull.blackoutBypassedByDieId ? HEX.amber : HEX.censorRed,
        },
        cx,
        cy - 18,
      ),
    );
    this.blackoutLayer.addChild(
      makeText(
        sub,
        { fontSize: subSize, fontWeight: 'bold', fill: HEX.newsprint, letterSpacing: 1 },
        cx,
        cy + 18,
      ),
    );
  }

  private getCascadeStepDuration(index: number): number {
    // GDD: base pace for 1..8, doubles speed after 8, rapid snap after 14.
    if (index < 8) return 0.4;
    if (index < 14) return 0.2;
    return 0.09;
  }

  private beginPostSpin(): void {
    const pull = this.activePull;
    if (!pull) {
      this.finishSequence();
      return;
    }

    if (pull.redactedWarning) {
      this.juice.audio.playRedactedRattle();
      this.juice.triggerCameraJolt(4);
      this.juice.triggerRedFlash(0.25);
    }

    if (pull.triggeredBlackout) {
      this.phase = 'blackout_reveal';
      this.phaseTimer = 0;
      this.juice.audio.playBlackoutSlam(Boolean(pull.blackoutBypassedByDieId));
      this.juice.triggerCameraJolt(12);
      this.juice.triggerRedFlash(pull.blackoutBypassedByDieId ? 0.2 : 0.72);
      this.renderBlackoutShutter(pull);
      this.onPullPayout?.(pull);
      return;
    }

    if (pull.patternHits.length === 0) {
      this.onPullPayout?.(pull);
      this.finishSequence();
      return;
    }

    this.phase = 'tally_cascade';
    this.cascadeIndex = 0;
    this.cascadeTimer = 0;
    this.advanceCascadeStep(0);
  }

  private advanceCascadeStep(idx: number): void {
    const pull = this.activePull;
    if (!pull || idx >= pull.patternHits.length) return;
    const hit = pull.patternHits[idx];
    this.rollingTotal += hit.score;
    this.onRollingTally?.(this.rollingTotal);

    const isFinal = idx === pull.patternHits.length - 1;
    this.renderPatternHitHighlight(hit);
    this.juice.audio.playScoreChime(idx, isFinal);
    if (isFinal) {
      this.juice.triggerCameraJolt(7);
      this.showEffectsBanner(pull);
      this.showCenterBanner(
        `STAMPED +${pull.totalImpressions} IMP · ${pull.patternHits.length} PATTERN${pull.patternHits.length > 1 ? 'S' : ''}`,
        HEX.lampHot,
        HEX.amberDim,
      );
      this.onPullPayout?.(pull);
      this.phase = 'final_hold';
      this.phaseTimer = 0;
    } else {
      this.juice.triggerCameraJolt(2.2);
    }
  }

  private finishSequence(): void {
    this.juice.audio.stopSlowRollWhirr();
    this.slowRollActive = false;
    this.phase = 'idle';
    this.phaseTimer = 0;
    this.clearOverlays();
    this.onRollingTally?.(0);
    this.onSequenceComplete?.();
  }

  public tick(deltaSec: number): void {
    if (!this.geom || this.reels.length === 0) return;
    const stepH = this.geom.cellH + this.geom.rowGap;

    // 1. Always decay overshoot bounce smoothly on stopped columns
    for (const rv of this.reels) {
      if (rv.stopped && (Math.abs(rv.bounceOffsetPx) > 0.2 || Math.abs(rv.bounceVel) > 0.2)) {
        const spring = -rv.bounceOffsetPx * 210;
        rv.bounceVel = (rv.bounceVel + spring * deltaSec) * Math.pow(0.06, deltaSec);
        rv.bounceOffsetPx += rv.bounceVel * deltaSec;
        rv.stripContainer.y = this.geom.cellAreaY + rv.bounceOffsetPx;
      }
    }

    if (this.phase === 'idle') return;
    this.phaseTimer += deltaSec;

    if (this.phase === 'spinning') {
      let anySpinning = false;
      for (const rv of this.reels) {
        if (rv.stopped) continue;

        // Trigger Column 5 65% speed slow-roll right after Column 4 locks!
        if (
          rv.col === 4 &&
          this.activePull?.column5SlowRoll &&
          !this.slowRollActive &&
          this.phaseTimer >= PressAnimator.BASE_STOPS[3]
        ) {
          this.slowRollActive = true;
          rv.speedPxPerSec = PressAnimator.BASE_SPIN_SPEED * 0.65;
          if (this.slowRollTag) this.slowRollTag.visible = true;
          this.drawColumnFrame(rv, false, true);
          this.juice.audio.startSlowRollWhirr();
        }

        if (this.phaseTimer >= rv.stopTimeSec) {
          rv.stopped = true;
          rv.bounceOffsetPx = 6;
          rv.bounceVel = 0;
          if (rv.col === 4 && this.slowRollActive) {
            this.slowRollActive = false;
            if (this.slowRollTag) this.slowRollTag.visible = false;
            this.juice.audio.stopSlowRollWhirr();
          }
          this.drawColumnFrame(rv, false, false);
          this.paintColumnRest(rv, this.activePull?.grid ?? null);
          this.juice.audio.playCylinderStop(rv.col);
          this.juice.triggerCameraJolt(rv.col === 4 ? 3.2 : 1.5);
          continue;
        }

        anySpinning = true;
        rv.scrollOffsetPx += rv.speedPxPerSec * deltaSec;
        while (rv.scrollOffsetPx >= stepH) {
          rv.scrollOffsetPx -= stepH;
          rv.glyphRingIdx = (rv.glyphRingIdx + 1) % Math.max(1, this.glyphOrder.length);
        }

        // Render downward cycling glyphs inside the masked window
        for (let slot = 0; slot < PRESS_ROWS + 1; slot += 1) {
          const gIdx =
            (rv.glyphRingIdx + slot) % Math.max(1, this.glyphOrder.length);
          const gId = this.glyphOrder[gIdx];
          this.paintCellGraphic(rv.cells[slot], gId, false, true);
          const wrap = rv.cells[slot].bg.parent;
          if (wrap) {
            wrap.y = (slot - 1) * stepH + rv.scrollOffsetPx;
          }
        }
        this.juice.audio.playReelSpinTick();
      }

      if (this.slowRollActive && this.slowRollTag && !this.reducedFlashing) {
        this.slowRollTag.alpha = 0.92 + Math.sin(this.phaseTimer * 18) * 0.08;
      }

      if (!anySpinning) {
        this.beginPostSpin();
      }
      return;
    }

    if (this.phase === 'blackout_reveal') {
      if (this.phaseTimer >= 1.15) {
        this.finishSequence();
      }
      return;
    }

    if (this.phase === 'tally_cascade') {
      this.cascadeTimer += deltaSec;
      const stepDur = this.getCascadeStepDuration(this.cascadeIndex);
      if (this.cascadeTimer >= stepDur) {
        this.cascadeTimer -= stepDur;
        this.cascadeIndex += 1;
        this.advanceCascadeStep(this.cascadeIndex);
      }
      return;
    }

    if (this.phase === 'final_hold') {
      if (this.phaseTimer >= 1.8) {
        this.finishSequence();
      }
    }
  }

  public destroy(): void {
    this.juice.audio.stopSlowRollWhirr();
    this.view.destroy({ children: true });
  }
}
