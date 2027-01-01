import { Container, Graphics } from 'pixi.js';
import type { DeadpressEngine, GameState } from '../contracts';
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
    if (isJam) {
      const bg = new Graphics();
      bg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });
      this.view.addChild(bg);
      const mw = Math.min(540, width - 120);
      const mh = 154;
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
    const b = computeWallBounds(width, height);

    this.view.addChild(
      makeText(
        'WALL 4 — BREAKER PANEL & ARCHIVE CABINET',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 18,
          fontWeight: 'bold',
          letterSpacing: 3,
          fill: HEX.amber,
        },
        b.centerX,
        b.safeTop + 14,
      ),
    );

    const topY = b.safeTop + 38;
    const panelH = Math.min(Math.max(460, b.safeHeight - 44), 600);
    const gap = 36;
    const leftW = Math.round((b.safeWidth - gap) * 0.5);
    const rightW = b.safeWidth - gap - leftW;
    const cabX = b.safeLeft + leftW + gap;

    // -----------------------------------------------------------------------
    // Copper Bus Bridge connecting Breaker Panel -> Archive Electric Lock
    // -----------------------------------------------------------------------
    const bridge = new Graphics();
    const busX = b.safeLeft + leftW - 22;
    const bridgeY = topY + 236;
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
        topY + 24,
      ),
    );

    // Analog Voltmeter Dial
    const poweredCount = state.bunkerPuzzle.fuseSlots.filter((s) => s.powered).length;
    const totalSlots = Math.max(1, state.bunkerPuzzle.fuseSlots.length);
    const voltRatio = poweredCount / totalSlots;
    const dialCx = b.safeLeft + leftW / 2;
    const dialR = Math.min(40, Math.max(30, Math.round(panelH * 0.068)));
    const dialCy = topY + 38 + dialR;

    const meter = new Graphics();
    meter
      .circle(dialCx, dialCy, dialR)
      .fill({ color: HEX.ironDark })
      .stroke({ color: solved ? HEX.amber : HEX.brass, width: 3 });
    // Arc ticks from -150 deg to -30 deg
    for (let i = 0; i <= 6; i += 1) {
      const a = Math.PI + (i / 6) * Math.PI;
      const x1 = dialCx + Math.cos(a) * (dialR - 12);
      const y1 = dialCy + Math.sin(a) * (dialR - 12);
      const x2 = dialCx + Math.cos(a) * (dialR - 5);
      const y2 = dialCy + Math.sin(a) * (dialR - 5);
      meter.moveTo(x1, y1).lineTo(x2, y2).stroke({
        color: i >= 5 ? HEX.censorRed : HEX.newsprint,
        width: 2,
      });
    }
    // Pivoting needle
    const needleAngle = Math.PI + voltRatio * Math.PI;
    meter
      .moveTo(dialCx, dialCy + 4)
      .lineTo(
        dialCx + Math.cos(needleAngle) * (dialR - 14),
        dialCy + Math.sin(needleAngle) * (dialR - 14),
      )
      .stroke({ color: solved ? HEX.amber : HEX.censorRed, width: 2.5 });
    meter.circle(dialCx, dialCy + 4, 5).fill({ color: HEX.brass });
    this.view.addChild(meter);

    this.view.addChild(
      makeText(
        '0V',
        { fontSize: 8, fill: HEX.newsprintDim },
        dialCx - 24,
        dialCy + 14,
      ),
    );
    this.view.addChild(
      makeText(
        'MAX',
        { fontSize: 8, fill: HEX.censorRed },
        dialCx + 22,
        dialCy + 14,
      ),
    );
    this.view.addChild(
      makeText(
        solved ? 'STATUS: OVERRIDE' : `BUS LOAD: ${Math.round(voltRatio * 100)}%`,
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 1, fill: solved ? HEX.amber : HEX.newsprint },
        dialCx,
        dialCy + dialR + 14,
      ),
    );

    // Vertical Collector Bus Wire & proportional Fuse Slot sizing
    const fuseStartY = dialCy + dialR + 28;
    const noteH = Math.min(100, Math.max(76, Math.round(panelH * 0.165)));
    const noteY = topY + panelH - noteH - 16;
    const fuseAreaH = Math.max(198, noteY - fuseStartY - 12);
    const slotCount = Math.max(1, state.bunkerPuzzle.fuseSlots.length);
    const slotGap = 10;
    const slotH = Math.floor((fuseAreaH - slotGap * (slotCount - 1)) / slotCount);

    const collectorTop = fuseStartY + Math.round(slotH * 0.5);
    const collectorBottom = fuseStartY + (slotCount - 1) * (slotH + slotGap) + Math.round(slotH * 0.5);
    const glow = new Graphics();
    glow.rect(busX - 3, collectorTop, 6, Math.max(10, collectorBottom - collectorTop)).fill({
      color: solved ? HEX.amber : HEX.brassDark,
    });
    this.view.addChild(glow);
    this.energizedGlow = glow;

    // Fuse Slots with Glass Cartridge + Pivoting Knife-Switch Lever
    state.bunkerPuzzle.fuseSlots.forEach((slot, idx) => {
      const sy = fuseStartY + idx * (slotH + slotGap);
      const sx = b.safeLeft + 24;
      const sw = leftW - 60;
      const sh = slotH;

      const sg = new Graphics();
      sg.roundRect(sx, sy, sw, sh, 4)
        .fill({ color: HEX.ironDark })
        .stroke({ color: slot.powered ? HEX.amber : HEX.brassDark, width: 2 });

      // Horizontal copper branch wire reaching collector bus
      sg.rect(sx + sw, sy + sh / 2 - 2.5, busX - (sx + sw), 5).fill({
        color: slot.powered ? HEX.amber : HEX.brassDark,
      });

      // Tungsten indicator bulb
      sg.circle(sx + 24, sy + sh / 2, 9)
        .fill({ color: slot.powered ? HEX.amber : HEX.charcoal })
        .stroke({ color: HEX.brass, width: 1.5 });
      if (slot.powered) {
        sg.circle(sx + 24, sy + sh / 2, 16).fill({ color: HEX.amber, alpha: 0.16 });
      }

      // Glass cartridge fuse tube
      sg.roundRect(sx + 48, sy + sh / 2 - 11, 56, 22, 4)
        .fill({ color: slot.powered ? HEX.amberDim : HEX.charcoal, alpha: 0.85 })
        .stroke({ color: HEX.newsprintDim, width: 1 });
      sg.rect(sx + 46, sy + sh / 2 - 11, 10, 22).fill({ color: HEX.brass });
      sg.rect(sx + 96, sy + sh / 2 - 11, 10, 22).fill({ color: HEX.brass });
      sg.moveTo(sx + 56, sy + sh / 2)
        .lineTo(sx + 96, sy + sh / 2)
        .stroke({ color: slot.powered ? HEX.newsprint : HEX.brassDark, width: 2 });

      // Pivoting Knife-Switch icon (UP when powered, DOWN when open)
      const kPivotX = sx + 122;
      const kPivotY = sy + sh / 2;
      sg.moveTo(kPivotX, kPivotY)
        .lineTo(kPivotX + 16, slot.powered ? kPivotY - 22 : kPivotY + 22)
        .stroke({ color: slot.powered ? HEX.amber : HEX.newsprintDim, width: 4 });
      sg.circle(kPivotX + 16, slot.powered ? kPivotY - 22 : kPivotY + 22, 4).fill({
        color: slot.powered ? HEX.censorRed : HEX.brassDark,
      });

      this.view.addChild(sg);

      this.view.addChild(
        makeText(
          slot.label,
          {
            fontSize: 11.5,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: slot.powered ? HEX.amber : HEX.newsprint,
          },
          sx + 154,
          sy + 28,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          slot.powered ? 'ENERGIZED · BUS LIVE' : 'OPEN CIRCUIT',
          { fontSize: 9.5, fill: slot.powered ? HEX.newsprint : HEX.newsprintDim },
          sx + 154,
          sy + 52,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeBrassButton(
          slot.powered ? 'CUT POWER' : 'THROW FUSE',
          sx + sw - 124,
          sy + 25,
          108,
          34,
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

    // Pinned Cipher Scrap Note from Wall 2 Loose Brass Plate
    const noteX = b.safeLeft + 24;
    const noteW = leftW - 48;
    const hasClue = Boolean(state.bunkerPuzzle.cipherClueText);
    drawBrassPanel(this.view, noteX, noteY, noteW, noteH, {
      fill: hasClue ? HEX.ironMid : HEX.ironDark,
      border: hasClue ? HEX.amber : HEX.brassDark,
      rivets: false,
    });
    this.view.addChild(
      makeText(
        hasClue ? 'PINNED CIPHER SCRAP (WALL 2 PLATE)' : 'CIPHER SCRAP — EMPTY',
        { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 1.2, fill: hasClue ? HEX.amber : HEX.brassLight },
        noteX + 16,
        noteY + 24,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        state.bunkerPuzzle.cipherClueText ??
          'Inspect loose brass plates or Living Slug whispers for relay notes.',
        {
          fontSize: 10,
          fill: hasClue ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: noteW - 32,
        },
        noteX + 16,
        noteY + 58,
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
        topY + 24,
      ),
    );

    const keyH = Math.min(130, Math.max(104, Math.round(panelH * 0.215)));
    const keyY = topY + panelH - keyH - 16;
    const drawerAreaTop = topY + 50;
    const drawerAreaH = Math.max(196, keyY - drawerAreaTop - 16);
    const dCount = Math.max(1, state.bunkerPuzzle.archiveDrawers.length);
    const dGap = 14;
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
      // Brass pull handle
      dg.roundRect(dx + dw / 2 - 28, dy + dh - 20, 56, 8, 3).fill({
        color: drawer.locked ? HEX.brassDark : HEX.brassLight,
      });
      this.view.addChild(dg);

      this.view.addChild(
        makeText(
          drawer.label,
          {
            fontSize: 12,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: drawer.locked ? HEX.censorRed : HEX.amber,
          },
          dx + 16,
          dy + 26,
          0,
          0.5,
        ),
      );

      if (drawer.opened) {
        // Aged newsprint dossier card inside opened drawer
        const dos = new Graphics();
        dos
          .roundRect(dx + 16, dy + 48, dw - 160, 68, 2)
          .fill({ color: HEX.newsprint, alpha: 0.14 })
          .stroke({ color: HEX.brass, width: 1 });
        this.view.addChild(dos);
        this.view.addChild(
          makeText(
            drawer.contentsSummary ?? 'EMPTY DRAWER',
            {
              fontSize: 10,
              fill: HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: dw - 180,
            },
            dx + 28,
            dy + 82,
            0,
            0.5,
          ),
        );
      } else {
        this.view.addChild(
          makeText(
            drawer.locked
              ? 'LOCKED — ENERGIZE BREAKER CONDUIT TO RELEASE TUMBLER'
              : 'UNLOCKED — CLICK TO INSPECT DOSSIER',
            {
              fontSize: 10,
              fill: drawer.locked ? HEX.censorRed : HEX.newsprintDim,
              wordWrap: true,
              wordWrapWidth: dw - 160,
            },
            dx + 16,
            dy + 78,
            0,
            0.5,
          ),
        );
      }

      this.view.addChild(
        makeBrassButton(
          drawer.locked ? 'LOCKED' : drawer.opened ? 'CLOSE' : 'OPEN',
          dx + dw - 122,
          dy + 54,
          104,
          34,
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

    // Master Override Keyhole housing with cylinder & key graphic
    const keyX = cabX + 26;
    const keyW = rightW - 52;
    const hasKey = state.bunkerPuzzle.hasMasterOverrideKey;
    const armed = state.bunkerPuzzle.finalOverrideArmed;
    drawBrassPanel(this.view, keyX, keyY, keyW, keyH, {
      fill: HEX.ironDark,
      border: armed || hasKey ? HEX.amber : HEX.censorRedDark,
      borderWidth: 2,
      rivets: false,
    });

    const lockCx = keyX + 46;
    const lockCy = keyY + Math.round(keyH * 0.52);
    const lockG = new Graphics();
    lockG
      .circle(lockCx, lockCy, 26)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: hasKey || armed ? HEX.amber : HEX.brassDark, width: 3 });
    if (hasKey || armed) {
      // Inserted ornate brass override key
      lockG
        .roundRect(lockCx - 16, lockCy - 5, 32, 10, 3)
        .fill({ color: HEX.amber })
        .stroke({ color: HEX.ironDark, width: 1.5 });
      lockG.circle(lockCx, lockCy, 4).fill({ color: HEX.ironDark });
    } else {
      // Dark keyhole slot
      lockG.circle(lockCx, lockCy - 5, 5).fill({ color: HEX.ironDark });
      lockG.poly([lockCx - 3, lockCy - 2, lockCx + 3, lockCy - 2, lockCx + 6, lockCy + 14, lockCx - 6, lockCy + 14]).fill({ color: HEX.ironDark });
    }
    this.view.addChild(lockG);

    this.view.addChild(
      makeText(
        'MASTER OVERRIDE KEYHOLE',
        { fontSize: 11.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.brassLight },
        keyX + 90,
        keyY + 34,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        armed
          ? 'FINAL EDITION ARMED — CHIEF EDITOR DISCONNECTED.'
          : hasKey
            ? 'OVERRIDE KEY INSERTED — READY TO PRINT FINAL EDITION.'
            : 'Key missing. Solve Breaker Conduit & inspect Archive Drawer 2.',
        {
          fontSize: 10,
          fill: armed ? HEX.amber : hasKey ? HEX.newsprint : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: keyW - 248,
        },
        keyX + 90,
        keyY + 74,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        armed ? 'ARMED' : 'TURN KEY',
        keyX + keyW - 138,
        keyY + 46,
        120,
        36,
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
    if (state.phase === 'true_ending' || armed) {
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
          'EXTRA! EXTRA! — FINAL EDITION PRINTED',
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
          'CHIEF EDITOR DISCONNECTED · MASTER OVERRIDE COMPLETE',
          { fontSize: 12, fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.newsprint },
          mx + mw / 2,
          my + 96,
        ),
      );
      this.view.addChild(
        makeText(
          `DIGITS LOST: ${state.hands.totalFingersLost}/10  ·  FINAL IMPRESSIONS: ${state.cycle.bankedImpressions}  ·  STAMPS: ${state.economy.brassStamps}`,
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
