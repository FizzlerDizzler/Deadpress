import { Container, Graphics, type FederatedPointerEvent } from 'pixi.js';
import {
  PRESS_COLS,
  type DeadpressEngine,
  type DieInstance,
  type EtchingDef,
  type GameState,
  type HandSide,
  type LivingSlugId,
  type PressCol,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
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

type PreviewTarget =
  | { readonly kind: 'die'; readonly dieId: string }
  | { readonly kind: 'column'; readonly col: PressCol }
  | { readonly kind: 'splint'; readonly hand: HandSide }
  | { readonly kind: 'slug'; readonly slugId: LivingSlugId };

interface PreviewBounds {
  x: number;
  y: number;
  w: number;
  h: number;
  compact: boolean;
}

function isSamePreviewTarget(a: PreviewTarget | null, b: PreviewTarget | null): boolean {
  if (!a || !b || a.kind !== b.kind) return false;
  if (a.kind === 'die' && b.kind === 'die') return a.dieId === b.dieId;
  if (a.kind === 'column' && b.kind === 'column') return a.col === b.col;
  if (a.kind === 'splint' && b.kind === 'splint') return a.hand === b.hand;
  if (a.kind === 'slug' && b.kind === 'slug') return a.slugId === b.slugId;
  return false;
}

interface Ember {
  x: number;
  y: number;
  vx: number;
  vy: number;
  life: number;
  maxLife: number;
  radius: number;
}

export class Wall2CrucibleScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;

  private moltenSurface: Graphics | null = null;
  private emberGraphics: Graphics | null = null;
  private potRimGlow: Graphics | null = null;
  private dragGhost: Container | null = null;
  private previewContainer: Container | null = null;
  private previewBounds: PreviewBounds = { x: 0, y: 0, w: 0, h: 0, compact: false };
  private previewTarget: PreviewTarget | null = null;

  private pulseClock = 0;
  private reducedFlashing = false;
  private embers: Ember[] = [];
  private emberSeed = 0x1924c2;

  private potCenter = { x: 0, y: 0, r: 90 };
  private stagedDieId: string | null = null;
  private draggingDieId: string | null = null;
  private dragStartPos = { x: 0, y: 0 };
  private dragMoved = false;
  private hoverPot = false;
  private lastCrucibleHoverNotifyMs = 0;
  private lastState: GameState | null = null;
  private lastW = 1280;
  private lastH = 720;

  public constructor(engine: DeadpressEngine, juice: StageJuiceHooks) {
    this.engine = engine;
    this.juice = juice;
    this.view.eventMode = 'static';
    this.view.on('globalpointermove', this.handleGlobalMove);
    this.view.on('pointerup', this.handleGlobalUp);
    this.view.on('pointerupoutside', this.handleGlobalUp);
  }

  private nextRand(): number {
    this.emberSeed = (Math.imul(this.emberSeed, 1664525) + 1013904223) >>> 0;
    return this.emberSeed / 0xffffffff;
  }

  public update(state: GameState, width: number, height: number): void {
    this.lastState = state;
    this.lastW = width;
    this.lastH = height;
    this.reducedFlashing = state.settings.reducedFlashing;

    // Clear staged mold if the die was consumed/removed or crucible locked
    if (
      this.stagedDieId &&
      !state.equippedDies.some((d) => d.instanceId === this.stagedDieId && !d.lockedByHandInjury)
    ) {
      this.stagedDieId = null;
    }
    if (state.cycle.crucibleUsedThisEdition || state.hands.penalties.crucibleGraftingDisabled) {
      this.stagedDieId = null;
    }
    const pt = this.previewTarget;
    if (
      pt?.kind === 'die' &&
      !state.equippedDies.some((d) => d.instanceId === pt.dieId)
    ) {
      this.previewTarget = null;
    } else if (
      pt?.kind === 'slug' &&
      !state.livingSlugs.some((s) => s.slugId === pt.slugId)
    ) {
      this.previewTarget = null;
    }

    this.rebuild(state, width, height);
  }

  private findActiveEtching(state: GameState, effectKey: string): EtchingDef | null {
    const activeMax = state.hands.penalties.activeDieSlotsMax;
    for (const die of state.equippedDies) {
      if (die.lockedByHandInjury || die.slotIndex >= activeMax) continue;
      for (const etch of die.etchings) {
        if (etch.effectKey === effectKey) return etch;
      }
    }
    for (const graft of state.columnGrafts) {
      if (graft.etching.effectKey === effectKey) return graft.etching;
    }
    return null;
  }

  private getHotMoldMult(state: GameState): number | null {
    const etch = this.findActiveEtching(state, 'hot_mold_bonus');
    if (!etch) return null;
    const raw = Number(etch.params.mult ?? etch.hotMoldMultiplier);
    return Number.isFinite(raw) && raw > 0 ? raw : null;
  }

  private getSmeltStampsBonus(state: GameState): number | null {
    const etch = this.findActiveEtching(state, 'smelt_stamps');
    if (!etch) return null;
    const raw = Number(etch.params.amount);
    return Number.isFinite(raw) && raw > 0 ? raw : null;
  }

  private setPreviewTarget(target: PreviewTarget): void {
    if (this.draggingDieId) return;
    if (isSamePreviewTarget(this.previewTarget, target)) return;
    this.previewTarget = target;
    if (this.lastState) {
      this.renderPreviewContent(this.lastState);
    }
  }

  private clearPreviewTarget(target: PreviewTarget): void {
    if (!isSamePreviewTarget(this.previewTarget, target)) return;
    this.previewTarget = null;
    if (this.lastState) {
      this.renderPreviewContent(this.lastState);
    }
  }

  private attachPreviewHover(
    node: Container,
    target: PreviewTarget,
    ensureInteractive = false,
  ): void {
    if (ensureInteractive) {
      node.eventMode = 'static';
    }
    node.on('pointerover', () => this.setPreviewTarget(target));
    node.on('pointerout', () => this.clearPreviewTarget(target));
  }

  private rebuild(state: GameState, width: number, height: number): void {
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.moltenSurface = null;
    this.emberGraphics = null;
    this.potRimGlow = null;
    this.dragGhost = null;
    this.previewContainer = null;

    const isJam = Boolean(this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset);
    const b = computeWallBounds(width, height);
    const uiScale = Math.max(0.68, Math.min(1.08, Math.min(width / 1920, height / 1080)));
    const fs = (px1080: number): number => Math.max(11, Math.round(px1080 * uiScale));

    if (isJam) {
      // Pitch-black void + warm molten glow pool + dark scarred iron workbench
      const voidBg = new Graphics();
      voidBg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });
      const glowX = b.safeLeft + Math.round((b.safeWidth - 24) * 0.21);
      const glowY = height * 0.42;
      voidBg.ellipse(glowX, glowY, width * 0.36, height * 0.42).fill({
        color: HEX.moltenOrange,
        alpha: 0.065,
      });
      voidBg.ellipse(b.centerX, height * 0.48, b.safeWidth * 0.55, height * 0.48).fill({
        color: HEX.deskDark,
        alpha: 0.45,
      });
      this.view.addChild(voidBg);
    } else {
      drawBunkerBackdrop(this.view, width, height, HEX.amber, this.reducedFlashing);
    }

    this.view.addChild(
      makeText(
        isJam ? 'LEAD CRUCIBLE & DIE RACK' : 'WALL 2 — LEAD CRUCIBLE & WORKBENCH',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(26),
          fontWeight: 'bold',
          letterSpacing: 2.5,
          fill: HEX.lampHot,
        },
        b.centerX,
        b.safeTop + (isJam ? -8 : 14),
      ),
    );
    if (isJam) {
      const imp = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
      const snap = this.engine.getJamSnapshot?.();
      const clampSeg =
        typeof snap?.clampsOwned === 'number' && typeof snap?.clampsMax === 'number'
          ? ` · CLAMPS ${snap.clampsOwned}/${snap.clampsMax}`
          : '';
      this.view.addChild(
        makeText(
          `ED.${state.editionNumber} · IMP ${imp}/${state.quota.finalQuota} · STAMPS ★ ${state.economy.brassStamps} · MULT ×${state.economy.editionMult.toFixed(2)}${clampSeg}`,
          { fontSize: fs(18), fontWeight: 'bold', letterSpacing: 1, fill: HEX.amber },
          b.centerX,
          b.safeTop + 18,
        ),
      );
    }

    const compact = width <= 1320 || height <= 760;
    const colGap = compact ? 18 : 24;
    const leftW = Math.round((b.safeWidth - colGap) * 0.42);
    const rightW = b.safeWidth - colGap - leftW;
    const topY = b.safeTop + (isJam ? 38 : compact ? 34 : 38);
    const panelH = Math.min(Math.max(460, b.safeHeight - (compact ? 38 : 44)), 740);

    const graftingDisabled = state.hands.penalties.crucibleGraftingDisabled;
    const alreadyUsed = state.cycle.crucibleUsedThisEdition;
    const crucibleOpen = !graftingDisabled && !alreadyUsed;
    const stagedDie = this.stagedDieId
      ? (state.equippedDies.find((d) => d.instanceId === this.stagedDieId) ?? null)
      : null;

    // -----------------------------------------------------------------------
    // 1. Cast-iron Lead Crucible Smelting Pot (Left Column)
    // -----------------------------------------------------------------------
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, panelH, {
      fill: HEX.ironPanel,
      border: stagedDie ? HEX.amber : HEX.brass,
      borderWidth: stagedDie ? 3 : 2.5,
    });
    this.view.addChild(
      makeText(
        'SMELTING POT · MOLTEN LEAD',
        { fontSize: fs(17), fontWeight: 'bold', letterSpacing: 1.8, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + 24,
      ),
    );

    // Status pill
    const statusLabel = graftingDisabled
      ? 'GRAFTING LOCKED · LEFT HAND INJURY'
      : alreadyUsed
        ? 'CRUCIBLE SPENT THIS EDITION'
        : stagedDie
          ? 'MOLD STAGED — CHOOSE DIE OR COLUMN'
          : 'OPEN · CLICK OR DRAG A DIE TO STAGE';
    this.view.addChild(
      makeText(
        statusLabel,
        {
          fontSize: fs(14),
          fontWeight: 'bold',
          letterSpacing: 0.7,
          fill: graftingDisabled
            ? HEX.censorRed
            : alreadyUsed
              ? HEX.newsprintDim
              : HEX.amber,
        },
        b.safeLeft + leftW / 2,
        topY + 46,
      ),
    );

    const potZoneH = Math.round(panelH * 0.42);
    const potCx = b.safeLeft + leftW / 2;
    const potCy = topY + Math.round(58 + potZoneH * 0.45);
    const potR = Math.min(108, Math.round(leftW * 0.23), Math.round(potZoneH * 0.36));
    this.potCenter = { x: potCx, y: potCy, r: potR + 20 };

    const pot = new Graphics();
    pot
      .circle(potCx, potCy, potR + 18)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 4 });
    pot.circle(potCx, potCy, potR + 6).fill({ color: HEX.ironPlate });
    pot
      .poly([
        potCx + potR * 0.65,
        potCy - potR * 0.45,
        potCx + potR * 1.18,
        potCy - potR * 0.92,
        potCx + potR * 1.24,
        potCy - potR * 0.82,
        potCx + potR * 0.71,
        potCy - potR * 0.35,
      ])
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.brass, width: 1 });
    this.view.addChild(pot);

    // Interactive drop-target rim highlight
    const rimGlow = new Graphics();
    this.potRimGlow = rimGlow;
    this.drawPotRimGlow();
    this.view.addChild(rimGlow);

    // Molten glowing amber/red surface
    const molten = new Graphics();
    molten.circle(potCx, potCy, potR - 4).fill({ color: HEX.censorRedDark, alpha: 0.95 });
    molten.circle(potCx, potCy, potR * 0.88).fill({ color: HEX.amberDim, alpha: 0.55 });
    molten.circle(potCx, potCy, potR * 0.72).fill({ color: HEX.amberDim, alpha: 0.78 });
    molten.circle(potCx, potCy, potR * 0.54).fill({ color: HEX.amber, alpha: 0.65 });
    molten.circle(potCx - 8, potCy - 6, potR * 0.32).fill({ color: HEX.amber, alpha: 0.8 });
    molten.ellipse(potCx - 16, potCy - 14, potR * 0.22, potR * 0.1).fill({
      color: HEX.newsprint,
      alpha: 0.35,
    });
    molten.ellipse(potCx + 28, potCy + 24, 15, 6).fill({ color: HEX.ironDark, alpha: 0.55 });
    molten.ellipse(potCx - 30, potCy + 18, 11, 5).fill({ color: HEX.ironDark, alpha: 0.48 });
    this.view.addChild(molten);
    this.moltenSurface = molten;

    // Animated rising embers layer
    const emberG = new Graphics();
    this.emberGraphics = emberG;
    this.view.addChild(emberG);

    // Staged Mold / Pour Readout Card
    const moldX = b.safeLeft + 24;
    const moldY = topY + Math.round(panelH * 0.52);
    const moldW = leftW - 48;
    const moldH = Math.max(88, Math.round(panelH * 0.175));
    drawBrassPanel(this.view, moldX, moldY, moldW, moldH, {
      fill: HEX.ironDark,
      border: stagedDie ? HEX.amber : HEX.brassDark,
      rivets: false,
    });

    if (stagedDie) {
      const core = stagedDie.etchings[0];
      this.view.addChild(
        makeText(
          `SACRIFICING: ${stagedDie.name.toUpperCase()}`,
          { fontSize: 10.5, fontWeight: 'bold', fill: HEX.censorRed, letterSpacing: 0.8 },
          moldX + 14,
          moldY + 22,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          core ? `ETCHING: ${core.name.toUpperCase()} — ${core.description}` : stagedDie.description,
          {
            fontSize: 9.5,
            fill: HEX.amber,
            wordWrap: true,
            wordWrapWidth: moldW - 140,
          },
          moldX + 14,
          moldY + 52,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          `TARGET: ${(core?.graftableTo ?? 'both').toUpperCase()}`,
          { fontSize: 9, fill: HEX.brassLight },
          moldX + 14,
          moldY + moldH - 16,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeBrassButton('CANCEL MOLD', moldX + moldW - 118, moldY + moldH / 2 - 17, 104, 34, {
          danger: true,
          fontSize: 9.5,
          onClick: () => {
            this.stagedDieId = null;
            this.previewTarget = null;
            this.rebuild(state, width, height);
          },
        }),
      );
    } else {
      this.view.addChild(
        makeText(
          'MOLTEN ETCHING MOLD — EMPTY',
          { fontSize: 10.5, fontWeight: 'bold', fill: HEX.brassLight, letterSpacing: 1 },
          moldX + moldW / 2,
          moldY + 34,
        ),
      );
      this.view.addChild(
        makeText(
          crucibleOpen
            ? 'Click or drag any equipped Type-Die into the Crucible to melt its Etching onto another Die or a Press Column.'
            : graftingDisabled
              ? 'Left Hand too injured to safely pour molten lead.'
              : 'Crucible cooling until the next Edition or Smelter node.',
          {
            fontSize: 9.5,
            fill: HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: moldW - 32,
            align: 'center',
          },
          moldX + moldW / 2,
          moldY + 68,
        ),
      );
    }

    // Severed Digit Tray -> Brass Splint Casting (strict per-hand matching)
    const trayX = b.safeLeft + 24;
    const trayY = moldY + moldH + 10;
    const trayW = leftW - 48;
    const trayH = Math.max(106, topY + panelH - trayY - 14);
    drawBrassPanel(this.view, trayX, trayY, trayW, trayH, {
      fill: HEX.ironDark,
      border: HEX.brassDark,
      rivets: false,
    });
    const unsmelted = state.hands.severedDigits.filter((d) => !d.smelted);
    const leftDigit = unsmelted.find((d) => d.hand === 'left') ?? null;
    const rightDigit = unsmelted.find((d) => d.hand === 'right') ?? null;
    const canLeft =
      crucibleOpen &&
      leftDigit !== null &&
      state.hands.leftDigitStatuses.includes('bandaged_stub');
    const canRight =
      crucibleOpen &&
      rightDigit !== null &&
      state.hands.rightDigitStatuses.includes('bandaged_stub');

    this.view.addChild(
      makeText(
        `SEVERED DIGIT TRAY (${unsmelted.length})`,
        { fontSize: 10.5, fontWeight: 'bold', letterSpacing: 1, fill: HEX.brassLight },
        trayX + trayW / 2,
        trayY + 17,
      ),
    );

    const trayPadX = 16;
    const btnGap = 12;
    const btnW = Math.floor((trayW - trayPadX * 2 - btnGap) / 2);
    const leftBtnX = trayX + trayPadX;
    const rightBtnX = leftBtnX + btnW + btnGap;
    const tagY = trayY + Math.round(trayH * 0.30);
    const btnY = trayY + Math.round(trayH * 0.44);
    const btnH = trayH < 135 ? 30 : 34;

    const leftTag = leftDigit
      ? `LEFT TRAY: READY (#${leftDigit.fingerIndex + 1})`
      : 'LEFT TRAY: NONE';
    const rightTag = rightDigit
      ? `RIGHT TRAY: READY (#${rightDigit.fingerIndex + 1})`
      : 'RIGHT TRAY: NONE';

    this.view.addChild(
      makeText(
        leftTag,
        {
          fontSize: compact ? 8.8 : 9.5,
          fontWeight: 'bold',
          fill: canLeft ? HEX.amber : leftDigit ? HEX.censorRed : HEX.newsprintDim,
        },
        leftBtnX + btnW / 2,
        tagY,
      ),
    );
    this.view.addChild(
      makeText(
        rightTag,
        {
          fontSize: compact ? 8.8 : 9.5,
          fontWeight: 'bold',
          fill: canRight ? HEX.amber : rightDigit ? HEX.censorRed : HEX.newsprintDim,
        },
        rightBtnX + btnW / 2,
        tagY,
      ),
    );

    const castSplint = (side: HandSide): void => {
      const digit = side === 'left' ? leftDigit : rightDigit;
      const allowed = side === 'left' ? canLeft : canRight;
      if (!allowed || !digit) return;
      this.juice.audio.playSplintCast();
      this.juice.triggerCameraJolt(6);
      this.engine.smeltSeveredDigit(digit.id, side);
    };

    const leftSplintBtn = makeBrassButton('CAST LEFT SPLINT', leftBtnX, btnY, btnW, btnH, {
      active: canLeft,
      disabled: !canLeft,
      fontSize: compact ? 9 : 9.5,
      onClick: () => castSplint('left'),
    });
    this.attachPreviewHover(leftSplintBtn, { kind: 'splint', hand: 'left' }, !canLeft);
    this.view.addChild(leftSplintBtn);

    const rightSplintBtn = makeBrassButton('CAST RIGHT SPLINT', rightBtnX, btnY, btnW, btnH, {
      active: canRight,
      disabled: !canRight,
      fontSize: compact ? 9 : 9.5,
      onClick: () => castSplint('right'),
    });
    this.attachPreviewHover(rightSplintBtn, { kind: 'splint', hand: 'right' }, !canRight);
    this.view.addChild(rightSplintBtn);

    const knownSplintWeight = state.hands.brassSplints[0]?.redactedWeightAdded;
    const trayFooter =
      unsmelted.length === 0
        ? 'NO SEVERED DIGITS RECOVERED -- CAST SPLINTS TO RESTORE GRIP'
        : typeof knownSplintWeight === 'number'
          ? `EACH SPLINT ADDS +${knownSplintWeight} PERMANENT REDACTED BAR WEIGHT (BONUS: +${state.cycle.redactedBarWeightBonus})`
          : `EACH SPLINT ADDS PERMANENT REDACTED BAR WEIGHT (BONUS: +${state.cycle.redactedBarWeightBonus})`;
    this.view.addChild(
      makeText(
        trayFooter,
        {
          fontSize: compact ? 7.8 : 8.5,
          fill: unsmelted.length === 0 ? HEX.newsprintDim : HEX.brassLight,
          wordWrap: true,
          wordWrapWidth: trayW - 24,
          align: 'center',
        },
        trayX + trayW / 2,
        trayY + trayH - 16,
      ),
    );

    // -----------------------------------------------------------------------
    // 2. Workbench 6-Slot Type-Die Rack (Right Column Upper)
    // -----------------------------------------------------------------------
    const rightX = b.safeLeft + leftW + colGap;
    const hasSlugs = state.livingSlugs.length > 0;
    const gapY = hasSlugs ? (compact ? 6 : 8) : compact ? 7 : 10;
    const previewH = hasSlugs
      ? isJam
        ? compact
          ? 112
          : 148
        : compact
          ? 96
          : 122
      : isJam
        ? Math.min(185, Math.max(132, Math.round(panelH * 0.25)))
        : Math.min(138, Math.max(100, Math.round(panelH * 0.18)));
    const slugPanelH = hasSlugs
      ? isJam
        ? compact
          ? 92
          : 112
        : compact
          ? 84
          : 104
      : 0;
    const plateH = isJam
      ? 0
      : hasSlugs
        ? compact
          ? 60
          : 76
        : Math.min(96, Math.max(66, Math.round(panelH * 0.12)));
    const colPanelH = hasSlugs
      ? isJam
        ? compact
          ? 104
          : 128
        : compact
          ? 94
          : 122
      : Math.min(148, Math.max(106, Math.round(panelH * 0.195)));
    const rightGapCount = (isJam ? 2 : 3) + (hasSlugs ? 1 : 0);
    const rackH =
      panelH - colPanelH - slugPanelH - previewH - plateH - gapY * rightGapCount;
    drawBrassPanel(this.view, rightX, topY, rightW, rackH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    const activeMax = state.hands.penalties.activeDieSlotsMax;
    this.view.addChild(
      makeText(
        `TYPE-DIE RACK -- ${activeMax}/6 SLOTS OPEN`,
        { fontSize: fs(17), fontWeight: 'bold', letterSpacing: 1.8, fill: HEX.brassLight },
        rightX + rightW / 2,
        topY + (hasSlugs && compact ? 15 : compact ? 18 : 22),
      ),
    );

    const gridCols = 3;
    const slotGap = compact ? 10 : 12;
    const slotRowGap = hasSlugs ? (compact ? 6 : 10) : compact ? 8 : 12;
    const slotTopPad = hasSlugs ? (compact ? 28 : 36) : compact ? 34 : 42;
    const slotBotPad = hasSlugs ? (compact ? 8 : 12) : compact ? 10 : 14;
    const slotW = (rightW - 44 - slotGap * (gridCols - 1)) / gridCols;
    const slotH = Math.max(60, Math.floor((rackH - slotTopPad - slotBotPad - slotRowGap) / 2));

    for (let i = 0; i < 6; i += 1) {
      const col = i % gridCols;
      const row = Math.floor(i / gridCols);
      const sx = rightX + 22 + col * (slotW + slotGap);
      const sy = topY + slotTopPad + row * (slotH + slotRowGap);
      const locked = i >= activeMax;
      const die = state.equippedDies[i];
      const isStaged = Boolean(die && stagedDie && die.instanceId === stagedDie.instanceId);
      const isPourTarget = Boolean(
        die &&
          !locked &&
          !die.lockedByHandInjury &&
          stagedDie &&
          !isStaged &&
          die.etchings.length < die.maxEtchings &&
          (stagedDie.etchings[0]?.graftableTo ?? 'both') !== 'column',
      );

      const sg = new Graphics();
      sg.roundRect(sx, sy, slotW, slotH, 3)
        .fill({
          color: locked
            ? HEX.ironDark
            : isStaged
              ? HEX.censorRedDark
              : isPourTarget
                ? HEX.amberDim
                : die
                  ? HEX.ironMid
                  : HEX.charcoal,
        })
        .stroke({
          color: locked
            ? HEX.censorRedDark
            : isStaged
              ? HEX.censorRed
              : isPourTarget
                ? HEX.amber
                : die
                  ? HEX.amber
                  : HEX.brassDark,
          width: isStaged || isPourTarget || (die && !locked) ? 2 : 1.5,
        });
      this.view.addChild(sg);

      this.view.addChild(
        makeText(
          `SLOT ${i + 1}`,
          { fontSize: compact ? 8.5 : 9, fill: locked ? HEX.censorRed : HEX.brassLight },
          sx + 10,
          sy + (compact ? 11 : 14),
          0,
          0.5,
        ),
      );

      if (locked) {
        this.view.addChild(
          makeText(
            'CLAMPED',
            { fontSize: 11, fontWeight: 'bold', fill: HEX.censorRed },
            sx + slotW / 2,
            sy + slotH / 2 - 4,
          ),
        );
        this.view.addChild(
          makeText(
            'LOST LEFT FINGER',
            { fontSize: 8.5, fill: HEX.newsprintDim },
            sx + slotW / 2,
            sy + slotH / 2 + 14,
          ),
        );
      } else if (die) {
        const diePreviewTarget: PreviewTarget = { kind: 'die', dieId: die.instanceId };
        // Etching count pill
        const etchCount = `${die.etchings.length}/${die.maxEtchings} ETCH`;
        this.view.addChild(
          makeText(
            etchCount,
            {
              fontSize: compact ? 8 : 8.5,
              fontWeight: 'bold',
              fill: die.etchings.length >= die.maxEtchings ? HEX.amber : HEX.newsprintDim,
            },
            sx + slotW - 10,
            sy + (compact ? 11 : 14),
            1,
            0.5,
          ),
        );
        this.view.addChild(
          makeText(
            die.name.toUpperCase(),
            { fontSize: compact ? 10.5 : fs(16), fontWeight: 'bold', fill: HEX.amber },
            sx + slotW / 2,
            sy + (compact ? 25 : 36),
          ),
        );
        this.view.addChild(
          makeText(
            die.description,
            {
              fontSize: compact ? (hasSlugs ? 8.2 : 8.8) : fs(12),
              fill: HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: slotW - 14,
              align: 'center',
            },
            sx + slotW / 2,
            sy + (compact ? Math.round(slotH * 0.56) : Math.round(slotH * 0.54)),
          ),
        );

        // Action button / Drag surface + preview hover
        if (isPourTarget && stagedDie) {
          const hoverBg = new Graphics();
          hoverBg.roundRect(sx, sy, slotW, slotH, 3).fill({ color: 0xffffff, alpha: 0.01 });
          hoverBg.eventMode = 'static';
          hoverBg.on('pointerover', () => this.setPreviewTarget(diePreviewTarget));
          hoverBg.on('pointerout', () => this.clearPreviewTarget(diePreviewTarget));
          this.view.addChild(hoverBg);

          const pourBtn = makeBrassButton(
            'POUR ONTO DIE',
            sx + 12,
            sy + slotH - (compact ? 24 : 28),
            slotW - 24,
            compact ? 19 : 22,
            {
              active: true,
              fontSize: compact ? 8.5 : 9,
              onClick: () => {
                this.juice.audio.playMoltenHiss();
                this.juice.triggerCameraJolt(6);
                const srcId = stagedDie.instanceId;
                this.stagedDieId = null;
                this.previewTarget = null;
                this.engine.graftDieOntoDie(srcId, die.instanceId);
              },
            },
          );
          this.attachPreviewHover(pourBtn, diePreviewTarget);
          this.view.addChild(pourBtn);
        } else if (crucibleOpen) {
          const hit = new Graphics();
          hit.roundRect(sx, sy, slotW, slotH, 3).fill({ color: 0xffffff, alpha: 0.01 });
          hit.eventMode = 'static';
          hit.cursor = 'grab';
          hit.on('pointerover', () => this.setPreviewTarget(diePreviewTarget));
          hit.on('pointerout', () => this.clearPreviewTarget(diePreviewTarget));
          hit.on('pointerdown', (evt: FederatedPointerEvent) => this.beginDieDrag(die, evt));
          hit.on('pointerup', (evt: FederatedPointerEvent) => this.handleGlobalUp(evt));
          hit.on('pointerupoutside', (evt: FederatedPointerEvent) => this.handleGlobalUp(evt));
          this.view.addChild(hit);

          this.view.addChild(
            makeText(
              isStaged ? 'STAGED IN POT' : 'CLICK / DRAG -> MELT',
              {
                fontSize: compact ? 8 : 8.5,
                fontWeight: 'bold',
                fill: isStaged ? HEX.newsprint : HEX.brassLight,
              },
              sx + slotW / 2,
              sy + slotH - (compact ? 10 : 13),
            ),
          );
        } else {
          const hoverBg = new Graphics();
          hoverBg.roundRect(sx, sy, slotW, slotH, 3).fill({ color: 0xffffff, alpha: 0.01 });
          hoverBg.eventMode = 'static';
          hoverBg.on('pointerover', () => this.setPreviewTarget(diePreviewTarget));
          hoverBg.on('pointerout', () => this.clearPreviewTarget(diePreviewTarget));
          this.view.addChild(hoverBg);
        }
      } else {
        this.view.addChild(
          makeText(
            'EMPTY',
            { fontSize: 10, fill: HEX.newsprintDim },
            sx + slotW / 2,
            sy + slotH / 2,
          ),
        );
      }
    }

    // -----------------------------------------------------------------------
    // 3. 5-Column Brass Cylinder Mold Strip (Right Column Middle)
    // -----------------------------------------------------------------------
    const colY = topY + rackH + gapY;
    const canPourColumn = Boolean(
      stagedDie && (stagedDie.etchings[0]?.graftableTo ?? 'both') !== 'die',
    );
    drawBrassPanel(this.view, rightX, colY, rightW, colPanelH, {
      fill: HEX.ironPanel,
      border: canPourColumn ? HEX.amber : HEX.brass,
      borderWidth: canPourColumn ? 2.5 : 1.5,
    });
    this.view.addChild(
      makeText(
        canPourColumn
          ? 'PRESS CYLINDER MOLDS -- CLICK A COLUMN TO GRAFT'
          : 'PRESS CYLINDER GRAFTS (COLUMNS I - V)',
        {
          fontSize: compact ? 9.5 : 10.5,
          fontWeight: 'bold',
          letterSpacing: 1.3,
          fill: canPourColumn ? HEX.amber : HEX.brassLight,
        },
        rightX + rightW / 2,
        colY + (hasSlugs && compact ? 12 : compact ? 15 : 18),
      ),
    );

    const cGap = 10;
    const cW = (rightW - 44 - cGap * (PRESS_COLS - 1)) / PRESS_COLS;
    const cTop = hasSlugs ? (compact ? 22 : 28) : compact ? 27 : 32;
    const cBot = hasSlugs ? (compact ? 6 : 9) : compact ? 9 : 12;
    for (let c = 0; c < PRESS_COLS; c += 1) {
      const cx = rightX + 22 + c * (cW + cGap);
      const cy = colY + cTop;
      const ch = colPanelH - cTop - cBot;
      const colIdx = c as PressCol;
      const colPreviewTarget: PreviewTarget = { kind: 'column', col: colIdx };
      const grafts = state.columnGrafts.filter((g) => g.col === c);

      const cg = new Graphics();
      cg.roundRect(cx, cy, cW, ch, 3)
        .fill({ color: grafts.length > 0 ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: grafts.length > 0 || canPourColumn ? HEX.amber : HEX.brassDark, width: 1.5 });
      cg.eventMode = 'static';
      cg.on('pointerover', () => this.setPreviewTarget(colPreviewTarget));
      cg.on('pointerout', () => this.clearPreviewTarget(colPreviewTarget));
      this.view.addChild(cg);

      this.view.addChild(
        makeText(
          `COL ${ROMAN_COLS[c]}`,
          { fontSize: compact ? 9.5 : 10, fontWeight: 'bold', fill: grafts.length > 0 ? HEX.newsprint : HEX.brassLight },
          cx + cW / 2,
          cy + (compact ? 12 : 16),
        ),
      );
      this.view.addChild(
        makeText(
          grafts.length > 0
            ? grafts.map((g) => g.etching.name).join(' / ')
            : 'PLAIN BRASS',
          {
            fontSize: compact ? 8 : 8.5,
            fill: grafts.length > 0 ? HEX.newsprint : HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: cW - 10,
            align: 'center',
          },
          cx + cW / 2,
          cy + (canPourColumn ? Math.round(ch * 0.44) : Math.round(ch * 0.56)),
        ),
      );

      if (canPourColumn && stagedDie) {
        const colBtn = makeBrassButton(
          `POUR -> ${ROMAN_COLS[c]}`,
          cx + 6,
          cy + ch - (compact ? 21 : 24),
          cW - 12,
          compact ? 17 : 18,
          {
            active: true,
            fontSize: compact ? 8 : 8.5,
            onClick: () => {
              this.juice.audio.playMoltenHiss();
              this.juice.triggerCameraJolt(6);
              const srcId = stagedDie.instanceId;
              this.stagedDieId = null;
              this.previewTarget = null;
              this.engine.graftDieOntoColumn(srcId, colIdx);
            },
          },
        );
        this.attachPreviewHover(colBtn, colPreviewTarget);
        this.view.addChild(colBtn);
      }
    }

    // -----------------------------------------------------------------------
    // 3b. Living Slug Molds Strip (shown when player owns 1+ Living Slugs)
    // -----------------------------------------------------------------------
    let nextPanelY = colY + colPanelH + gapY;
    if (hasSlugs) {
      const slugY = nextPanelY;
      const canOfferSlugPour = Boolean(
        stagedDie &&
          crucibleOpen &&
          typeof this.engine.graftDieOntoSlug === 'function' &&
          state.livingSlugs.some((s) => s.graftedEtchings.length < 2),
      );
      drawBrassPanel(this.view, rightX, slugY, rightW, slugPanelH, {
        fill: HEX.ironPanel,
        border: canOfferSlugPour ? HEX.censorRed : HEX.brassDark,
        borderWidth: canOfferSlugPour ? 2 : 1.5,
      });
      this.view.addChild(
        makeText(
          'LIVING SLUG MOLDS (ANGERS SLUG)',
          {
            fontSize: compact ? 9.2 : 10.5,
            fontWeight: 'bold',
            letterSpacing: 1.2,
            fill: canOfferSlugPour ? HEX.censorRed : HEX.brassLight,
          },
          rightX + rightW / 2,
          slugY + (compact ? 12 : 15),
        ),
      );

      const sGap = 10;
      const sCount = state.livingSlugs.length;
      const sW = (rightW - 44 - sGap * (sCount - 1)) / Math.max(1, sCount);
      const sTop = compact ? 23 : 28;
      const sBot = compact ? 6 : 8;
      const sH = Math.max(46, slugPanelH - sTop - sBot);

      state.livingSlugs.forEach((slug, sIdx) => {
        const sx = rightX + 22 + sIdx * (sW + sGap);
        const sy = slugY + sTop;
        const moodText = slug.angered ? 'ANGERED' : slug.mood.toUpperCase();
        const isFull = slug.graftedEtchings.length >= 2;
        const canGraftSlug = Boolean(
          stagedDie &&
            crucibleOpen &&
            !isFull &&
            typeof this.engine.graftDieOntoSlug === 'function',
        );
        const slugPreviewTarget: PreviewTarget = { kind: 'slug', slugId: slug.slugId };

        const sg = new Graphics();
        sg.roundRect(sx, sy, sW, sH, 3)
          .fill({
            color: canGraftSlug
              ? HEX.censorRedDark
              : slug.angered
                ? HEX.ironMid
                : HEX.ironDark,
          })
          .stroke({
            color: canGraftSlug || slug.angered ? HEX.censorRed : HEX.brassDark,
            width: canGraftSlug ? 1.8 : 1.2,
          });
        sg.eventMode = 'static';
        sg.on('pointerover', () => this.setPreviewTarget(slugPreviewTarget));
        sg.on('pointerout', () => this.clearPreviewTarget(slugPreviewTarget));
        this.view.addChild(sg);

        const moodBadgeFontSize = compact ? 7.5 : 8.5;
        const moodBadgeLabel = makeText(
          moodText,
          {
            fontSize: moodBadgeFontSize,
            fontWeight: 'bold',
            letterSpacing: 0.4,
            fill: slug.angered
              ? HEX.censorRed
              : slug.mood === 'calm'
                ? HEX.brassLight
                : HEX.lampHot,
          },
          0,
          0,
          0.5,
          0.5,
        );
        const mbW = Math.ceil(moodBadgeLabel.width) + 10;
        const mbH = compact ? 13 : 16;
        const mbX = sx + sW - 7 - mbW;
        const row1Y = sy + (compact ? 11 : 13);
        const mbBg = new Graphics();
        mbBg
          .roundRect(mbX, row1Y - mbH / 2, mbW, mbH, 2)
          .fill({
            color: slug.angered
              ? HEX.ironDark
              : slug.mood === 'calm'
                ? HEX.ironMid
                : HEX.amberDim,
          })
          .stroke({
            color: slug.angered
              ? HEX.censorRed
              : slug.mood === 'calm'
                ? HEX.brassDark
                : HEX.amber,
            width: 1,
          });
        moodBadgeLabel.position.set(mbX + mbW / 2, row1Y);
        this.view.addChild(mbBg, moodBadgeLabel);

        const upperSlugName = slug.def.name.toUpperCase();
        const nameMaxW = Math.max(48, mbX - (sx + 7) - 6);
        const baseNameSize = compact ? 8.8 : 10;
        const approxNameW = upperSlugName.length * baseNameSize * 0.62;
        const nameSize =
          approxNameW > nameMaxW
            ? Math.max(7.2, Math.floor((baseNameSize * nameMaxW) / approxNameW * 10) / 10)
            : baseNameSize;

        this.view.addChild(
          makeText(
            upperSlugName,
            {
              fontSize: nameSize,
              fontWeight: 'bold',
              fill: slug.angered ? HEX.newsprint : HEX.amber,
            },
            sx + 7,
            row1Y,
            0,
            0.5,
          ),
        );

        const row2Y = sy + (compact ? 24 : 28);
        this.view.addChild(
          makeText(
            `${slug.graftedEtchings.length}/2 ETCH`,
            {
              fontSize: compact ? 7.8 : 8.5,
              fontWeight: 'bold',
              fill: isFull ? HEX.amber : HEX.newsprintDim,
            },
            sx + 7,
            row2Y,
            0,
            0.5,
          ),
        );

        if (canGraftSlug && stagedDie) {
          const slugBtnH = compact ? 17 : 20;
          const slugBtn = makeBrassButton(
            'POUR -> SLUG',
            sx + 7,
            sy + sH - slugBtnH - 4,
            sW - 14,
            slugBtnH,
            {
              danger: true,
              fontSize: compact ? 7.8 : 8.8,
              onClick: () => {
                this.juice.audio.playMoltenHiss();
                this.juice.triggerCameraJolt(6);
                const srcId = stagedDie.instanceId;
                this.stagedDieId = null;
                this.previewTarget = null;
                this.engine.graftDieOntoSlug?.(srcId, slug.slugId);
              },
            },
          );
          this.attachPreviewHover(slugBtn, slugPreviewTarget);
          this.view.addChild(slugBtn);
        } else {
          const slugNote = isFull
            ? 'MAX 2 ETCHINGS'
            : slug.graftedEtchings.length > 0
              ? slug.graftedEtchings.map((e) => e.name.toUpperCase()).join(' / ')
              : 'HOVER TO INSPECT';
          this.view.addChild(
            makeText(
              slugNote,
              {
                fontSize: compact ? 7.5 : 8.2,
                fill: isFull ? HEX.amber : HEX.newsprintDim,
              },
              sx + sW / 2,
              sy + sH - (compact ? 11 : 13),
            ),
          );
        }
      });

      nextPanelY = slugY + slugPanelH + gapY;
    }

    // -----------------------------------------------------------------------
    // 4. Diegetic Brass Crucible Preview Plate (Right Column Lower)
    // -----------------------------------------------------------------------
    const previewY = nextPanelY;
    this.previewBounds = { x: rightX, y: previewY, w: rightW, h: previewH, compact };
    const previewContainer = new Container();
    previewContainer.position.set(rightX, previewY);
    this.previewContainer = previewContainer;
    this.view.addChild(previewContainer);
    this.renderPreviewContent(state);

    // -----------------------------------------------------------------------
    // 5. Loose Brass Floor Plate (meta-puzzle -- hidden in Jam Edition)
    // -----------------------------------------------------------------------
    if (isJam) {
      return;
    }
    const plateY = previewY + previewH + gapY;
    const plateHActual = Math.max(58, topY + panelH - plateY);
    const opened = state.bunkerPuzzle.brassPlateOpened;
    drawBrassPanel(this.view, rightX, plateY, rightW, plateHActual, {
      fill: HEX.ironDark,
      border: opened ? HEX.amber : HEX.brassDark,
      borderWidth: 2,
    });
    if (opened) {
      // Recessed sliding plate ghost offset to show physical movement
      const slide = new Graphics();
      slide
        .roundRect(rightX + 8, plateY + 10, rightW - 16, plateHActual - 20, 3)
        .stroke({ color: HEX.amber, width: 1, alpha: 0.35 });
      this.view.addChild(slide);
    }

    this.view.addChild(
      makeText(
        opened ? 'RECESSED CIPHER CAVITY -- EXPOSED' : 'LOOSE BRASS FLOOR PLATE',
        {
          fontSize: compact ? 10 : 11,
          fontWeight: 'bold',
          letterSpacing: 1.5,
          fill: opened ? HEX.amber : HEX.brassLight,
        },
        rightX + 24,
        plateY + (compact ? 19 : 24),
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        opened
          ? (state.bunkerPuzzle.cipherClueText ?? 'SCRATCHED INSCRIPTION REVEALED.')
          : 'Rivet #3 looks loose. Pry the brass plate aside to inspect underneath.',
        {
          fontSize: compact ? 9.5 : 10.5,
          fill: opened ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: rightW - 210,
        },
        rightX + 24,
        plateY + Math.round(plateHActual * 0.63),
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        opened ? 'CLOSE PLATE' : 'PRY PLATE',
        rightX + rightW - 156,
        plateY + plateHActual / 2 - 17,
        132,
        34,
        {
          active: opened,
          fontSize: compact ? 9.5 : 10.5,
          onClick: () => {
            this.juice.audio.playBreakerSnap();
            this.engine.inspectBrassPlate();
          },
        },
      ),
    );
  }

  private renderPreviewContent(state: GameState): void {
    const c = this.previewContainer;
    if (!c) return;
    c.removeChildren().forEach((child) => child.destroy({ children: true }));

    const { w, h, compact } = this.previewBounds;
    if (w <= 0 || h <= 0) return;

    const graftingDisabled = state.hands.penalties.crucibleGraftingDisabled;
    const alreadyUsed = state.cycle.crucibleUsedThisEdition;
    const crucibleOpen = !graftingDisabled && !alreadyUsed;
    const stagedDie = this.stagedDieId
      ? (state.equippedDies.find((d) => d.instanceId === this.stagedDieId) ?? null)
      : null;
    const stagedEtching = stagedDie?.etchings[0] ?? null;
    const stagedEtchName = stagedEtching?.name ?? stagedDie?.name ?? '';
    const graftableTo = stagedEtching?.graftableTo ?? 'both';

    const unsmelted = state.hands.severedDigits.filter((d) => !d.smelted);
    const leftDigit = unsmelted.find((d) => d.hand === 'left') ?? null;
    const rightDigit = unsmelted.find((d) => d.hand === 'right') ?? null;
    const canLeft =
      crucibleOpen &&
      leftDigit !== null &&
      state.hands.leftDigitStatuses.includes('bandaged_stub');
    const canRight =
      crucibleOpen &&
      rightDigit !== null &&
      state.hands.rightDigitStatuses.includes('bandaged_stub');

    const hotMoldMult = this.getHotMoldMult(state);
    const hotMoldPctText =
      hotMoldMult !== null
        ? `${Math.round((hotMoldMult - 1) * 100) >= 0 ? '+' : ''}${Math.round((hotMoldMult - 1) * 100)}%`
        : '';
    const hotMoldSummary =
      hotMoldMult !== null
        ? `HOT MOLD x${hotMoldMult} (${hotMoldPctText} GRAFT EFFECT)`
        : '';
    const smeltStampsBonus = this.getSmeltStampsBonus(state);

    // Choose explicit hover target or sensible default preview
    let activeTarget: PreviewTarget | null = this.previewTarget;
    if (!activeTarget) {
      if (stagedDie) {
        const defaultDie =
          graftableTo !== 'column'
            ? state.equippedDies.find(
                (d) =>
                  d.instanceId !== stagedDie.instanceId &&
                  !d.lockedByHandInjury &&
                  d.slotIndex < state.hands.penalties.activeDieSlotsMax &&
                  d.etchings.length < d.maxEtchings,
              )
            : undefined;
        if (defaultDie) {
          activeTarget = { kind: 'die', dieId: defaultDie.instanceId };
        } else if (graftableTo !== 'die') {
          const occupied = new Set(state.columnGrafts.map((g) => g.col));
          let pick: PressCol = 0;
          for (let col = 0; col < PRESS_COLS; col += 1) {
            if (!occupied.has(col as PressCol)) {
              pick = col as PressCol;
              break;
            }
          }
          activeTarget = { kind: 'column', col: pick };
        }
      } else if (unsmelted.length > 0) {
        const hand: HandSide = canLeft
          ? 'left'
          : canRight
            ? 'right'
            : leftDigit
              ? 'left'
              : 'right';
        activeTarget = { kind: 'splint', hand };
      }
    }

    let headerLabel = 'CRUCIBLE PREVIEW';
    let borderColor: number = stagedDie ? HEX.amber : HEX.brass;
    let titleText = '';
    let titleColor: number = HEX.amber;
    let detailText = '';
    let detailColor: number = HEX.newsprint;
    let warningText = '';
    let footerText = '';
    let footerColor: number = HEX.brassLight;

    if (activeTarget?.kind === 'die') {
      const targetDie = state.equippedDies.find((d) => d.instanceId === activeTarget.dieId);
      headerLabel = 'CRUCIBLE PREVIEW -- DIE SLOT';
      if (!targetDie) {
        titleText = 'NO DIE IN SLOT';
        titleColor = HEX.newsprintDim;
        detailText = 'Hover an equipped Type-Die, Column I-V mold, or Splint button.';
        detailColor = HEX.newsprintDim;
      } else if (stagedDie) {
        const isStaged = targetDie.instanceId === stagedDie.instanceId;
        const locked =
          targetDie.lockedByHandInjury ||
          targetDie.slotIndex >= state.hands.penalties.activeDieSlotsMax;
        const valid =
          !isStaged &&
          !locked &&
          targetDie.etchings.length < targetDie.maxEtchings &&
          graftableTo !== 'column';
        if (valid) {
          borderColor = HEX.amber;
          const comboNames = [
            ...targetDie.etchings.map((e) => e.name.toUpperCase()),
            stagedEtchName.toUpperCase(),
          ];
          titleText = `DIE-ONTO-DIE: ${targetDie.name.toUpperCase()} -> ${targetDie.etchings.length + 1}/${targetDie.maxEtchings} ETCHINGS`;
          titleColor = HEX.amber;
          detailText = `COMBO: ${comboNames.join(' + ')}`;
          detailColor = HEX.newsprint;
          footerText = hotMoldSummary
            ? `${hotMoldSummary} -- CONSUMES ${stagedDie.name.toUpperCase()}`
            : `CONSUMES ${stagedDie.name.toUpperCase()} -- ONE CRUCIBLE POUR PER EDITION`;
          footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
        } else {
          borderColor = HEX.censorRed;
          titleText = isStaged
            ? `STAGED SOURCE: ${targetDie.name.toUpperCase()}`
            : locked
              ? `SLOT LOCKED: ${targetDie.name.toUpperCase()}`
              : graftableTo === 'column'
                ? 'COLUMN-ONLY ETCHING STAGED'
                : `SLOTS FULL: ${targetDie.name.toUpperCase()} (${targetDie.etchings.length}/${targetDie.maxEtchings})`;
          titleColor = HEX.censorRed;
          const existingNames =
            targetDie.etchings.length > 0
              ? targetDie.etchings.map((e) => e.name.toUpperCase()).join(' + ')
              : 'NONE';
          detailText = `CURRENT (${targetDie.etchings.length}/${targetDie.maxEtchings}): ${existingNames}`;
          detailColor = HEX.newsprint;
          footerText = hotMoldSummary || 'SELECT ANOTHER OPEN DIE SLOT OR COLUMN I-V MOLD';
          footerColor = hotMoldSummary ? HEX.amber : HEX.newsprintDim;
        }
      } else {
        titleText = `${targetDie.name.toUpperCase()} (${targetDie.etchings.length}/${targetDie.maxEtchings} ETCHINGS)`;
        titleColor = HEX.amber;
        const etchLine =
          targetDie.etchings.length > 0
            ? targetDie.etchings.map((e) => `${e.name.toUpperCase()}: ${e.description}`).join(' | ')
            : targetDie.description;
        detailText = etchLine;
        detailColor = HEX.newsprint;
        const targetScope = (targetDie.etchings[0]?.graftableTo ?? 'both').toUpperCase();
        footerText = hotMoldSummary
          ? `GRAFTABLE TO: ${targetScope} -- ${hotMoldSummary}`
          : `GRAFTABLE TO: ${targetScope} -- CLICK OR DRAG INTO POT TO STAGE`;
        footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
      }
    } else if (activeTarget?.kind === 'column') {
      const col = activeTarget.col;
      const colLabel = `COL ${ROMAN_COLS[col]}`;
      const existing = state.columnGrafts.filter((g) => g.col === col);
      headerLabel = `CRUCIBLE PREVIEW -- ${colLabel} MOLD`;
      if (stagedDie && graftableTo !== 'die') {
        borderColor = existing.length > 0 ? HEX.censorRed : HEX.amber;
        titleText = `${colLabel} GRAFT: ${stagedEtchName.toUpperCase()}`;
        titleColor = HEX.amber;
        if (existing.length > 0) {
          detailText = `OVERWRITES: ${existing.map((g) => g.etching.name.toUpperCase()).join(' + ')}`;
          detailColor = HEX.censorRed;
        } else {
          detailText = 'INSTALLS ON PLAIN BRASS';
          detailColor = HEX.newsprint;
        }
        footerText = hotMoldSummary
          ? `${hotMoldSummary} -- CONSUMES ${stagedDie.name.toUpperCase()}`
          : `${stagedEtching?.description ?? stagedDie.description}`;
        footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
      } else if (stagedDie && graftableTo === 'die') {
        borderColor = HEX.censorRed;
        titleText = `${colLabel} -- BLOCKED (DIE-ONLY ETCHING)`;
        titleColor = HEX.censorRed;
        detailText =
          existing.length > 0
            ? `CURRENT: ${existing.map((g) => g.etching.name.toUpperCase()).join(' + ')}`
            : 'PLAIN BRASS';
        detailColor = HEX.newsprint;
        footerText = 'STAGE A COLUMN/BOTH ETCHING OR SELECT AN OPEN TYPE-DIE SLOT';
        footerColor = HEX.newsprintDim;
      } else {
        titleText = `${colLabel} MOLD -- ${existing.length > 0 ? 'GRAFTED' : 'PLAIN BRASS'}`;
        titleColor = existing.length > 0 ? HEX.amber : HEX.brassLight;
        detailText =
          existing.length > 0
            ? existing.map((g) => `${g.etching.name.toUpperCase()}: ${g.etching.description}`).join(' | ')
            : 'INSTALLS ON PLAIN BRASS ONCE A DIE IS STAGED IN THE POT.';
        detailColor = existing.length > 0 ? HEX.newsprint : HEX.newsprintDim;
        footerText = hotMoldSummary || 'CLICK OR DRAG A TYPE-DIE INTO THE SMELTING POT TO STAGE';
        footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
      }
    } else if (activeTarget?.kind === 'splint') {
      const side = activeTarget.hand;
      const sideLabel = side === 'left' ? 'LEFT' : 'RIGHT';
      const digit = side === 'left' ? leftDigit : rightDigit;
      const statuses =
        side === 'left' ? state.hands.leftDigitStatuses : state.hands.rightDigitStatuses;
      const hasStub = statuses.includes('bandaged_stub');
      const canCast = side === 'left' ? canLeft : canRight;
      headerLabel = `CRUCIBLE PREVIEW -- ${sideLabel} SPLINT`;

      const knownWeight = state.hands.brassSplints[0]?.redactedWeightAdded;
      const currentBonus = state.cycle.redactedBarWeightBonus;
      const weightNote =
        typeof knownWeight === 'number'
          ? `PERMANENT REDACTED BAR WEIGHT: +${knownWeight} (CURRENT BONUS: +${currentBonus})`
          : `ADDS PERMANENT REDACTED BAR WEIGHT (CURRENT BONUS: +${currentBonus})`;

      if (digit !== null) {
        borderColor = canCast ? HEX.amber : HEX.censorRed;
        titleText = `RESTORE ${sideLabel} HAND -- DIGIT SLOT #${digit.fingerIndex + 1}`;
        titleColor = canCast ? HEX.amber : HEX.censorRed;
        if (canCast) {
          detailText = `CASTS ${sideLabel} BRASS SPLINT FROM ${sideLabel} TRAY (#${digit.fingerIndex + 1}) -- CONSUMES CRUCIBLE`;
          detailColor = HEX.newsprint;
        } else if (!crucibleOpen) {
          detailText = graftingDisabled
            ? 'LOCKED: LEFT HAND INJURY DISABLES CRUCIBLE'
            : 'LOCKED: CRUCIBLE SPENT THIS EDITION';
          detailColor = HEX.censorRed;
        } else if (!hasStub) {
          detailText = `BLOCKED: NO BANDAGED STUB ON ${sideLabel} HAND`;
          detailColor = HEX.censorRed;
        }
        footerText = weightNote;
        footerColor = canCast ? HEX.censorRed : HEX.newsprintDim;
      } else {
        borderColor = HEX.brassDark;
        titleText = `${sideLabel} SPLINT -- NO ${sideLabel} DIGIT IN TRAY`;
        titleColor = HEX.newsprintDim;
        detailText = `REQUIRES AN UNSMELTED ${sideLabel} SEVERED DIGIT (OPPOSITE-HAND DIGITS BLOCKED).`;
        detailColor = HEX.newsprintDim;
        footerText = weightNote;
        footerColor = HEX.newsprintDim;
      }
    } else if (activeTarget?.kind === 'slug') {
      const targetSlug = state.livingSlugs.find((s) => s.slugId === activeTarget.slugId);
      headerLabel = 'CRUCIBLE PREVIEW -- LIVING SLUG';
      if (!targetSlug) {
        titleText = 'LIVING SLUG NOT FOUND';
        titleColor = HEX.newsprintDim;
        detailText = 'Hover an owned Living Slug mold to inspect grafting effects.';
        detailColor = HEX.newsprintDim;
      } else {
        const moodText = targetSlug.angered ? 'ANGERED' : targetSlug.mood.toUpperCase();
        const currentCount = targetSlug.graftedEtchings.length;
        const canGraft = Boolean(
          stagedDie &&
            crucibleOpen &&
            currentCount < 2 &&
            typeof this.engine.graftDieOntoSlug === 'function',
        );
        const existingNames =
          currentCount > 0
            ? targetSlug.graftedEtchings.map((e) => e.name.toUpperCase()).join(' + ')
            : 'NONE';

        borderColor = canGraft || targetSlug.angered ? HEX.censorRed : HEX.brassDark;
        titleText = canGraft
          ? `${targetSlug.def.name.toUpperCase()} [${moodText}] -- ${currentCount}/2 -> ${currentCount + 1}/2 ETCH`
          : `${targetSlug.def.name.toUpperCase()} [${moodText}] -- ${currentCount}/2 ETCH`;
        titleColor = targetSlug.angered || canGraft ? HEX.amber : HEX.brassLight;
        detailText =
          stagedDie && currentCount < 2
            ? `CURRENT (${currentCount}/2): ${existingNames}  |  POUR: ${stagedEtchName.toUpperCase()}`
            : currentCount >= 2
              ? `CURRENT (2/2): ${existingNames}  |  SLOTS FULL`
              : `CURRENT (${currentCount}/2): ${existingNames}  |  STAGE A DIE TO POUR`;
        detailColor = HEX.newsprint;
        warningText = 'WARNING: ANGERS SLUG & MUTATES TRIGGER';
        footerText = canGraft && stagedDie
          ? hotMoldSummary
            ? `${hotMoldSummary} -- CONSUMES ${stagedDie.name.toUpperCase()}`
            : `CONSUMES ${stagedDie.name.toUpperCase()} -- ONE CRUCIBLE POUR PER EDITION`
          : targetSlug.angered
            ? targetSlug.def.angeredEffectDescription
            : hotMoldSummary || targetSlug.def.effectDescription;
        footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
      }
    } else {
      const currentBonus = state.cycle.redactedBarWeightBonus;
      const knownWeight = state.hands.brassSplints[0]?.redactedWeightAdded;
      headerLabel = 'CRUCIBLE PREVIEW';
      titleText = graftingDisabled
        ? 'CRUCIBLE LOCKED -- LEFT HAND INJURY'
        : alreadyUsed
          ? 'CRUCIBLE SPENT THIS EDITION'
          : stagedDie
            ? `STAGED: ${stagedDie.name.toUpperCase()} -- CHOOSE TARGET`
            : 'CRUCIBLE READY -- NO ACTION STAGED';
      titleColor = graftingDisabled
        ? HEX.censorRed
        : alreadyUsed
          ? HEX.newsprintDim
          : HEX.amber;
      detailText = stagedDie
        ? `HOVER A TYPE-DIE SLOT OR COL I-V MOLD TO PREVIEW ${stagedEtchName.toUpperCase()}.`
        : 'HOVER ANY TYPE-DIE SLOT, COLUMN I-V MOLD, OR SPLINT BUTTON TO PREVIEW OUTCOMES.';
      detailColor = HEX.newsprint;
      const bonusPart =
        typeof knownWeight === 'number'
          ? `SPLINT WEIGHT: +${knownWeight} (BONUS: +${currentBonus})`
          : `REDACTED WEIGHT BONUS: +${currentBonus}`;
      footerText = hotMoldSummary ? `${hotMoldSummary} -- ${bonusPart}` : bonusPart;
      footerColor = hotMoldSummary ? HEX.amber : HEX.brassLight;
    }

    drawBrassPanel(c, 0, 0, w, h, {
      fill: HEX.ironDark,
      border: borderColor,
      borderWidth: 1.5,
      rivets: false,
    });

    const padX = 14;
    const headerY = compact ? 14 : 18;
    const dividerY = compact ? 26 : 31;

    c.addChild(
      makeText(
        headerLabel,
        {
          fontSize: compact ? 9 : 10,
          fontWeight: 'bold',
          letterSpacing: 1.2,
          fill: HEX.brassLight,
        },
        padX,
        headerY,
        0,
        0.5,
      ),
    );

    if (smeltStampsBonus !== null) {
      const badgeText = makeText(
        `SYNERGY: +${smeltStampsBonus} BRASS STAMPS ON SMELT`,
        {
          fontSize: compact ? 8 : 9,
          fontWeight: 'bold',
          letterSpacing: 0.4,
          fill: HEX.ironDark,
        },
        0,
        0,
        0.5,
        0.5,
      );
      const badgeW = Math.ceil(badgeText.width) + 16;
      const badgeH = compact ? 16 : 20;
      const badgeX = w - padX - badgeW;
      const badgeY = headerY - badgeH / 2;
      const badgeBg = new Graphics();
      badgeBg
        .roundRect(badgeX, badgeY, badgeW, badgeH, 2)
        .fill({ color: HEX.amber })
        .stroke({ color: HEX.lampHot, width: 1 });
      badgeText.position.set(badgeX + badgeW / 2, headerY);
      c.addChild(badgeBg, badgeText);
    } else if (hotMoldMult !== null) {
      const badgeText = makeText(
        `HOT MOLD: x${hotMoldMult}`,
        {
          fontSize: compact ? 8 : 9,
          fontWeight: 'bold',
          letterSpacing: 0.4,
          fill: HEX.amber,
        },
        0,
        0,
        0.5,
        0.5,
      );
      const badgeW = Math.ceil(badgeText.width) + 14;
      const badgeH = compact ? 16 : 19;
      const badgeX = w - padX - badgeW;
      const badgeY = headerY - badgeH / 2;
      const badgeBg = new Graphics();
      badgeBg
        .roundRect(badgeX, badgeY, badgeW, badgeH, 2)
        .fill({ color: HEX.ironPanel })
        .stroke({ color: HEX.amber, width: 1 });
      badgeText.position.set(badgeX + badgeW / 2, headerY);
      c.addChild(badgeBg, badgeText);
    }

    const divider = new Graphics();
    divider
      .moveTo(padX, dividerY)
      .lineTo(w - padX, dividerY)
      .stroke({ color: HEX.brassDark, width: 1, alpha: 0.85 });
    c.addChild(divider);

    const bodyTop = dividerY + (warningText ? (compact ? 4 : 6) : compact ? 6 : 8);
    const bodyBottom = h - (warningText ? (compact ? 6 : 8) : compact ? 8 : 10);
    const bodyH = Math.max(40, bodyBottom - bodyTop);
    const titleY = bodyTop + Math.max(8, Math.round(bodyH * (warningText ? 0.13 : 0.14)));
    const detailY = bodyTop + Math.round(bodyH * (warningText ? 0.39 : 0.5));
    const warningY = bodyTop + Math.round(bodyH * 0.64);
    const footerY = bodyBottom - Math.max(6, Math.round(bodyH * (warningText ? 0.11 : 0.1)));

    c.addChild(
      makeText(
        titleText,
        {
          fontSize: compact ? (warningText ? 9.2 : 10) : 12,
          fontWeight: 'bold',
          letterSpacing: 0.6,
          fill: titleColor,
          wordWrap: true,
          wordWrapWidth: w - padX * 2,
        },
        padX,
        titleY,
        0,
        0.5,
      ),
    );
    c.addChild(
      makeText(
        detailText,
        {
          fontSize: compact ? (warningText ? 8.3 : 9) : 10.5,
          fill: detailColor,
          wordWrap: true,
          wordWrapWidth: w - padX * 2,
        },
        padX,
        detailY,
        0,
        0.5,
      ),
    );
    if (warningText) {
      c.addChild(
        makeText(
          warningText,
          {
            fontSize: compact ? 8.3 : 10,
            fontWeight: 'bold',
            letterSpacing: 0.6,
            fill: HEX.censorRed,
            wordWrap: true,
            wordWrapWidth: w - padX * 2,
          },
          padX,
          warningY,
          0,
          0.5,
        ),
      );
    }
    c.addChild(
      makeText(
        footerText,
        {
          fontSize: compact ? (warningText ? 7.8 : 8.3) : 9.5,
          fontWeight: 'bold',
          fill: footerColor,
          wordWrap: true,
          wordWrapWidth: w - padX * 2,
        },
        padX,
        footerY,
        0,
        0.5,
      ),
    );
  }

  private drawPotRimGlow(): void {
    if (!this.potRimGlow) return;
    this.potRimGlow.clear();
    if (!this.hoverPot && !this.stagedDieId) return;
    this.potRimGlow
      .circle(this.potCenter.x, this.potCenter.y, this.potCenter.r)
      .stroke({
        color: HEX.amber,
        width: this.hoverPot ? 4 : 2.5,
        alpha: this.hoverPot ? 0.95 : 0.65,
      });
  }

  private beginDieDrag(die: DieInstance, evt: FederatedPointerEvent): void {
    const local = this.view.toLocal(evt.global);
    this.draggingDieId = die.instanceId;
    this.dragStartPos = { x: local.x, y: local.y };
    this.dragMoved = false;

    const ghost = new Container();
    const bg = new Graphics();
    bg.roundRect(-64, -20, 128, 40, 3)
      .fill({ color: HEX.amberDim, alpha: 0.92 })
      .stroke({ color: HEX.amber, width: 2 });
    ghost.addChild(
      bg,
      makeText(
        die.name.toUpperCase(),
        { fontSize: 10, fontWeight: 'bold', fill: HEX.newsprint },
        0,
        0,
      ),
    );
    ghost.position.set(local.x, local.y);
    ghost.visible = false;
    this.dragGhost = ghost;
    this.view.addChild(ghost);
  }

  private triggerCrucibleHoverNotify(): void {
    const now = Date.now();
    if (now - this.lastCrucibleHoverNotifyMs < 2000) return;
    this.lastCrucibleHoverNotifyMs = now;
    this.engine.notifyCrucibleHover?.();
  }

  private readonly handleGlobalMove = (evt: FederatedPointerEvent): void => {
    if (!this.view.visible || !this.draggingDieId) return;
    const local = this.view.toLocal(evt.global);
    const dist = Math.hypot(local.x - this.dragStartPos.x, local.y - this.dragStartPos.y);
    if (dist > 8) {
      this.dragMoved = true;
      if (this.dragGhost) {
        this.dragGhost.visible = true;
        this.dragGhost.position.set(local.x, local.y);
      }
      const potDist = Math.hypot(local.x - this.potCenter.x, local.y - this.potCenter.y);
      const nextHover = potDist <= this.potCenter.r + 24;
      if (nextHover !== this.hoverPot) {
        this.hoverPot = nextHover;
        this.drawPotRimGlow();
        if (nextHover) {
          this.triggerCrucibleHoverNotify();
        }
      }
    }
  };

  private readonly handleGlobalUp = (evt: FederatedPointerEvent): void => {
    if (!this.view.visible || !this.draggingDieId) return;
    const draggedId = this.draggingDieId;
    const wasMoved = this.dragMoved;
    this.draggingDieId = null;
    this.hoverPot = false;
    if (this.dragGhost) {
      this.dragGhost.destroy({ children: true });
      this.dragGhost = null;
    }

    const local = this.view.toLocal(evt.global);
    const potDist = Math.hypot(local.x - this.potCenter.x, local.y - this.potCenter.y);
    const droppedInPot = potDist <= this.potCenter.r + 28;

    if (!wasMoved || droppedInPot) {
      const nextStagedId =
        this.stagedDieId === draggedId && !droppedInPot ? null : draggedId;
      this.stagedDieId = nextStagedId;
      this.previewTarget = null;
      this.juice.audio.playMoltenHiss();
      if (nextStagedId !== null) {
        this.triggerCrucibleHoverNotify();
      }
    }
    this.drawPotRimGlow();
    if (this.lastState) {
      this.rebuild(this.lastState, this.lastW, this.lastH);
    }
  };

  public tick(deltaSec: number): void {
    this.pulseClock += deltaSec;
    if (this.moltenSurface) {
      this.moltenSurface.alpha = this.reducedFlashing
        ? 0.92
        : 0.85 + Math.sin(this.pulseClock * 2.4) * 0.13;
    }

    if (this.emberGraphics) {
      const eg = this.emberGraphics;
      eg.clear();
      if (!this.reducedFlashing) {
        if (this.embers.length < 14 && this.nextRand() < deltaSec * 12) {
          this.embers.push({
            x: this.potCenter.x + (this.nextRand() - 0.5) * this.potCenter.r * 1.1,
            y: this.potCenter.y + (this.nextRand() - 0.5) * this.potCenter.r * 0.45,
            vx: (this.nextRand() - 0.5) * 20,
            vy: -28 - this.nextRand() * 34,
            life: 0,
            maxLife: 1.0 + this.nextRand() * 0.8,
            radius: 1.5 + this.nextRand() * 2.2,
          });
        }
        const alive: Ember[] = [];
        for (const em of this.embers) {
          em.life += deltaSec;
          em.x += em.vx * deltaSec;
          em.y += em.vy * deltaSec;
          const a = Math.max(0, 1 - em.life / em.maxLife) * 0.78;
          if (a > 0.03) {
            eg.circle(em.x, em.y, em.radius).fill({ color: HEX.amber, alpha: a });
            alive.push(em);
          }
        }
        this.embers = alive;
      }
    }
  }

  public destroy(): void {
    this.view.off('globalpointermove', this.handleGlobalMove);
    this.view.off('pointerup', this.handleGlobalUp);
    this.view.off('pointerupoutside', this.handleGlobalUp);
    this.view.destroy({ children: true });
  }
}
