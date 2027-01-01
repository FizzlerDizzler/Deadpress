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
} from './wallUtils';

export class Wall4BreakerScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;

  public constructor(engine: DeadpressEngine) {
    this.engine = engine;
  }

  public update(state: GameState, width: number, height: number): void {
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    drawBunkerBackdrop(
      this.view,
      width,
      height,
      state.bunkerPuzzle.breakerSequenceSolved ? HEX.amber : HEX.brassDark,
      state.settings.reducedFlashing,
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

    const topY = b.safeTop + 42;
    const panelH = Math.min(b.safeHeight - 54, 520);
    const gap = 24;
    const leftW = Math.round((b.safeWidth - gap) * 0.5);
    const rightW = b.safeWidth - gap - leftW;

    // 1. Iron Breaker Panel (left)
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, panelH, {
      fill: HEX.ironPanel,
      border: state.bunkerPuzzle.breakerSequenceSolved ? HEX.amber : HEX.brass,
      borderWidth: 2.5,
    });
    this.view.addChild(
      makeText(
        'HIGH-VOLTAGE FUSE CONDUIT',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + 26,
      ),
    );

    // Status indicator lamps
    const solved = state.bunkerPuzzle.breakerSequenceSolved;
    this.view.addChild(
      makeText(
        solved
          ? 'STATUS: CIRCUIT ENERGIZED'
          : 'STATUS: RELAY INCOMPLETE — TOGGLE FUSES',
        {
          fontSize: 10.5,
          fontWeight: 'bold',
          fill: solved ? HEX.amber : HEX.newsprintDim,
        },
        b.safeLeft + leftW / 2,
        topY + 50,
      ),
    );

    state.bunkerPuzzle.fuseSlots.forEach((slot, idx) => {
      const sy = topY + 78 + idx * 102;
      const sx = b.safeLeft + 26;
      const sw = leftW - 52;
      const sh = 86;

      const sg = new Graphics();
      sg.roundRect(sx, sy, sw, sh, 4)
        .fill({ color: HEX.ironDark })
        .stroke({ color: slot.powered ? HEX.amber : HEX.brassDark, width: 2 });

      // Tungsten indicator bulb
      sg.circle(sx + 28, sy + sh / 2, 10)
        .fill({ color: slot.powered ? HEX.amber : HEX.charcoal })
        .stroke({ color: HEX.brass, width: 1.5 });
      if (slot.powered) {
        sg.circle(sx + 28, sy + sh / 2, 18).fill({ color: HEX.amber, alpha: 0.16 });
      }
      // Copper bus bar
      sg.rect(sx + 54, sy + sh / 2 - 4, 34, 8).fill({
        color: slot.powered ? HEX.brassLight : HEX.brassDark,
      });
      this.view.addChild(sg);

      this.view.addChild(
        makeText(
          slot.label,
          {
            fontSize: 12,
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: slot.powered ? HEX.amber : HEX.newsprint,
          },
          sx + 104,
          sy + 28,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          slot.powered ? 'ENERGIZED' : 'OPEN CIRCUIT',
          { fontSize: 10, fill: slot.powered ? HEX.newsprint : HEX.newsprintDim },
          sx + 104,
          sy + 54,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeBrassButton(
          slot.powered ? 'CUT POWER' : 'THROW FUSE',
          sx + sw - 134,
          sy + 26,
          116,
          34,
          {
            active: slot.powered,
            fontSize: 10,
            onClick: () => this.engine.toggleBreakerFuse(slot.slotIndex),
          },
        ),
      );
    });

    // Owned fuses footer
    this.view.addChild(
      makeText(
        `OWNED FUSES: ${state.bunkerPuzzle.ownedFuseIds.length}`,
        { fontSize: 10, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + panelH - 30,
      ),
    );

    // 2. Archive Cabinet & Master Override Keyhole (right)
    const cabX = b.safeLeft + leftW + gap;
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
        topY + 26,
      ),
    );

    state.bunkerPuzzle.archiveDrawers.forEach((drawer, idx) => {
      const dy = topY + 66 + idx * 134;
      const dx = cabX + 26;
      const dw = rightW - 52;
      const dh = 114;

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
      this.view.addChild(
        makeText(
          drawer.opened
            ? (drawer.contentsSummary ?? 'EMPTY DRAWER')
            : drawer.locked
              ? 'LOCKED — ENERGIZE BREAKER CONDUIT'
              : 'UNLOCKED — CLICK TO INSPECT',
          {
            fontSize: 10,
            fill: drawer.opened ? HEX.newsprint : HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: dw - 156,
          },
          dx + 16,
          dy + 60,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeBrassButton(
          drawer.locked ? 'LOCKED' : drawer.opened ? 'CLOSE' : 'OPEN',
          dx + dw - 122,
          dy + 34,
          104,
          34,
          {
            disabled: drawer.locked,
            active: drawer.opened,
            fontSize: 10,
            onClick: () => this.engine.openArchiveDrawer(drawer.drawerId),
          },
        ),
      );
    });

    // Master Override Keyhole housing
    const keyY = topY + panelH - 134;
    const keyX = cabX + 26;
    const keyW = rightW - 52;
    const hasKey = state.bunkerPuzzle.hasMasterOverrideKey;
    const armed = state.bunkerPuzzle.finalOverrideArmed;
    drawBrassPanel(this.view, keyX, keyY, keyW, 108, {
      fill: HEX.ironDark,
      border: armed || hasKey ? HEX.amber : HEX.censorRedDark,
      rivets: false,
    });
    this.view.addChild(
      makeText(
        'MASTER OVERRIDE KEYHOLE',
        { fontSize: 11.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.brassLight },
        keyX + 20,
        keyY + 28,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        armed
          ? 'FINAL EDITION ARMED — CHIEF EDITOR DISCONNECTED.'
          : hasKey
            ? 'OVERRIDE KEY FOUND — READY TO ARM.'
            : 'Key missing. Solve Breaker Conduit & search Archive.',
        {
          fontSize: 10,
          fill: armed ? HEX.amber : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: keyW - 180,
        },
        keyX + 20,
        keyY + 64,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        armed ? 'ARMED' : 'TURN KEY',
        keyX + keyW - 140,
        keyY + 36,
        120,
        36,
        {
          disabled: !hasKey || armed,
          active: hasKey && !armed,
          fontSize: 10.5,
          onClick: () => this.engine.armFinalOverride(),
        },
      ),
    );
  }

  public tick(_deltaSec: number): void {
    /* Static wall in Sprint 1 shell */
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
