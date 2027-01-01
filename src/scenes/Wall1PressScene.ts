import { Container, Graphics, Text } from 'pixi.js';
import {
  PRESS_COLS,
  PRESS_ROWS,
  type DeadpressEngine,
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
  drawBunkerBackdrop,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
  type StageJuiceHooks,
} from './wallUtils';

const ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

export class Wall1PressScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly staticLayer = new Container();
  private readonly modalLayer = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;
  private readonly pressAnimator: PressAnimator;
  private readonly hands: FirstPersonHands;

  private lastState: GameState | null = null;
  private lastWidth = 1280;
  private lastHeight = 720;

  private leverArmPivot: Container | null = null;
  private leverPullAnim = 0;
  private gaugeText: Text | null = null;
  private gaugeFill: Graphics | null = null;
  private gaugeRect = { x: 0, y: 0, w: 0, h: 0 };
  private rollingBonusImpressions = 0;
  private guillotineChoiceAnnounced = false;
  private baseBankedBeforePull = 0;

  public constructor(engine: DeadpressEngine, juice: StageJuiceHooks) {
    this.engine = engine;
    this.juice = juice;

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
      },
    );
    this.hands = new FirstPersonHands();

    this.view.addChild(this.staticLayer);
    this.view.addChild(this.pressAnimator.view);
    this.view.addChild(this.hands.view);
    this.view.addChild(this.modalLayer);
  }

  /** Safe entry point for Spacebar / Lever click honoring animation phase. */
  public requestPull(): void {
    if (this.hands.isChopping()) return;
    if (this.pressAnimator.isBusy()) {
      this.pressAnimator.fastForwardHold();
      return;
    }
    const state = this.engine.getState();
    if (
      state.phase === 'guillotine_choice' ||
      state.phase === 'game_over' ||
      state.phase === 'cycle_select' ||
      state.phase === 'between_cycles' ||
      state.phase === 'true_ending'
    ) {
      return;
    }
    this.baseBankedBeforePull =
      state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    this.engine.pullLever();
  }

  public update(state: GameState, width: number, height: number): void {
    if (
      (!state.lastPull || state.pullHistoryCount === 0) &&
      this.pressAnimator.getLastPullIndex() > 0
    ) {
      this.pressAnimator.reset();
    }
    const prevPullIndex = this.pressAnimator.getLastPullIndex();
    const newPull = state.lastPull;
    const isFreshPull = Boolean(newPull && newPull.pullIndex > prevPullIndex);

    this.lastState = state;
    this.lastWidth = width;
    this.lastHeight = height;

    this.rebuild(state, width, height);

    if (isFreshPull && newPull) {
      this.leverPullAnim = 1.0;
      if (newPull.leverJammed) {
        this.hands.triggerJamRecoil();
      }
      this.pressAnimator.startPull(newPull, state);
    }
  }

  private rebuild(state: GameState, width: number, height: number): void {
    this.staticLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.leverArmPivot = null;
    this.gaugeText = null;
    this.gaugeFill = null;

    const showGuillotineChoice =
      state.phase === 'guillotine_choice' &&
      state.cycle.pendingGuillotineChops > 0 &&
      !this.pressAnimator.isBusy() &&
      !this.hands.isChopping();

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

    drawBunkerBackdrop(
      this.staticLayer,
      width,
      height,
      armed ? HEX.censorRed : HEX.amber,
      state.settings.reducedFlashing,
    );

    const b = computeWallBounds(width, height);
    const scale = Math.min(1, b.safeWidth / 1140, b.safeHeight / 680);

    // Wall station title plaque
    this.staticLayer.addChild(
      makeText(
        'WALL 1 — BRASS LINOTYPE PRESS',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: Math.round(18 * Math.max(0.85, scale)),
          fontWeight: 'bold',
          letterSpacing: 3,
          fill: HEX.amber,
        },
        b.centerX,
        b.safeTop + 12,
      ),
    );

    // Core cabinet sizing (clears Guillotine overhead rail cleanly at 1280×720–1920×1080)
    const restReserve = Math.min(114, Math.max(88, Math.round(b.safeHeight * 0.165)));
    const railClearance = b.safeHeight <= 640 ? 128 : 112;
    const cabinetW = Math.min(Math.round(b.safeWidth * 0.72), 860);
    const cabinetH = Math.min(Math.round(b.safeHeight - restReserve - railClearance), 492);
    const cabinetX = Math.round(b.centerX - cabinetW / 2 - 42 * scale);
    const cabinetY = Math.round(b.safeTop + 32);

    // 1. Overhead Brass Ticker-Tape housing
    const tickerH = 38;
    drawBrassPanel(this.staticLayer, cabinetX + 26, cabinetY, cabinetW - 52, tickerH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      rivets: false,
    });
    const latestMsg = state.tickerLog[state.tickerLog.length - 1];
    const fallbackLine = this.buildFallbackTelemetry(state);
    const tickerColor = latestMsg
      ? latestMsg.tone === 'danger'
        ? HEX.censorRed
        : latestMsg.tone === 'warning' || latestMsg.tone === 'triumph'
          ? HEX.amber
          : HEX.newsprint
      : state.phase === 'guillotine_choice' || state.lastPull?.triggeredBlackout
        ? HEX.censorRed
        : state.phase === 'between_cycles' || (state.lastPull?.totalImpressions ?? 0) > 0
          ? HEX.amber
          : HEX.newsprint;
    const rawTicker = latestMsg
      ? `${latestMsg.speakerLabel}: ${latestMsg.text}`
      : fallbackLine;
    const clippedTicker =
      rawTicker.length > 98 ? `${rawTicker.slice(0, 95)}…` : rawTicker;
    this.staticLayer.addChild(
      makeText(
        clippedTicker,
        { fontSize: 10, fontWeight: 'bold', fill: tickerColor, letterSpacing: 0.4 },
        cabinetX + cabinetW / 2,
        cabinetY + tickerH / 2,
      ),
    );

    // 2. Main Linotype Press body
    const bodyY = cabinetY + tickerH + 8;
    const bodyH = cabinetH - tickerH - 8;
    drawBrassPanel(this.staticLayer, cabinetX, bodyY, cabinetW, bodyH, {
      fill: HEX.ironPanel,
      border: armed ? HEX.censorRedDark : HEX.brass,
      borderWidth: 3,
    });

    // Quota & Proof-Check Gauge
    const gaugeX = cabinetX + 24;
    const gaugeY = bodyY + 18;
    const gaugeW = cabinetW - 48;
    const gaugeH = 34;
    this.drawQuotaGauge(state, gaugeX, gaugeY, gaugeW, gaugeH);

    // 3. 5×3 Reel-Cylinder Matrix geometry passed to PressAnimator
    const matrixTop = gaugeY + gaugeH + 16;
    const matrixBottom = bodyY + bodyH - 56;
    const matrixH = Math.max(150, matrixBottom - matrixTop);
    const matrixW = cabinetW - 48;
    const matrixX = cabinetX + 24;
    const colGap = 10;
    const colW = (matrixW - colGap * (PRESS_COLS - 1)) / PRESS_COLS;
    const rowGap = 6;
    const headerH = 22;
    const holdBtnH = 26;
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
        .stroke({ color: isHeld || hasGraft ? HEX.amber : HEX.brassDark, width: 1 });
      this.staticLayer.addChild(plate);
      this.staticLayer.addChild(
        makeText(
          hasGraft ? `COL ${ROMAN_COLS[col]} · GRAFT` : `COL ${ROMAN_COLS[col]}`,
          {
            fontSize: 10,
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
          matrixBottom + 8,
          colW - 4,
          holdBtnH,
          {
            active: isHeld,
            disabled: holdDisabled,
            fontSize: 10,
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

    // 4. Cycle Mode selector buttons below cabinet skirt
    const modeRowY = bodyY + bodyH + 10;
    const modeGap = 12;
    const modeCount = state.cycle.availableModes.length;
    const modeBtnW = Math.min(240, (cabinetW - modeGap * (modeCount - 1)) / modeCount);
    state.cycle.availableModes.forEach((cfg, idx) => {
      const mx = cabinetX + idx * (modeBtnW + modeGap);
      const active = state.cycle.selectedMode === cfg.mode;
      this.staticLayer.addChild(
        makeBrassButton(
          `${cfg.label} (${cfg.pulls}P · ${cfg.stampReward}★)`,
          mx,
          modeRowY,
          modeBtnW,
          34,
          {
            active,
            disabled: showGuillotineChoice || this.pressAnimator.isBusy(),
            fontSize: 11,
            onClick: () => this.engine.selectCycleMode(cfg.mode),
          },
        ),
      );
    });

    this.staticLayer.addChild(
      makeText(
        `PULLS: ${state.cycle.pullsRemaining}/${state.cycle.pullsTotal}`,
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 1, fill: HEX.amber },
        cabinetX + cabinetW - 6,
        modeRowY + 17,
        1,
        0.5,
      ),
    );

    // 5. Heavy Cast-Iron Impression Lever (right of cabinet)
    const leverBoxX = cabinetX + cabinetW + 18;
    const leverBoxY = bodyY + 26;
    const leverBoxW = Math.max(94, Math.round(116 * scale));
    const leverBoxH = bodyH - 52;
    this.drawImpressionLever(state, leverBoxX, leverBoxY, leverBoxW, leverBoxH);

    // 6. First-Person Hands & Brass Guillotine Hand-Rest
    const restW = Math.min(cabinetW + 140, b.safeWidth - 16);
    const restX = Math.round(b.centerX - restW / 2);
    const restH = Math.min(114, Math.max(88, b.safeBottom - (modeRowY + 42)));
    const restY = b.safeBottom - restH;
    this.hands.rebuild(
      state.hands,
      { restX, restY, restW, restH, centerX: b.centerX },
      armed,
      state.settings.reducedFlashing,
    );

    const needsCycleCommit =
      (state.phase === 'cycle_select' || state.phase === 'between_cycles') &&
      !this.pressAnimator.isBusy() &&
      !this.hands.isChopping();

    // 7. Cycle Commit / Guillotine Choice / Ending overlays
    if (showGuillotineChoice) {
      this.drawGuillotineChoiceModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (needsCycleCommit) {
      this.drawCycleCommitModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (state.phase === 'true_ending') {
      const ow = Math.min(580, cabinetW - 40);
      const oh = 122;
      const ox = cabinetX + (cabinetW - ow) / 2;
      const oy = bodyY + (bodyH - oh) / 2;
      drawBrassPanel(this.modalLayer, ox, oy, ow, oh, {
        fill: HEX.ironDark,
        border: HEX.amber,
        borderWidth: 3,
      });
      this.modalLayer.addChild(
        makeText(
          'FINAL EDITION PRINTED — OVERRIDE COMPLETE',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 16,
            fontWeight: 'bold',
            fill: HEX.amber,
            letterSpacing: 1.5,
          },
          ox + ow / 2,
          oy + 40,
        ),
      );
      this.modalLayer.addChild(
        makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 - 96, oy + 70, 192, 34, {
          active: true,
          fontSize: 11,
          onClick: () => this.engine.resetRun(),
        }),
      );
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
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 1.5 });
    this.staticLayer.addChild(frame);

    const fill = new Graphics();
    this.gaugeFill = fill;
    this.staticLayer.addChild(fill);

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
      .roundRect(x + 6, y + 6, 268, h - 12, 2)
      .fill({ color: HEX.ironDark, alpha: 0.82 });
    this.staticLayer.addChild(badgeLeft);

    const badgeRight = new Graphics();
    badgeRight
      .roundRect(x + w - 256, y + 6, 250, h - 12, 2)
      .fill({ color: HEX.ironDark, alpha: 0.82 });
    this.staticLayer.addChild(badgeRight);

    this.gaugeText = makeText(
      '',
      { fontSize: 10, fontWeight: 'bold', fill: HEX.newsprint, letterSpacing: 0.7 },
      x + 12,
      y + h / 2,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeText);

    this.staticLayer.addChild(
      makeText(
        `CHK1 ${Math.round(c1Pct * 100)}% (${q.proofCheckCycle1Target})  ·  CHK2 ${Math.round(c2Pct * 100)}% (${q.proofCheckCycle2Target})`,
        { fontSize: 10, fill: HEX.amber },
        x + w - 10,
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
    const safeBanked = state.cycle.bankedImpressions;
    const liveTotal =
      this.pressAnimator.isBusy() && this.rollingBonusImpressions > 0
        ? Math.min(
            safeBanked + state.cycle.unbankedImpressions,
            this.baseBankedBeforePull + this.rollingBonusImpressions,
          )
        : safeBanked + state.cycle.unbankedImpressions;
    const unbankedVisible = Math.max(0, liveTotal - safeBanked);
    const bankedRatio = q.finalQuota > 0 ? Math.min(1, safeBanked / q.finalQuota) : 0;
    const totalRatio = q.finalQuota > 0 ? Math.min(1, liveTotal / q.finalQuota) : 0;

    this.gaugeFill.clear();
    if (totalRatio > 0) {
      // Tarnished brass shows unbanked Impressions currently at risk of Blackout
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
    this.gaugeText.text = `ED.${q.editionNumber} · ${cycleTag} · ${liveTotal}/${q.finalQuota} IMP${riskSuffix}`;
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

    const trackX = x + w / 2 - 7;
    const trackY = y + 44;
    const trackH = h - 114;
    const slot = new Graphics();
    slot
      .roundRect(trackX, trackY, 14, trackH, 7)
      .fill({ color: HEX.charcoal })
      .stroke({ color: HEX.brassDark, width: 2 });
    this.staticLayer.addChild(slot);

    const pivot = new Container();
    pivot.position.set(x + w / 2, trackY + trackH * 0.72);
    const arm = new Graphics();
    const armLen = Math.max(70, trackH * 0.62);
    arm.rect(-5, -armLen, 10, armLen).fill({ color: HEX.brassDark }).stroke({
      color: HEX.brassLight,
      width: 1,
    });
    arm
      .roundRect(-24, -armLen - 22, 48, 26, 6)
      .fill({
        color: state.phase === 'guillotine_choice' ? HEX.censorRedDark : HEX.censorRed,
      })
      .stroke({ color: HEX.newsprint, width: 1.5 });
    arm.rect(-18, -armLen - 16, 36, 4).fill({ color: HEX.amber, alpha: 0.35 });
    pivot.addChild(arm);
    this.staticLayer.addChild(pivot);
    this.leverArmPivot = pivot;

    const cycleLocked =
      state.phase === 'cycle_select' || state.phase === 'between_cycles';
    const disabled =
      state.phase === 'guillotine_choice' ||
      state.phase === 'game_over' ||
      state.phase === 'true_ending' ||
      cycleLocked;
    const btnLabel = cycleLocked
      ? 'PICK CYCLE'
      : state.hands.penalties.rightHandUnusable
        ? 'LEFT PULL'
        : 'PULL [SPC]';
    this.staticLayer.addChild(
      makeBrassButton(
        btnLabel,
        x + 8,
        y + h - 46,
        w - 16,
        34,
        {
          active: !disabled,
          disabled,
          fontSize: 10.5,
          onClick: () => this.requestPull(),
        },
      ),
    );

    if (!disabled) {
      housing.eventMode = 'static';
      housing.cursor = 'pointer';
      housing.on('pointertap', () => this.requestPull());
      pivot.eventMode = 'static';
      pivot.cursor = 'pointer';
      pivot.on('pointertap', () => this.requestPull());
    }

    const drag = state.hands.penalties.leverDragFactor;
    const strainActive = drag > 1.05 || state.hands.penalties.leverJamChance > 0;
    const strainColor =
      state.hands.penalties.rightHandUnusable || state.hands.penalties.leverJamChance > 0
        ? HEX.censorRed
        : HEX.amber;

    this.staticLayer.addChild(
      makeText(
        strainActive ? 'GRIP STRAIN' : 'LEVER',
        {
          fontSize: 9.5,
          fontWeight: 'bold',
          letterSpacing: 1.5,
          fill: strainActive ? strainColor : HEX.brassLight,
        },
        x + w / 2,
        y + 16,
      ),
    );

    if (strainActive) {
      const barW = w - 24;
      const barX = x + 12;
      const barY = y + 26;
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
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.ironDark, alpha: 0.72 });
    this.modalLayer.addChild(dim);

    const mw = Math.min(620, cabinetW - 56);
    const mh = 216;
    const mx = cabinetX + (cabinetW - mw) / 2;
    const my = bodyY + (bodyH - mh) / 2;
    drawBrassPanel(this.modalLayer, mx, my, mw, mh, {
      fill: HEX.charcoal,
      border: HEX.amber,
      borderWidth: 3,
    });

    const isBetween = state.phase === 'between_cycles';
    this.modalLayer.addChild(
      makeText(
        isBetween
          ? `PROOF CHECK PASSED — COMMIT CYCLE ${state.cycle.cycleNumber}`
          : `${state.quota.editionTitle} — COMMIT CYCLE ${state.cycle.cycleNumber}`,
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 15.5,
          fontWeight: 'bold',
          letterSpacing: 1.5,
          fill: HEX.amber,
        },
        mx + mw / 2,
        my + 32,
      ),
    );
    this.modalLayer.addChild(
      makeText(
        isBetween
          ? `CHECKPOINT TARGET: ${state.cycle.currentCheckpointTarget} IMP  ·  SWIVEL OPEN FOR CRUCIBLE & SHOP`
          : `CHECKPOINT TARGET: ${state.cycle.currentCheckpointTarget} IMP  ·  SELECT RUN SIZE TO UNLOCK LEVER`,
        { fontSize: 10, fontWeight: 'bold', fill: HEX.newsprint, letterSpacing: 0.8 },
        mx + mw / 2,
        my + 58,
      ),
    );

    const modes = state.cycle.availableModes;
    const gap = 18;
    const cardW = (mw - 48 - gap * Math.max(0, modes.length - 1)) / Math.max(1, modes.length);
    const cardY = my + 82;
    const cardH = 112;

    modes.forEach((cfg, idx) => {
      const cx = mx + 24 + idx * (cardW + gap);
      const extraInk =
        cfg.mode === 'short_edition' ? state.hands.penalties.shortEditionExtraInkPerPull : 0;
      const cap = state.hands.penalties.maxPullsPerCycleCap;
      const pulls = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;

      const cg = new Graphics();
      cg.roundRect(cx, cardY, cardW, cardH, 3)
        .fill({ color: HEX.ironDark })
        .stroke({ color: cfg.mode === 'short_edition' ? HEX.censorRedDark : HEX.brass, width: 1.8 });
      this.modalLayer.addChild(cg);

      this.modalLayer.addChild(
        makeText(
          `${pulls} PULLS  ·  +${cfg.stampReward} ★ STAMP${cfg.stampReward > 1 ? 'S' : ''}`,
          { fontSize: 11, fontWeight: 'bold', fill: HEX.amber },
          cx + cardW / 2,
          cardY + 24,
        ),
      );
      this.modalLayer.addChild(
        makeText(
          extraInk > 0 ? `${cfg.riskNote} (+${extraInk} Ink/pull)` : cfg.riskNote,
          {
            fontSize: 9.2,
            fill: extraInk > 0 ? HEX.censorRed : HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: cardW - 22,
            align: 'center',
          },
          cx + cardW / 2,
          cardY + 46,
        ),
      );
      this.modalLayer.addChild(
        makeBrassButton(cfg.label, cx + 18, cardY + 66, cardW - 36, 34, {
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
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.ironDark, alpha: 0.78 });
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
      if (this.hands.isChopping()) return;
      this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
      this.juice.audio.playGuillotineChop();
      this.juice.triggerRedFlash(0.85);
      this.juice.triggerCameraJolt(14);
      this.hands.triggerChop(hand, () => {
        this.engine.chooseGuillotineHand(hand);
      });
    };

    // Left Hand Choice Card
    this.drawChoiceHandCard(
      mx + 22,
      cardY,
      cardW,
      cardH,
      'CLAMP LEFT HAND',
      `${state.hands.leftFingers}/5 FINGERS INTACT`,
      'Locks Workbench Type-Die slots',
      state.hands.leftFingers <= 0,
      () => triggerChoice('left'),
    );
    // Right Hand Choice Card
    this.drawChoiceHandCard(
      mx + 42 + cardW,
      cardY,
      cardW,
      cardH,
      'CLAMP RIGHT HAND',
      `${state.hands.rightFingers}/5 FINGERS INTACT`,
      'Degrades Lever grip & holds',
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
    countText: string,
    warningText: string,
    disabled: boolean,
    onClick: () => void,
  ): void {
    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: disabled ? HEX.brassDark : HEX.censorRedDark, width: 1.5 });
    this.modalLayer.addChild(g);

    this.modalLayer.addChild(
      makeText(
        countText,
        { fontSize: 11, fontWeight: 'bold', fill: disabled ? HEX.newsprintDim : HEX.newsprint },
        x + w / 2,
        y + 22,
      ),
    );
    this.modalLayer.addChild(
      makeText(
        warningText,
        { fontSize: 9.5, fill: HEX.brassLight },
        x + w / 2,
        y + 42,
      ),
    );
    this.modalLayer.addChild(
      makeBrassButton(buttonLabel, x + 16, y + 60, w - 32, 34, {
        danger: true,
        disabled,
        fontSize: 11,
        onClick,
      }),
    );
  }

  public tick(deltaSec: number): void {
    if (this.leverPullAnim > 0) {
      const drag = this.lastState?.hands.penalties.leverDragFactor ?? 1;
      this.leverPullAnim = Math.max(0, this.leverPullAnim - (deltaSec * 2.6) / drag);
      const swing = Math.sin(this.leverPullAnim * Math.PI);
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = swing * 0.85;
      }
      this.hands.setLeverThrow(swing);
    } else {
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = 0;
      }
      this.hands.setLeverThrow(0);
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
