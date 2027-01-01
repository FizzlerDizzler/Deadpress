import { Container, Graphics, Text } from 'pixi.js';
import {
  PRESS_COLS,
  PRESS_ROWS,
  type DeadpressEngine,
  type EditorLineEvent,
  type GameState,
  type HandSide,
  type PressCol,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import { FirstPersonHands } from './FirstPersonHands';
import { PressAnimator } from './PressAnimator';
import {
  computeWallBounds,
  drawBrassPanel,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
  type StageJuiceHooks,
} from './wallUtils';

const ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

interface DustMote {
  x: number;
  y: number;
  speedY: number;
  driftX: number;
  radius: number;
  alpha: number;
  phase: number;
}

export class Wall1PressScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly staticLayer = new Container();
  private readonly atmosphereLayer = new Container();
  private readonly modalLayer = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;
  private readonly pressAnimator: PressAnimator;
  private readonly hands: FirstPersonHands;
  private readonly onPullVisualSettled?: () => void;
  private readonly onViewHeadline?: () => void;

  private lastState: GameState | null = null;
  private lastWidth = 1440;
  private lastHeight = 900;

  private reactionGroup: Container | null = null;
  private reactionText = '';
  private reactionTone: EditorLineEvent['tone'] = 'neutral';
  private reactionTimer = 0;

  private leverArmPivot: Container | null = null;
  private leverPullAnim = 0;
  private pullQueued = false;
  private queuedLamp: Graphics | null = null;
  private queuedText: Text | null = null;
  private queuedLampPos = { x: 0, y: 0, w: 0 };

  private gaugeText: Text | null = null;
  private gaugeFill: Graphics | null = null;
  private gaugeRect = { x: 0, y: 0, w: 0, h: 0 };
  private rollingBonusImpressions = 0;
  private guillotineChoiceAnnounced = false;
  private baseBankedBeforePull = 0;

  private voidGlintGraphics: Graphics | null = null;
  private voidGlintAnchor = { x: 0, y: 0, armed: false };
  private dustGraphics: Graphics | null = null;
  private dustMotes: DustMote[] = [];
  private atmosClock = 0;
  private reducedFlashing = false;

  public constructor(
    engine: DeadpressEngine,
    juice: StageJuiceHooks,
    options?: {
      onPullVisualSettled?: () => void;
      onViewHeadline?: () => void;
    },
  ) {
    this.engine = engine;
    this.juice = juice;
    this.onPullVisualSettled = options?.onPullVisualSettled;
    this.onViewHeadline = options?.onViewHeadline;

    this.pressAnimator = new PressAnimator(
      juice,
      (rollingDelta) => {
        this.rollingBonusImpressions = rollingDelta;
        this.refreshGaugeLive();
      },
      () => {
        this.rollingBonusImpressions = 0;
        if (this.lastState) {
          this.rebuild(this.lastState, this.lastWidth, this.lastHeight);
        }
        if (this.pullQueued) {
          this.pullQueued = false;
          const latest = this.engine.getState();
          if (
            latest.phase === 'press_active' &&
            latest.cycle.pullsRemaining > 0 &&
            !this.hands.isChopping() &&
            !this.pressAnimator.isBusy()
          ) {
            this.requestPull();
            return;
          }
        }
        this.onPullVisualSettled?.();
      },
    );
    this.hands = new FirstPersonHands();

    this.view.addChild(this.staticLayer);
    this.view.addChild(this.atmosphereLayer);
    this.view.addChild(this.pressAnimator.view);
    this.view.addChild(this.hands.view);
    this.view.addChild(this.modalLayer);
  }

  public isBusy(): boolean {
    return this.pressAnimator.isBusy() || this.hands.isChopping();
  }

  /** Shows a brief stamped Chief Editor reaction ribbon right below the Press crown. */
  public showEditorReaction(event: EditorLineEvent): void {
    this.reactionText = event.text;
    this.reactionTone = event.tone;
    this.reactionTimer = 4.2;
    this.juice.audio.playTickerClick();
    this.renderReactionBanner();
  }

  /** Triggers the slow-mo Guillotine chop sequence via keyboard (`L` / `R`) or card click. */
  public chooseGuillotineHandShortcut(hand: HandSide): void {
    const state = this.engine.getState();
    if (
      state.phase !== 'guillotine_choice' ||
      state.cycle.pendingGuillotineChops <= 0 ||
      this.hands.isChopping() ||
      this.pressAnimator.isBusy()
    ) {
      return;
    }
    const available = hand === 'left' ? state.hands.leftFingers : state.hands.rightFingers;
    if (available <= 0) return;

    this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.juice.audio.playGuillotineClampLock();
    this.juice.setCameraPitchOffset(22);
    this.hands.triggerChop(
      hand,
      () => {
        this.juice.audio.playGuillotineImpact();
        this.juice.triggerRedFlash(0.95);
        this.juice.triggerCameraJolt(18);
        this.engine.chooseGuillotineHand(hand);
      },
      () => {
        if (this.lastState) {
          this.rebuild(this.lastState, this.lastWidth, this.lastHeight);
        }
      },
    );
  }

  private renderReactionBanner(): void {
    if (this.reactionGroup) {
      this.reactionGroup.destroy({ children: true });
      this.reactionGroup = null;
    }
    if (!this.reactionText || this.reactionTimer <= 0) return;

    const grp = new Container();
    const b = computeWallBounds(this.lastWidth, this.lastHeight);
    const cabinetW = Math.min(Math.round(b.safeWidth * 0.68), 836);
    const cabinetY = Math.round(Math.max(46, Math.min(62, this.lastHeight * 0.068)));
    const clipped =
      this.reactionText.length > 86
        ? `${this.reactionText.slice(0, 83)}…`
        : this.reactionText;
    const w = Math.min(cabinetW - 60, Math.max(300, clipped.length * 7.2 + 72));
    const h = 26;
    const x = Math.round(this.lastWidth * 0.5 - w / 2);
    const y = cabinetY + 4;
    const isDanger = this.reactionTone === 'danger';
    const isWarm = this.reactionTone === 'triumph' || this.reactionTone === 'warning';
    const border = isDanger ? HEX.censorRed : isWarm ? HEX.lampHot : HEX.brass;
    const bg = isDanger ? HEX.censorRedDark : isWarm ? HEX.amberDim : HEX.ironDark;

    const g = new Graphics();
    g.roundRect(x, y, w, h, 2)
      .fill({ color: bg, alpha: 0.98 })
      .stroke({ color: border, width: 1.6 });
    grp.addChild(g);
    grp.addChild(
      makeText(
        `EDITOR: ${clipped}`,
        { fontSize: 9.4, fontWeight: 'bold', letterSpacing: 0.6, fill: HEX.newsprint },
        x + w / 2,
        y + h / 2,
      ),
    );
    this.reactionGroup = grp;
    this.view.addChild(grp);
  }

  /** Safe entry point for Spacebar / Lever click honoring animation phase & input queue. */
  public requestPull(): void {
    if (this.hands.isChopping()) return;
    const state = this.engine.getState();
    if (state.phase !== 'press_active') {
      this.pullQueued = false;
      this.refreshQueuedIndicator();
      return;
    }

    if (this.pressAnimator.isBusy()) {
      if (state.cycle.pullsRemaining <= 0) {
        if (this.pressAnimator.getPhase() === 'final_hold') {
          this.pressAnimator.fastForwardHold();
        } else {
          this.juice.audio.playBreakerSnap();
        }
        return;
      }
      if (this.pressAnimator.getPhase() === 'final_hold') {
        this.pullQueued = false;
        this.pressAnimator.fastForwardHold();
        this.baseBankedBeforePull =
          state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
        this.engine.pullLever();
        return;
      }
      this.pullQueued = true;
      this.juice.audio.playBreakerSnap();
      this.refreshQueuedIndicator();
      return;
    }

    if (state.cycle.pullsRemaining <= 0) {
      this.pullQueued = false;
      this.refreshQueuedIndicator();
      return;
    }

    this.pullQueued = false;
    this.refreshQueuedIndicator();
    this.baseBankedBeforePull =
      state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    this.engine.pullLever();
  }

  public update(state: GameState, width: number, height: number): void {
    if (
      state.phase !== 'press_active' ||
      state.cycle.pullsRemaining <= 0 ||
      state.pullHistoryCount === 0
    ) {
      this.pullQueued = false;
    }
    if (
      (!state.lastPull || state.pullHistoryCount === 0) &&
      this.pressAnimator.getLastPullIndex() > 0
    ) {
      this.pressAnimator.reset();
    }
    if (state.pullHistoryCount === 0 && state.hands.totalFingersLost === 0) {
      this.hands.resetStains();
    }
    const prevPullIndex = this.pressAnimator.getLastPullIndex();
    const newPull = state.lastPull;
    const isFreshPull = Boolean(newPull && newPull.pullIndex > prevPullIndex);

    this.lastState = state;
    this.lastWidth = width;
    this.lastHeight = height;
    this.reducedFlashing = state.settings.reducedFlashing;

    this.rebuild(state, width, height, isFreshPull);

    if (isFreshPull && newPull) {
      this.leverPullAnim = 1.0;
      if (newPull.leverJammed) {
        this.hands.triggerJamRecoil();
      }
      this.pressAnimator.startPull(newPull, state);
    }
  }

  private ensureDustMotes(width: number, height: number): void {
    if (this.dustMotes.length === 18) return;
    let seed = 0x1924c7;
    const next = (): number => {
      seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
      return seed / 0xffffffff;
    };
    this.dustMotes = [];
    for (let i = 0; i < 18; i += 1) {
      this.dustMotes.push({
        x: width * (0.26 + next() * 0.48),
        y: height * (0.06 + next() * 0.72),
        speedY: 4 + next() * 9,
        driftX: (next() - 0.5) * 6,
        radius: 0.9 + next() * 1.4,
        alpha: 0.16 + next() * 0.28,
        phase: next() * Math.PI * 2,
      });
    }
  }

  private drawDarkBunkerDesk(
    width: number,
    height: number,
    cabinetX: number,
    cabinetY: number,
    cabinetW: number,
    cabinetH: number,
    armed: boolean,
  ): void {
    const g = new Graphics();

    // 1. Infinite true-black void (NO back wall, NO room edges, NO rivets)
    g.rect(0, 0, width, height).fill({ color: HEX.trueBlack });

    // 2. Two brass pneumatic dispatch tubes rising from behind Press crown & vanishing into pure black
    const tubeXs = [
      cabinetX + cabinetW * 0.22,
      cabinetX + cabinetW * 0.78,
    ];
    for (const tx of tubeXs) {
      const steps = 6;
      for (let s = 0; s < steps; s += 1) {
        const yBottom = cabinetY + 4 - s * (cabinetY / steps);
        const segH = cabinetY / steps + 2;
        const fade = Math.max(0, 0.42 - s * 0.085);
        if (fade <= 0.01) continue;
        g.rect(tx - 15, yBottom - segH, 30, segH).fill({
          color: HEX.brassDark,
          alpha: fade,
        });
        g.rect(tx - 5, yBottom - segH, 7, segH).fill({
          color: HEX.amber,
          alpha: fade * 0.32,
        });
        if (s === 0) {
          // Flange collar where tube meets press crown
          g.roundRect(tx - 21, yBottom - 10, 42, 10, 2)
            .fill({ color: HEX.ironPlate })
            .stroke({ color: HEX.brass, width: 1.5 });
        }
      }
    }

    // 3. Single tight overhead industrial lamp rim grazing top-center
    const lampW = Math.min(280, Math.round(cabinetW * 0.34));
    const lampX = width * 0.5;
    g.poly([
      lampX - lampW * 0.26,
      0,
      lampX + lampW * 0.26,
      0,
      lampX + lampW * 0.5,
      10,
      lampX - lampW * 0.5,
      10,
    ]).fill({ color: HEX.ironDark });
    g.rect(lampX - lampW * 0.42, 8, lampW * 0.84, 3).fill({
      color: armed ? HEX.censorRed : HEX.lampHot,
      alpha: 0.72,
    });

    // Warm volumetric tungsten beam cone spilling downward over Press & desk
    const coneColor = armed ? HEX.censorRed : HEX.amber;
    g.poly([
      lampX - lampW * 0.44,
      10,
      lampX + lampW * 0.44,
      10,
      width * 0.82,
      height * 0.88,
      width * 0.18,
      height * 0.88,
    ]).fill({ color: coneColor, alpha: 0.048 });
    g.ellipse(lampX, cabinetY + cabinetH * 0.42, cabinetW * 0.56, cabinetH * 0.54).fill({
      color: coneColor,
      alpha: 0.068,
    });

    // 4. First-person tabletop workbench desk (scarred oiled timber/iron widening toward camera)
    const deskTopY = cabinetY + cabinetH - 20;
    const deskTopHalfW = cabinetW * 0.66;
    const deskBotHalfW = width * 0.56;
    g.poly([
      lampX - deskTopHalfW,
      deskTopY,
      lampX + deskTopHalfW,
      deskTopY,
      lampX + deskBotHalfW,
      height,
      lampX - deskBotHalfW,
      height,
    ]).fill({ color: HEX.deskDark });
    // Warm lit center desk plane directly under Press
    g.ellipse(lampX, deskTopY + 72, cabinetW * 0.54, 118).fill({
      color: HEX.deskMid,
      alpha: 0.78,
    });
    // Subtle wood/iron grain streaks & scattered ink blots
    for (let i = 0; i < 9; i += 1) {
      const gy = deskTopY + 12 + i * ((height - deskTopY) / 9);
      const half = deskTopHalfW + (deskBotHalfW - deskTopHalfW) * (i / 9);
      g.moveTo(lampX - half * 0.85, gy)
        .lineTo(lampX + half * 0.85, gy + (i % 2 === 0 ? 1.5 : -1))
        .stroke({ color: HEX.trueBlack, width: 1.4, alpha: 0.45 });
    }
    // Worn brass back-edge lip of the workbench
    g.rect(lampX - deskTopHalfW, deskTopY, deskTopHalfW * 2, 4).fill({
      color: HEX.brassDark,
      alpha: 0.72,
    });
    g.rect(lampX - deskTopHalfW * 0.65, deskTopY, deskTopHalfW * 1.3, 1.5).fill({
      color: HEX.amber,
      alpha: 0.4,
    });
    // Heavy cast shadow directly underneath Press iron legs
    g.ellipse(cabinetX + cabinetW * 0.5, cabinetY + cabinetH + 14, cabinetW * 0.54, 24).fill({
      color: HEX.trueBlack,
      alpha: 0.86,
    });
    // A couple of scattered fallen lead type-slugs resting in the amber edge light
    for (const [sx, sy] of [
      [cabinetX - 46, cabinetY + cabinetH + 22],
      [cabinetX - 28, cabinetY + cabinetH + 34],
      [cabinetX + cabinetW + 18, cabinetY + cabinetH + 30],
    ]) {
      g.rect(sx, sy, 14, 7)
        .fill({ color: HEX.ironPlate })
        .stroke({ color: HEX.brassDark, width: 0.8 });
    }

    this.staticLayer.addChild(g);

    // Atmosphere layer: faint Chief Editor presence glint in the pitch-black void + floating dust motes
    this.atmosphereLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.voidGlintGraphics = new Graphics();
    this.voidGlintAnchor = { x: width * 0.5, y: Math.max(18, cabinetY * 0.46), armed };
    this.atmosphereLayer.addChild(this.voidGlintGraphics);
    this.drawVoidGlint();

    this.ensureDustMotes(width, height);
    this.dustGraphics = new Graphics();
    this.atmosphereLayer.addChild(this.dustGraphics);
    this.drawDustMotes();
  }

  private drawVoidGlint(): void {
    const vg = this.voidGlintGraphics;
    if (!vg) return;
    vg.clear();
    const { x, y, armed } = this.voidGlintAnchor;
    // Ultra-subtle frosted transom gleam & brass rim glint in the dark — NEVER a face or body
    const pulse = this.reducedFlashing ? 0.08 : 0.055 + Math.sin(this.atmosClock * 0.9) * 0.035;
    const tint = armed ? HEX.censorRed : HEX.amber;
    vg.rect(x - 62, y, 124, 1.5).fill({ color: tint, alpha: pulse * 0.7 });
    vg.rect(x - 16, y + 6, 10, 1.8).fill({ color: tint, alpha: pulse * 1.1 });
    vg.rect(x + 6, y + 6, 10, 1.8).fill({ color: tint, alpha: pulse * 1.1 });
  }

  private drawDustMotes(): void {
    const dg = this.dustGraphics;
    if (!dg) return;
    dg.clear();
    const tint = this.voidGlintAnchor.armed ? HEX.censorRed : HEX.lampHot;
    for (const m of this.dustMotes) {
      dg.circle(m.x, m.y, m.radius).fill({ color: tint, alpha: m.alpha });
    }
  }

  private drawPressureDial(
    state: GameState,
    x: number,
    y: number,
    radius: number,
  ): void {
    const pressure = state.cycle.pressure + state.cycle.pityValvePressure;
    const cx = x + radius;
    const cy = y + radius;
    const g = new Graphics();

    // Heavy iron mounting plate
    g.roundRect(x - 8, y - 8, radius * 2 + 16, radius * 2 + 32, 5)
      .fill({ color: HEX.ironDark, alpha: 0.96 })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    // Brass bezel ring
    g.circle(cx, cy, radius + 3)
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.lampHot, width: 1.4 });
    // Aged cream/newsprint dial face catching warm tungsten lamp light
    g.circle(cx, cy, radius - 3)
      .fill({ color: HEX.deskDark })
      .stroke({ color: HEX.brass, width: 1.2 });
    g.circle(cx, cy, radius - 6).fill({ color: HEX.newsprint, alpha: 0.3 });

    // Radial tick marks from -135° to +135°
    const startAng = Math.PI * 0.75;
    const sweep = Math.PI * 1.5;
    const maxScale = 20;
    for (let i = 0; i <= 10; i += 1) {
      const ang = startAng + (i / 10) * sweep;
      const inner = i % 2 === 0 ? radius - 12 : radius - 9;
      const outer = radius - 4;
      g.moveTo(cx + Math.cos(ang) * inner, cy + Math.sin(ang) * inner)
        .lineTo(cx + Math.cos(ang) * outer, cy + Math.sin(ang) * outer)
        .stroke({
          color: i >= 8 ? HEX.censorRed : HEX.amber,
          width: i % 2 === 0 ? 1.8 : 1,
        });
    }

    // Needle pointing to current Pressure
    const ratio = Math.max(0, Math.min(1, pressure / maxScale));
    const needleAng = startAng + ratio * sweep;
    g.moveTo(cx, cy)
      .lineTo(cx + Math.cos(needleAng) * (radius - 9), cy + Math.sin(needleAng) * (radius - 9))
      .stroke({ color: pressure > 0 ? HEX.censorRed : HEX.lampHot, width: 2.2 });
    g.circle(cx, cy, 4).fill({ color: HEX.brass }).stroke({ color: HEX.ironDark, width: 1 });

    this.staticLayer.addChild(g);
    this.staticLayer.addChild(
      makeText(
        `PRESS ${pressure}`,
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 0.8, fill: HEX.amber },
        cx,
        y + radius * 2 + 12,
      ),
    );
  }

  private drawBloodInkVial(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const g = new Graphics();
    const hasBlood = state.hands.totalFingersLost > 0;
    g.roundRect(x, y, w, h, 4)
      .fill({ color: HEX.ironDark, alpha: 0.96 })
      .stroke({ color: hasBlood ? HEX.censorRed : HEX.brassDark, width: 1.5 });

    // Vertical glass sight vial
    const vx = x + 10;
    const vy = y + 10;
    const vw = 18;
    const vh = h - 20;
    g.roundRect(vx, vy, vw, vh, 8)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brass, width: 1.2 });
    const fillFrac = Math.min(1, Math.max(0.22, (state.economy.editionMult - 0.6) / 2.2));
    const fillH = Math.round((vh - 6) * fillFrac);
    g.roundRect(vx + 3, vy + vh - 3 - fillH, vw - 6, fillH, 5).fill({
      color: hasBlood ? HEX.censorRed : HEX.amber,
      alpha: 0.88,
    });
    // Glass specular streak
    g.rect(vx + 4, vy + 4, 2.5, vh - 8).fill({ color: HEX.newsprint, alpha: 0.25 });
    this.staticLayer.addChild(g);

    this.staticLayer.addChild(
      makeText(
        'MULT',
        { fontSize: 8.5, fontWeight: 'bold', letterSpacing: 1, fill: HEX.brassLight },
        x + 36,
        y + 18,
        0,
        0.5,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `×${state.economy.editionMult.toFixed(2)}`,
        {
          fontSize: 13,
          fontWeight: 'bold',
          fill: hasBlood ? HEX.censorRed : HEX.lampHot,
        },
        x + 36,
        y + 38,
        0,
        0.5,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `BLOOD ×${state.hands.bloodInkMult.toFixed(2)}`,
        { fontSize: 7.5, fill: hasBlood ? HEX.amber : HEX.newsprintDim },
        x + 36,
        y + 58,
        0,
        0.5,
      ),
    );
  }

  private drawStampTray(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const g = new Graphics();
    g.roundRect(x, y, w, h, 4)
      .fill({ color: HEX.deskDark, alpha: 0.96 })
      .stroke({ color: HEX.brassDark, width: 1.8 });
    g.roundRect(x + 4, y + 4, w - 8, h - 8, 2).stroke({
      color: HEX.trueBlack,
      width: 1.2,
    });

    // Physical stacked brass punch-stamp tokens inside tray (never casino chips!)
    const shown = Math.min(8, state.economy.brassStamps);
    for (let i = 0; i < shown; i += 1) {
      const col = i % 4;
      const row = Math.floor(i / 4);
      const sx = x + 16 + col * 20;
      const sy = y + 36 + row * 16;
      g.roundRect(sx, sy, 14, 10, 2)
        .fill({ color: HEX.brass })
        .stroke({ color: HEX.lampHot, width: 0.9 });
      g.rect(sx + 3, sy + 2, 8, 2).fill({ color: HEX.trueBlack, alpha: 0.5 });
    }
    this.staticLayer.addChild(g);

    this.staticLayer.addChild(
      makeText(
        `STAMPS ★ ${state.economy.brassStamps}`,
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 0.9, fill: HEX.lampHot },
        x + w / 2,
        y + 18,
      ),
    );
    if (state.economy.brassStamps === 0) {
      this.staticLayer.addChild(
        makeText(
          'EMPTY TRAY',
          { fontSize: 8, fill: HEX.newsprintDim },
          x + w / 2,
          y + h - 22,
        ),
      );
    }
  }

  private rebuild(
    state: GameState,
    width: number,
    height: number,
    suppressModals = false,
  ): void {
    this.staticLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.leverArmPivot = null;
    this.queuedLamp = null;
    this.queuedText = null;
    this.gaugeText = null;
    this.gaugeFill = null;

    const busy = suppressModals || this.pressAnimator.isBusy() || this.hands.isChopping();
    const showGuillotineChoice =
      state.phase === 'guillotine_choice' &&
      state.cycle.pendingGuillotineChops > 0 &&
      !busy;

    const armed =
      state.cycle.guillotineArmed ||
      state.cycle.pendingGuillotineChops > 0 ||
      showGuillotineChoice;

    if (showGuillotineChoice) {
      this.juice.setCameraPitchOffset(14);
      if (!this.guillotineChoiceAnnounced) {
        this.guillotineChoiceAnnounced = true;
        this.juice.audio.playGuillotineArm();
      }
    } else {
      this.guillotineChoiceAnnounced = false;
      this.juice.setCameraPitchOffset(0);
    }

    const b = computeWallBounds(width, height);
    const scale = Math.min(1, b.safeWidth / 1220, height / 840);

    // Core cabinet sizing optimized for dark desk perspective + big foreground hands
    const cabinetY = Math.round(Math.max(46, Math.min(62, height * 0.068)));
    const handsReserve = Math.min(202, Math.max(154, Math.round(height * 0.228)));
    const modeRowH = 48;
    const tickerBottomPad = 38;
    const availableForCab = height - cabinetY - handsReserve - modeRowH - tickerBottomPad;
    const cabinetW = Math.min(Math.round(b.safeWidth * 0.68), 836);
    const cabinetH = Math.max(320, Math.min(availableForCab, 486));
    const cabinetX = Math.round(width * 0.5 - cabinetW * 0.5);

    // 1. True-black void, pneumatic tubes into darkness, overhead tungsten cone, scarred desk
    this.drawDarkBunkerDesk(width, height, cabinetX, cabinetY, cabinetW, cabinetH, armed);

    // 2. Overhead Press Crown Brass Ticker-Tape Slot (physical newsprint strip)
    const tickerH = 34;
    drawBrassPanel(this.staticLayer, cabinetX + 26, cabinetY, cabinetW - 52, tickerH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      rivets: false,
    });
    const tapeBg = new Graphics();
    tapeBg
      .roundRect(cabinetX + 38, cabinetY + 6, cabinetW - 76, tickerH - 12, 1)
      .fill({ color: HEX.newsprint, alpha: 0.96 })
      .stroke({ color: HEX.brassDark, width: 1 });
    this.staticLayer.addChild(tapeBg);

    const latestMsg = state.tickerLog[state.tickerLog.length - 1];
    const fallbackLine = this.buildFallbackTelemetry(state);
    const tickerInk = latestMsg
      ? latestMsg.tone === 'danger'
        ? HEX.censorRedDark
        : HEX.trueBlack
      : state.phase === 'guillotine_choice' || state.lastPull?.triggeredBlackout
        ? HEX.censorRedDark
        : HEX.trueBlack;
    const rawTicker = latestMsg
      ? `${latestMsg.speakerLabel}: ${latestMsg.text}`
      : fallbackLine;
    const clippedTicker =
      rawTicker.length > 94 ? `${rawTicker.slice(0, 91)}…` : rawTicker;
    this.staticLayer.addChild(
      makeText(
        clippedTicker,
        { fontSize: 9.8, fontWeight: 'bold', fill: tickerInk, letterSpacing: 0.3 },
        cabinetX + cabinetW / 2,
        cabinetY + tickerH / 2,
      ),
    );

    // 3. 3D-Beveled Cast-Iron & Brass Linotype Press Chassis
    const bodyY = cabinetY + tickerH + 8;
    const bodyH = cabinetH - tickerH - 8;
    // Deep side cheek shadows for tabletop 3D thickness
    const chassisShadow = new Graphics();
    chassisShadow
      .roundRect(cabinetX - 8, bodyY + 6, cabinetW + 16, bodyH + 10, 6)
      .fill({ color: HEX.trueBlack, alpha: 0.85 });
    // Angled top cast-iron hood rim catching overhead tungsten highlight
    chassisShadow
      .poly([
        cabinetX + 10,
        bodyY - 6,
        cabinetX + cabinetW - 10,
        bodyY - 6,
        cabinetX + cabinetW,
        bodyY + 2,
        cabinetX,
        bodyY + 2,
      ])
      .fill({ color: HEX.ironPlate })
      .stroke({ color: armed ? HEX.censorRed : HEX.lampHot, width: 1.4 });
    this.staticLayer.addChild(chassisShadow);

    drawBrassPanel(this.staticLayer, cabinetX, bodyY, cabinetW, bodyH, {
      fill: HEX.ironPanel,
      border: armed ? HEX.censorRedDark : HEX.brass,
      borderWidth: 3,
    });

    // Diegetic Proof-Check Sight-Glass Gauge
    const gaugeX = cabinetX + 24;
    const gaugeY = bodyY + 14;
    const gaugeW = cabinetW - 48;
    const gaugeH = 32;
    this.drawQuotaGauge(state, gaugeX, gaugeY, gaugeW, gaugeH);

    // 4. 5×3 Reel-Cylinder Matrix geometry passed to PressAnimator
    const matrixTop = gaugeY + gaugeH + 12;
    const matrixBottom = bodyY + bodyH - 46;
    const matrixH = Math.max(140, matrixBottom - matrixTop);
    const matrixW = cabinetW - 48;
    const matrixX = cabinetX + 24;
    const colGap = 10;
    const colW = (matrixW - colGap * (PRESS_COLS - 1)) / PRESS_COLS;
    const rowGap = 6;
    const headerH = 22;
    const holdBtnH = 25;
    const cellAreaY = matrixTop + headerH;
    const cellAreaH = matrixH - headerH;
    const cellH = (cellAreaH - rowGap * (PRESS_ROWS - 1)) / PRESS_ROWS;

    for (let col = 0; col < PRESS_COLS; col += 1) {
      const cx = matrixX + col * (colW + colGap);
      const isHeld = state.cycle.heldColumns[col];
      const hasGraft = state.columnGrafts.some((g) => g.col === col);
      const plate = new Graphics();
      plate
        .roundRect(cx, matrixTop, colW, headerH - 3, 2)
        .fill({ color: isHeld || hasGraft ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: isHeld || hasGraft ? HEX.lampHot : HEX.brassDark, width: 1 });
      this.staticLayer.addChild(plate);
      this.staticLayer.addChild(
        makeText(
          hasGraft ? `COL ${ROMAN_COLS[col]} · GRAFT` : `COL ${ROMAN_COLS[col]}`,
          {
            fontSize: 9.5,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: isHeld || hasGraft ? HEX.newsprint : HEX.brassLight,
          },
          cx + colW / 2,
          matrixTop + (headerH - 3) / 2,
        ),
      );

      const holdDisabled =
        state.hands.penalties.columnHoldDisabled ||
        showGuillotineChoice ||
        this.pressAnimator.isBusy();
      this.staticLayer.addChild(
        makeBrassButton(
          state.hands.penalties.columnHoldDisabled
            ? 'LOCKED'
            : isHeld
              ? 'HELD'
              : 'HOLD',
          cx + 2,
          matrixBottom + 7,
          colW - 4,
          holdBtnH,
          {
            active: isHeld,
            disabled: holdDisabled,
            fontSize: 9.5,
            onClick: () => {
              this.juice.audio.playBreakerSnap();
              this.engine.toggleColumnHold(col as PressCol);
            },
          },
        ),
      );
    }

    this.pressAnimator.build(state, {
      x: matrixX,
      y: matrixTop,
      colW,
      colGap,
      cellAreaY,
      cellAreaH,
      cellH,
      rowGap,
    });

    // 5. Left Flank Diegetic Instruments (Pressure Dial, Blood-Ink Vial, Brass Stamp Tray)
    const flankW = 104;
    const flankX = cabinetX - flankW - 18;
    if (flankX > 14) {
      this.drawPressureDial(state, flankX + 10, bodyY + 18, 36);
      this.drawBloodInkVial(state, flankX, bodyY + 132, flankW, 74);
      this.drawStampTray(state, flankX, bodyY + 224, flankW, 82);
    }

    // 6. Ink-stamped Work-Order Cycle Mode tags below cabinet apron
    const modeRowY = bodyY + bodyH + 8;
    const modeGap = 12;
    const modeCount = state.cycle.availableModes.length;
    const modeBtnW = Math.min(230, (cabinetW - modeGap * (modeCount - 1)) / modeCount);
    state.cycle.availableModes.forEach((cfg, idx) => {
      const mx = cabinetX + idx * (modeBtnW + modeGap);
      const active = state.cycle.selectedMode === cfg.mode;
      this.staticLayer.addChild(
        makeBrassButton(
          `${cfg.label} (${cfg.pulls}P · ${cfg.stampReward}★)`,
          mx,
          modeRowY,
          modeBtnW,
          30,
          {
            active,
            disabled: showGuillotineChoice || this.pressAnimator.isBusy(),
            fontSize: 10,
            onClick: () => this.engine.selectCycleMode(cfg.mode),
          },
        ),
      );
    });

    // 7. Heavy Cast-Iron Impression Lever + Pulls Ratchet Counter + QUEUED Lamp (Right Flank)
    const leverBoxX = cabinetX + cabinetW + 18;
    const leverBoxY = bodyY + 10;
    const leverBoxW = Math.max(96, Math.round(112 * scale));
    const leverBoxH = bodyH - 18;
    this.drawImpressionLever(state, leverBoxX, leverBoxY, leverBoxW, leverBoxH);

    // 8. Big Weathered First-Person Hands & Tabletop Guillotine Clamp
    const restW = Math.min(cabinetW + 250, width - 48);
    const restX = Math.round(width * 0.5 - restW / 2);
    const restY = height - tickerBottomPad - handsReserve;
    this.hands.rebuild(
      state.hands,
      { restX, restY, restW, restH: handsReserve, centerX: width * 0.5 },
      armed,
      state.settings.reducedFlashing,
    );

    const needsCycleCommit =
      (state.phase === 'cycle_select' || state.phase === 'between_cycles') &&
      !busy;

    // 9. Editor Work-Order Commit Sheet / Guillotine Choice / Endings
    if (showGuillotineChoice) {
      this.drawGuillotineChoiceModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (needsCycleCommit) {
      this.drawCycleCommitModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (state.phase === 'true_ending' || state.phase === 'jam_complete') {
      const isJam = Boolean(this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset);
      const ow = Math.min(580, cabinetW - 40);
      const oh = 132;
      const ox = cabinetX + (cabinetW - ow) / 2;
      const oy = bodyY + (bodyH - oh) / 2;
      drawBrassPanel(this.modalLayer, ox, oy, ow, oh, {
        fill: HEX.ironDark,
        border: HEX.amber,
        borderWidth: 3,
      });
      this.modalLayer.addChild(
        makeText(
          isJam
            ? 'FINAL EDITION APPROVED — SHIFT SURVIVED'
            : 'FINAL EDITION PRINTED — OVERRIDE COMPLETE',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 16,
            fontWeight: 'bold',
            fill: HEX.amber,
            letterSpacing: 1.5,
          },
          ox + ow / 2,
          oy + 38,
        ),
      );
      if (isJam && this.onViewHeadline) {
        this.modalLayer.addChild(
          makeBrassButton('VIEW FRONT PAGE', ox + ow / 2 - 198, oy + 72, 186, 36, {
            active: false,
            fontSize: 10.5,
            onClick: () => this.onViewHeadline?.(),
          }),
        );
        this.modalLayer.addChild(
          makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 + 12, oy + 72, 186, 36, {
            active: true,
            fontSize: 10.5,
            onClick: () => this.engine.resetRun(),
          }),
        );
      } else {
        this.modalLayer.addChild(
          makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 - 96, oy + 74, 192, 34, {
            active: true,
            fontSize: 11,
            onClick: () => this.engine.resetRun(),
          }),
        );
      }
    } else if (state.phase === 'game_over') {
      const ow = Math.min(540, cabinetW - 40);
      const oh = 108;
      const ox = cabinetX + (cabinetW - ow) / 2;
      const oy = bodyY + (bodyH - oh) / 2;
      drawBrassPanel(this.modalLayer, ox, oy, ow, oh, {
        fill: HEX.ironDark,
        border: HEX.censorRed,
        borderWidth: 3,
      });
      this.modalLayer.addChild(
        makeText(
          'OPERATOR UNFIT — DISPATCHING REPLACEMENT',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 16,
            fontWeight: 'bold',
            fill: HEX.censorRed,
            letterSpacing: 1.5,
          },
          ox + ow / 2,
          oy + 38,
        ),
      );
      this.modalLayer.addChild(
        makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 - 96, oy + 62, 192, 32, {
          active: true,
          fontSize: 11,
          onClick: () => this.engine.resetRun(),
        }),
      );
    }
  }

  private drawQuotaGauge(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    this.gaugeRect = { x, y, w, h };
    const q = state.quota;
    const frame = new Graphics();
    frame
      .roundRect(x, y, w, h, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brass, width: 1.6 });
    this.staticLayer.addChild(frame);

    const fill = new Graphics();
    this.gaugeFill = fill;
    this.staticLayer.addChild(fill);

    // Subtle glass tube glare band across sight-glass
    const glare = new Graphics();
    glare.rect(x + 4, y + 3, w - 8, 3).fill({ color: HEX.newsprint, alpha: 0.14 });
    this.staticLayer.addChild(glare);

    const c1Pct = q.proofCheckCycle1Ratio;
    const c2Pct = q.proofCheckCycle2Ratio;
    const c1X = x + Math.round(w * c1Pct);
    const c2X = x + Math.round(w * c2Pct);

    const ticks = new Graphics();
    ticks.rect(c1X - 1.5, y - 4, 3, 9).fill({ color: HEX.censorRed });
    ticks.rect(c1X - 1.5, y + h - 5, 3, 9).fill({ color: HEX.censorRed });
    ticks.rect(c2X - 1.5, y - 4, 3, 9).fill({ color: HEX.censorRed });
    ticks.rect(c2X - 1.5, y + h - 5, 3, 9).fill({ color: HEX.censorRed });
    this.staticLayer.addChild(ticks);

    const badgeLeft = new Graphics();
    badgeLeft
      .roundRect(x + 6, y + 5, 290, h - 10, 2)
      .fill({ color: HEX.ironDark, alpha: 0.86 });
    this.staticLayer.addChild(badgeLeft);

    const badgeRight = new Graphics();
    badgeRight
      .roundRect(x + w - 216, y + 5, 210, h - 10, 2)
      .fill({ color: HEX.ironDark, alpha: 0.86 });
    this.staticLayer.addChild(badgeRight);

    this.gaugeText = makeText(
      '',
      { fontSize: 10, fontWeight: 'bold', fill: HEX.newsprint, letterSpacing: 0.6 },
      x + 12,
      y + h / 2,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeText);

    this.staticLayer.addChild(
      makeText(
        `DUE ${state.cycle.currentCheckpointTarget}  ·  FINAL ${q.finalQuota}`,
        { fontSize: 9.8, fontWeight: 'bold', fill: HEX.lampHot },
        x + w - 12,
        y + h / 2,
        1,
        0.5,
      ),
    );
    this.refreshGaugeLive();
  }

  private refreshGaugeLive(): void {
    const state = this.lastState;
    if (!state || !this.gaugeFill || !this.gaugeText) return;
    const { x, y, w, h } = this.gaugeRect;
    const q = state.quota;
    const target = Math.max(1, state.cycle.currentCheckpointTarget);
    const safeBanked = state.cycle.bankedImpressions;
    const liveTotal =
      this.pressAnimator.isBusy() && this.rollingBonusImpressions > 0
        ? Math.min(
            safeBanked + state.cycle.unbankedImpressions,
            this.baseBankedBeforePull + this.rollingBonusImpressions,
          )
        : safeBanked + state.cycle.unbankedImpressions;
    const unbankedVisible = Math.max(0, liveTotal - safeBanked);
    const bankedRatio = Math.min(1, safeBanked / target);
    const totalRatio = Math.min(1, liveTotal / target);

    this.gaugeFill.clear();
    if (totalRatio > 0) {
      // Tarnished brass shows unbanked Impressions at risk of Blackout
      this.gaugeFill
        .roundRect(x + 2, y + 2, Math.max(4, (w - 4) * totalRatio), h - 4, 2)
        .fill({ color: unbankedVisible > 0 ? HEX.brass : HEX.amber });
    }
    if (bankedRatio > 0) {
      // Solid tungsten amber shows safely banked Impressions
      this.gaugeFill
        .roundRect(x + 2, y + 2, Math.max(4, (w - 4) * bankedRatio), h - 4, 2)
        .fill({ color: HEX.amber });
    }

    const cycleTag = state.cycle.isOvertime ? 'OVERTIME' : `C${state.cycle.cycleNumber}`;
    const riskSuffix = unbankedVisible > 0 ? ` (+${unbankedVisible})` : '';
    this.gaugeText.text = `ED.${q.editionNumber} · ${cycleTag} · ${liveTotal}/${target} DUE${riskSuffix}`;
    this.gaugeText.style.fill = state.cycle.isOvertime ? HEX.censorRed : HEX.newsprint;
  }

  private drawImpressionLever(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const housing = drawBrassPanel(this.staticLayer, x, y, w, h, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });

    // Mechanical Pulls Ratchet Counter plaque at top of lever housing
    const counterBg = new Graphics();
    counterBg
      .roundRect(x + 10, y + 10, w - 20, 34, 2)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brassDark, width: 1.2 });
    this.staticLayer.addChild(counterBg);
    this.staticLayer.addChild(
      makeText(
        'PULLS',
        { fontSize: 7.5, fontWeight: 'bold', letterSpacing: 1.2, fill: HEX.brassLight },
        x + w / 2,
        y + 19,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `${state.cycle.pullsRemaining}/${state.cycle.pullsTotal}`,
        { fontSize: 13, fontWeight: 'bold', fill: HEX.lampHot },
        x + w / 2,
        y + 34,
      ),
    );

    // Diegetic QUEUED indicator lamp collar (lit when Space is pressed during animation)
    this.queuedLampPos = { x: x + 10, y: y + 50, w: w - 20 };
    const lamp = new Graphics();
    this.queuedLamp = lamp;
    this.staticLayer.addChild(lamp);
    const qText = makeText(
      'QUEUED',
      { fontSize: 8.5, fontWeight: 'bold', letterSpacing: 1.2, fill: HEX.ironDark },
      x + w / 2,
      y + 59,
    );
    this.queuedText = qText;
    this.staticLayer.addChild(qText);
    this.refreshQueuedIndicator();

    const drag = state.hands.penalties.leverDragFactor;
    const strainActive = drag > 1.05 || state.hands.penalties.leverJamChance > 0;
    const strainColor =
      state.hands.penalties.rightHandUnusable || state.hands.penalties.leverJamChance > 0
        ? HEX.censorRed
        : HEX.amber;

    if (strainActive) {
      const barW = w - 24;
      const barX = x + 12;
      const barY = y + 76;
      const fillRatio = Math.min(1, (drag - 0.85) / 1.15);
      const sg = new Graphics();
      sg.roundRect(barX, barY, barW, 8, 2)
        .fill({ color: HEX.charcoal })
        .stroke({ color: strainColor, width: 1 });
      sg.roundRect(barX + 1, barY + 1, Math.max(4, (barW - 2) * fillRatio), 6, 1).fill({
        color: strainColor,
      });
      this.staticLayer.addChild(sg);
    }

    const trackX = x + w / 2 - 7;
    const trackY = y + (strainActive ? 92 : 78);
    const trackH = Math.max(96, h - (strainActive ? 156 : 142));
    const slot = new Graphics();
    slot
      .roundRect(trackX, trackY, 14, trackH, 7)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brassDark, width: 2 });
    this.staticLayer.addChild(slot);

    const pivot = new Container();
    pivot.position.set(x + w / 2, trackY + trackH * 0.78);
    const arm = new Graphics();
    const armLen = Math.max(68, trackH * 0.68);
    arm
      .rect(-5.5, -armLen, 11, armLen)
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.brassLight, width: 1 });
    // Specular rod highlight
    arm.rect(-3, -armLen + 2, 3, armLen - 4).fill({ color: HEX.lampHot, alpha: 0.35 });
    // Crimson bakelite lever grip handle
    arm
      .roundRect(-25, -armLen - 22, 50, 26, 6)
      .fill({
        color: state.phase === 'guillotine_choice' ? HEX.censorRedDark : HEX.censorRed,
      })
      .stroke({ color: HEX.newsprint, width: 1.4 });
    arm.rect(-19, -armLen - 17, 38, 4).fill({ color: HEX.lampHot, alpha: 0.42 });
    pivot.addChild(arm);
    this.staticLayer.addChild(pivot);
    this.leverArmPivot = pivot;

    const cycleLocked =
      state.phase === 'cycle_select' || state.phase === 'between_cycles';
    const disabled =
      state.phase === 'guillotine_choice' ||
      state.phase === 'game_over' ||
      state.phase === 'true_ending' ||
      state.phase === 'jam_complete' ||
      cycleLocked;
    const btnLabel = cycleLocked
      ? 'PICK CYCLE'
      : state.hands.penalties.rightHandUnusable
        ? 'LEFT PULL'
        : 'PULL [SPC]';
    this.staticLayer.addChild(
      makeBrassButton(btnLabel, x + 8, y + h - 44, w - 16, 34, {
        active: !disabled,
        disabled,
        fontSize: 10,
        onClick: () => this.requestPull(),
      }),
    );

    if (!disabled) {
      housing.eventMode = 'static';
      housing.cursor = 'pointer';
      housing.on('pointertap', () => this.requestPull());
      pivot.eventMode = 'static';
      pivot.cursor = 'pointer';
      pivot.on('pointertap', () => this.requestPull());
    }
  }

  private refreshQueuedIndicator(): void {
    const lamp = this.queuedLamp;
    const label = this.queuedText;
    if (!lamp || !label) return;
    const { x, y, w } = this.queuedLampPos;
    lamp.clear();
    if (this.pullQueued) {
      lamp
        .roundRect(x, y, w, 18, 2)
        .fill({ color: HEX.lampHot })
        .stroke({ color: HEX.newsprint, width: 1 });
      label.visible = true;
      label.text = 'QUEUED';
      label.style.fill = HEX.ironDark;
    } else {
      lamp
        .roundRect(x, y, w, 18, 2)
        .fill({ color: HEX.trueBlack, alpha: 0.45 })
        .stroke({ color: HEX.brassDark, width: 1, alpha: 0.6 });
      label.visible = true;
      label.text = 'READY';
      label.style.fill = HEX.brassDark;
    }
  }

  private buildFallbackTelemetry(state: GameState): string {
    if (state.phase === 'cycle_select') {
      return `CHIEF EDITOR: ${state.quota.editionTitle} — COMMIT CYCLE ${state.cycle.cycleNumber} TO UNLOCK LEVER.`;
    }
    if (state.phase === 'between_cycles') {
      return `LINOTYPE: PROOF CHECK PASSED. SWIVEL OPEN FOR CRUCIBLE / DUMBWAITER OR COMMIT CYCLE ${state.cycle.cycleNumber}.`;
    }
    if (state.phase === 'guillotine_choice') {
      return 'GUILLOTINE CLAMP: PROOF CHECK MISSED. SELECT LEFT OR RIGHT HAND.';
    }
    if (state.phase === 'true_ending') {
      return 'MASTER OVERRIDE: FORBIDDEN FINAL EDITION PRINTED.';
    }
    if (state.phase === 'game_over') {
      return 'CHIEF EDITOR: OPERATOR UNFIT — DISPATCHING REPLACEMENT.';
    }
    const pull = state.lastPull;
    if (!pull) {
      return `LINOTYPE: ${state.quota.editionTitle} — PULL LEVER [SPACE].`;
    }
    if (pull.leverJammed) return 'IMPRESSION LEVER: JAMMED — PULL AGAIN.';
    if (pull.triggeredBlackout) {
      return pull.blackoutBypassedByDieId
        ? 'BYPASS FUSE: CENSOR BLACKOUT ABSORBED.'
        : `CENSOR BLACKOUT: ${pull.impressionsBurned} UNBANKED IMPRESSIONS BURNED.`;
    }
    if (pull.patternHits.length > 0) {
      return `PROOF SHEET: +${pull.totalImpressions} IMPRESSIONS ACROSS ${pull.patternHits.length} PATTERN${pull.patternHits.length > 1 ? 'S' : ''}.`;
    }
    return pull.pityValveBonus > 0
      ? `LINOTYPE: DEAD PULL. STEAM RELIEF +${pull.pityValveBonus} PRESSURE.`
      : 'LINOTYPE: DEAD PULL — NO PATTERNS.';
  }

  private drawCycleCommitModal(
    state: GameState,
    cabinetX: number,
    bodyY: number,
    cabinetW: number,
    bodyH: number,
  ): void {
    const dim = new Graphics();
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.trueBlack, alpha: 0.72 });
    this.modalLayer.addChild(dim);

    const mw = Math.min(620, cabinetW - 56);
    const mh = 224;
    const mx = cabinetX + (cabinetW - mw) / 2;
    const my = bodyY + (bodyH - mh) / 2;

    // Physical Editor's Work-Order Sheet resting on the press bed with brass clipboard clamp
    const sheet = new Graphics();
    sheet.roundRect(mx + 6, my + 8, mw, mh, 3).fill({ color: HEX.trueBlack, alpha: 0.7 });
    sheet
      .roundRect(mx, my, mw, mh, 2)
      .fill({ color: HEX.newsprint })
      .stroke({ color: HEX.brassDark, width: 2.5 });
    // Aged ink inner rule border
    sheet.rect(mx + 10, my + 12, mw - 20, mh - 22).stroke({
      color: HEX.ironDark,
      width: 1,
      alpha: 0.45,
    });
    // Heavy brass clipboard clamp at top edge
    sheet
      .roundRect(mx + mw / 2 - 58, my - 10, 116, 20, 3)
      .fill({ color: HEX.brass })
      .stroke({ color: HEX.ironDark, width: 1.8 });
    sheet.rect(mx + mw / 2 - 48, my - 7, 96, 4).fill({ color: HEX.lampHot, alpha: 0.55 });
    this.modalLayer.addChild(sheet);

    const isOpening = state.pullHistoryCount === 0 && state.editionNumber === 1;
    const isBetween = state.phase === 'between_cycles';
    this.modalLayer.addChild(
      makeText(
        isBetween
          ? `PROOF CHECK PASSED — CYCLE ${state.cycle.cycleNumber} ORDER`
          : `${state.quota.editionTitle} — CYCLE ${state.cycle.cycleNumber} ORDER`,
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 15.5,
          fontWeight: 'bold',
          letterSpacing: 1.4,
          fill: HEX.ironDark,
        },
        mx + mw / 2,
        my + 32,
      ),
    );
    this.modalLayer.addChild(
      makeText(
        isBetween
          ? `DUE: ${state.cycle.currentCheckpointTarget} IMP  ·  SWIVEL OPEN FOR CRUCIBLE & SHOP`
          : isOpening
            ? 'MATCH GLYPHS ON 5×3 PRESS TO PAY QUOTA · MISS A CHECK, FEED A FINGER'
            : `DUE: ${state.cycle.currentCheckpointTarget} IMP  ·  SIGN RUN ORDER TO UNLOCK LEVER`,
        {
          fontSize: isOpening ? 9.0 : 9.8,
          fontWeight: 'bold',
          fill: HEX.censorRedDark,
          letterSpacing: 0.6,
        },
        mx + mw / 2,
        my + 58,
      ),
    );

    const modes = state.cycle.availableModes;
    const gap = 18;
    const cardW = (mw - 48 - gap * Math.max(0, modes.length - 1)) / Math.max(1, modes.length);
    const cardY = my + 84;
    const cardH = 114;

    modes.forEach((cfg, idx) => {
      const cx = mx + 24 + idx * (cardW + gap);
      const extraInk =
        cfg.mode === 'short_edition' ? state.hands.penalties.shortEditionExtraInkPerPull : 0;
      const cap = state.hands.penalties.maxPullsPerCycleCap;
      const pulls = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;

      const cg = new Graphics();
      cg.roundRect(cx, cardY, cardW, cardH, 2)
        .fill({ color: HEX.gauzeDirty, alpha: 0.9 })
        .stroke({
          color: cfg.mode === 'short_edition' ? HEX.censorRedDark : HEX.ironDark,
          width: 1.6,
        });
      this.modalLayer.addChild(cg);

      this.modalLayer.addChild(
        makeText(
          `${pulls} PULLS  ·  +${cfg.stampReward} ★ STAMP${cfg.stampReward > 1 ? 'S' : ''}`,
          { fontSize: 11, fontWeight: 'bold', fill: HEX.ironDark },
          cx + cardW / 2,
          cardY + 24,
        ),
      );
      this.modalLayer.addChild(
        makeText(
          extraInk > 0 ? `${cfg.riskNote} (+${extraInk} Ink/pull)` : cfg.riskNote,
          {
            fontSize: 9.2,
            fill: extraInk > 0 ? HEX.censorRedDark : HEX.ironPanel,
            wordWrap: true,
            wordWrapWidth: cardW - 22,
            align: 'center',
          },
          cx + cardW / 2,
          cardY + 46,
        ),
      );
      this.modalLayer.addChild(
        makeBrassButton(cfg.label, cx + 18, cardY + 68, cardW - 36, 34, {
          active: true,
          danger: cfg.mode === 'short_edition',
          fontSize: 11,
          onClick: () => this.engine.selectCycleMode(cfg.mode),
        }),
      );
    });
  }

  private drawGuillotineChoiceModal(
    state: GameState,
    cabinetX: number,
    bodyY: number,
    cabinetW: number,
    bodyH: number,
  ): void {
    const dim = new Graphics();
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.trueBlack, alpha: 0.82 });
    this.modalLayer.addChild(dim);

    const mw = Math.min(590, cabinetW - 64);
    const mh = 214;
    const mx = cabinetX + (cabinetW - mw) / 2;
    const my = bodyY + (bodyH - mh) / 2;
    drawBrassPanel(this.modalLayer, mx, my, mw, mh, {
      fill: HEX.charcoal,
      border: HEX.censorRed,
      borderWidth: 3,
    });

    this.modalLayer.addChild(
      makeText(
        'PROOF CHECK MISSED — FEED THE CLAMP',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 17,
          fontWeight: 'bold',
          letterSpacing: 2,
          fill: HEX.censorRed,
        },
        mx + mw / 2,
        my + 32,
      ),
    );
    const bloodPct = Math.round(state.hands.bloodInkPerFinger * 100);
    this.modalLayer.addChild(
      makeText(
        `CHOPS REQUIRED: ${state.cycle.pendingGuillotineChops}  ·  BLOOD INK BONUS: +${bloodPct}% MULT PER LOST FINGER`,
        { fontSize: 10.5, fontWeight: 'bold', fill: HEX.amber, letterSpacing: 0.8 },
        mx + mw / 2,
        my + 60,
      ),
    );

    const cardW = (mw - 64) / 2;
    const cardY = my + 84;
    const cardH = 108;

    const triggerChoice = (hand: HandSide): void => {
      this.chooseGuillotineHandShortcut(hand);
    };

    this.drawChoiceHandCard(
      mx + 22,
      cardY,
      cardW,
      cardH,
      '[L] CLAMP LEFT HAND',
      state.hands.leftDigitStatuses,
      `${state.hands.leftFingers}/5 INTACT · LOCKS DIE SLOTS`,
      state.hands.leftFingers <= 0,
      () => triggerChoice('left'),
    );
    this.drawChoiceHandCard(
      mx + 42 + cardW,
      cardY,
      cardW,
      cardH,
      '[R] CLAMP RIGHT HAND',
      state.hands.rightDigitStatuses,
      `${state.hands.rightFingers}/5 INTACT · DEGRADES LEVER`,
      state.hands.rightFingers <= 0,
      () => triggerChoice('right'),
    );
  }

  private drawChoiceHandCard(
    x: number,
    y: number,
    w: number,
    h: number,
    buttonLabel: string,
    statuses: readonly import('../contracts').FingerStatus[],
    warningText: string,
    disabled: boolean,
    onClick: () => void,
  ): void {
    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: disabled ? HEX.brassDark : HEX.censorRedDark, width: 1.5 });
    this.modalLayer.addChild(g);

    // 5 visual digit pips so the player immediately reads each hand's state
    const pipGap = 22;
    const pipStartX = x + w / 2 - pipGap * 2;
    const pipY = y + 20;
    const pipG = new Graphics();
    statuses.forEach((st, i) => {
      const px = pipStartX + i * pipGap;
      if (st === 'intact') {
        pipG.circle(px, pipY, 6).fill({ color: HEX.skinLight }).stroke({ color: HEX.amber, width: 1.2 });
      } else if (st === 'brass_splint') {
        pipG.roundRect(px - 5, pipY - 6, 10, 12, 2).fill({ color: HEX.brass }).stroke({ color: HEX.lampHot, width: 1.2 });
      } else {
        pipG.moveTo(px - 5, pipY - 5).lineTo(px + 5, pipY + 5).stroke({ color: HEX.censorRed, width: 2.2 });
        pipG.moveTo(px + 5, pipY - 5).lineTo(px - 5, pipY + 5).stroke({ color: HEX.censorRed, width: 2.2 });
      }
    });
    this.modalLayer.addChild(pipG);

    this.modalLayer.addChild(
      makeText(
        warningText,
        { fontSize: 9.2, fontWeight: 'bold', fill: disabled ? HEX.newsprintDim : HEX.brassLight },
        x + w / 2,
        y + 42,
      ),
    );
    this.modalLayer.addChild(
      makeBrassButton(buttonLabel, x + 16, y + 60, w - 32, 34, {
        danger: true,
        disabled,
        fontSize: 10.5,
        onClick,
      }),
    );
  }

  public tick(deltaSec: number): void {
    this.atmosClock += deltaSec;

    // Gentle void presence glint & floating dust motes in the amber beam
    if (!this.reducedFlashing) {
      this.drawVoidGlint();
      for (const m of this.dustMotes) {
        m.y -= m.speedY * deltaSec;
        m.x += Math.sin(this.atmosClock * 0.6 + m.phase) * m.driftX * deltaSec;
        if (m.y < 14) {
          m.y = this.lastHeight * 0.78;
        }
      }
      this.drawDustMotes();
    }

    if (this.leverPullAnim > 0) {
      const drag = this.lastState?.hands.penalties.leverDragFactor ?? 1;
      this.leverPullAnim = Math.max(0, this.leverPullAnim - (deltaSec * 2.6) / drag);
      const swing = Math.sin(this.leverPullAnim * Math.PI);
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = swing * 0.85;
      }
      this.hands.setLeverThrow(swing);
    } else if (this.pullQueued) {
      // Pre-cocked mechanical tension while next pull is queued
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = 0.18;
      }
      if (this.queuedLamp && !this.reducedFlashing) {
        this.queuedLamp.alpha = 0.78 + Math.sin(this.atmosClock * 14) * 0.22;
      }
      this.hands.setLeverThrow(0.14);
    } else {
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = 0;
      }
      if (this.queuedLamp) {
        this.queuedLamp.alpha = 1;
      }
      this.hands.setLeverThrow(0);
    }

    if (this.reactionTimer > 0) {
      this.reactionTimer = Math.max(0, this.reactionTimer - deltaSec);
      if (this.reactionGroup) {
        this.reactionGroup.alpha = Math.min(1, this.reactionTimer / 0.6);
      }
      if (this.reactionTimer <= 0 && this.reactionGroup) {
        this.reactionGroup.destroy({ children: true });
        this.reactionGroup = null;
      }
    }

    this.pressAnimator.tick(deltaSec);
    this.hands.tick(deltaSec);
  }

  public destroy(): void {
    this.pressAnimator.destroy();
    this.hands.destroy();
    this.view.destroy({ children: true });
  }
}
