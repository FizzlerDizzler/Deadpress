import { Container, Graphics } from 'pixi.js';
import {
  PRESS_COLS,
  PRESS_ROWS,
  type DeadpressEngine,
  type FingerStatus,
  type GameState,
  type GlyphId,
  type PressCol,
  type PressRow,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import {
  computeWallBounds,
  drawBrassPanel,
  drawBunkerBackdrop,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
} from './wallUtils';

const ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

export class Wall1PressScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;
  private leverArmPivot: Container | null = null;
  private leverPullAnim = 0;
  private lastPullCount = 0;
  private pulseClock = 0;
  private bladeGlow: Graphics | null = null;
  private reducedFlashing = false;
  private guillotineArmed = false;

  public constructor(engine: DeadpressEngine) {
    this.engine = engine;
  }

  public update(state: GameState, width: number, height: number): void {
    this.reducedFlashing = state.settings.reducedFlashing;
    this.guillotineArmed =
      state.cycle.guillotineArmed || state.cycle.pendingGuillotineChops > 0;
    if (state.pullHistoryCount > this.lastPullCount) {
      this.leverPullAnim = 1.0;
      this.lastPullCount = state.pullHistoryCount;
    }

    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.leverArmPivot = null;
    this.bladeGlow = null;

    drawBunkerBackdrop(
      this.view,
      width,
      height,
      this.guillotineArmed ? HEX.censorRed : HEX.amber,
      this.reducedFlashing,
    );

    const b = computeWallBounds(width, height);
    const scale = Math.min(1, b.safeWidth / 1140, b.safeHeight / 700);

    // Wall station title plaque
    this.view.addChild(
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
        b.safeTop + 14,
      ),
    );

    // Core cabinet sizing
    const cabinetW = Math.min(Math.round(b.safeWidth * 0.72), 840);
    const cabinetH = Math.min(Math.round(b.safeHeight * 0.66), 476);
    const cabinetX = Math.round(b.centerX - cabinetW / 2 - 42 * scale);
    const cabinetY = Math.round(b.safeTop + 36);

    // 1. Overhead Brass Ticker-Tape housing on top of cabinet
    const tickerH = 38;
    drawBrassPanel(this.view, cabinetX + 26, cabinetY, cabinetW - 52, tickerH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      rivets: false,
    });
    const latestMsg = state.tickerLog[state.tickerLog.length - 1];
    const tickerColor =
      latestMsg?.tone === 'danger'
        ? HEX.censorRed
        : latestMsg?.tone === 'warning' || latestMsg?.tone === 'triumph'
          ? HEX.amber
          : HEX.newsprint;
    const rawTicker = latestMsg ? `${latestMsg.speakerLabel}: ${latestMsg.text}` : '';
    const clippedTicker =
      rawTicker.length > 98 ? `${rawTicker.slice(0, 95)}…` : rawTicker;
    this.view.addChild(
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
    drawBrassPanel(this.view, cabinetX, bodyY, cabinetW, bodyH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 3,
    });

    // Quota & Proof-Check Gauge inside top of cabinet
    const gaugeX = cabinetX + 24;
    const gaugeY = bodyY + 18;
    const gaugeW = cabinetW - 48;
    const gaugeH = 34;
    this.drawQuotaGauge(state, gaugeX, gaugeY, gaugeW, gaugeH);

    // 3. 5×3 Reel-Cylinder Matrix
    const matrixTop = gaugeY + gaugeH + 16;
    const matrixBottom = bodyY + bodyH - 58;
    const matrixH = Math.max(150, matrixBottom - matrixTop);
    const matrixW = cabinetW - 48;
    const matrixX = cabinetX + 24;
    const colGap = 10;
    const colW = (matrixW - colGap * (PRESS_COLS - 1)) / PRESS_COLS;
    const rowGap = 6;
    const headerH = 22;
    const holdBtnH = 26;
    const cellAreaH = matrixH - headerH;
    const cellH = (cellAreaH - rowGap * (PRESS_ROWS - 1)) / PRESS_ROWS;

    const glyphKeys = Object.keys(state.glyphCatalog);
    const grid = state.lastPull?.grid;
    const winningCells = new Set<string>();
    for (const hit of state.lastPull?.patternHits ?? []) {
      for (const c of hit.cells) {
        winningCells.add(`${c.col},${c.row}`);
      }
    }

    for (let col = 0; col < PRESS_COLS; col += 1) {
      const cx = matrixX + col * (colW + colGap);
      const isHeld = state.cycle.heldColumns[col];

      // Column Roman plate
      const plate = new Graphics();
      plate
        .roundRect(cx, matrixTop, colW, headerH - 3, 2)
        .fill({ color: isHeld ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: isHeld ? HEX.amber : HEX.brassDark, width: 1 });
      this.view.addChild(plate);
      this.view.addChild(
        makeText(
          `COL ${ROMAN_COLS[col]}`,
          {
            fontSize: 10,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: isHeld ? HEX.newsprint : HEX.brassLight,
          },
          cx + colW / 2,
          matrixTop + (headerH - 3) / 2,
        ),
      );

      // Vertical cylinder housing background
      const cyl = new Graphics();
      cyl
        .roundRect(cx, matrixTop + headerH, colW, cellAreaH, 3)
        .fill({ color: HEX.ironDark })
        .stroke({ color: isHeld ? HEX.amber : HEX.brass, width: isHeld ? 2 : 1.5 });
      this.view.addChild(cyl);

      // 3 stamped rows
      for (let row = 0; row < PRESS_ROWS; row += 1) {
        const cy = matrixTop + headerH + row * (cellH + rowGap);
        const fallbackId: GlyphId = glyphKeys[(col * 3 + row) % glyphKeys.length];
        const glyphId = grid ? grid[col as PressCol][row as PressRow] : fallbackId;
        const def = state.glyphCatalog[glyphId];
        const isWin = winningCells.has(`${col},${row}`);
        const isHazard = def?.kind === 'hazard';

        const cellG = new Graphics();
        cellG
          .roundRect(cx + 4, cy + 3, colW - 8, cellH - 6, 2)
          .fill({
            color: isHazard ? HEX.censorRedDark : isWin ? HEX.amberDim : HEX.ironMid,
          })
          .stroke({
            color: isHazard ? HEX.censorRed : isWin ? HEX.amber : HEX.brassDark,
            width: isWin || isHazard ? 2 : 1,
          });
        this.view.addChild(cellG);

        // Stamped proof-sheet glyph symbol
        this.view.addChild(
          makeText(
            def?.symbol ?? '?',
            {
              fontFamily: FONT_STACK.serif,
              fontSize: Math.max(22, Math.min(38, Math.round(cellH * 0.48))),
              fontWeight: 'bold',
              fill: isHazard
                ? HEX.censorRed
                : isWin
                  ? HEX.newsprint
                  : HEX.amber,
            },
            cx + colW / 2,
            cy + cellH * 0.42,
          ),
        );

        // Small glyph name + base value pulled strictly from GlyphDef
        this.view.addChild(
          makeText(
            def ? `${def.name.toUpperCase()} (${def.baseValue})` : glyphId,
            {
              fontSize: 8.5,
              fill: isHazard ? HEX.newsprint : HEX.newsprintDim,
            },
            cx + colW / 2,
            cy + cellH - 12,
          ),
        );
      }

      // Column Hold toggle button below cylinder
      const holdDisabled = state.hands.penalties.columnHoldDisabled;
      this.view.addChild(
        makeBrassButton(
          holdDisabled ? 'LOCKED' : isHeld ? 'HELD' : 'HOLD',
          cx + 2,
          matrixBottom + 8,
          colW - 4,
          holdBtnH,
          {
            active: isHeld,
            disabled: holdDisabled,
            fontSize: 10,
            onClick: () => this.engine.toggleColumnHold(col as PressCol),
          },
        ),
      );
    }

    // 4. Cycle Mode selector buttons below hold row inside lower skirt
    const modeRowY = bodyY + bodyH + 10;
    const modeGap = 12;
    const modeCount = state.cycle.availableModes.length;
    const modeBtnW = Math.min(240, (cabinetW - modeGap * (modeCount - 1)) / modeCount);
    state.cycle.availableModes.forEach((cfg, idx) => {
      const mx = cabinetX + idx * (modeBtnW + modeGap);
      const active = state.cycle.selectedMode === cfg.mode;
      this.view.addChild(
        makeBrassButton(
          `${cfg.label} (${cfg.pulls}P · ${cfg.stampReward}★)`,
          mx,
          modeRowY,
          modeBtnW,
          34,
          {
            active,
            fontSize: 11,
            onClick: () => this.engine.selectCycleMode(cfg.mode),
          },
        ),
      );
    });

    // Pulls counter plaque on right side of lower skirt
    const pullsText = `PULLS: ${state.cycle.pullsRemaining}/${state.cycle.pullsTotal}`;
    this.view.addChild(
      makeText(
        pullsText,
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 1, fill: HEX.amber },
        cabinetX + cabinetW - 6,
        modeRowY + 17,
        1,
        0.5,
      ),
    );

    // 5. Heavy Cast-Iron Impression Lever (right of cabinet)
    const leverBoxX = cabinetX + cabinetW + 18;
    const leverBoxY = bodyY + 46;
    const leverBoxW = Math.max(92, Math.round(112 * scale));
    const leverBoxH = bodyH - 86;
    this.drawImpressionLever(state, leverBoxX, leverBoxY, leverBoxW, leverBoxH);

    // 6. Guillotine Blade Rail & First-Person Hands silhouette at bottom
    this.drawHandsAndGuillotine(state, b, cabinetX, cabinetW, modeRowY + 48);
  }

  private drawQuotaGauge(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const q = state.quota;
    const banked = state.cycle.bankedImpressions;
    const ratio = q.finalQuota > 0 ? Math.min(1, banked / q.finalQuota) : 0;

    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 1.5 });

    // Filled ink progress bar
    if (ratio > 0) {
      g.roundRect(x + 2, y + 2, Math.max(4, (w - 4) * ratio), h - 4, 2).fill({
        color: banked >= state.cycle.currentCheckpointTarget ? HEX.amber : HEX.brass,
      });
    }

    // Proof Check tick markers (driven by EditionQuota ratios — zero hardcoding)
    const c1Pct = q.proofCheckCycle1Ratio;
    const c2Pct = q.proofCheckCycle2Ratio;
    const c1X = x + Math.round(w * c1Pct);
    const c2X = x + Math.round(w * c2Pct);

    // Top & bottom notch markers so text inside the gauge remains crisp and unobstructed
    g.rect(c1X - 1.5, y - 4, 3, 9).fill({ color: HEX.censorRed });
    g.rect(c1X - 1.5, y + h - 5, 3, 9).fill({ color: HEX.censorRed });
    g.rect(c2X - 1.5, y - 4, 3, 9).fill({ color: HEX.censorRed });
    g.rect(c2X - 1.5, y + h - 5, 3, 9).fill({ color: HEX.censorRed });
    this.view.addChild(g);

    this.view.addChild(
      makeText(
        `ED.${q.editionNumber} · C${state.cycle.cycleNumber} · ${banked}/${q.finalQuota} IMP`,
        { fontSize: 10.5, fontWeight: 'bold', fill: HEX.newsprint, letterSpacing: 0.8 },
        x + 12,
        y + h / 2,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        `CHK1 ${Math.round(c1Pct * 100)}% (${q.proofCheckCycle1Target})  ·  CHK2 ${Math.round(c2Pct * 100)}% (${q.proofCheckCycle2Target})`,
        { fontSize: 10, fill: HEX.amber },
        x + w - 10,
        y + h / 2,
        1,
        0.5,
      ),
    );
  }

  private drawImpressionLever(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const housing = drawBrassPanel(this.view, x, y, w, h, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });

    // Vertical track slot
    const trackX = x + w / 2 - 7;
    const trackY = y + 44;
    const trackH = h - 114;
    const slot = new Graphics();
    slot
      .roundRect(trackX, trackY, 14, trackH, 7)
      .fill({ color: HEX.charcoal })
      .stroke({ color: HEX.brassDark, width: 2 });
    this.view.addChild(slot);

    // Animated lever arm
    const pivot = new Container();
    pivot.position.set(x + w / 2, trackY + trackH * 0.72);
    const arm = new Graphics();
    const armLen = Math.max(70, trackH * 0.62);
    arm.rect(-5, -armLen, 10, armLen).fill({ color: HEX.brassDark }).stroke({
      color: HEX.brassLight,
      width: 1,
    });
    // Heavy cast-iron grip knob
    arm
      .roundRect(-24, -armLen - 22, 48, 26, 6)
      .fill({
        color: state.phase === 'guillotine_choice' ? HEX.censorRedDark : HEX.censorRed,
      })
      .stroke({ color: HEX.newsprint, width: 1.5 });
    arm.rect(-18, -armLen - 16, 36, 4).fill({ color: HEX.amber, alpha: 0.35 });
    pivot.addChild(arm);
    this.view.addChild(pivot);
    this.leverArmPivot = pivot;

    // Pull action button at base of housing
    const disabled =
      state.phase === 'guillotine_choice' || state.phase === 'game_over';
    this.view.addChild(
      makeBrassButton(
        state.hands.penalties.rightHandUnusable ? 'LEFT PULL' : 'PULL [SPC]',
        x + 8,
        y + h - 46,
        w - 16,
        34,
        {
          active: !disabled,
          disabled,
          fontSize: 10.5,
          onClick: () => this.engine.pullLever(),
        },
      ),
    );

    if (!disabled) {
      housing.eventMode = 'static';
      housing.cursor = 'pointer';
      housing.on('pointertap', () => this.engine.pullLever());
      pivot.eventMode = 'static';
      pivot.cursor = 'pointer';
      pivot.on('pointertap', () => this.engine.pullLever());
    }

    this.view.addChild(
      makeText(
        'LEVER',
        { fontSize: 10, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        x + w / 2,
        y + 18,
      ),
    );
  }

  private drawHandsAndGuillotine(
    state: GameState,
    b: ReturnType<typeof computeWallBounds>,
    cabinetX: number,
    cabinetW: number,
    topY: number,
  ): void {
    const restH = Math.max(88, b.safeBottom - topY);
    const restW = Math.min(cabinetW + 140, b.safeWidth - 16);
    const restX = Math.round(b.centerX - restW / 2);
    const restY = Math.round(b.safeBottom - Math.min(restH, 108));
    const drawH = b.safeBottom - restY;

    // Brass guillotine hand-rest base bar
    drawBrassPanel(this.view, restX, restY, restW, drawH, {
      fill: HEX.ironDark,
      border: this.guillotineArmed ? HEX.censorRed : HEX.brassDark,
      borderWidth: this.guillotineArmed ? 2 : 1.5,
      rivets: false,
    });

    // Hanging Guillotine blade edge telegraph
    const blade = new Graphics();
    const bladeW = Math.min(340, restW * 0.42);
    const bladeX = b.centerX - bladeW / 2;
    blade
      .poly([
        bladeX,
        restY + 2,
        bladeX + bladeW,
        restY + 2,
        bladeX + bladeW - 14,
        restY + 18,
        bladeX + 14,
        restY + 12,
      ])
      .fill({ color: this.guillotineArmed ? HEX.censorRed : HEX.ironPlate })
      .stroke({ color: HEX.newsprint, width: 1, alpha: 0.7 });
    this.view.addChild(blade);
    this.bladeGlow = blade;

    // Center Blood-Ink Multiplier & Hand Status readout
    const bloodLabel = `BLOOD INK ×${state.hands.bloodInkMult.toFixed(2)}  ·  LOST: ${state.hands.totalFingersLost}/10`;
    this.view.addChild(
      makeText(
        bloodLabel,
        {
          fontSize: 10.5,
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: state.hands.totalFingersLost > 0 ? HEX.censorRed : HEX.brassLight,
        },
        b.centerX,
        restY + 34,
      ),
    );

    // Draw Left & Right First-Person hand silhouettes
    this.drawHandSilhouette(
      'LEFT HAND (WORKBENCH)',
      state.hands.leftDigitStatuses,
      restX + 26,
      restY + 12,
      'left',
    );
    this.drawHandSilhouette(
      'RIGHT HAND (LEVER)',
      state.hands.rightDigitStatuses,
      restX + restW - 226,
      restY + 12,
      'right',
    );

    // Guillotine choice buttons when a Mid-Cycle Proof Check is missed
    if (state.phase === 'guillotine_choice' && state.cycle.pendingGuillotineChops > 0) {
      const btnW = 158;
      this.view.addChild(
        makeBrassButton(
          'CHOP LEFT HAND',
          b.centerX - btnW - 10,
          restY + drawH - 42,
          btnW,
          30,
          {
            danger: true,
            disabled: state.hands.leftFingers <= 0,
            fontSize: 10.5,
            onClick: () => this.engine.chooseGuillotineHand('left'),
          },
        ),
      );
      this.view.addChild(
        makeBrassButton(
          'CHOP RIGHT HAND',
          b.centerX + 10,
          restY + drawH - 42,
          btnW,
          30,
          {
            danger: true,
            disabled: state.hands.rightFingers <= 0,
            fontSize: 10.5,
            onClick: () => this.engine.chooseGuillotineHand('right'),
          },
        ),
      );
    } else if (state.phase === 'game_over') {
      this.view.addChild(
        makeText(
          'OPERATOR UNFIT — DISPATCHING REPLACEMENT',
          { fontSize: 12, fontWeight: 'bold', fill: HEX.censorRed },
          cabinetX + cabinetW / 2,
          restY + drawH - 22,
        ),
      );
    } else {
      this.view.addChild(
        makeText(
          state.hands.penalties.activePenalties.length > 0
            ? state.hands.penalties.activePenalties.map((p) => p.label).join(' · ')
            : 'GUILLOTINE CLAMP — STANDBY',
          {
            fontSize: 10,
            fill:
              state.hands.penalties.activePenalties.length > 0
                ? HEX.amber
                : HEX.newsprintDim,
          },
          b.centerX,
          restY + drawH - 22,
        ),
      );
    }
  }

  private drawHandSilhouette(
    label: string,
    statuses: readonly [
      FingerStatus,
      FingerStatus,
      FingerStatus,
      FingerStatus,
      FingerStatus,
    ],
    x: number,
    y: number,
    side: 'left' | 'right',
  ): void {
    const g = new Graphics();
    const fingerHeights = side === 'left' ? [26, 36, 42, 38, 28] : [28, 38, 42, 36, 26];
    const spacing = 36;
    const baseY = y + 66;

    // Palm base
    g.roundRect(x + 8, baseY, 178, 22, 6)
      .fill({ color: HEX.newsprintDim, alpha: 0.28 })
      .stroke({ color: HEX.brassDark, width: 1.5 });

    statuses.forEach((status, i) => {
      const fx = x + 16 + i * spacing;
      const fullH = fingerHeights[i];
      if (status === 'intact') {
        g.roundRect(fx, baseY - fullH, 22, fullH + 4, 8)
          .fill({ color: HEX.newsprint, alpha: 0.72 })
          .stroke({ color: HEX.brass, width: 1.5 });
      } else if (status === 'bandaged_stub') {
        const stubH = Math.round(fullH * 0.42);
        g.roundRect(fx, baseY - stubH, 22, stubH + 4, 5)
          .fill({ color: HEX.newsprintDim })
          .stroke({ color: HEX.censorRed, width: 2 });
        g.rect(fx + 2, baseY - stubH + 3, 18, 4).fill({ color: HEX.censorRed });
      } else {
        // Brass Splint prosthetic
        g.roundRect(fx + 2, baseY - fullH, 18, fullH + 4, 4)
          .fill({ color: HEX.brass })
          .stroke({ color: HEX.amber, width: 1.5 });
        g.rect(fx + 5, baseY - Math.round(fullH * 0.55), 12, 3).fill({
          color: HEX.ironDark,
        });
      }
    });
    this.view.addChild(g);

    this.view.addChild(
      makeText(
        label,
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 1, fill: HEX.brassLight },
        x + 97,
        y + 4,
      ),
    );
  }

  public tick(deltaSec: number): void {
    this.pulseClock += deltaSec;
    if (this.leverArmPivot) {
      if (this.leverPullAnim > 0) {
        this.leverPullAnim = Math.max(0, this.leverPullAnim - deltaSec * 2.8);
        const swing = Math.sin(this.leverPullAnim * Math.PI);
        this.leverArmPivot.rotation = swing * 0.85;
      } else {
        this.leverArmPivot.rotation = 0;
      }
    }
    if (this.bladeGlow && this.guillotineArmed && !this.reducedFlashing) {
      this.bladeGlow.alpha = 0.72 + Math.sin(this.pulseClock * 8) * 0.28;
    } else if (this.bladeGlow) {
      this.bladeGlow.alpha = 1;
    }
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
