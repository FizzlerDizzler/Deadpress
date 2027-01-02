import { Container, Graphics } from 'pixi.js';
import type { DeadpressEngine, GameState, PressLoadoutDef } from '../contracts';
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

export class Wall4BreakerScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;
  private energizedGlow: Graphics | null = null;
  private pulseClock = 0;
  private reducedFlashing = false;

  public constructor(engine: DeadpressEngine, juice: StageJuiceHooks) {
    this.engine = engine;
    this.juice = juice;
  }

  public update(state: GameState, width: number, height: number): void {
    this.reducedFlashing = state.settings.reducedFlashing;
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.energizedGlow = null;

    const isJam = Boolean(this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset);
    const hasLoadouts = Boolean(
      (state.availableLoadouts && state.availableLoadouts.length > 0) ||
        typeof this.engine.selectPressLoadout === 'function',
    );
    const loadouts = state.availableLoadouts ?? [];
    const b = computeWallBounds(width, height);
    const uiScale = Math.max(0.68, Math.min(1.08, Math.min(width / 1920, height / 1080)));
    const fs = (px1080: number): number => Math.max(9.5, Math.round(px1080 * uiScale));

    const canSwitchRuleset = typeof this.engine.setBunkerEscapeMode === 'function';
    if (isJam && !hasLoadouts) {
      const bg = new Graphics();
      bg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });
      this.view.addChild(bg);
      const mw = Math.min(540, width - 120);
      const mh = canSwitchRuleset ? 198 : 154;
      const mx = Math.round(width / 2 - mw / 2);
      const my = Math.round(height / 2 - mh / 2);
      drawBrassPanel(this.view, mx, my, mw, mh, {
        fill: HEX.ironDark,
        border: HEX.brassDark,
        borderWidth: 2,
      });
      this.view.addChild(
        makeText(
          'META-CONDUIT DECOMMISSIONED',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 18,
            fontWeight: 'bold',
            letterSpacing: 2,
            fill: HEX.amber,
          },
          mx + mw / 2,
          my + 52,
        ),
      );
      this.view.addChild(
        makeText(
          'Sealed for the Jam Edition. Press, Crucible, and Dumbwaiter Shop remain active.',
          {
            fontSize: 10.5,
            fill: HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: mw - 60,
            align: 'center',
          },
          mx + mw / 2,
          my + 98,
        ),
      );
      if (canSwitchRuleset) {
        const bw = Math.min(390, mw - 48);
        this.view.addChild(
          makeBrassButton(
            'UNSEAL BREAKER & ARCHIVE (ESCAPE MODE)',
            mx + Math.round((mw - bw) / 2),
            my + mh - 50,
            bw,
            32,
            {
              active: false,
              fontSize: 9.5,
              onClick: () => {
                this.juice.triggerCameraJolt(3);
                this.engine.setBunkerEscapeMode?.(true);
              },
            },
          ),
        );
      }
      return;
    }

    if (isJam && hasLoadouts) {
      this.renderCenteredJamLoadoutRack(state, loadouts, width, height, b, uiScale, fs);
      return;
    }

    const solved = state.bunkerPuzzle.breakerSequenceSolved;
    drawBunkerBackdrop(
      this.view,
      width,
      height,
      solved ? HEX.amber : HEX.brassDark,
      this.reducedFlashing,
    );

    const compactHeader = width <= 1360;
    this.view.addChild(
      makeText(
        hasLoadouts
          ? 'WALL 4 -- LOADOUT RACK, BREAKER PANEL & ARCHIVE'
          : 'WALL 4 -- BREAKER PANEL & ARCHIVE CABINET',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(20),
          fontWeight: 'bold',
          letterSpacing: compactHeader ? 1.3 : 2.5,
          fill: HEX.amber,
        },
        canSwitchRuleset && compactHeader ? b.safeLeft : b.centerX,
        b.safeTop + 12,
        canSwitchRuleset && compactHeader ? 0 : 0.5,
        0.5,
      ),
    );
    if (canSwitchRuleset) {
      const btnW = compactHeader ? 216 : 236;
      const btnH = 24;
      const bx = b.safeRight - btnW;
      const by = b.safeTop;
      const switchBtn = new Container();
      switchBtn.position.set(bx, by);
      const sbg = new Graphics();
      const drawSwitchBg = (hovered: boolean): void => {
        sbg.clear();
        sbg
          .roundRect(0, 0, btnW, btnH, 3)
          .fill({ color: hovered ? HEX.amber : HEX.ironMid })
          .stroke({ color: hovered ? HEX.newsprint : HEX.lampHot, width: 2 });
      };
      drawSwitchBg(false);
      switchBtn.addChild(sbg);
      const switchLabel = makeText(
        'SEAL CONDUIT (JAM SHIFT)',
        {
          fontSize: compactHeader ? 9 : 9.5,
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: HEX.lampHot,
        },
        btnW / 2,
        btnH / 2,
      );
      switchBtn.addChild(switchLabel);
      switchBtn.eventMode = 'static';
      switchBtn.cursor = 'pointer';
      switchBtn.on('pointerover', () => {
        drawSwitchBg(true);
        switchLabel.style.fill = HEX.ironDark;
      });
      switchBtn.on('pointerout', () => {
        drawSwitchBg(false);
        switchLabel.style.fill = HEX.lampHot;
      });
      switchBtn.on('pointertap', () => {
        this.juice.triggerCameraJolt(3);
        this.engine.setBunkerEscapeMode?.(false);
      });
      this.view.addChild(switchBtn);
    }

    let topY = b.safeTop + 34;
    if (hasLoadouts) {
      const rackH = Math.min(156, Math.max(132, Math.round(b.safeHeight * 0.215)));
      this.renderDockedLoadoutRack(state, loadouts, b.safeLeft, topY, b.safeWidth, rackH, fs);
      topY += rackH + 12;
    }

    const remainingH = Math.max(380, b.safeBottom - topY - 4);
    const panelH = hasLoadouts ? Math.min(remainingH, 560) : Math.min(Math.max(460, remainingH), 600);
    const gap = 36;
    const leftW = Math.round((b.safeWidth - gap) * 0.5);
    const rightW = b.safeWidth - gap - leftW;
    const cabX = b.safeLeft + leftW + gap;

    // -----------------------------------------------------------------------
    // Copper Bus Bridge connecting Breaker Panel -> Archive Electric Lock
    // -----------------------------------------------------------------------
    const bridge = new Graphics();
    const busX = b.safeLeft + leftW - 22;
    const bridgeY = topY + Math.round(panelH * 0.45);
    bridge
      .rect(b.safeLeft + leftW, bridgeY - 8, gap, 16)
      .fill({ color: HEX.ironDark })
      .stroke({ color: solved ? HEX.amber : HEX.brassDark, width: 2 });
    bridge
      .rect(b.safeLeft + leftW, bridgeY - 3, gap, 6)
      .fill({ color: solved ? HEX.amber : HEX.brassDark });
    this.view.addChild(bridge);

    // -----------------------------------------------------------------------
    // 1. Iron Breaker Panel + Analog Voltmeter Dial (Left)
    // -----------------------------------------------------------------------
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, panelH, {
      fill: HEX.ironPanel,
      border: solved ? HEX.amber : HEX.brass,
      borderWidth: 2.5,
    });
    this.view.addChild(
      makeText(
        'HIGH-VOLTAGE FUSE CONDUIT',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + 20,
      ),
    );

    const poweredCount = state.bunkerPuzzle.fuseSlots.filter((s) => s.powered).length;
    const totalSlots = Math.max(1, state.bunkerPuzzle.fuseSlots.length);
    const voltRatio = poweredCount / totalSlots;
    const dialCx = b.safeLeft + leftW / 2;
    const dialR = Math.min(40, Math.max(24, Math.round(panelH * 0.066)));
    const dialCy = topY + 34 + dialR;

    const meter = new Graphics();
    meter
      .circle(dialCx, dialCy, dialR)
      .fill({ color: HEX.ironDark })
      .stroke({ color: solved ? HEX.amber : HEX.brass, width: 3 });
    for (let i = 0; i <= 6; i += 1) {
      const a = Math.PI + (i / 6) * Math.PI;
      const x1 = dialCx + Math.cos(a) * (dialR - 11);
      const y1 = dialCy + Math.sin(a) * (dialR - 11);
      const x2 = dialCx + Math.cos(a) * (dialR - 4);
      const y2 = dialCy + Math.sin(a) * (dialR - 4);
      meter.moveTo(x1, y1).lineTo(x2, y2).stroke({
        color: i >= 5 ? HEX.censorRed : HEX.newsprint,
        width: 2,
      });
    }
    const needleAngle = Math.PI + voltRatio * Math.PI;
    meter
      .moveTo(dialCx, dialCy + 3)
      .lineTo(
        dialCx + Math.cos(needleAngle) * (dialR - 12),
        dialCy + Math.sin(needleAngle) * (dialR - 12),
      )
      .stroke({ color: solved ? HEX.amber : HEX.censorRed, width: 2.5 });
    meter.circle(dialCx, dialCy + 3, 4.5).fill({ color: HEX.brass });
    this.view.addChild(meter);

    this.view.addChild(
      makeText('0V', { fontSize: 8, fill: HEX.newsprintDim }, dialCx - dialR * 0.58, dialCy + 12),
    );
    this.view.addChild(
      makeText('MAX', { fontSize: 8, fill: HEX.censorRed }, dialCx + dialR * 0.54, dialCy + 12),
    );
    this.view.addChild(
      makeText(
        solved ? 'STATUS: OVERRIDE' : `BUS LOAD: ${Math.round(voltRatio * 100)}%`,
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 1, fill: solved ? HEX.amber : HEX.newsprint },
        dialCx,
        dialCy + dialR + 12,
      ),
    );

    const fuseStartY = dialCy + dialR + 24;
    const noteH = Math.min(116, Math.max(92, Math.round(panelH * 0.22)));
    const noteY = topY + panelH - noteH - 12;
    const fuseAreaH = Math.max(150, noteY - fuseStartY - 10);
    const slotCount = Math.max(1, state.bunkerPuzzle.fuseSlots.length);
    const slotGap = 8;
    const slotH = Math.floor((fuseAreaH - slotGap * (slotCount - 1)) / slotCount);

    const collectorTop = fuseStartY + Math.round(slotH * 0.5);
    const collectorBottom = fuseStartY + (slotCount - 1) * (slotH + slotGap) + Math.round(slotH * 0.5);
    const glow = new Graphics();
    glow.rect(busX - 3, collectorTop, 6, Math.max(10, collectorBottom - collectorTop)).fill({
      color: solved ? HEX.amber : HEX.brassDark,
    });
    this.view.addChild(glow);
    this.energizedGlow = glow;

    state.bunkerPuzzle.fuseSlots.forEach((slot, idx) => {
      const sy = fuseStartY + idx * (slotH + slotGap);
      const sx = b.safeLeft + 24;
      const sw = leftW - 60;
      const sh = slotH;

      const sg = new Graphics();
      sg.roundRect(sx, sy, sw, sh, 4)
        .fill({ color: HEX.ironDark })
        .stroke({ color: slot.powered ? HEX.amber : HEX.brassDark, width: 2 });

      sg.rect(sx + sw, sy + sh / 2 - 2.5, busX - (sx + sw), 5).fill({
        color: slot.powered ? HEX.amber : HEX.brassDark,
      });

      sg.circle(sx + 24, sy + sh / 2, 8)
        .fill({ color: slot.powered ? HEX.amber : HEX.charcoal })
        .stroke({ color: HEX.brass, width: 1.5 });
      if (slot.powered) {
        sg.circle(sx + 24, sy + sh / 2, 14).fill({ color: HEX.amber, alpha: 0.16 });
      }

      sg.roundRect(sx + 46, sy + sh / 2 - 10, 56, 20, 4)
        .fill({ color: slot.powered ? HEX.amberDim : HEX.charcoal, alpha: 0.85 })
        .stroke({ color: HEX.newsprintDim, width: 1 });
      sg.rect(sx + 44, sy + sh / 2 - 10, 10, 20).fill({ color: HEX.brass });
      sg.rect(sx + 94, sy + sh / 2 - 10, 10, 20).fill({ color: HEX.brass });
      sg.moveTo(sx + 54, sy + sh / 2)
        .lineTo(sx + 94, sy + sh / 2)
        .stroke({ color: slot.powered ? HEX.newsprint : HEX.brassDark, width: 2 });

      const kPivotX = sx + 120;
      const kPivotY = sy + sh / 2;
      const leverSpan = Math.min(20, Math.round(sh * 0.3));
      sg.moveTo(kPivotX, kPivotY)
        .lineTo(kPivotX + 15, slot.powered ? kPivotY - leverSpan : kPivotY + leverSpan)
        .stroke({ color: slot.powered ? HEX.amber : HEX.newsprintDim, width: 3.5 });
      sg.circle(kPivotX + 15, slot.powered ? kPivotY - leverSpan : kPivotY + leverSpan, 3.5).fill({
        color: slot.powered ? HEX.censorRed : HEX.brassDark,
      });

      this.view.addChild(sg);

      this.view.addChild(
        makeText(
          slot.label,
          {
            fontSize: sh < 66 ? 10.5 : 11.5,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: slot.powered ? HEX.amber : HEX.newsprint,
          },
          sx + 150,
          sy + Math.round(sh * 0.34),
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          slot.powered ? 'ENERGIZED | BUS LIVE' : 'OPEN CIRCUIT',
          { fontSize: sh < 66 ? 8.5 : 9.5, fill: slot.powered ? HEX.newsprint : HEX.newsprintDim },
          sx + 150,
          sy + Math.round(sh * 0.68),
          0,
          0.5,
        ),
      );
      const btnH = Math.min(34, Math.max(26, sh - 16));
      this.view.addChild(
        makeBrassButton(
          slot.powered ? 'CUT POWER' : 'THROW FUSE',
          sx + sw - 122,
          sy + Math.round((sh - btnH) / 2),
          106,
          btnH,
          {
            active: slot.powered,
            fontSize: 9.5,
            onClick: () => {
              this.juice.triggerCameraJolt(2.2);
              this.engine.toggleBreakerFuse(slot.slotIndex);
            },
          },
        ),
      );
    });

    const noteX = b.safeLeft + 24;
    const noteW = leftW - 48;
    const hasClue = Boolean(state.bunkerPuzzle.cipherClueText);
    const shortCircuited = Boolean(state.bunkerPuzzle.lastShortCircuit);
    const activationOrder = state.bunkerPuzzle.fuseActivationOrder ?? [];
    const sequenceStatusText = shortCircuited
      ? 'SHORT-CIRCUIT TRIPPED -- CHECK CIPHER ORDER'
      : solved
        ? 'CONDUIT SEQUENCE VERIFIED -- DRAWER 2 UNLOCKED'
        : `SEQUENCE: ${
            activationOrder.length > 0
              ? activationOrder
                  .map((i) => state.bunkerPuzzle.fuseSlots[i]?.label ?? String(i))
                  .join(' -> ')
              : 'NONE'
          }`;
    const clueCount = state.bunkerPuzzle.discoveredClueIds.length;

    drawBrassPanel(this.view, noteX, noteY, noteW, noteH, {
      fill: hasClue ? HEX.ironMid : HEX.ironDark,
      border: shortCircuited ? HEX.censorRed : hasClue || solved ? HEX.amber : HEX.brassDark,
      rivets: false,
    });
    this.view.addChild(
      makeText(
        hasClue ? 'PINNED CIPHER SCRAP (WALL 2 PLATE)' : 'CIPHER SCRAP -- EMPTY',
        { fontSize: 9, fontWeight: 'bold', letterSpacing: 1, fill: hasClue ? HEX.amber : HEX.brassLight },
        noteX + 14,
        noteY + 14,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        `CLUES RECOVERED: ${clueCount}/4`,
        {
          fontSize: 9,
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: clueCount > 0 ? HEX.amber : HEX.newsprintDim,
        },
        noteX + noteW - 14,
        noteY + 14,
        1,
        0.5,
      ),
    );

    const statusStripY = noteY + 26;
    const statusStripH = 22;
    const stripG = new Graphics();
    stripG
      .roundRect(noteX + 12, statusStripY, noteW - 24, statusStripH, 2)
      .fill({
        color: shortCircuited
          ? HEX.censorRedDark
          : solved
            ? HEX.amberDim
            : HEX.charcoal,
      })
      .stroke({
        color: shortCircuited ? HEX.censorRed : solved ? HEX.lampHot : HEX.brassDark,
        width: shortCircuited || solved ? 1.5 : 1,
      });
    this.view.addChild(stripG);
    this.view.addChild(
      makeText(
        sequenceStatusText,
        {
          fontSize: 9,
          fontWeight: 'bold',
          letterSpacing: 0.5,
          fill: HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: noteW - 32,
          align: 'center',
        },
        noteX + noteW / 2,
        statusStripY + statusStripH / 2,
      ),
    );

    const clueBottomCenterY = Math.round((statusStripY + statusStripH + (noteY + noteH - 6)) * 0.5);
    this.view.addChild(
      makeText(
        state.bunkerPuzzle.cipherClueText ??
          'Inspect loose brass plates or Living Slug whispers for relay notes.',
        {
          fontSize: 9,
          fill: hasClue ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: noteW - 28,
        },
        noteX + 14,
        clueBottomCenterY,
        0,
        0.5,
      ),
    );

    // -----------------------------------------------------------------------
    // 2. Steel Archive Cabinet & Master Override Keyhole (Right)
    // -----------------------------------------------------------------------
    drawBrassPanel(this.view, cabX, topY, rightW, panelH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2.5,
    });
    this.view.addChild(
      makeText(
        'STEEL ARCHIVE CABINET',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        cabX + rightW / 2,
        topY + 20,
      ),
    );

    const keyH = Math.min(126, Math.max(90, Math.round(panelH * 0.21)));
    const keyY = topY + panelH - keyH - 12;
    const drawerAreaTop = topY + 42;
    const drawerAreaH = Math.max(150, keyY - drawerAreaTop - 12);
    const dCount = Math.max(1, state.bunkerPuzzle.archiveDrawers.length);
    const dGap = 10;
    const dh = Math.floor((drawerAreaH - dGap * (dCount - 1)) / dCount);

    state.bunkerPuzzle.archiveDrawers.forEach((drawer, idx) => {
      const dy = drawerAreaTop + idx * (dh + dGap);
      const dx = cabX + 26;
      const dw = rightW - 52;

      const dg = new Graphics();
      dg.roundRect(dx, dy, dw, dh, 4)
        .fill({ color: drawer.opened ? HEX.ironMid : HEX.ironDark })
        .stroke({
          color: drawer.locked ? HEX.censorRedDark : drawer.opened ? HEX.amber : HEX.brass,
          width: 2,
        });
      dg.roundRect(dx + dw / 2 - 28, dy + dh - 14, 56, 6, 3).fill({
        color: drawer.locked ? HEX.brassDark : HEX.brassLight,
      });
      this.view.addChild(dg);

      this.view.addChild(
        makeText(
          drawer.label,
          {
            fontSize: dh < 90 ? 10.5 : 12,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: drawer.locked ? HEX.censorRed : HEX.amber,
          },
          dx + 16,
          dy + Math.round(Math.min(26, dh * 0.26)),
          0,
          0.5,
        ),
      );

      const contentTop = dy + Math.round(Math.min(42, dh * 0.4));
      const contentH = Math.max(26, dh - (contentTop - dy) - 18);
      if (drawer.opened) {
        const dos = new Graphics();
        dos
          .roundRect(dx + 16, contentTop, dw - 156, contentH, 2)
          .fill({ color: HEX.newsprint, alpha: 0.14 })
          .stroke({ color: HEX.brass, width: 1 });
        this.view.addChild(dos);
        this.view.addChild(
          makeText(
            drawer.contentsSummary ?? 'EMPTY DRAWER',
            {
              fontSize: dh < 90 ? 9 : 10,
              fill: HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: dw - 176,
            },
            dx + 26,
            contentTop + Math.round(contentH / 2),
            0,
            0.5,
          ),
        );
      } else {
        this.view.addChild(
          makeText(
            drawer.locked
              ? 'LOCKED -- ENERGIZE BREAKER CONDUIT TO RELEASE TUMBLER'
              : 'UNLOCKED -- CLICK TO INSPECT DOSSIER',
            {
              fontSize: dh < 90 ? 9 : 10,
              fill: drawer.locked ? HEX.censorRed : HEX.newsprintDim,
              wordWrap: true,
              wordWrapWidth: dw - 156,
            },
            dx + 16,
            contentTop + Math.round(contentH / 2),
            0,
            0.5,
          ),
        );
      }

      const dBtnH = Math.min(34, Math.max(26, dh - 24));
      this.view.addChild(
        makeBrassButton(
          drawer.locked ? 'LOCKED' : drawer.opened ? 'CLOSE' : 'OPEN',
          dx + dw - 120,
          dy + Math.round((dh - dBtnH) / 2),
          104,
          dBtnH,
          {
            disabled: drawer.locked,
            active: drawer.opened,
            fontSize: 10,
            onClick: () => {
              this.juice.triggerCameraJolt(2.5);
              this.engine.openArchiveDrawer(drawer.drawerId);
            },
          },
        ),
      );
    });

    const keyX = cabX + 26;
    const keyW = rightW - 52;
    const hasKey = state.bunkerPuzzle.hasMasterOverrideKey;
    const armed = state.bunkerPuzzle.finalOverrideArmed;
    drawBrassPanel(this.view, keyX, keyY, keyW, keyH, {
      fill: armed ? HEX.ironMid : HEX.ironDark,
      border: armed || hasKey ? HEX.amber : HEX.censorRedDark,
      borderWidth: armed ? 2.5 : 2,
      rivets: false,
    });

    const lockCx = keyX + 44;
    const lockCy = keyY + Math.round(keyH * 0.5);
    const lockR = Math.min(26, Math.round(keyH * 0.25));
    const lockG = new Graphics();
    lockG
      .circle(lockCx, lockCy, lockR)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: hasKey || armed ? HEX.amber : HEX.brassDark, width: 3 });
    if (hasKey || armed) {
      lockG
        .roundRect(lockCx - 15, lockCy - 5, 30, 10, 3)
        .fill({ color: HEX.amber })
        .stroke({ color: HEX.ironDark, width: 1.5 });
      lockG.circle(lockCx, lockCy, 4).fill({ color: HEX.ironDark });
    } else {
      lockG.circle(lockCx, lockCy - 5, 4.5).fill({ color: HEX.ironDark });
      lockG
        .poly([
          lockCx - 3,
          lockCy - 2,
          lockCx + 3,
          lockCy - 2,
          lockCx + 5.5,
          lockCy + 12,
          lockCx - 5.5,
          lockCy + 12,
        ])
        .fill({ color: HEX.ironDark });
    }
    this.view.addChild(lockG);

    this.view.addChild(
      makeText(
        'MASTER OVERRIDE KEYHOLE',
        { fontSize: 11, fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.brassLight },
        keyX + 86,
        keyY + Math.round(keyH * 0.3),
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        armed
          ? 'OVERRIDE ARMED -- PRINT EDITION 4 ON WALL 1 TO DISCONNECT EDITOR'
          : hasKey
            ? 'OVERRIDE KEY INSERTED -- READY TO PRINT FINAL EDITION.'
            : 'Key missing. Solve Breaker Conduit & inspect Archive Drawer 2.',
        {
          fontSize: 9.5,
          fontWeight: armed ? 'bold' : 'normal',
          fill: armed ? HEX.amber : hasKey ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: Math.max(120, keyW - 238),
        },
        keyX + 86,
        keyY + Math.round(keyH * 0.68),
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        armed ? 'ARMED' : 'TURN KEY',
        keyX + keyW - 134,
        keyY + Math.round((keyH - 34) / 2),
        118,
        34,
        {
          disabled: !hasKey || armed,
          active: hasKey && !armed,
          fontSize: 10.5,
          onClick: () => {
            this.juice.triggerCameraJolt(10);
            this.juice.audio.playInkStampHit();
            this.engine.armFinalOverride();
          },
        },
      ),
    );

    // -----------------------------------------------------------------------
    // 3. True Ending 1920s Front-Page Masthead Overlay
    // -----------------------------------------------------------------------
    if (state.phase === 'true_ending') {
      const dim = new Graphics();
      dim.rect(0, 0, width, height).fill({ color: HEX.ironDark, alpha: 0.72 });
      this.view.addChild(dim);

      const mw = Math.min(680, b.safeWidth - 80);
      const mh = 236;
      const mx = b.centerX - mw / 2;
      const my = b.centerY - mh / 2;
      drawBrassPanel(this.view, mx, my, mw, mh, {
        fill: HEX.charcoal,
        border: HEX.amber,
        borderWidth: 4,
      });
      this.view.addChild(
        makeText(
          'EXTRA! EXTRA! -- FINAL EDITION PRINTED',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 24,
            fontWeight: 'bold',
            letterSpacing: 2,
            fill: HEX.amber,
          },
          mx + mw / 2,
          my + 52,
        ),
      );
      this.view.addChild(
        makeText(
          'CHIEF EDITOR DISCONNECTED | MASTER OVERRIDE COMPLETE',
          { fontSize: 12, fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.newsprint },
          mx + mw / 2,
          my + 96,
        ),
      );
      this.view.addChild(
        makeText(
          `DIGITS LOST: ${state.hands.totalFingersLost}/10  |  FINAL IMPRESSIONS: ${state.cycle.bankedImpressions}  |  STAMPS: ${state.economy.brassStamps}`,
          { fontSize: 11, fill: HEX.brassLight },
          mx + mw / 2,
          my + 132,
        ),
      );
      this.view.addChild(
        makeBrassButton('BEGIN NEW SHIFT', mx + mw / 2 - 110, my + 166, 220, 40, {
          active: true,
          fontSize: 12,
          onClick: () => this.engine.resetRun(),
        }),
      );
    }
  }

  private renderCenteredJamLoadoutRack(
    state: GameState,
    loadouts: readonly PressLoadoutDef[],
    width: number,
    height: number,
    b: ReturnType<typeof computeWallBounds>,
    uiScale: number,
    fs: (px1080: number) => number,
  ): void {
    const bg = new Graphics();
    bg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });

    // Overhead dark conduit bars vanishing straight into true black
    for (const frac of [0.22, 0.5, 0.78]) {
      const px = b.safeLeft + b.safeWidth * frac;
      bg.rect(px - 10, 0, 20, height).fill({ color: HEX.brassDark, alpha: 0.22 });
      bg.rect(px - 2, 0, 4, height).fill({ color: HEX.amber, alpha: 0.08 });
    }
    bg.ellipse(width * 0.5, height * 0.48, b.safeWidth * 0.52, height * 0.42).fill({
      color: HEX.moltenOrange,
      alpha: 0.055,
    });
    this.view.addChild(bg);

    const canSwitchRuleset = typeof this.engine.setBunkerEscapeMode === 'function';
    const rackW = Math.min(1260, b.safeWidth);
    const rackH = Math.min(470, Math.max(320, b.safeHeight - (canSwitchRuleset ? 124 : 96)));
    const rackX = Math.round(b.centerX - rackW / 2);
    const rackY = Math.round(b.centerY - rackH / 2 - (canSwitchRuleset ? 8 : 0));

    this.view.addChild(
      makeText(
        'STARTING PRESS -- SHIFT LOADOUT RACK',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(26),
          fontWeight: 'bold',
          letterSpacing: 3,
          fill: HEX.lampHot,
        },
        b.centerX,
        rackY - 30,
      ),
    );
    this.view.addChild(
      makeText(
        'Select your Press configuration before pulling the lever',
        { fontSize: fs(14), fill: HEX.newsprintDim },
        b.centerX,
        rackY - 8,
      ),
    );

    drawBrassPanel(this.view, rackX, rackY, rackW, rackH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2.5,
    });

    this.view.addChild(
      makeText(
        'WALL 4 -- RIVETED BRASS LOADOUT RACK',
        { fontSize: fs(14), fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        rackX + rackW / 2,
        rackY + 26,
      ),
    );

    if (loadouts.length === 0) {
      this.renderStandbyLoadoutBox(rackX + 36, rackY + 60, rackW - 72, rackH - 96, fs);
    } else {
      const padX = 28;
      const gap = Math.round(Math.max(14, 22 * uiScale));
      const count = loadouts.length;
      const cardW = Math.floor((rackW - padX * 2 - gap * (count - 1)) / count);
      const cardY = rackY + 52;
      const cardH = rackH - 78;

      loadouts.forEach((loadout, idx) => {
        const cx = rackX + padX + idx * (cardW + gap);
        this.renderLoadoutCard(
          loadout,
          state.selectedLoadoutId === loadout.id,
          cx,
          cardY,
          cardW,
          cardH,
          false,
          fs,
        );
      });
    }

    if (canSwitchRuleset) {
      const btnW = Math.min(410, rackW - 40);
      this.view.addChild(
        makeBrassButton(
          'UNSEAL BREAKER & ARCHIVE (ESCAPE MODE)',
          Math.round(b.centerX - btnW / 2),
          rackY + rackH + 10,
          btnW,
          30,
          {
            active: false,
            fontSize: Math.max(10, fs(12)),
            onClick: () => {
              this.juice.triggerCameraJolt(3);
              this.engine.setBunkerEscapeMode?.(true);
            },
          },
        ),
      );
      this.view.addChild(
        makeText(
          '[A] PNEUMATIC  |  [D] CRUCIBLE  |  [1] PRESS',
          { fontSize: fs(12.5), letterSpacing: 1.4, fill: HEX.brass },
          b.centerX,
          rackY + rackH + 54,
        ),
      );
    } else {
      this.view.addChild(
        makeText(
          '[A] PNEUMATIC  |  [D] CRUCIBLE  |  [1] PRESS',
          { fontSize: fs(13), letterSpacing: 1.4, fill: HEX.brass },
          b.centerX,
          rackY + rackH + 24,
        ),
      );
    }
  }

  private renderDockedLoadoutRack(
    state: GameState,
    loadouts: readonly PressLoadoutDef[],
    x: number,
    y: number,
    w: number,
    h: number,
    fs: (px1080: number) => number,
  ): void {
    drawBrassPanel(this.view, x, y, w, h, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        'STARTING PRESS -- SHIFT LOADOUT RACK',
        { fontSize: fs(13), fontWeight: 'bold', letterSpacing: 1.8, fill: HEX.brassLight },
        x + 20,
        y + 15,
        0,
        0.5,
      ),
    );

    if (loadouts.length === 0) {
      this.renderStandbyLoadoutBox(x + 20, y + 28, w - 40, h - 38, fs);
      return;
    }

    const padX = 18;
    const gap = 14;
    const cardY = y + 27;
    const cardH = h - 37;
    const count = loadouts.length;
    const cardW = Math.floor((w - padX * 2 - gap * (count - 1)) / count);

    loadouts.forEach((loadout, idx) => {
      const cx = x + padX + idx * (cardW + gap);
      this.renderLoadoutCard(
        loadout,
        state.selectedLoadoutId === loadout.id,
        cx,
        cardY,
        cardW,
        cardH,
        true,
        fs,
      );
    });
  }

  private renderStandbyLoadoutBox(
    x: number,
    y: number,
    w: number,
    h: number,
    fs: (px1080: number) => number,
  ): void {
    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    this.view.addChild(g);
    this.view.addChild(
      makeText(
        'LOADOUT RACK STANDBY -- NO SHIFT PROFILES ISSUED',
        { fontSize: fs(13), fontWeight: 'bold', letterSpacing: 1.2, fill: HEX.newsprintDim },
        x + w / 2,
        y + h / 2,
      ),
    );
  }

  private renderLoadoutCard(
    loadout: PressLoadoutDef,
    selected: boolean,
    x: number,
    y: number,
    w: number,
    h: number,
    compactDocked: boolean,
    fs: (px1080: number) => number,
  ): void {
    const locked = !loadout.unlocked;
    const cardG = new Graphics();
    cardG
      .roundRect(x, y, w, h, 3)
      .fill({ color: locked ? HEX.ironDark : selected ? HEX.ironMid : HEX.ironDark })
      .stroke({
        color: locked ? HEX.brassDark : selected ? HEX.amber : HEX.brass,
        width: selected && !locked ? 2.5 : 1.5,
      });
    this.view.addChild(cardG);

    const buttonLabel = locked ? 'LOCKED' : selected ? 'EQUIPPED' : 'SELECT LOADOUT';

    if (compactDocked) {
      if (w < 320 || h < 110) {
        const innerX = x + 10;
        const innerW = Math.max(100, w - 20);
        const statTag = `F${loadout.startingFingers} · C${loadout.startingClamps}`;
        const statText = makeText(
          statTag,
          {
            fontSize: 8.5,
            fontWeight: 'bold',
            fill: locked ? HEX.newsprintDim : HEX.brassLight,
          },
          x + w - 10,
          y + 12,
          1,
          0.5,
        );
        this.view.addChild(statText);

        const maxNameW = Math.max(80, innerW - statText.width - 8);
        const upperName = loadout.name.toUpperCase();
        const nameText = makeText(
          upperName,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 9.5,
            fontWeight: 'bold',
            fill: locked ? HEX.newsprintDim : selected ? HEX.amber : HEX.newsprint,
          },
          innerX,
          y + 12,
          0,
          0.5,
        );
        if (nameText.width > maxNameW) {
          const shrunk = Math.max(7.5, Math.floor((9.5 * maxNameW) / nameText.width * 2) / 2);
          nameText.style.fontSize = shrunk;
        }
        this.view.addChild(nameText);

        const divider = new Graphics();
        divider
          .moveTo(innerX, y + 21)
          .lineTo(x + w - 10, y + 21)
          .stroke({ color: locked ? HEX.brassDark : selected ? HEX.amberDim : HEX.brassDark, width: 1 });
        this.view.addChild(divider);

        const btnH = 21;
        const btnY = y + h - btnH - 6;
        const modTop = y + 24;
        const modMaxH = Math.max(20, btnY - modTop - 3);
        const clip = new Graphics();
        clip.rect(innerX - 2, modTop, innerW + 4, modMaxH).fill({ color: 0xffffff });
        const modWrap = new Container();
        modWrap.mask = clip;
        const modText = makeText(
          loadout.modifierSummary,
          {
            fontSize: 8.5,
            fill: locked ? HEX.newsprintDim : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: innerW,
            lineHeight: 10,
          },
          innerX,
          modTop + modMaxH / 2,
          0,
          0.5,
        );
        modWrap.addChild(modText);
        this.view.addChild(clip, modWrap);

        const shortBtnLabel = locked ? 'LOCKED' : selected ? 'EQUIPPED' : 'SELECT';
        this.view.addChild(
          makeBrassButton(shortBtnLabel, innerX, btnY, innerW, btnH, {
            disabled: locked,
            active: selected && !locked,
            fontSize: 8.5,
            onClick: () => {
              this.juice.triggerCameraJolt(2.5);
              this.engine.selectPressLoadout?.(loadout.id);
            },
          }),
        );
        return;
      }

      const btnW = Math.min(130, Math.max(106, Math.round(w * 0.34)));
      const btnH = 32;
      const textMaxW = Math.max(120, w - btnW - 30);

      const upperName = loadout.name.toUpperCase();
      const baseNameSize = fs(15);
      const approxNameW = upperName.length * baseNameSize * 0.64;
      const nameSize =
        approxNameW > textMaxW
          ? Math.max(8.5, Math.floor((baseNameSize * textMaxW) / approxNameW))
          : baseNameSize;

      this.view.addChild(
        makeText(
          upperName,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: nameSize,
            fontWeight: 'bold',
            fill: locked ? HEX.newsprintDim : selected ? HEX.amber : HEX.newsprint,
          },
          x + 12,
          y + Math.round(h * 0.19),
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          loadout.tagline,
          {
            fontSize: 9,
            fill: HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: textMaxW,
          },
          x + 12,
          y + Math.round(h * 0.39),
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          `FINGERS: ${loadout.startingFingers}  |  CLAMPS: ${loadout.startingClamps}`,
          {
            fontSize: 9.5,
            fontWeight: 'bold',
            fill: locked ? HEX.newsprintDim : HEX.brassLight,
          },
          x + 12,
          y + Math.round(h * 0.6),
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          loadout.modifierSummary,
          {
            fontSize: 9,
            fill: locked ? HEX.newsprintDim : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: textMaxW,
          },
          x + 12,
          y + Math.round(h * 0.81),
          0,
          0.5,
        ),
      );

      this.view.addChild(
        makeBrassButton(
          buttonLabel,
          x + w - btnW - 10,
          y + Math.round((h - btnH) / 2),
          btnW,
          btnH,
          {
            disabled: locked,
            active: selected && !locked,
            fontSize: 9,
            onClick: () => {
              this.juice.triggerCameraJolt(2.5);
              this.engine.selectPressLoadout?.(loadout.id);
            },
          },
        ),
      );
      return;
    }

    // Full Jam centered card
    const statusPill = new Graphics();
    statusPill
      .roundRect(x + 16, y + 16, w - 32, 24, 2)
      .fill({
        color: locked ? HEX.charcoal : selected ? HEX.amberDim : HEX.brassDark,
      })
      .stroke({
        color: locked ? HEX.brassDark : selected ? HEX.amber : HEX.brass,
        width: 1.2,
      });
    this.view.addChild(statusPill);
    this.view.addChild(
      makeText(
        locked ? 'SEALED CONFIGURATION' : selected ? 'ACTIVE CONFIGURATION' : 'AVAILABLE CONFIGURATION',
        { fontSize: fs(11), fontWeight: 'bold', letterSpacing: 1, fill: HEX.newsprint },
        x + w / 2,
        y + 28,
      ),
    );

    this.view.addChild(
      makeText(
        loadout.name.toUpperCase(),
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(21),
          fontWeight: 'bold',
          fill: locked ? HEX.newsprintDim : selected ? HEX.lampHot : HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: w - 28,
          align: 'center',
        },
        x + w / 2,
        y + 74,
      ),
    );

    this.view.addChild(
      makeText(
        loadout.tagline,
        {
          fontSize: fs(13),
          fill: HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: w - 32,
          align: 'center',
        },
        x + w / 2,
        y + 122,
      ),
    );

    // Riveted brass stat plate for FINGERS & CLAMPS
    const statY = y + 158;
    const statH = 54;
    const statG = new Graphics();
    statG
      .roundRect(x + 18, statY, w - 36, statH, 3)
      .fill({ color: HEX.ironPanel })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    statG.rect(x + w / 2, statY + 8, 1, statH - 16).fill({ color: HEX.brassDark });
    this.view.addChild(statG);

    this.view.addChild(
      makeText(
        `FINGERS: ${loadout.startingFingers}`,
        { fontSize: fs(14), fontWeight: 'bold', fill: locked ? HEX.newsprintDim : HEX.amber },
        x + 18 + (w - 36) * 0.25,
        statY + statH / 2,
      ),
    );
    this.view.addChild(
      makeText(
        `CLAMPS: ${loadout.startingClamps}`,
        { fontSize: fs(14), fontWeight: 'bold', fill: locked ? HEX.newsprintDim : HEX.brassLight },
        x + 18 + (w - 36) * 0.75,
        statY + statH / 2,
      ),
    );

    const modCenterY = Math.round((statY + statH + (y + h - 62)) * 0.5);
    this.view.addChild(
      makeText(
        loadout.modifierSummary,
        {
          fontSize: fs(13),
          fill: locked ? HEX.newsprintDim : HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: w - 36,
          align: 'center',
        },
        x + w / 2,
        modCenterY,
      ),
    );

    this.view.addChild(
      makeBrassButton(buttonLabel, x + 22, y + h - 54, w - 44, 38, {
        disabled: locked,
        active: selected && !locked,
        fontSize: fs(13),
        onClick: () => {
          this.juice.triggerCameraJolt(2.5);
          this.engine.selectPressLoadout?.(loadout.id);
        },
      }),
    );
  }

  public tick(deltaSec: number): void {
    this.pulseClock += deltaSec;
    if (!this.energizedGlow) return;
    this.energizedGlow.alpha = this.reducedFlashing
      ? 1
      : 0.78 + Math.sin(this.pulseClock * 5) * 0.22;
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
