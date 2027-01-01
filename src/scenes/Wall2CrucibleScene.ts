import { Container, Graphics, type FederatedPointerEvent } from 'pixi.js';
import {
  PRESS_COLS,
  type DeadpressEngine,
  type DieInstance,
  type GameState,
  type HandSide,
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

    this.rebuild(state, width, height);
  }

  private rebuild(state: GameState, width: number, height: number): void {
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.moltenSurface = null;
    this.emberGraphics = null;
    this.potRimGlow = null;
    this.dragGhost = null;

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

    const colGap = 24;
    const leftW = Math.round((b.safeWidth - colGap) * 0.42);
    const rightW = b.safeWidth - colGap - leftW;
    const topY = b.safeTop + 38;
    const panelH = Math.min(Math.max(460, b.safeHeight - 44), 600);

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
    const potR = Math.min(98, Math.round(leftW * 0.23), Math.round(potZoneH * 0.37));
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
          moldY + 82,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeBrassButton('CANCEL MOLD', moldX + moldW - 118, moldY + 35, 104, 34, {
          danger: true,
          fontSize: 9.5,
          onClick: () => {
            this.stagedDieId = null;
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

    // Severed Digit Tray → Brass Splint Casting
    const trayX = b.safeLeft + 24;
    const trayY = moldY + moldH + 12;
    const trayW = leftW - 48;
    const trayH = Math.max(106, topY + panelH - trayY - 16);
    drawBrassPanel(this.view, trayX, trayY, trayW, trayH, {
      fill: HEX.ironDark,
      border: HEX.brassDark,
      rivets: false,
    });
    const unsmelted = state.hands.severedDigits.filter((d) => !d.smelted);
    this.view.addChild(
      makeText(
        `SEVERED DIGIT TRAY (${unsmelted.length})`,
        { fontSize: 10.5, fontWeight: 'bold', letterSpacing: 1, fill: HEX.brassLight },
        trayX + trayW / 2,
        trayY + 20,
      ),
    );

    if (unsmelted.length === 0) {
      this.view.addChild(
        makeText(
          'NO SEVERED DIGITS RECOVERED',
          { fontSize: 10, fill: HEX.newsprintDim },
          trayX + trayW / 2,
          trayY + trayH * 0.5,
        ),
      );
      this.view.addChild(
        makeText(
          'Cast Brass Splints here to restore grip (+Redacted Weight)',
          { fontSize: 9, fill: HEX.brassLight },
          trayX + trayW / 2,
          trayY + trayH * 0.72,
        ),
      );
    } else {
      const target = unsmelted[0];
      const canLeft = state.hands.leftDigitStatuses.includes('bandaged_stub');
      const canRight = state.hands.rightDigitStatuses.includes('bandaged_stub');
      this.view.addChild(
        makeText(
          `${target.hand.toUpperCase()} DIGIT #${target.fingerIndex + 1} READY TO SMELT`,
          { fontSize: 10.5, fontWeight: 'bold', fill: HEX.censorRed },
          trayX + trayW / 2,
          trayY + 48,
        ),
      );
      const btnGap = 12;
      const btnW = Math.floor((trayW - 40 - btnGap) / 2);
      const castSplint = (side: HandSide): void => {
        this.juice.audio.playSplintCast();
        this.juice.triggerCameraJolt(6);
        this.engine.smeltSeveredDigit(target.id, side);
      };
      this.view.addChild(
        makeBrassButton('CAST LEFT SPLINT', trayX + 20, trayY + 76, btnW, 34, {
          active: canLeft,
          disabled: !canLeft,
          fontSize: 9.5,
          onClick: () => castSplint('left'),
        }),
      );
      this.view.addChild(
        makeBrassButton(
          'CAST RIGHT SPLINT',
          trayX + 20 + btnW + btnGap,
          trayY + 76,
          btnW,
          34,
          {
            active: canRight,
            disabled: !canRight,
            fontSize: 9.5,
            onClick: () => castSplint('right'),
          },
        ),
      );
      this.view.addChild(
        makeText(
          'Warning: Each Brass Splint permanently increases Redacted Bar weight',
          { fontSize: 8.5, fill: HEX.newsprintDim },
          trayX + trayW / 2,
          trayY + trayH - 18,
        ),
      );
    }

    // -----------------------------------------------------------------------
    // 2. Workbench 6-Slot Type-Die Rack (Right Column Upper)
    // -----------------------------------------------------------------------
    const rightX = b.safeLeft + leftW + colGap;
    const rackH = Math.round(panelH * (isJam ? 0.64 : 0.53));
    drawBrassPanel(this.view, rightX, topY, rightW, rackH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    const activeMax = state.hands.penalties.activeDieSlotsMax;
    this.view.addChild(
      makeText(
        `TYPE-DIE RACK · ${activeMax}/6 SLOTS OPEN`,
        { fontSize: fs(17), fontWeight: 'bold', letterSpacing: 1.8, fill: HEX.brassLight },
        rightX + rightW / 2,
        topY + 22,
      ),
    );

    const gridCols = 3;
    const slotGap = 12;
    const slotW = (rightW - 44 - slotGap * (gridCols - 1)) / gridCols;
    const slotH = Math.max(84, Math.floor((rackH - 64 - 12) / 2));

    for (let i = 0; i < 6; i += 1) {
      const col = i % gridCols;
      const row = Math.floor(i / gridCols);
      const sx = rightX + 22 + col * (slotW + slotGap);
      const sy = topY + 42 + row * (slotH + 12);
      const locked = i >= activeMax;
      const die = state.equippedDies[i];
      const isStaged = Boolean(die && stagedDie && die.instanceId === stagedDie.instanceId);
      const isPourTarget = Boolean(
        die &&
          !locked &&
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
          { fontSize: 9, fill: locked ? HEX.censorRed : HEX.brassLight },
          sx + 10,
          sy + 14,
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
        // Etching count pill
        const etchCount = `${die.etchings.length}/${die.maxEtchings} ETCH`;
        this.view.addChild(
          makeText(
            etchCount,
            {
              fontSize: 8.5,
              fontWeight: 'bold',
              fill: die.etchings.length >= die.maxEtchings ? HEX.amber : HEX.newsprintDim,
            },
            sx + slotW - 10,
            sy + 14,
            1,
            0.5,
          ),
        );
        this.view.addChild(
          makeText(
            die.name.toUpperCase(),
            { fontSize: fs(16), fontWeight: 'bold', fill: HEX.amber },
            sx + slotW / 2,
            sy + 38,
          ),
        );
        this.view.addChild(
          makeText(
            die.description,
            {
              fontSize: fs(13),
              fill: HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: slotW - 16,
              align: 'center',
            },
            sx + slotW / 2,
            sy + 68,
          ),
        );

        // Action button / Drag surface
        if (isPourTarget && stagedDie) {
          this.view.addChild(
            makeBrassButton('POUR ONTO DIE', sx + 12, sy + slotH - 30, slotW - 24, 22, {
              active: true,
              fontSize: 9,
              onClick: () => {
                this.juice.audio.playMoltenHiss();
                this.juice.triggerCameraJolt(6);
                const srcId = stagedDie.instanceId;
                this.stagedDieId = null;
                this.engine.graftDieOntoDie(srcId, die.instanceId);
              },
            }),
          );
        } else if (crucibleOpen) {
          const hit = new Graphics();
          hit.roundRect(sx, sy, slotW, slotH, 3).fill({ color: 0xffffff, alpha: 0.01 });
          hit.eventMode = 'static';
          hit.cursor = 'grab';
          hit.on('pointerdown', (evt: FederatedPointerEvent) => this.beginDieDrag(die, evt));
          hit.on('pointerup', (evt: FederatedPointerEvent) => this.handleGlobalUp(evt));
          hit.on('pointerupoutside', (evt: FederatedPointerEvent) => this.handleGlobalUp(evt));
          this.view.addChild(hit);

          this.view.addChild(
            makeText(
              isStaged ? 'STAGED IN POT' : 'CLICK / DRAG → MELT',
              {
                fontSize: 8.5,
                fontWeight: 'bold',
                fill: isStaged ? HEX.newsprint : HEX.brassLight,
              },
              sx + slotW / 2,
              sy + slotH - 13,
            ),
          );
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
    // 3. 5-Column Brass Cylinder Mold Strip (Right Column Middle / Lower in Jam)
    // -----------------------------------------------------------------------
    const colY = topY + rackH + 12;
    const colPanelH = isJam
      ? Math.max(118, topY + panelH - colY)
      : Math.max(106, Math.round(panelH * 0.215));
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
          ? 'PRESS CYLINDER MOLDS — CLICK A COLUMN TO GRAFT'
          : 'PRESS CYLINDER GRAFTS (COLUMNS I – V)',
        {
          fontSize: 10.5,
          fontWeight: 'bold',
          letterSpacing: 1.4,
          fill: canPourColumn ? HEX.amber : HEX.brassLight,
        },
        rightX + rightW / 2,
        colY + 18,
      ),
    );

    const cGap = 10;
    const cW = (rightW - 44 - cGap * (PRESS_COLS - 1)) / PRESS_COLS;
    for (let c = 0; c < PRESS_COLS; c += 1) {
      const cx = rightX + 22 + c * (cW + cGap);
      const cy = colY + 34;
      const ch = colPanelH - 46;
      const grafts = state.columnGrafts.filter((g) => g.col === c);

      const cg = new Graphics();
      cg.roundRect(cx, cy, cW, ch, 3)
        .fill({ color: grafts.length > 0 ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: grafts.length > 0 || canPourColumn ? HEX.amber : HEX.brassDark, width: 1.5 });
      this.view.addChild(cg);

      this.view.addChild(
        makeText(
          `COL ${ROMAN_COLS[c]}`,
          { fontSize: 10, fontWeight: 'bold', fill: grafts.length > 0 ? HEX.newsprint : HEX.brassLight },
          cx + cW / 2,
          cy + 16,
        ),
      );
      this.view.addChild(
        makeText(
          grafts.length > 0
            ? grafts.map((g) => g.etching.name).join(' · ')
            : 'PLAIN BRASS',
          {
            fontSize: 8.5,
            fill: grafts.length > 0 ? HEX.newsprint : HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: cW - 10,
            align: 'center',
          },
          cx + cW / 2,
          cy + 40,
        ),
      );

      if (canPourColumn && stagedDie) {
        this.view.addChild(
          makeBrassButton(`POUR → ${ROMAN_COLS[c]}`, cx + 6, cy + ch - 24, cW - 12, 18, {
            active: true,
            fontSize: 8.5,
            onClick: () => {
              this.juice.audio.playMoltenHiss();
              this.juice.triggerCameraJolt(6);
              const srcId = stagedDie.instanceId;
              this.stagedDieId = null;
              this.engine.graftDieOntoColumn(srcId, c as PressCol);
            },
          }),
        );
      }
    }

    // -----------------------------------------------------------------------
    // 4. Loose Brass Floor Plate (meta-puzzle — hidden in Jam Edition)
    // -----------------------------------------------------------------------
    if (isJam) {
      return;
    }
    const plateY = colY + colPanelH + 12;
    const plateH = Math.max(82, topY + panelH - plateY);
    const opened = state.bunkerPuzzle.brassPlateOpened;
    drawBrassPanel(this.view, rightX, plateY, rightW, plateH, {
      fill: HEX.ironDark,
      border: opened ? HEX.amber : HEX.brassDark,
      borderWidth: 2,
    });
    if (opened) {
      // Recessed sliding plate ghost offset to show physical movement
      const slide = new Graphics();
      slide
        .roundRect(rightX + 8, plateY + 10, rightW - 16, plateH - 20, 3)
        .stroke({ color: HEX.amber, width: 1, alpha: 0.35 });
      this.view.addChild(slide);
    }

    this.view.addChild(
      makeText(
        opened ? 'RECESSED CIPHER CAVITY — EXPOSED' : 'LOOSE BRASS FLOOR PLATE',
        {
          fontSize: 11,
          fontWeight: 'bold',
          letterSpacing: 1.5,
          fill: opened ? HEX.amber : HEX.brassLight,
        },
        rightX + 24,
        plateY + 26,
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
          fontSize: 10.5,
          fill: opened ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: rightW - 210,
        },
        rightX + 24,
        plateY + plateH * 0.58,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        opened ? 'CLOSE PLATE' : 'PRY PLATE',
        rightX + rightW - 156,
        plateY + plateH / 2 - 18,
        132,
        36,
        {
          active: opened,
          fontSize: 10.5,
          onClick: () => {
            this.juice.audio.playBreakerSnap();
            this.engine.inspectBrassPlate();
          },
        },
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
      this.stagedDieId = this.stagedDieId === draggedId && !droppedInPot ? null : draggedId;
      this.juice.audio.playMoltenHiss();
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
